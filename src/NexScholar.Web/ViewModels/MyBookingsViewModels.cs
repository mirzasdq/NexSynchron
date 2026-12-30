using System.ComponentModel.DataAnnotations;

namespace NexScholar.Web.ViewModels;

public static class MyBookingsTabs
{
    public const string Active = "Active";
    public const string Queue = "Queue";
    public const string Past = "Past";
    public const string Cancelled = "Cancelled";
    public const string Refunds = "Refunds";
}

public class MyBookingsIndexViewModel
{
    public string ActiveTab { get; set; } = MyBookingsTabs.Active;
    public int ActiveCount { get; set; }
    public int QueueCount { get; set; }
    public int PastCount { get; set; }
    public int CancelledCount { get; set; }
    public int RefundCount { get; set; }

    public List<BookingCardViewModel> Bookings { get; set; } = [];
    public List<RefundRecordViewModel> Refunds { get; set; } = [];
}

public class BookingCardViewModel
{
    public int BookingId { get; set; }
    public string BookingReference { get; set; } = string.Empty;
    public int EventId { get; set; }
    public string EventTitle { get; set; } = string.Empty;
    public string EventImageUrl { get; set; } = string.Empty;
    public string TrainerName { get; set; } = "TBA";
    public string EventDateLabel { get; set; } = string.Empty;
    public string TimeLabel { get; set; } = string.Empty;
    public string LocationDisplay { get; set; } = string.Empty;
    public decimal FeeAmount { get; set; }
    public string Status { get; set; } = string.Empty;
    public string StatusBadgeText { get; set; } = string.Empty;
    public string StatusBadgeClass { get; set; } = "nxs-badge-neutral";
    public int? QueuePosition { get; set; }
    public DateTime? HoldExpiresAtUtc { get; set; }
    public bool CanLeaveQueue { get; set; }
    public bool CanAccessEvent { get; set; }
    public bool IsEligibleForCertificate { get; set; }
    public List<BookingTimelineStepViewModel> Timeline { get; set; } = [];
}

public class BookingTimelineStepViewModel
{
    public string Label { get; set; } = string.Empty;
    public string? TimestampLabel { get; set; }
    public bool IsCompleted { get; set; }
}

public class RefundRecordViewModel
{
    public string BookingReference { get; set; } = string.Empty;
    public string EventTitle { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty; // Pending / Completed
    public string StatusBadgeClass { get; set; } = "nxs-badge-info";
    public string DateLabel { get; set; } = string.Empty;
}

public class BookingDetailsViewModel
{
    public BookingCardViewModel Booking { get; set; } = new();
    public bool HasAttended { get; set; }
    public string? CheckedInAtLabel { get; set; }
    public bool HasSubmittedFeedback { get; set; }
    public int? ExistingRating { get; set; }
    public string? ExistingComments { get; set; }
    public bool CanDownloadCertificate { get; set; }
    public string CertificateDisabledTooltip { get; set; } = "Attend the event and submit feedback to unlock";
    public List<LearningMaterialItemViewModel> Materials { get; set; } = [];
}

public class LearningMaterialItemViewModel
{
    public string Title { get; set; } = string.Empty;
    public string FileType { get; set; } = "PDF";
    public string DownloadUrl { get; set; } = "#";
}

public class SubmitFeedbackInputModel
{
    [Required]
    public int BookingId { get; set; }

    [Range(1, 5, ErrorMessage = "Please select a rating between 1 and 5 stars.")]
    public int Rating { get; set; }

    [StringLength(1000)]
    public string? Comments { get; set; }
}
