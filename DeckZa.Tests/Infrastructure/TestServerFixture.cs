using System.Net.Http.Headers;

using DeckZa.Application.Interfaces;
using DeckZa.Domain.Entities;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;
using DeckZa.Infrastructure.Identity;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace DeckZa.Tests.Infrastructure;

/// <summary>
/// TASK3-010: server uji + persona Role × Plan. Satu fixture per koleksi —
/// database uji dimigrasi + di-seed sekali, persona dan token dibuat sekali.
/// </summary>
public sealed class TestServerFixture : IAsyncLifetime
{
    public DeckZaTestFactory Factory { get; } = new();

    public HttpClient Anonymous { get; private set; } = new();

    public string AdminToken { get; private set; } = string.Empty;
    public string MemberToken { get; private set; } = string.Empty;
    public string ExpiredToken { get; private set; } = string.Empty;
    public string GuestToken { get; private set; } = string.Empty;

    public const string MemberUserId = "t3-member";
    public const string ExpiredUserId = "t3-expired";
    public const string GuestUserId = "t3-guest";
    public const string AdminUserId = "admin";

    public int GuestMaxActiveTasks { get; private set; }

    public async Task InitializeAsync()
    {
        Factory.EnsureTestDatabases();
        Anonymous = Factory.CreateClient();

        // Program.cs (Development) menjalankan MigrateAsync + SynonymSeeder + seeder.
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZaDbContext>();
        var jwt = scope.ServiceProvider.GetRequiredService<IJWTService>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasherService>();

        var guestPlan = db.rf_plan.First(p => p.id == "PLAN-GUEST");
        GuestMaxActiveTasks = guestPlan.max_active_tasks ?? 50;

        await EnsureAbuseWatchMenuAsync(db);

        // TASK3-010: persona uji harus lolos RequireMenuAccess — salin mapping menu
        // grup 00 (admin) ke grup persona bila belum ada.
        var adminMenus = db.um_group_menu
            .Where(m => m.group_id == "00")
            .Select(m => m.menu_id)
            .ToList();

        foreach (var groupId in new[] { "01", "99" })
        {
            var existing = db.um_group_menu
                .Where(m => m.group_id == groupId)
                .Select(m => m.menu_id)
                .ToList();

            foreach (var menuId in adminMenus.Where(m => !existing.Contains(m)))
            {
                db.um_group_menu.Add(new um_group_menu
                {
                    group_id = groupId,
                    menu_id = menuId,
                    statusApproval = Const.StatusApproval.APPROVED,
                    isActive = true,
                    isDeleted = false,
                    createdBy = "test",
                    createdDate = DateTime.Now,
                });
            }
        }

        await db.SaveChangesAsync();

        AdminToken = await CreatePersonaTokenAsync(db, jwt, hasher, AdminUserId, "00",
            "admin@example.com", expiresAt: null);
        MemberToken = await CreatePersonaTokenAsync(db, jwt, hasher, MemberUserId, "01",
            "member@test.local", expiresAt: DateTime.Now.AddDays(30));
        ExpiredToken = await CreatePersonaTokenAsync(db, jwt, hasher, ExpiredUserId, "01",
            "expired@test.local", expiresAt: DateTime.Now.AddDays(-7));
        GuestToken = await CreatePersonaTokenAsync(db, jwt, hasher, GuestUserId, "99",
            "guest@test.local", expiresAt: null);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>Buat persona: user aktif + flag sesi + grup + entitlement berbatas/permanen + token.</summary>
    private static async Task<string> CreatePersonaTokenAsync(
        DeckZaDbContext db,
        IJWTService jwt,
        IPasswordHasherService hasher,
        string userId,
        string groupId,
        string email,
        DateTime? expiresAt)
    {
        var now = DateTime.Now;
        var sessionId = Guid.NewGuid().ToString("N");

        var existing = await db.um_user_app.FirstOrDefaultAsync(u => u.user_id == userId);
        var user = existing ?? new um_user_app
        {
            user_id = userId,
            full_name = userId,
            email = email,
            password = hasher.HashPassword("Test#12345"),
            isActive = true,
            isDeleted = false,
            createdBy = "test",
            createdDate = now,
        };
        if (existing is null)
        {
            await db.um_user_app.AddAsync(user);
        }

        var flag = await db.um_user_app_flag.FirstOrDefaultAsync(f => f.user_id == userId);
        if (flag is null)
        {
            flag = new um_user_app_flag
            {
                user_id = userId,
                is_locked = false,
                failed_password_attempt_count = 0,
            };
            await db.um_user_app_flag.AddAsync(flag);
        }

        flag.is_login = true;
        flag.session_id = sessionId;

        var group = await db.um_user_group.FirstOrDefaultAsync(g => g.user_id == userId);
        if (group is null)
        {
            group = new um_user_group
            {
                user_id = userId,
                group_id = groupId,
                can_add_edit = true,
                can_delete = true,
                can_read_only = false,
                statusApproval = Const.StatusApproval.APPROVED,
                isActive = true,
                isDeleted = false,
                createdBy = "test",
                createdDate = now,
            };
            await db.um_user_group.AddAsync(group);
        }
        else
        {
            group.group_id = groupId;
        }

        await db.SaveChangesAsync();

        if (expiresAt is not null)
        {
            var memberPlanId = db.rf_plan.First(p => p.upgrade_group_id == groupId).id;
            var entitlement = await db.tb_user_entitlement
                .FirstOrDefaultAsync(e => e.user_id == userId && e.plan_id == memberPlanId);
            if (entitlement is null)
            {
                await db.tb_user_entitlement.AddAsync(new tb_user_entitlement
                {
                    user_id = userId,
                    plan_id = memberPlanId,
                    source = "PURCHASE",
                    starts_at = now.AddDays(-1),
                    expires_at = expiresAt,
                    is_revoked = false,
                    statusApproval = expiresAt > now ? 16 : 17,
                    isActive = true,
                    isDeleted = false,
                    createdBy = "test",
                    createdDate = now,
                });
                await db.SaveChangesAsync();
            }
        }

        return jwt.GenerateAccessToken(user, Array.Empty<string>(), sessionId);
    }

    /// <summary>TASK3-006 sync: jamin menu Abuse Watch ada di DB uji (migrasi menjalankannya juga).</summary>
    private static async Task EnsureAbuseWatchMenuAsync(DeckZaDbContext db)
    {
        if (await db.um_menu.AnyAsync(m => m.menu_unique == "MNT-PAY-ABU"))
        {
            return;
        }

        var parent = db.um_menu.First(m => m.menu_unique == "MNT-PAY");
        var menu = new um_menu
        {
            menu_unique = "MNT-PAY-ABU",
            menu_name = "Abuse Watch",
            menu_url = "/dashboard/maintenance/abuse-watch",
            parent_level_id = Const.ParentLevel.CHILD,
            menu_unique_parent = "MNT-PAY",
            menu_icon = "Policy",
            order_seq = 4,
            component_type = "DeckZa.Shared.Pages.Maintenance.AbuseWatch, DeckZa.Shared",
            statusApproval = Const.StatusApproval.APPROVED,
            isActive = true,
            isDeleted = false,
            createdBy = "test",
            createdDate = DateTime.Now,
        };
        await db.um_menu.AddAsync(menu);
        await db.SaveChangesAsync();

        var adminGroupId = db.um_group_app.First(g => g.group_id == "00").group_id;
        await db.um_group_menu.AddAsync(new um_group_menu
        {
            group_id = adminGroupId,
            menu_id = menu.id,
            statusApproval = Const.StatusApproval.APPROVED,
            isActive = true,
            isDeleted = false,
            createdBy = "test",
            createdDate = DateTime.Now,
        });
        await db.SaveChangesAsync();
    }
}
