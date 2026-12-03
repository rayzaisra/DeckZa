using Microsoft.EntityFrameworkCore;

using DeckZa.Application.DTOs.General;
using DeckZa.Application.DTOs.Plans;
using DeckZa.Application.Interfaces;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Services;

public class PlanService : IPlanService
{
    private const string AdministratorGroupId = "00";

    private readonly DeckZaDbContext _context;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IBillingSettingsService _billingSettings;
    private readonly IEntitlementAuditLogger _entitlementAuditLogger;

    public PlanService(
        DeckZaDbContext context,
        IUnitOfWork unitOfWork,
        IBillingSettingsService billingSettings,
        IEntitlementAuditLogger entitlementAuditLogger)
    {
        _context = context;
        _unitOfWork = unitOfWork;
        _billingSettings = billingSettings;
        _entitlementAuditLogger = entitlementAuditLogger;
    }

    public async Task<EffectivePlanDto?> GetEffectivePlanAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        var billingMode = await _billingSettings.GetBillingModeAsync(cancellationToken);

        var groupId = await _context.um_user_group
            .AsNoTracking()
            .Where(e => e.user_id == userId
                        && e.isActive == true
                        && e.isDeleted == false)
            .Select(e => e.group_id)
            .FirstOrDefaultAsync(cancellationToken);

        DateTime? entitlementExpiresAt;

        DeckZa.Domain.Entities.rf_plan? plan;
        if (groupId == AdministratorGroupId)
        {
            // Administrator: bypass entitlement, perilaku sekarang (jalur grup lama).
            plan = await ResolvePlanByGroupAsync(groupId, cancellationToken)
                   ?? await ResolveDefaultPlanAsync(cancellationToken);
            entitlementExpiresAt = null;
        }
        else
        {
            (plan, entitlementExpiresAt) =
                await ResolveEntitledPlanAsync(userId, billingMode, cancellationToken);
            plan ??= await ResolveFreePlanAsync(cancellationToken);
        }

        if (plan == null)
        {
            return null;
        }

        var isFreeTier = plan.price_amount <= 0;

        return new EffectivePlanDto
        {
            Id = plan.id,
            PlanName = plan.plan_name,
            OrderSeq = plan.order_seq,
            MaxActiveTasks = plan.max_active_tasks,
            ReportPeriodMonths = plan.report_period_months,
            AllowsCalendar = plan.allows_calendar,
            AllowsExcelImport = plan.allows_excel_import,
            AllowsSupervisorMode = plan.allows_supervisor_mode,
            MaxMasterRowsPerTable = plan.max_master_rows_per_table,
            IsEntitled = groupId == AdministratorGroupId || !isFreeTier,
            ExpiresAt = entitlementExpiresAt,
            BillingMode = billingMode,
            IsFreeTier = isFreeTier,
        };
    }

    public async Task<EffectivePlanDto?> GetEffectivePlanWithUsageAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var plan = await GetEffectivePlanAsync(userId, cancellationToken);
        if (plan == null || string.IsNullOrWhiteSpace(userId))
        {
            return plan;
        }

        plan.ActiveTaskCount = await _unitOfWork.Tasks.CountActiveByUserAsync(userId, cancellationToken);
        return plan;
    }

    // TASK3-004 §1: pindah plan sesuai aturan dua mode.
    public async Task<BaseGeneralResponse> SelectPlanAsync(
        string userId,
        string planId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(planId))
        {
            return FailKey("PlanNotAvailable", "Plan is not available.");
        }

        var plan = await _context.rf_plan
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.id == planId && e.isActive == true && e.isDeleted == false,
                cancellationToken);

        if (plan == null)
        {
            return FailKey("PlanNotAvailable", "Plan is not available.");
        }

        var groupId = await _context.um_user_group
            .AsNoTracking()
            .Where(e => e.user_id == userId
                        && e.isActive == true
                        && e.isDeleted == false)
            .Select(e => e.group_id)
            .FirstOrDefaultAsync(cancellationToken);

        // Admin (grup 00) boleh memilih plan apa pun (untuk pengujian).
        if (groupId != AdministratorGroupId)
        {
            var mode = await _billingSettings.GetBillingModeAsync(cancellationToken);
            var now = DateTime.Now;
            var entitlement = await GetLatestEntitlementAsync(
                userId, plan.id, permanentOnly: false, now, cancellationToken);

            if (plan.price_amount <= 0)
            {
                if (mode == Const.BillingMode.ONE_TIME)
                {
                    // Plan gratis tidak pernah dibeli; ONE_TIME tidak bisa kembali ke Guest.
                    return FailKey("PaymentPlanNotOwned", "You have never purchased this plan.");
                }

                // SUBSCRIPTION: plan gratis selalu boleh.
            }
            else if (entitlement == null)
            {
                return FailKey("PaymentPlanNotOwned", "You have never purchased this plan.");
            }
            else if (entitlement.expires_at.HasValue)
            {
                // Entitlement berbatas (era subscription) tidak diakui pada ONE_TIME;
                // entitlement kedaluwarsa ditolak pada kedua mode.
                return FailKey("PaymentExpiredCannotSelect", "This plan has expired. Please renew it.");
            }
        }

        await using var transaction = await _unitOfWork.BeginTransactionAsync(cancellationToken);

        var user = await _unitOfWork.UmUserApp.GetByIdAsync(userId);
        var previousPlanId = user?.plan_id;
        if (user == null)
        {
            return FailKey("PlanNotAvailable", "Plan is not available.");
        }

        var changedAt = DateTime.Now;
        if (!string.Equals(user.plan_id, plan.id, StringComparison.OrdinalIgnoreCase))
        {
            user.plan_id = plan.id;
            user.modifiedBy = userId;
            user.modifiedDate = changedAt;
            await _unitOfWork.UmUserApp.UpdateAsync(user);
        }

        var existingRole = await _unitOfWork.UmUserGroup.GetActiveByIdAsync(userId, cancellationToken);
        DeckZa.Domain.Entities.um_user_group role;
        if (existingRole == null)
        {
            role = new DeckZa.Domain.Entities.um_user_group
            {
                user_id = userId,
                createdBy = userId,
                createdDate = DateTime.Now,
                isActive = true,
                isDeleted = false,
                statusApproval = Const.StatusApproval.APPROVED,
                can_add_edit = true,
                can_delete = true,
                can_read_only = false,
            };
            await _unitOfWork.UmUserGroup.AddAsync(role, cancellationToken);
        }
        else
        {
            role = existingRole;
        }

        var previousGroupId = role.group_id;
        var groupChanged = false;
        if (!string.IsNullOrWhiteSpace(plan.upgrade_group_id)
            && !string.Equals(previousGroupId, plan.upgrade_group_id, StringComparison.OrdinalIgnoreCase))
        {
            groupChanged = true;
            role.group_id = plan.upgrade_group_id;
            role.modifiedBy = userId;
            role.modifiedDate = changedAt;
            await _unitOfWork.UmUserGroup.UpdateAsync(role);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        // TASK3-006: audit perubahan entitlement (aktor = user itu sendiri).
        await _entitlementAuditLogger.LogAsync(userId, userId, "plan_id",
            previousPlanId, plan.id, cancellationToken);

        if (groupChanged)
        {
            await _entitlementAuditLogger.LogAsync(userId, userId, "group_id",
                previousGroupId, plan.upgrade_group_id, cancellationToken);
        }

        return SuccessKey("PlanSelected", "Plan applied successfully.");
    }

    // Entitlement terbaru untuk (user, plan) - read-only untuk validasi select.
    private async Task<DeckZa.Domain.Entities.tb_user_entitlement?> GetLatestEntitlementAsync(
        string userId,
        string planId,
        bool permanentOnly,
        DateTime now,
        CancellationToken cancellationToken)
    {
        return await _context.tb_user_entitlement
            .AsNoTracking()
            .Where(e => e.user_id == userId
                        && e.plan_id == planId
                        && e.is_revoked == false
                        && e.isActive == true
                        && e.isDeleted != true
                        && e.starts_at <= now
                        && (!permanentOnly || e.expires_at == null))
            .OrderByDescending(e => e.starts_at)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static BaseGeneralResponse FailKey(string messageKey, string message) => new()
    {
        Success = false,
        Code = Const.ERROR_CODE,
        Message = message,
        MessageKey = messageKey,
    };

    private static BaseGeneralResponse SuccessKey(string messageKey, string message) => new()
    {
        Success = true,
        Code = Const.SUCCESS_CODE,
        Message = message,
        MessageKey = messageKey,
    };

    private async Task<DeckZa.Domain.Entities.rf_plan?> ResolvePlanByGroupAsync(
        string groupId,
        CancellationToken cancellationToken)
    {
        return await _context.rf_plan
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.upgrade_group_id == groupId
                     && e.isActive == true
                     && e.isDeleted == false,
                cancellationToken);
    }

    private async Task<DeckZa.Domain.Entities.rf_plan?> ResolveDefaultPlanAsync(
        CancellationToken cancellationToken)
    {
        return await _context.rf_plan
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.isDefault == true
                     && e.isActive == true
                     && e.isDeleted == false,
                cancellationToken);
    }

    // Fallback plan gratis: price_amount <= 0, order_seq terkecil. Bukan is_default.
    private async Task<DeckZa.Domain.Entities.rf_plan?> ResolveFreePlanAsync(
        CancellationToken cancellationToken)
    {
        return await _context.rf_plan
            .AsNoTracking()
            .Where(e => e.price_amount <= 0
                        && e.isActive == true
                        && e.isDeleted == false)
            .OrderBy(e => e.order_seq)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private async Task<(DeckZa.Domain.Entities.rf_plan? Plan, DateTime? ExpiresAt)> ResolveEntitledPlanAsync(
        string userId,
        string billingMode,
        CancellationToken cancellationToken)
    {
        var selectedPlanId = await _context.um_user_app
            .AsNoTracking()
            .Where(e => e.user_id == userId)
            .Select(e => e.plan_id)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrWhiteSpace(selectedPlanId))
        {
            return (null, null);
        }

        var plan = await _context.rf_plan
            .AsNoTracking()
            .FirstOrDefaultAsync(
                e => e.id == selectedPlanId
                     && e.isActive == true
                     && e.isDeleted == false,
                cancellationToken);

        if (plan == null)
        {
            return (null, null);
        }

        // Plan gratis tidak pernah butuh entitlement - selalu boleh dipakai.
        if (plan.price_amount <= 0)
        {
            return (plan, null);
        }

        var now = DateTime.Now;
        var entitlement = await _context.tb_user_entitlement
            .AsNoTracking()
            .Where(e => e.user_id == userId
                        && e.plan_id == plan.id
                        && e.is_revoked == false
                        && e.isActive == true
                        && e.isDeleted != true
                        && e.starts_at <= now)
            .OrderByDescending(e => e.starts_at)
            .Select(e => new { e.expires_at })
            .FirstOrDefaultAsync(cancellationToken);

        if (entitlement == null)
        {
            return (null, null);
        }

        // ONE_TIME: entitlement permanen (expires_at NULL). Entitlement berbatas
        // waktu tidak diakui pada mode ini.
        // SUBSCRIPTION: entitlement aktif (expires_at NULL atau > now).
        var entitled = billingMode == Const.BillingMode.ONE_TIME
            ? entitlement.expires_at == null
            : entitlement.expires_at == null || entitlement.expires_at > now;

        if (!entitled)
        {
            return (null, null);
        }

        // Mode global adalah kebijakan aktif: plan ber-billing_period ONE_TIME
        // ditolak pada mode SUBSCRIPTION.
        if (billingMode == Const.BillingMode.SUBSCRIPTION
            && string.Equals(plan.billing_period, Const.BillingPeriod.ONE_TIME, StringComparison.OrdinalIgnoreCase))
        {
            return (null, null);
        }

        return (plan, entitlement.expires_at);
    }
}
