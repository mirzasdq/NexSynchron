using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NexScholar.Web.ViewModels;

public sealed class MyEventsSummaryMetricsViewModel
{
    public int TotalEventsCount { get; init; }
    public int ConfirmedBookingsCount { get; init; }
    public int SeatsOnHoldCount { get; init; }
    public int WaitlistCount { get; init; }
    public decimal TotalReceived { get; init; }
    public decimal TotalRefunded { get; init; }
    public decimal NetRevenue => Math.Max(0m, TotalReceived - TotalRefunded);
}

public sealed class OrganiserEventRowViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string ImageUrl { get; init; } = string.Empty;
    public string EventDateLabel { get; init; } = string.Empty;
    public string TimeRangeLabel { get; init; } = string.Empty;
    public string VenueLabel { get; init; } = string.Empty;
    public string TrainerName { get; init; } = "Unassigned";
    public decimal FeeAmount { get; init; }
    public bool IsFree => FeeAmount <= 0m;
    public string FeeLabel => IsFree ? "Free" : $"RM {FeeAmount:N2}";
    public int Capacity { get; init; }
    public int OccupiedSeats { get; init; }
    public int WaitlistedSeats { get; init; }
    public decimal EventRevenue { get; init; }
    public string Status { get; init; } = string.Empty;
    public string RegistrationBadgeLabel { get; init; } = string.Empty;
    public string RegistrationBadgeTone { get; init; } = "available";
}

public sealed class MyEventsOverviewViewModel
{
    public MyEventsSummaryMetricsViewModel Summary { get; init; } = new();
    public IReadOnlyList<OrganiserEventRowViewModel> Events { get; init; } = Array.Empty<OrganiserEventRowViewModel>();
    public int TotalEventsCount { get; init; }
    public bool HasMoreEvents { get; init; }
    public string? StatusMessage { get; init; }
}

public sealed class MyEventsListViewModel
{
    public string? SearchQuery { get; init; }
    public string StatusFilter { get; init; } = "All";
    public IReadOnlyList<OrganiserEventRowViewModel> Events { get; init; } = Array.Empty<OrganiserEventRowViewModel>();
    public string? StatusMessage { get; init; }
}

public sealed class EventFormInputModel : IValidatableObject
{
    public int? EventId { get; set; }

    [Required(ErrorMessage = "Event name is required.")]
    [StringLength(180, MinimumLength = 3)]
    [Display(Name = "Event Name")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Description is required.")]
    [StringLength(2000, MinimumLength = 10)]
    [Display(Name = "Description")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "Event Image")]
    public IFormFile? ImageFile { get; set; }
    public string? ExistingImageUrl { get; set; }

    [Required(ErrorMessage = "Event date is required.")]
    [DataType(DataType.Date)]
    [Display(Name = "Event Date")]
    public DateTime EventDate { get; set; } = DateTime.Today.AddDays(14);

    [Required(ErrorMessage = "Start time is required.")]
    [DataType(DataType.Time)]
    [Display(Name = "Start Time")]
    public TimeSpan StartTime { get; set; } = new(9, 0, 0);

    [Required(ErrorMessage = "End time is required.")]
    [DataType(DataType.Time)]
    [Display(Name = "End Time")]
    public TimeSpan EndTime { get; set; } = new(13, 0, 0);

    [Required(ErrorMessage = "Venue or meeting URL is required.")]
    [StringLength(250, MinimumLength = 2)]
    [Display(Name = "Venue / Meeting URL")]
    public string VenueOrMeetingUrl { get; set; } = string.Empty;

    [Required(ErrorMessage = "Registration deadline is required.")]
    [Display(Name = "Registration Deadline")]
    public DateTime RegistrationDeadline { get; set; } = DateTime.Today.AddDays(12).AddHours(17);

    [Display(Name = "Trainer")]
    public int? TrainerId { get; set; }

    [Required(ErrorMessage = "Seat capacity is required.")]
    [Range(1, 5000, ErrorMessage = "Capacity must be between 1 and 5000.")]
    [Display(Name = "Seat Capacity")]
    public int Capacity { get; set; } = 30;

    [Required(ErrorMessage = "Payment amount is required (enter 0 for Free).")]
    [Range(0, 100000, ErrorMessage = "Payment amount cannot be negative.")]
    [Display(Name = "Payment Amount (RM)")]
    public decimal FeeAmount { get; set; }

    [Required]
    [Display(Name = "Event Status")]
    public string Status { get; set; } = "Published";

    public IReadOnlyList<SelectListItem> TrainerOptions { get; set; } = Array.Empty<SelectListItem>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (EndTime <= StartTime)
        {
            yield return new ValidationResult(
                "End time must be later than start time.",
                new[] { nameof(EndTime) });
        }

        var eventStartLocal = EventDate.Date.Add(StartTime);
        if (RegistrationDeadline > eventStartLocal)
        {
            yield return new ValidationResult(
                "Registration deadline cannot be after the event starts.",
                new[] { nameof(RegistrationDeadline) });
        }
    }
}

public sealed class ManageEventBookingRowViewModel
{
    public int BookingId { get; init; }
    public string BookingReference { get; init; } = string.Empty;
    public string ParticipantName { get; init; } = string.Empty;
    public string ParticipantEmail { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string PaymentSummary { get; init; } = "Free";
    public string CreatedAtLabel { get; init; } = string.Empty;
    public string? CheckedInAtLabel { get; init; }
    public bool CanCheckIn { get; init; }
}

public sealed class ManageEventViewModel
{
    public OrganiserEventRowViewModel Event { get; init; } = new();
    public IReadOnlyList<ManageEventBookingRowViewModel> Bookings { get; init; } = Array.Empty<ManageEventBookingRowViewModel>();
    public string? StatusMessage { get; init; }
}

public sealed class AttendanceRecordRowViewModel
{
    public int BookingId { get; init; }
    public string BookingReference { get; init; } = string.Empty;
    public string ParticipantName { get; init; } = string.Empty;
    public string Initials { get; init; } = "NS";
    public string EventTitle { get; init; } = string.Empty;
    public int EventId { get; init; }
    public string Status { get; init; } = string.Empty;
    public string CheckedInTimeLabel { get; init; } = string.Empty;
}

public sealed class AttendanceEventBlockViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ImageUrl { get; init; } = string.Empty;
    public string EventDateLabel { get; init; } = string.Empty;
    public string TimeLabel { get; init; } = string.Empty;
    public string VenueLabel { get; init; } = string.Empty;
    public bool IsOnline { get; init; }
    public int CheckedInCount { get; init; }
    public int ExpectedCount { get; init; }
    public int Capacity { get; init; }
    public int CheckInPercent => ExpectedCount > 0 ? Math.Min(100, (int)Math.Round(100.0 * CheckedInCount / ExpectedCount)) : 0;
    public string StatusLabel { get; init; } = string.Empty;
    public string StatusTone { get; init; } = "available";
}

public sealed class AttendanceAttendeeItemViewModel
{
    public int BookingId { get; init; }
    public string BookingReference { get; init; } = string.Empty;
    public string ParticipantName { get; init; } = string.Empty;
    public string Initials { get; init; } = "NS";
    public string Status { get; init; } = string.Empty;
    public bool IsCheckedIn { get; init; }
    public string? CheckedInTimeLabel { get; init; }
}

public sealed class AttendancePageViewModel
{
    public int? SelectedEventId { get; init; }
    public AttendanceEventBlockViewModel? SelectedEvent { get; init; }
    public string? SearchQuery { get; init; }
    public IReadOnlyList<AttendanceEventBlockViewModel> EventBlocks { get; init; } = Array.Empty<AttendanceEventBlockViewModel>();
    public IReadOnlyList<AttendanceAttendeeItemViewModel> CheckedInAttendees { get; init; } = Array.Empty<AttendanceAttendeeItemViewModel>();
    public IReadOnlyList<AttendanceAttendeeItemViewModel> PendingAttendees { get; init; } = Array.Empty<AttendanceAttendeeItemViewModel>();
    public IReadOnlyList<string> SampleCheckInCodes { get; init; } = Array.Empty<string>();
}

public sealed class AttendanceScanResponse
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public AttendanceRecordRowViewModel? Record { get; init; }
}

public sealed class PaymentReportRowViewModel
{
    public int PaymentId { get; init; }
    public string TransactionReference { get; init; } = string.Empty;
    public string BookingReference { get; init; } = string.Empty;
    public string ParticipantName { get; init; } = string.Empty;
    public int EventId { get; init; }
    public string EventTitle { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string AmountLabel => $"RM {Amount:N2}";
    public string Status { get; init; } = string.Empty;
    public string StatusTone { get; init; } = "available";
    public string TimestampLabel { get; init; } = string.Empty;
}

public sealed class ReportEventBlockViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ImageUrl { get; init; } = string.Empty;
    public string EventDateLabel { get; init; } = string.Empty;
    public string TimeLabel { get; init; } = string.Empty;
    public string VenueLabel { get; init; } = string.Empty;
    public decimal FeeAmount { get; init; }
    public string FeeLabel => FeeAmount <= 0m ? "Free" : $"RM {FeeAmount:N2}";
    public string StatusLabel { get; init; } = string.Empty;
    public string StatusTone { get; init; } = "available";
    public int ConfirmedBookingsCount { get; init; }
    public int TransactionCount { get; init; }
    public decimal TotalReceived { get; init; }
    public decimal TotalRefunded { get; init; }
    public decimal NetRevenue => Math.Max(0m, TotalReceived - TotalRefunded);
}

public sealed class ReportsPageViewModel
{
    public int? SelectedEventId { get; init; }
    public ReportEventBlockViewModel? SelectedEvent { get; init; }
    public string? SearchQuery { get; init; }
    public string StatusFilter { get; init; } = "All";
    public MyEventsSummaryMetricsViewModel Summary { get; init; } = new();
    public IReadOnlyList<ReportEventBlockViewModel> EventBlocks { get; init; } = Array.Empty<ReportEventBlockViewModel>();
    public IReadOnlyList<PaymentReportRowViewModel> Payments { get; init; } = Array.Empty<PaymentReportRowViewModel>();
}
