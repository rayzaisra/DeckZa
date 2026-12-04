namespace DeckZa.Domain.Enums;

public static class EmailTemplateKeys
{
    public const string RegistrationReceived = "REGISTRATION_RECEIVED";
    public const string RegistrationApproved = "REGISTRATION_APPROVED";
    public const string RegistrationRejected = "REGISTRATION_REJECTED";
    public const string PaymentReceived = "PAYMENT_RECEIVED";
    public const string PaymentApproved = "PAYMENT_APPROVED";
    public const string PaymentRejected = "PAYMENT_REJECTED";
    public const string Notification = "NOTIFICATION";
    public const string ForgotPassword = "FORGOT_PASSWORD";

    // TASK3-005: penegakan expiry & pengingat perpanjangan.
    public const string SubscriptionExpired = "SUBSCRIPTION_EXPIRED";
    public const string SubscriptionReminder = "SUBSCRIPTION_REMINDER";
}
