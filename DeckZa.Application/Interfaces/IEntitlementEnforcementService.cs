using DeckZa.Application.DTOs.General;

namespace DeckZa.Application.Interfaces;

/// <summary>
/// TASK3-005: lapis asinkron penegakan masa aktif — job harian menurunkan akses
/// user yang entitlement-nya lewat, mengirim pengingat perpanjangan, dan aksi
/// admin pencabutan entitlement. Penegakan sinkron tetap di <see cref="IPlanService"/>.
/// </summary>
public interface IEntitlementEnforcementService
{
    /// <summary>Menurunkan user (non-admin) yang entitlement-nya lewat ke plan gratis. Mengembalikan jumlah user diturunkan.</summary>
    Task<int> ExpireOverdueAsync(CancellationToken cancellationToken = default);

    /// <summary>Mengirim pengingat perpanjangan BILL_RMDAY hari sebelum expiry; idempoten per entitlement per hari.</summary>
    Task<int> SendRemindersAsync(CancellationToken cancellationToken = default);

    /// <summary>Admin mencabut entitlement: is_revoked + jejak, lalu menurunkan akses bila tidak ada entitlement aktif lain.</summary>
    Task<BaseGeneralResponse> RevokeEntitlementAsync(long entitlementId, string? reason, CancellationToken cancellationToken = default);
}
