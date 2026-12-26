namespace NexScholar.Web.Models;

public static class UserRoles
{
    public const string Administrator = "Administrator";
    public const string Organiser = "Organiser";
    public const string Trainer = "Trainer";
    public const string Participant = "Participant";
}

public static class EventStatuses
{
    public const string Draft = "Draft";
    public const string Published = "Published";
    public const string RegistrationClosed = "RegistrationClosed";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";
}

public static class BookingStatuses
{
    public const string OnHold = "OnHold";
    public const string Confirmed = "Confirmed";
    public const string Waitlisted = "Waitlisted";
    public const string Expired = "Expired";
    public const string Cancelled = "Cancelled";
    public const string Attended = "Attended";
    public const string Certified = "Certified";

    public static readonly string[] OccupyingSeat =
        { OnHold, Confirmed, Attended, Certified };

    public static readonly string[] ConfirmedEquivalent =
        { Confirmed, Attended, Certified };
}

public static class NotificationCategories
{
    public const string BookingUpdate = "BookingUpdate";
    public const string QueueChange = "QueueChange";
    public const string Refund = "Refund";
    public const string EventReminder = "EventReminder";
    public const string Cancellation = "Cancellation";
}

public static class PaymentStatuses
{
    public const string Success = "Success";
    public const string Refunded = "Refunded";
    public const string Pending = "Pending";
    public const string Failed = "Failed";
}

public static class CustomClaimTypes
{
    public const string IsTrainer = "nxs:is_trainer";
}
