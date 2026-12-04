using Microsoft.EntityFrameworkCore;

using DeckZa.Application.DTOs.Plans;
using DeckZa.Application.Interfaces.Queries;
using DeckZa.Domain.Enums;
using DeckZa.Infrastructure.Data;

namespace DeckZa.Infrastructure.Queries;

public class PlanQueryService : IPlanQueryService
{
    private readonly DeckZaDbContext _context;

    public PlanQueryService(DeckZaDbContext context) => _context = context;

    public async Task<List<PlanDto>> GetActivePlansAsync(CancellationToken cancellationToken = default)
    {
        var plans = await _context.rf_plan
            .AsNoTracking()
            .Where(e => e.isActive == true && e.isDeleted == false)
            .OrderBy(e => e.order_seq)
            .ThenBy(e => e.plan_name)
            .Select(e => new PlanDto
            {
                Id = e.id,
                PlanName = e.plan_name,
                Description = e.description,
                PriceAmount = e.price_amount,
                PriceCurrency = e.price_currency,
                BillingPeriod = e.billing_period,
                BillingIntervalCount = e.billing_interval_count,
                MaxActiveTasks = e.max_active_tasks,
                ReportPeriodMonths = e.report_period_months,
                AllowsCalendar = e.allows_calendar,
                AllowsExcelImport = e.allows_excel_import,
                AllowsSupervisorMode = e.allows_supervisor_mode,
                MaxMasterRowsPerTable = e.max_master_rows_per_table,
                UpgradeGroupId = e.upgrade_group_id,
                OrderSeq = e.order_seq,
            })
            .ToListAsync(cancellationToken);

        if (plans.Count == 0)
        {
            return plans;
        }

        var planIds = plans.Select(e => e.Id).ToList();
        var features = await _context.rf_plan_feature
            .AsNoTracking()
            .Where(e => planIds.Contains(e.plan_id)
                        && e.isActive == true
                        && e.isDeleted == false)
            .OrderBy(e => e.plan_id)
            .ThenBy(e => e.order_seq)
            .Select(e => new { e.plan_id, e.feature_text })
            .ToListAsync(cancellationToken);

        var featureLookup = features
            .GroupBy(e => e.plan_id)
            .ToDictionary(
                g => g.Key,
                g => g.Select(e => e.feature_text).ToList());

        foreach (var plan in plans)
        {
            plan.Features = featureLookup.TryGetValue(plan.Id, out var items)
                ? items
                : new List<string>();
        }

        return plans;
    }

    // TASK3-004 §2: daftar plan milik user + status (15 Perpetual / 16 Active / 17 Expired).
    // Satu baris per plan (entitlement terbaru), status dihitung per TASK3-013 §3.5.
    public async Task<List<OwnedPlanDto>> GetOwnedPlansAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var rows = await (from entitlement in _context.tb_user_entitlement.AsNoTracking()
                          join plan in _context.rf_plan.AsNoTracking() on entitlement.plan_id equals plan.id
                          where entitlement.user_id == userId
                                && entitlement.is_revoked == false
                                && entitlement.isActive == true
                                && entitlement.isDeleted != true
                                && plan.isActive == true
                                && plan.isDeleted == false
                          orderby entitlement.plan_id, entitlement.starts_at descending
                          select new
                          {
                              plan.id,
                              plan.plan_name,
                              plan.order_seq,
                              plan.price_amount,
                              plan.billing_period,
                              entitlement.expires_at,
                          })
            .ToListAsync(cancellationToken);

        var currentPlanId = await _context.um_user_app
            .AsNoTracking()
            .Where(e => e.user_id == userId)
            .Select(e => e.plan_id)
            .FirstOrDefaultAsync(cancellationToken);

        return rows
            .GroupBy(e => e.id)
            .Select(group => group.First())
            .Select(e => new OwnedPlanDto
            {
                PlanId = e.id,
                PlanName = e.plan_name ?? e.id,
                OrderSeq = e.order_seq,
                PriceAmount = e.price_amount,
                StatusApproval = ResolvePlanStatus(e.billing_period, e.expires_at),
                ExpiresAt = e.expires_at,
                IsCurrent = string.Equals(currentPlanId, e.id, StringComparison.OrdinalIgnoreCase),
            })
            .OrderBy(e => e.OrderSeq)
            .ThenBy(e => e.PlanName)
            .ToList();
    }

    // TASK3-013 §3.5: status dihitung dari billing_period + expires_at saat query.
    private static int ResolvePlanStatus(string? billingPeriod, DateTime? expiresAt)
    {
        if (string.Equals(billingPeriod, Const.BillingPeriod.ONE_TIME, StringComparison.OrdinalIgnoreCase))
        {
            return Const.StatusApproval.PERPETUAL;
        }

        if (expiresAt is null)
        {
            return Const.StatusApproval.PERPETUAL;
        }

        return expiresAt.Value > DateTime.Now
            ? Const.StatusApproval.ACTIVE
            : Const.StatusApproval.EXPIRED;
    }
}
