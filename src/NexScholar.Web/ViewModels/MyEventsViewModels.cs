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

public sealed class TentativeSlotInputModel
{
    [StringLength(45)]
    public string TimeRange { get; set; } = string.Empty;

    [StringLength(180)]
    public string Activity { get; set; } = string.Empty;
}

public sealed class EventFormInputModel : IValidatableObject
{
    private static readonly System.Text.RegularExpressions.Regex TimeRangeRegex = new(
        @"^\d{1,2}:\d{2}(?:\s*[AaPp][Mm])?\s*[–—-]\s*\d{1,2}:\d{2}(?:\s*[AaPp][Mm])?$",
        System.Text.RegularExpressions.RegexOptions.Compiled);

    public int? EventId { get; set; }

    [Required(ErrorMessage = "Event name is required.")]
    [StringLength(180, MinimumLength = 3)]
    [Display(Name = "Event Name")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Category is required.")]
    [Display(Name = "Category")]
    public string Category { get; set; } = "Research";

    [Required(ErrorMessage = "Format is required.")]
    [Display(Name = "Format")]
    public string Format { get; set; } = "Physical";

    [StringLength(150)]
    [Display(Name = "1-Line Summary (optional)")]
    public string? SummaryLine { get; set; }

    [StringLength(1600)]
    [Display(Name = "About This Workshop")]
    public string AboutDescription { get; set; } = string.Empty;

    [StringLength(800)]
    [Display(Name = "Key Takeaways (one per line, optional)")]
    public string? KeyTakeawaysText { get; set; }

    [Display(Name = "Tentative Schedule (optional)")]
    public List<TentativeSlotInputModel> TentativeSlots { get; set; } = new();

    [StringLength(600)]
    [Display(Name = "What to Bring / Prerequisites (one per line, optional)")]
    public string? PrerequisitesText { get; set; }

    /// <summary>
    /// Fallback / composed full description stored in Events.Description.
    /// </summary>
    [StringLength(2000)]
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

    [StringLength(250)]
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
    public IReadOnlyList<SelectListItem> CategoryOptions { get; set; } = Array.Empty<SelectListItem>();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(AboutDescription) && string.IsNullOrWhiteSpace(Description))
        {
            yield return new ValidationResult(
                "Please enter workshop details in About This Workshop.",
                new[] { nameof(AboutDescription) });
        }

        if (!string.Equals(Format, "Online", StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(VenueOrMeetingUrl))
        {
            yield return new ValidationResult(
                "Venue is required for physical events.",
                new[] { nameof(VenueOrMeetingUrl) });
        }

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

        if (TentativeSlots is not null)
        {
            for (int i = 0; i < TentativeSlots.Count; i++)
            {
                var slot = TentativeSlots[i];
                bool hasTime = !string.IsNullOrWhiteSpace(slot.TimeRange);
                bool hasAct = !string.IsNullOrWhiteSpace(slot.Activity);
                if (!hasTime && !hasAct)
                    continue;

                if (!hasTime || !hasAct)
                {
                    yield return new ValidationResult(
                        "Each tentative row must include both a time range and an activity.",
                        new[] { nameof(TentativeSlots) });
                    break;
                }

                if (!TimeRangeRegex.IsMatch(slot.TimeRange.Trim()))
                {
                    yield return new ValidationResult(
                        "Tentative time range must look like '09:00 AM - 10:30 AM' or '09:00 - 10:30'.",
                        new[] { nameof(TentativeSlots) });
                    break;
                }
            }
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

public sealed class FilesEventBlockViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string ImageUrl { get; init; } = string.Empty;
    public string EventDateLabel { get; init; } = string.Empty;
    public string TimeLabel { get; init; } = string.Empty;
    public string VenueLabel { get; init; } = string.Empty;
    public string StatusLabel { get; init; } = string.Empty;
    public string StatusTone { get; init; } = "available";
    public int FileCount { get; init; }
}

public sealed class EventMaterialRowViewModel
{
    public int MaterialId { get; init; }
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string OriginalFileName { get; init; } = string.Empty;
    public string FileExtensionLabel { get; init; } = "FILE";
    public string FileSizeLabel { get; init; } = string.Empty;
    public string UploadedByName { get; init; } = string.Empty;
    public string UploadedAtLabel { get; init; } = string.Empty;
    public string StoredPath { get; init; } = string.Empty;
    public string ContentType { get; init; } = "application/octet-stream";
}

public sealed class EventFilesPageViewModel
{
    public int? SelectedEventId { get; init; }
    public FilesEventBlockViewModel? SelectedEvent { get; init; }
    public string? SearchQuery { get; init; }
    public string StatusFilter { get; init; } = "All";
    public IReadOnlyList<FilesEventBlockViewModel> EventBlocks { get; init; } = Array.Empty<FilesEventBlockViewModel>();
    public IReadOnlyList<EventMaterialRowViewModel> Files { get; init; } = Array.Empty<EventMaterialRowViewModel>();
    public string? StatusMessage { get; init; }
    public string? ErrorMessage { get; init; }
}
