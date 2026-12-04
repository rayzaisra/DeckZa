namespace DeckZa.Domain.Enums;

public static class NotificationTypeIds
{
    public const string Approval = "11111111-1111-1111-1111-111111111111";
    public const string Export = "22222222-2222-2222-2222-222222222222";
    public const string PasswordReset = "33333333-3333-3333-3333-333333333333";
    public const string UserRegistration = "44444444-4444-4444-4444-444444444444";
    public const string PaymentRequest = "55555555-5555-5555-5555-555555555555";

    // TASK3-005: penegakan expiry & pengingat perpanjangan.
    public const string SubscriptionExpired = "66666666-6666-6666-6666-666666666666";
    public const string SubscriptionReminder = "77777777-7777-7777-7777-777777777777";
}
