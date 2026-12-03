namespace DeckZa.Domain.Enums;

public static class Const
{
    public const string SUCCESS_CODE = "00";
    public const string DATA_NOT_FOUND_CODE = "98";
    public const string ERROR_CODE = "99";
    public const string SESSION_EXPIRED_CODE = "95";

    public const string DEFAULT_GROUP_ID_ADMINISTRATOR_CODE = "00";
    public const string DEFAULT_GROUP_ID_MEMBER_CODE = "01";
    public const string DEFAULT_GROUP_ID_GUEST_CODE = "99";

    public static class StatusApproval
    {
        public const int DRAFT = 0;
        public const int OPEN = 1;
        public const int WAITING_APPROVAL = 2;
        public const int NEED_CONFIRM = 3;
        public const int APPROVED = 4;
        public const int REJECTED = 5;
        public const int HOLD = 6;
        public const int DROP = 7;
        public const int DELETED = 8;

        // TASK3-003: status plan pada tb_user_entitlement (TASK3-013 §3).
        // ISSUED = 14 (invoice) menyusul di TASK3-013; EXPIRED = 17 ditulis TASK3-005.
        public const int PERPETUAL = 15;
        public const int ACTIVE = 16;

        // TASK3-004: status plan kedaluwarsa untuk GET /api/plan/owned.
        public const int EXPIRED = 17;
    }

    public static class ApprovalType
    {
        public const string ADD = "A";
        public const string MODIFIED = "M";
        public const string DELETE = "D";
    }

    public static class ParentLevel
    {
        public const string FIRST_PARENT = "A";
        public const string SECOND_PARENT = "B";
        public const string CHILD = "D";
    }

    public static class RegistrationSource
    {
        public const string ADMIN = "ADMIN";
        public const string SELF = "SELF";
    }

    public static class PaymentStatus
    {
        public const string PENDING = "PENDING";
        public const string APPROVED = "APPROVED";
        public const string REJECTED = "REJECTED";
    }

    public static class InvoiceStatus
    {
        public const string ISSUED = "ISSUED";
        public const string VOID = "VOID";
    }

    public static class BillingPeriod
    {
        public const string ONE_TIME = "ONE_TIME";
        public const string MONTHLY = "MONTHLY";
        public const string YEARLY = "YEARLY";
    }

    public static class BillingMode
    {
        public const string ONE_TIME = "ONE_TIME";
        public const string SUBSCRIPTION = "SUBSCRIPTION";
    }

    // TASK3-003: sumber perolehan entitlement (tb_user_entitlement.source).
    // ADMIN_GRANT / MIGRATION hanya ditulis oleh backfill migrasi TASK3-001.
    public static class EntitlementSource
    {
        public const string PURCHASE = "PURCHASE";
        public const string RENEWAL = "RENEWAL";
    }

    public static class PlanIds
    {
        public const string Guest = "PLAN-GUEST";
        public const string Member = "PLAN-MEMBER";
    }
}
