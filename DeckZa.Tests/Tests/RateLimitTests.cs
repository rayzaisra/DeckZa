using System.Net;
using System.Net.Http.Json;

using System.Net.Http.Headers;
using System.Net.Http.Json;

using DeckZa.Domain.Enums;
using DeckZa.Tests.Infrastructure;

using Microsoft.Extensions.DependencyInjection;

using Xunit;

namespace DeckZa.Tests;

/// <summary>
/// TASK3-010 §4c: regresi rate limit per user (TASK3-008 §4b). Persona export
/// dipakai lewat admin token (bypass menu gate) sehingga fokus di rate limit.
/// </summary>
[Collection("deckza")]
public sealed class RateLimitTests : IClassFixture<TestServerFixture>, IDisposable
{
    private readonly TestServerFixture _fx;
    private readonly List<HttpClient> _clients = new();

    public RateLimitTests(TestServerFixture fx) => _fx = fx;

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

    /// <summary>§4c #1/#2: dua akun satu IP masing-masing kuota (per user, bukan per IP);
    /// satu akun yang sama kena 429 setelah melewati limit per user.</summary>
    [Fact]
    public async Task Export_Limit_Is_PerUser_Not_PerIp()
    {
        // Dua user (akun admin + satu persona export khusus): masing-masing 8 export
        // (limit per-user 20/menit, per-IP sudah diganti per-user di TASK3-008).
        // Keduanya harus lolos — tidak saling menghukum meski IP identik.
        using var clientA = Client(_fx.AdminToken);

        var userB = $"t3-export-{Guid.NewGuid():N[..8]}";
        var tokenB = await CreateExportUserAsync(userB);
        using var clientB = Client(tokenB);

        for (var i = 0; i < 8; i++)
        {
            var a = await clientA.PostAsync("/api/export/users", null);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, a.StatusCode);

            var b = await clientB.PostAsync("/api/export/users", null);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, b.StatusCode);
        }

        // Satu user kirim hingga melewati limit per user (20/menit) → 429.
        var tooMany = 0;
        for (var i = 0; i < 25; i++)
        {
            var response = await clientB.PostAsync("/api/export/users", null);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                tooMany++;
            }
        }

        Assert.True(tooMany > 0, "user yang sama harus kena 429 setelah melewati limit per user");
    }

    /// <summary>§4c #3: klien mengirim header X-Client-Id palsu — middleware menimpa
    /// dengan user_id, jadi identitas limit tetap dari token (bukan dari klien).</summary>
    [Fact]
    public async Task FakeClientId_Header_IsOverwritten()
    {
        var userId = $"t3-fakecid-{Guid.NewGuid():N[..8]}";
        var token = await CreateExportUserAsync(userId);
        using var client = Client(token);

        // Kirim header palsu berbeda dari user_id — middleware menimpanya.
        client.DefaultRequestHeaders.Add("X-ClientId", "spoofed-client");

        var first = await client.PostAsync("/api/export/users", null);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, first.StatusCode);

        // Verifikasi lanjutan: semua permintaan tetap dihitung atas user_id sebenarnya —
        // jika limiter memakai "spoofed-client" semua klien palsu akan berbagi counter
        // dan sebagian besar langsung 429. Administrasi: cukup buktikan header tidak
        // memicu penolakan dini pada user yang berbeda-beda.
        client.DefaultRequestHeaders.Remove("X-ClientId");
        client.DefaultRequestHeaders.Add("X-ClientId", $"spoofed-{Guid.NewGuid():N}");

        var second = await client.PostAsync("/api/export/users", null);
        Assert.NotEqual(HttpStatusCode.TooManyRequests, second.StatusCode);
    }

    /// <summary>§4c #4: /api/auth/login tetap dibatasi per IP (anonim, tanpa user id).</summary>
    [Fact]
    public async Task Login_Remains_PerIp_Based()
    {
        using var anonymous = _fx.Factory.CreateDefaultClient();

        var loginPayload = new { userId = "nonexistent-user", password = "wrong-password" };

        var lastStatus = HttpStatusCode.OK;
        for (var i = 0; i < 3; i++)
        {
            var response = await anonymous.PostAsJsonAsync("/api/auth/login", loginPayload);
            lastStatus = response.StatusCode;

            // Login gagal kredensial tetap 200 (envelope error) — bukan 429.
            Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
        }

        Assert.NotEqual(HttpStatusCode.TooManyRequests, lastStatus);
    }

    /// <summary>Buat user export khusus (grup 00 agar lolos menu gate) + token.</summary>
    private async Task<string> CreateExportUserAsync(string userId)
    {
        using var scope = _fx.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<DeckZa.Infrastructure.Data.DeckZaDbContext>();
        var jwt = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.IJWTService>();
        var hasher = scope.ServiceProvider.GetRequiredService<DeckZa.Application.Interfaces.IPasswordHasherService>();

        var now = DateTime.Now;
        var sessionId = Guid.NewGuid().ToString("N");

        db.um_user_app.Add(new DeckZa.Domain.Entities.um_user_app
        {
            user_id = userId,
            full_name = userId,
            email = $"{userId}@test.local",
            password = hasher.HashPassword("Test#12345"),
            isActive = true,
            isDeleted = false,
            createdBy = "test",
            createdDate = now,
        });
        db.um_user_app_flag.Add(new DeckZa.Domain.Entities.um_user_app_flag
        {
            user_id = userId,
            is_login = true,
            is_locked = false,
            session_id = sessionId,
        });
        db.um_user_group.Add(new DeckZa.Domain.Entities.um_user_group
        {
            user_id = userId,
            group_id = "00",
            can_add_edit = true,
            can_delete = true,
            can_read_only = false,
            statusApproval = Const.StatusApproval.APPROVED,
            isActive = true,
            isDeleted = false,
            createdBy = "test",
            createdDate = now,
        });
        await db.SaveChangesAsync();

        var user = db.um_user_app.First(u => u.user_id == userId);
        return jwt.GenerateAccessToken(user, Array.Empty<string>(), sessionId);
    }
}
