using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using DeckZa.Application.DTOs.Tasks;
using DeckZa.Infrastructure.Data;
using DeckZa.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using Xunit;
namespace DeckZa.Tests;

/// <summary>
/// TASK3-010 §4: empat regresi khusus bug audit — expiry ditegakkan tanpa job,
/// kuota tidak bisa dilewati paralelisme, otorisasi token basi, plan switch.
/// </summary>
[Collection("deckza")]
public sealed class AuditRegressionTests : IClassFixture<TestServerFixture>, IDisposable
{
    private readonly TestServerFixture _fx;
    private readonly List<HttpClient> _clients = new();

    public AuditRegressionTests(TestServerFixture fx) => _fx = fx;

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

    /// <summary>Regresi #1 (audit): expiry ditegakkan langsung oleh PlanService tanpa job.</summary>
    [Fact]
    public async Task ExpiredEntitlement_Calendar_Denied_Immediately()
    {
        // expired persona: entitlement expires_at sudah lewat (dibuat fixture).
        // Jika test ini hijau TANPA menjalankan SubscriptionExpiryJob, artinya
        // penegakan sinkron di PlanService bekerja.
        using var client = Client(_fx.ExpiredToken);

        var response = await client.PostAsJsonAsync("/api/task/calendar", new TaskCalendarRequestDto());

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>Regresi #2 (audit): kuota tidak bisa dilewati paralelisme (TASK3-008 §1).</summary>
    [Fact]
    public async Task ParallelTaskCreate_AtQuotaBoundary_OnlyOneSucceeds()
    {
        // Member: kuota tak terbatas → pakai guest (50). Buat 49 task, kirim 2 POST paralel
        // → tepat satu 200, satu 4xx. Guest quota test di PlanGateTests menguji jalur serupa.
        PlanGateTests.SeedTaskMaster(_fx, TestServerFixture.GuestUserId);

        using var scope = _fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();
        var statusId = db.rf_status
            .Where(s => s.owner_user_id == TestServerFixture.GuestUserId)
            .Select(s => s.status_id)
            .First();

        for (var i = 0; i < _fx.GuestMaxActiveTasks; i++)
        {
            db.tb_task.Add(new DeckZa.Domain.Entities.tb_task
            {
                id = Guid.NewGuid(),
                application_id = $"app-{TestServerFixture.GuestUserId}",
                title = $"parallel-{i}",
                request_by = TestServerFixture.GuestUserId,
                status_id = statusId,
                isActive = true,
                isDeleted = false,
                createdBy = TestServerFixture.GuestUserId,
                createdDate = DateTime.Now,
            });
        }
        await db.SaveChangesAsync();

        using var client = Client(_fx.GuestToken);
        var dto = new TaskEditDto
        {
            Title = $"parallel-post-{Guid.NewGuid():N}",
            RequestBy = TestServerFixture.GuestUserId,
            RequestDate = DateTime.Now,
            ApplicationId = $"app-{TestServerFixture.GuestUserId}",
            TaskTypeId = $"TT-{TestServerFixture.GuestUserId}",
            TaskPriorityId = $"TP-{TestServerFixture.GuestUserId}",
            StatusId = statusId,
        };

        var responses = await Task.WhenAll(
            client.PostAsJsonAsync("/api/task", dto),
            client.PostAsJsonAsync("/api/task", dto));

        var success = responses.Count(r => r.IsSuccessStatusCode);
        var rejected = responses.Count(r => !r.IsSuccessStatusCode);

        Assert.Equal(1, success);
        Assert.Equal(1, rejected);
    }

    /// <summary>Regresi #3 (audit): token basi — hak admin dicabut langsung di DB (TASK3-007).</summary>
    [Fact]
    public async Task StaleAdminToken_Export_CrossUser_Denied()
    {
        // Token admin masih "valid" secara JWT, tapi group 00 dicabut langsung di DB.
        // IsAdministratorAsync membaca DB → export lintas-user harus ditolak.
        using var scope = _fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();

        var adminGroup = await db.um_user_group
            .FirstOrDefaultAsync(g => g.user_id == TestServerFixture.AdminUserId);
        Assert.NotNull(adminGroup);
        var originalGroupId = adminGroup!.group_id;

        try
        {
            adminGroup.group_id = "99";
            await db.SaveChangesAsync();

            var fileName = $"stale-admin-{Guid.NewGuid():N}.pdf";
            var filePath = Path.Combine(_fx.Factory.ApiProjectPath, "exports", fileName);
            Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
            await System.IO.File.WriteAllBytesAsync(filePath, [1, 2, 3]);

            using var client = Client(_fx.AdminToken);
            var response = await client.GetAsync($"/api/export/download/{fileName}");

            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);

            System.IO.File.Delete(filePath);
        }
        finally
        {
            adminGroup.group_id = originalGroupId;
            await db.SaveChangesAsync();
        }
    }

    /// <summary>Regresi #4 (TASK3-002): ONE_TIME — select plan yang belum dibeli ditolak.</summary>
    [Fact]
    public async Task OneTime_Select_UnownedPlan_Rejected()
    {
        // Guest di mode ONE_TIME (default test DB) memilih plan apa pun → ditolak.
        using var client = Client(_fx.GuestToken);

        var response = await client.PostAsJsonAsync("/api/plan/select", new { planId = "PLAN-MEMBER" });

        Assert.False(response.IsSuccessStatusCode);
    }
}
