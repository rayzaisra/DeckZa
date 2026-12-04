using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using DeckZa.Application.DTOs.Tasks;
using DeckZa.Domain.Entities;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;
using DeckZa.Tests.Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace DeckZa.Tests;

/// <summary>
/// TASK3-010 matriks Role × Plan. Persona: admin (grup 00), member aktif,
/// member expired, guest — masing-masing dengan token nyata (bukan claim palsu).
/// </summary>
[Collection("deckza")]
public sealed class PlanGateTests : IClassFixture<TestServerFixture>, IDisposable
{
    private readonly TestServerFixture _fx;
    private readonly List<HttpClient> _clients = new();

    public PlanGateTests(TestServerFixture fx) => _fx = fx;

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

    [Theory]
    [InlineData("admin")]
    [InlineData("member")]
    public async Task Calendar_Allowed(string persona)
    {
        var token = persona == "admin" ? _fx.AdminToken : _fx.MemberToken;
        using var client = Client(token);

        var response = await client.PostAsJsonAsync("/api/task/calendar", new TaskCalendarRequestDto());

        Assert.NotEqual(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("expired")]
    [InlineData("guest")]
    public async Task Calendar_Denied(string persona)
    {
        var token = persona == "guest" ? _fx.GuestToken : _fx.ExpiredToken;
        using var client = Client(token);

        var response = await client.PostAsJsonAsync("/api/task/calendar", new TaskCalendarRequestDto());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Import_Guest_Denied()
    {
        using var client = Client(_fx.GuestToken);

        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent([1, 2, 3]), "file", "test.xlsx");

        var response = await client.PostAsync("/api/task/import", content);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task TaskCreate_Member_UnderLimit_Succeeds()
    {
        SeedTaskMaster(_fx, TestServerFixture.MemberUserId);

        using var client = Client(_fx.MemberToken);
        var dto = ValidTaskDto(TestServerFixture.MemberUserId);

        var response = await client.PostAsJsonAsync("/api/task", dto);

        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task TaskCreate_Guest_Rejected_WhenQuotaReached()
    {
        // Guest: 50 task aktif. Buat 50 langsung via DbContext lalu POST ke-51.
        SeedTaskMaster(_fx, TestServerFixture.GuestUserId);

        using var scope = _fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();
        var statusId = db.rf_status
            .Where(s => s.owner_user_id == TestServerFixture.GuestUserId)
            .Select(s => s.status_id)
            .First();

        for (var i = 0; i < _fx.GuestMaxActiveTasks; i++)
        {
            db.tb_task.Add(new tb_task
            {
                id = Guid.NewGuid(),
                application_id = SeedApplicationId(TestServerFixture.GuestUserId),
                title = $"bulk-{i}",
                request_by = TestServerFixture.GuestUserId,
                status_id = statusId,
                isActive = true,
                isDeleted = false,
                statusApproval = Const.StatusApproval.APPROVED,
                createdBy = TestServerFixture.GuestUserId,
                createdDate = DateTime.Now,
            });
        }
        await db.SaveChangesAsync();

        using var client = Client(_fx.GuestToken);
        var dto = ValidTaskDto(TestServerFixture.GuestUserId);
        var response = await client.PostAsJsonAsync("/api/task", dto);

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task MasterData_FourthRow_Rejected_ForGuest()
    {
        // Kuota guest: 3 baris master per tabel (PLAN-GUEST.MaxMasterRowsPerTable = 3).
        using var client = Client(_fx.GuestToken);
        for (var i = 1; i <= 4; i++)
        {
            var dto = new { id = string.Empty, description = $"app-{Guid.NewGuid():N}" };
            var response = await client.PostAsJsonAsync("/api/master-data/rf_application", dto);

            if (i <= 3)
            {
                Assert.True(response.IsSuccessStatusCode, $"row {i} should succeed");
            }
            else
            {
                Assert.False(response.IsSuccessStatusCode, "4th row should be rejected");
            }
        }
    }

    [Fact]
    public async Task PlanSelect_OneTime_GuestPlan_Rejected()
    {
        using var client = Client(_fx.GuestToken);

        var response = await client.PostAsJsonAsync("/api/plan/select", new { planId = "PLAN-GUEST" });

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task PlanSelect_Member_OwnedPlan_Allowed()
    {
        using var client = Client(_fx.MemberToken);

        var response = await client.PostAsJsonAsync("/api/plan/select", new { planId = "PLAN-MEMBER" });

        Assert.True(response.IsSuccessStatusCode);
    }

    private static string SeedApplicationId(string userId) => $"app-{userId}";

    private static TaskEditDto ValidTaskDto(string userId) => new()
    {
        Title = $"test-{Guid.NewGuid():N}",
        RequestBy = userId,
        RequestDate = DateTime.Now,
        ApplicationId = SeedApplicationId(userId),
        TaskTypeId = $"TT-{userId}",
        TaskPriorityId = $"TP-{userId}",
    };

    /// <summary>Seed master data minimal per persona agar CreateAsync lolos validasi referensi.</summary>
    internal static void SeedTaskMaster(TestServerFixture fx, string userId)
    {
        using var scope = fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();
        var now = DateTime.Now;
        var appId = SeedApplicationId(userId);

        if (!db.rf_application.Any(e => e.owner_user_id == userId))
        {
            db.rf_application.Add(new rf_application
            {
                application_id = appId,
                owner_user_id = userId,
                description = "test-app",
                isActive = true,
                isDeleted = false,
                createdBy = userId,
                createdDate = now,
            });
        }

        if (!db.rf_task_type.Any(e => e.owner_user_id == userId))
        {
            db.rf_task_type.Add(new rf_task_type
            {
                task_type_id = $"TT-{userId}",
                owner_user_id = userId,
                description = "test-type",
                isActive = true,
                isDeleted = false,
                createdBy = userId,
                createdDate = now,
            });
        }

        if (!db.rf_task_priority.Any(e => e.owner_user_id == userId))
        {
            db.rf_task_priority.Add(new rf_task_priority
            {
                task_priority_id = $"TP-{userId}",
                owner_user_id = userId,
                description = "test-priority",
                isActive = true,
                isDeleted = false,
                createdBy = userId,
                createdDate = now,
            });
        }

        if (!db.rf_status.Any(e => e.owner_user_id == userId))
        {
            db.rf_status.Add(new rf_status
            {
                status_id = $"ST-{userId}",
                owner_user_id = userId,
                description = "test-status",
                is_initial_status = true,
                is_completed_status = false,
                isActive = true,
                isDeleted = false,
                createdBy = userId,
                createdDate = now,
            });
        }

        db.SaveChanges();
    }

}
