using Microsoft.EntityFrameworkCore;

using DeckZa.Application.DTOs.General;
using DeckZa.Application.Interfaces;
using DeckZa.Domain.Entities;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Services;

/// <summary>
/// TASK3-005: lapis asinkron penegakan masa aktif. Job harian memanggil
/// <see cref="ExpireOverdueAsync"/> dan <see cref="SendRemindersAsync"/>; aksi admin
/// "Cabut entitlement" memanggil <see cref="RevokeEntitlementAsync"/>. Penegakan
/// sinkron tetap di <see cref="IPlanService.GetEffectivePlanAsync"/> (TASK3-002).
/// </summary>
public class EntitlementEnforcementService : IEntitlementEnforcementService
{
    private readonly DeckZaDbContext _context;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IBillingSettingsService _billingSettings;
    private readonly IEmailDispatchService _emailDispatch;
    private readonly INotificationService _notificationService;
    private readonly IErrorLogService _errorLog;
    private readonly ICurrentUserService _currentUser;
    private readonly IEntitlementAuditLogger _entitlementAuditLogger;
    public EntitlementEnforcementService(
        DeckZaDbContext context,
        IUnitOfWork unitOfWork,
        IBillingSettingsService billingSettings,
        IEmailDispatchService emailDispatch,
        INotificationService notificationService,
        IErrorLogService errorLog,
        ICurrentUserService currentUser,
        IEntitlementAuditLogger entitlementAuditLogger)
    {
        _context = context;
        _unitOfWork = unitOfWork;
        _billingSettings = billingSettings;
        _emailDispatch = emailDispatch;
        _notificationService = notificationService;
        _errorLog = errorLog;
        _currentUser = currentUser;
        _entitlementAuditLogger = entitlementAuditLogger;
    }

    /// <inheritdoc />
    public async Task<int> ExpireOverdueAsync(CancellationToken cancellationToken = default)
    {
        var mode = await _billingSettings.GetBillingModeAsync(cancellationToken);
        if (mode == Const.BillingMode.ONE_TIME)
        {
            // ONE_TIME: entitlement permanen - tidak ada yang perlu diturunkan.
            return 0;
        }

        var now = DateTime.Now;
        var activeEntitlements = _context.tb_user_entitlement
            .AsNoTracking()
            .Where(a => a.is_revoked == false
                        && a.isActive == true
                        && a.isDeleted != true
                        && (a.expires_at == null || a.expires_at > now));

        // Entitlement lewat milik user yang TIDAK punya entitlement aktif lain.
        var expiredRows = await _context.tb_user_entitlement
            .AsNoTracking()
            .Where(e => e.is_revoked == false
                        && e.isActive == true
                        && e.isDeleted != true
                        && e.expires_at != null
                        && e.expires_at <= now
                        && !activeEntitlements.Any(a => a.user_id == e.user_id))
            .Select(e => new { e.user_id, e.id, e.plan_id })
            .Distinct()
            .ToListAsync(cancellationToken);

        var downgraded = 0;
        foreach (var userId in expiredRows.Select(e => e.user_id).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var group = await _context.um_user_group
                .Where(g => g.user_id == userId && g.isActive == true && g.isDeleted == false)
                .FirstOrDefaultAsync(cancellationToken);

            // Lewati admin, user tanpa grup, dan yang sudah di Guest (idempoten).
            if (group == null
                || group.group_id == Const.DEFAULT_GROUP_ID_ADMINISTRATOR_CODE
                || group.group_id == Const.DEFAULT_GROUP_ID_GUEST_CODE)
            {
                continue;
            }

            var user = await _context.um_user_app
                .Where(u => u.user_id == userId && u.isActive == true && u.isDeleted != true)
                .FirstOrDefaultAsync(cancellationToken);
            if (user == null)
            {
                continue;
            }

            var latestExpired = expiredRows
                .Where(e => string.Equals(e.user_id, userId, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.id)
                .First();

            var planName = await _context.rf_plan
                .AsNoTracking()
                .Where(p => p.id == latestExpired.plan_id)
                .Select(p => p.plan_name)
                .FirstOrDefaultAsync(cancellationToken)
                ?? latestExpired.plan_id;

            await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

            var previousGroupId = group.group_id;
            var previousPlanId = user.plan_id;
            group.group_id = Const.DEFAULT_GROUP_ID_GUEST_CODE;
            group.modifiedBy = "system";
            group.modifiedDate = now;
            await _unitOfWork.UmUserGroup.UpdateAsync(group);

            if (!string.Equals(user.plan_id, Const.PlanIds.Guest, StringComparison.OrdinalIgnoreCase))
            {
                user.plan_id = Const.PlanIds.Guest;
                user.modifiedBy = "system";
                user.modifiedDate = now;
                await _unitOfWork.UmUserApp.UpdateAsync(user);
            }

            // TASK3-013 §3.5: tandai baris entitlement lewat sebagai EXPIRED (17).
            var overdueRows = await _context.tb_user_entitlement
                .Where(e => e.user_id == userId
                            && e.is_revoked == false
                            && e.isActive == true
                            && e.isDeleted != true
                            && e.expires_at != null
                            && e.expires_at <= now)
                .ToListAsync(cancellationToken);
            foreach (var row in overdueRows)
            {
                row.statusApproval = Const.StatusApproval.EXPIRED;
                row.modifiedBy = "system";
                row.modifiedDate = now;
            }

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            // TASK3-006: audit penurunan akses (aktor system).
            await _entitlementAuditLogger.LogAsync("system", userId, "group_id",
                previousGroupId, group.group_id, cancellationToken);
            await _entitlementAuditLogger.LogAsync("system", userId, "plan_id",
                previousPlanId, user.plan_id, cancellationToken);
            downgraded++;

            // Notifikasi + email di luar transaksi: gagal kirim tidak membatalkan penurunan.
            await _notificationService.CreateAsync(
                userId,
                "Subscription expired",
                $"Your {planName} subscription has ended. Your account has been moved to the free plan.",
                "/dashboard/billing",
                NotificationTypeIds.SubscriptionExpired,
                cancellationToken);

            await QueueTemplateEmailAsync(
                user.email,
                user.full_name,
                EmailTemplateKeys.SubscriptionExpired,
                latestExpired.id,
                new Dictionary<string, string>
                {
                    ["plan_name"] = planName,
                    ["expires_at"] = now.ToString("dd MMM yyyy"),
                    ["link"] = "/dashboard/billing",
                },
                cancellationToken);
        }

        return downgraded;
    }

    /// <inheritdoc />
    public async Task<int> SendRemindersAsync(CancellationToken cancellationToken = default)
    {
        var mode = await _billingSettings.GetBillingModeAsync(cancellationToken);
        if (mode == Const.BillingMode.ONE_TIME)
        {
            return 0;
        }

        var reminderDays = await _billingSettings.GetRenewalReminderDaysAsync(cancellationToken);
        if (reminderDays <= 0)
        {
            return 0; // Reminder dinonaktifkan via BILL_RMDAY <= 0.
        }

        var now = DateTime.Now;
        var today = now.Date;
        var deadline = now.AddDays(reminderDays);

        var rows = await _context.tb_user_entitlement
            .Where(e => e.is_revoked == false
                        && e.isActive == true
                        && e.isDeleted != true
                        && e.expires_at != null
                        && e.expires_at > now
                        && e.expires_at <= deadline
                        && (e.reminder_sent_date == null || e.reminder_sent_date < today))
            .OrderBy(e => e.expires_at)
            .ToListAsync(cancellationToken);

        var sent = 0;
        foreach (var entitlement in rows)
        {
            var groupId = await _context.um_user_group
                .AsNoTracking()
                .Where(g => g.user_id == entitlement.user_id && g.isActive == true && g.isDeleted == false)
                .Select(g => g.group_id)
                .FirstOrDefaultAsync(cancellationToken);

            // Lewati admin dan Guest.
            if (groupId == Const.DEFAULT_GROUP_ID_ADMINISTRATOR_CODE
                || groupId == Const.DEFAULT_GROUP_ID_GUEST_CODE)
            {
                continue;
            }

            var user = await _context.um_user_app
                .AsNoTracking()
                .Where(u => u.user_id == entitlement.user_id && u.isActive == true && u.isDeleted != true)
                .Select(u => new { u.email, u.full_name })
                .FirstOrDefaultAsync(cancellationToken);
            if (user == null)
            {
                continue;
            }

            var planName = await _context.rf_plan
                .AsNoTracking()
                .Where(p => p.id == entitlement.plan_id)
                .Select(p => p.plan_name)
                .FirstOrDefaultAsync(cancellationToken)
                ?? entitlement.plan_id;

            var expiresAt = entitlement.expires_at ?? now;

            await _notificationService.CreateAsync(
                entitlement.user_id,
                "Subscription expiring soon",
                $"Your {planName} subscription expires on {expiresAt:dd MMM yyyy}. Renew it to keep your plan features.",
                "/dashboard/billing",
                NotificationTypeIds.SubscriptionReminder,
                cancellationToken);

            await QueueTemplateEmailAsync(
                user.email,
                user.full_name,
                EmailTemplateKeys.SubscriptionReminder,
                entitlement.id,
                new Dictionary<string, string>
                {
                    ["plan_name"] = planName,
                    ["expires_at"] = expiresAt.ToString("dd MMM yyyy"),
                    ["days_left"] = Math.Max(1, (int)Math.Ceiling((expiresAt - now).TotalDays)).ToString(),
                    ["link"] = "/dashboard/billing",
                },
                cancellationToken);

            // Idempoten per entitlement per hari.
            entitlement.reminder_sent_date = today;
            entitlement.modifiedBy = "system";
            entitlement.modifiedDate = now;
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            sent++;
        }

        return sent;
    }

    /// <inheritdoc />
    public async Task<BaseGeneralResponse> RevokeEntitlementAsync(
        long entitlementId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        var actor = _currentUser.UserId ?? "system";
        var entitlement = await _context.tb_user_entitlement
            .FirstOrDefaultAsync(e => e.id == entitlementId && e.isDeleted != true, cancellationToken);

        if (entitlement == null)
        {
            return Fail("Entitlement not found.");
        }

        if (entitlement.is_revoked == true)
        {
            return Fail("Entitlement is already revoked.");
        }

        entitlement.is_revoked = true;
        entitlement.revoked_by = actor;
        entitlement.revoked_date = DateTime.Now;
        entitlement.revoke_reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        entitlement.modifiedBy = actor;
        entitlement.modifiedDate = DateTime.Now;

        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        // Turunkan akses bila user tidak punya entitlement aktif lain.
        var stillActive = await _context.tb_user_entitlement
            .AnyAsync(e => e.user_id == entitlement.user_id
                           && e.id != entitlement.id
                           && e.is_revoked == false
                           && e.isActive == true
                           && e.isDeleted != true
                           && (e.expires_at == null || e.expires_at > DateTime.Now),
                cancellationToken);

        if (!stillActive)
        {
            var group = await _context.um_user_group
                .Where(g => g.user_id == entitlement.user_id && g.isActive == true && g.isDeleted == false)
                .FirstOrDefaultAsync(cancellationToken);

            if (group != null
                && group.group_id != Const.DEFAULT_GROUP_ID_GUEST_CODE
                && group.group_id != Const.DEFAULT_GROUP_ID_ADMINISTRATOR_CODE)
            {
                group.group_id = Const.DEFAULT_GROUP_ID_GUEST_CODE;
                group.modifiedBy = actor;
                group.modifiedDate = DateTime.Now;
                await _unitOfWork.UmUserGroup.UpdateAsync(group);
            }

            var user = await _context.um_user_app
                .Where(u => u.user_id == entitlement.user_id)
                .FirstOrDefaultAsync(cancellationToken);

            if (user != null
                && !string.Equals(user.plan_id, Const.PlanIds.Guest, StringComparison.OrdinalIgnoreCase))
            {
                user.plan_id = Const.PlanIds.Guest;
                user.modifiedBy = actor;
                user.modifiedDate = DateTime.Now;
                await _unitOfWork.UmUserApp.UpdateAsync(user);
            }
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // TASK3-006: audit pencabutan entitlement.
        await _entitlementAuditLogger.LogAsync(actor, entitlement.user_id, "entitlement_revoked",
            "0", $"1 (alasan: {entitlement.revoke_reason})", cancellationToken);

        // F6: web notification saja, tanpa email.
        await _notificationService.CreateAsync(
            entitlement.user_id,
            "Entitlement revoked",
            string.IsNullOrWhiteSpace(reason)
                ? "Your plan access has been revoked by an administrator."
                : $"Your plan access has been revoked by an administrator. {reason.Trim()}",
            "/dashboard/billing",
            NotificationTypeIds.SubscriptionExpired,
            cancellationToken);

        return Success("Entitlement revoked.");
    }

    private async Task QueueTemplateEmailAsync(
        string? email,
        string? fullName,
        string templateKey,
        long entitlementId,
        Dictionary<string, string> values,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        try
        {
            var template = await _unitOfWork.EmailTemplates.GetActiveByKeyAsync(templateKey, cancellationToken);
            if (template == null)
            {
                return;
            }

            values["full_name"] = fullName ?? email;
            var subject = ApplyTemplate(template.subject, values);
            var bodyHtml = ApplyTemplate(template.body_html ?? string.Empty, values);
            var bodyText = ApplyTemplate(template.body_text ?? string.Empty, values);

            await _emailDispatch.QueueAsync(
                email,
                subject,
                bodyHtml,
                bodyText,
                "ENTITLEMENT",
                entitlementId.ToString(),
                null,
                cancellationToken);
        }
        catch (Exception ex)
        {
            await _errorLog.LogAsync("EntitlementEnforcement", "ERROR", ex);
        }
    }

    private static string ApplyTemplate(string template, IReadOnlyDictionary<string, string> values)
        => values.Aggregate(template ?? string.Empty, (current, item) => current.Replace("{{" + item.Key + "}}", item.Value));

    private static BaseGeneralResponse Fail(string message) => new()
    {
        Success = false,
        Code = Const.ERROR_CODE,
        Message = message,
    };

    private static BaseGeneralResponse Success(string message) => new()
    {
        Success = true,
        Code = Const.SUCCESS_CODE,
        Message = message,
    };
}
