namespace NexScholar.Web.ViewModels;

public sealed class EventTagViewModel
{
    public string Label { get; init; } = string.Empty;
    public string Tone { get; init; } = "neutral"; // category | neutral | free | paid | level
    public string? ScopeParam { get; init; }
    public string? CategoryParam { get; init; }
    public string? FormatParam { get; init; }
    public string? FeeParam { get; init; }
    public string? AvailabilityParam { get; init; }
}

public sealed class EventAgendaItemViewModel
{
    public string TimeLabel { get; init; } = string.Empty;
    public string Activity { get; init; } = string.Empty;
}

public sealed class EventDetailsViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? SummaryLine { get; init; }
    public string Category { get; init; } = string.Empty;
    public string? LevelLabel { get; init; }

    // Parsed left-column content
    public IReadOnlyList<string> AboutParagraphs { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> KeyTakeaways { get; init; } = Array.Empty<string>();
    public IReadOnlyList<EventAgendaItemViewModel> AgendaItems { get; init; } = Array.Empty<EventAgendaItemViewModel>();
    public IReadOnlyList<string> Prerequisites { get; init; } = Array.Empty<string>();

    // Schedule & venue (right sticky card)
    public string EventDateLabel { get; init; } = string.Empty;
    public string TimeRangeLabel { get; init; } = string.Empty;
    public bool IsOnline { get; init; }
    public string FormatLabel => IsOnline ? "Online" : "Physical";
    public string LocationDisplay { get; init; } = string.Empty;
    public string? LocationHint { get; init; }
    public string DeadlineLabel { get; init; } = string.Empty;

    // Organizer & Instructor (replaces "Trainer")
    public string OrganizerName { get; init; } = "NexScholar";
    public string OrganizerInitials { get; init; } = "NX";
    public string InstructorName { get; init; } = "To be announced";
    public string InstructorInitials { get; init; } = "—";
    public string? InstructorBio { get; init; }
    public bool HasInstructor { get; init; }

    // Authorization
    public bool CanEdit { get; init; }

    // Pricing
    public decimal FeeAmount { get; init; }
    public bool IsFree => FeeAmount <= 0m;
    public string PriceLabel => IsFree ? "Free" : $"RM {FeeAmount:N2}";

    // Capacity & availability
    public int Capacity { get; init; }
    public int OccupiedSeats { get; init; }
    public int WaitlistedCount { get; init; }
    public int RemainingSeats => Math.Max(0, Capacity - OccupiedSeats);
    public int OccupancyPercent => Capacity > 0
        ? Math.Min(100, (int)Math.Round(100.0 * OccupiedSeats / Capacity))
        : 0;
    public bool IsFull => RemainingSeats == 0;
    public bool IsClosed { get; init; }
    public bool IsCompleted { get; init; }
    public bool IsLowAvailability => !IsCompleted && !IsClosed && !IsFull && RemainingSeats <= 5;
    public string AvailabilityLabel { get; init; } = "Available";
    public string AvailabilityTone { get; init; } = "available"; // available | queue | closed
    public string SeatsSummaryLabel { get; init; } = string.Empty; // e.g. "6 of 25 left"
    public string OccupancyPercentLabel { get; init; } = string.Empty; // e.g. "76% full"

    // Registration CTA & flow routing ("free" | "payment" | "queue" | "queue-payment" | "none")
    public bool CanRegister => !IsClosed && !IsCompleted;
    public string RegistrationFlow { get; init; } = "none";
    public int NextQueuePosition => WaitlistedCount + 1;
    public string RegisterButtonLabel { get; init; } = "Register for seat";
    public string RegisterButtonTone { get; init; } = "primary"; // primary | waitlist | disabled
    public string? RegisterHelperNote { get; init; }

    // Media & navigation
    public string ImageUrl { get; init; } = string.Empty;
    public string ImageAlt { get; init; } = string.Empty;
    public IReadOnlyList<EventTagViewModel> Tags { get; init; } = Array.Empty<EventTagViewModel>();
    public IReadOnlyList<ExploreEventCardViewModel> RelatedEvents { get; init; } = Array.Empty<ExploreEventCardViewModel>();
}