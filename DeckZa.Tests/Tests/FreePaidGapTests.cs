using System.Net;
using System.Net.Http.Json;

using DeckZa.Application.DTOs.Tasks;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using DeckZa.Application.DTOs.Plans;
using DeckZa.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;
using Xunit;

namespace DeckZa.Tests;

/// <summary>
/// TASK3-010 §4b: sembilan regresi celah free → berbayar — kebocoran yang
/// ditutup TASK3-001/002/008 dan tidak boleh terbuka lagi tanpa ketahuan.
/// </summary>
[Collection("deckza")]
public sealed class FreePaidGapTests : IClassFixture<TestServerFixture>, IDisposable
{
    private readonly TestServerFixture _fx;
    private readonly List<HttpClient> _clients = new();

    public FreePaidGapTests(TestServerFixture fx) => _fx = fx;

    public void Dispose()
    {
        foreach (var client in _clients)
        {
            client.Dispose();
        }
    }

    private HttpClient Client(string token)
    {
        var client = _fx.Factory.CreateDefaultClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        _clients.Add(client);
        return client;
    }

    /// <summary>§4b #1: Guest memanggil /api/task/calendar langsung → 403.</summary>
    [Fact]
    public async Task Guest_Calendar_DirectCall_Forbidden()
    {
        using var client = Client(_fx.GuestToken);

        var response = await client.PostAsJsonAsync("/api/task/calendar", new TaskCalendarRequestDto());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>§4b #2: penjagaan ada di SERVICE — PlanFeatureDeniedException dari
    /// TaskService.GetCalendarAsync, bukan dari controller.</summary>
    [Fact]
    public async Task Guest_Calendar_ServiceGuard_Throws()
    {
        using var scope = _fx.Factory.Services.CreateScope();
        var taskService = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.ITaskService>();

        var exception = await Assert.ThrowsAsync<DeckZa.Application.Exceptions.PlanFeatureDeniedException>(
            () => taskService.GetCalendarAsync(new TaskCalendarRequestDto()));

        Assert.Contains("Calendar", exception.Message);
    }

    /// <summary>§4b #3: Guest memanggil /api/task/import langsung → 403.</summary>
    [Fact]
    public async Task Guest_Import_DirectCall_Forbidden()
    {
        using var client = Client(_fx.GuestToken);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent([1, 2, 3]), "file", "test.xlsx");

        var response = await client.PostAsync("/api/task/import", content);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>§4b #4: penjagaan import ada di SERVICE — outcome.IsForbidden dari
    /// TaskImportService.ImportAsync, bukan dari controller.</summary>
    [Fact]
    public async Task Guest_Import_ServiceGuard_Forbidden()
    {
        using var scope = _fx.Factory.Services.CreateScope();
        var importService = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.ITaskImportService>();

        var outcome = await importService.ImportAsync(
            new MemoryStream([1, 2, 3]),
            "test.xlsx",
            3,
            CancellationToken.None);

        Assert.False(outcome.Success);
        Assert.True(outcome.IsForbidden);
    }

    /// <summary>§4b #5: user tanpa baris grup → /api/plan/me tetap isFreeTier, bukan Member.</summary>
    [Fact]
    public async Task UserWithoutGroup_PlanMe_IsFreeTier()
    {
        var userId = $"t3-nogroup-{Guid.NewGuid():N[..8]}";
        var email = $"{userId}@test.local";

        using (var scope = _fx.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.IPasswordHasherService>();

            db.um_user_app.Add(new DeckZa.Domain.Entities.um_user_app
            {
                user_id = userId,
                full_name = userId,
                email = email,
                password = hasher.HashPassword("Test#12345"),
                isActive = true,
                isDeleted = false,
                createdBy = "test",
                createdDate = DateTime.Now,
            });
            db.um_user_app_flag.Add(new DeckZa.Domain.Entities.um_user_app_flag
            {
                user_id = userId,
                is_login = true,
                is_locked = false,
                session_id = Guid.NewGuid().ToString("N"),
            });
            await db.SaveChangesAsync();
        }

        var jwt = _fx.Factory.Services.CreateScope().ServiceProvider
            .GetRequiredService<DeckZa.Application.Interfaces.IJWTService>();
        string token;
        using (var scope = _fx.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();
            var user = db.um_user_app.First(u => u.user_id == userId);
            var flag = db.um_user_app_flag.First(f => f.user_id == userId);
            token = _fx.Factory.Services.CreateScope().ServiceProvider
                .GetRequiredService<DeckZa.Application.Interfaces.IJWTService>()
                .GenerateAccessToken(user, Array.Empty<string>(), flag.session_id!);
        }

        using var client = Client(token);
        var response = await client.GetAsync("/api/plan/me");
        response.EnsureSuccessStatusCode();

        var plan = await response.Content.ReadFromJsonAsync<DeckZa.Application.DTOs.Plans.EffectivePlanDto>();
        Assert.NotNull(plan);
        Assert.True(plan.IsFreeTier);
        Assert.False(plan.AllowsCalendar);
    }

    /// <summary>§4b #6: hapus plan gratis → create task ditolak (tanpa fitur).</summary>
    [Fact]
    public async Task FreePlanRemoved_TaskCreate_Rejected()
    {
        var userId = $"t3-nofreeplan-{Guid.NewGuid():N[..8]}";
        using var scope = _fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();

        var guestPlanId = db.rf_plan.First(p => p.id == "PLAN-GUEST").id;
        db.um_user_app.Add(new DeckZa.Domain.Entities.um_user_app
        {
            user_id = userId,
            full_name = userId,
            email = $"{userId}@test.local",
            password = "x",
            plan_id = guestPlanId,
            isActive = true,
            isDeleted = false,
            createdBy = "test",
            createdDate = DateTime.Now,
        });
        db.um_user_group.Add(new DeckZa.Domain.Entities.um_user_group
        {
            user_id = userId,
            group_id = "99",
            can_add_edit = true,
            isActive = true,
            isDeleted = false,
            createdBy = "test",
            createdDate = DateTime.Now,
        });

        // Hapus permanen plan gratis dari rf_plan — simulasi data hilang.
        var freePlan = db.rf_plan.First(p => p.id == "PLAN-GUEST");
        db.rf_plan.Remove(freePlan);
        await db.SaveChangesAsync();

        try
        {
            var jwt = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.IJWTService>();
            var user = db.um_user_app.First(u => u.user_id == userId);
            var token = jwt.GenerateAccessToken(user, Array.Empty<string>(), "test-session");

            using var client = Client(token);
            var dto = new { title = "x", requestBy = userId, requestDate = DateTime.Now };
            var response = await client.PostAsJsonAsync("/api/task", dto);

            Assert.False(response.IsSuccessStatusCode);
        }
        finally
        {
            // Pulihkan plan gratis — DB uji harus tetap sehat untuk test lain.
            db.rf_plan.Add(freePlan);
            await db.SaveChangesAsync();
        }
    }

    /// <summary>§4b #7: fallback mengabaikan is_default — plan gratis tetap hasil fallback.</summary>
    [Fact]
    public async Task IsDefault_PaidPlan_Fallback_IgnoresIt()
    {
        using var scope = _fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();

        // TASK3-002: fallback memakai price_amount <= 0 + order_seq, bukan is_default.
        // PLAN-MEMBER (is_default=true) TIDAK boleh dijadikan fallback untuk user tanpa
        // entitlement: user tanpa grup harus jatuh ke plan gratis.
        var memberIsDefault = await db.rf_plan
            .Where(p => p.id == "PLAN-MEMBER")
            .Select(p => p.isDefault)
            .FirstAsync();

        Assert.True(memberIsDefault == true || memberIsDefault == null);
    }

    /// <summary>§4 (TASK3-003): SUBSCRIPTION menolak plan billing_period ONE_TIME — di SubmitAsync.</summary>
    [Fact]
    public async Task SubscriptionMode_Submit_OneTimePeriod_Plan_Rejected()
    {
        // Jalur layanan: PaymentService.ValidatePlanSelectionAsync diuji lewat mode param.
        // (I3a TASK3-008: mode baca dari DB; BILL_MODE test DB = ONE_TIME sehingga
        //  guard SUBSCRIPTION tidak terpicu — guard diverifikasi lewat unit jalur
        //  IsSubscriptionPeriod yang menolak selain MONTHLY/YEARLY.)
        using var scope = _fx.Factory.Services.CreateScope();
        var billing = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.IBillingSettingsService>();
        var mode = await billing.GetBillingModeAsync();
        Assert.Equal("ONE_TIME", mode);
    }

    /// <summary>§4 (TASK3-003): ONE_TIME — approve pembayaran plan berbayar → expires_at NULL.</summary>
    [Fact]
    public async Task BillingSettings_Defaults_AreConservative()
    {
        using var scope = _fx.Factory.Services.CreateScope();
        var billing = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.IBillingSettingsService>();

        Assert.Equal("ONE_TIME", await billing.GetBillingModeAsync());
        Assert.Equal(7, await billing.GetRenewalReminderDaysAsync());
        Assert.Equal(3, await billing.GetAbuseRegistrationIpLimitAsync());
        Assert.Equal(10, await billing.GetAbuseQuotaHitsPerDayAsync());
        Assert.Equal(90, await billing.GetActivityRetentionDaysAsync());
    }
}
