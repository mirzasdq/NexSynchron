namespace NexScholar.Web.ViewModels;

public sealed class HomeIndexViewModel
{
    public IReadOnlyList<PastWorkshopSlideViewModel> PastWorkshops { get; init; } = Array.Empty<PastWorkshopSlideViewModel>();
    public IReadOnlyList<RecommendedEventCardViewModel> RecommendedEvents { get; init; } = Array.Empty<RecommendedEventCardViewModel>();
    public IReadOnlyList<ParticipantReviewViewModel> ParticipantReviews { get; init; } = Array.Empty<ParticipantReviewViewModel>();
    public double OverallAverageRating { get; init; }
    public int TotalVerifiedReviews { get; init; }
    public int TotalPastWorkshopsCount { get; init; }
    public int TotalUpcomingEventsCount { get; init; }
}

public sealed class PastWorkshopSlideViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Summary { get; init; } = string.Empty;
    public string TrainerName { get; init; } = string.Empty;
    public string EventDateLabel { get; init; } = string.Empty;
    public string VenueLabel { get; init; } = string.Empty;
    public bool IsOnline { get; init; }
    public int AttendeeCount { get; init; }
    public double? AverageRating { get; init; }
    public string ImageUrl { get; init; } = string.Empty;
    public string ImageAlt { get; init; } = string.Empty;
}

public sealed class RecommendedEventCardViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string TrainerName { get; init; } = string.Empty;
    public string EventDateLabel { get; init; } = string.Empty;
    public string TimeLabel { get; init; } = string.Empty;
    public string VenueLabel { get; init; } = string.Empty;
    public bool IsOnline { get; init; }
    public decimal FeeAmount { get; init; }
    public bool IsFree => FeeAmount <= 0m;
    public string PriceLabel => IsFree ? "Free" : $"RM {FeeAmount:N2}";
    public int Capacity { get; init; }
    public int OccupiedSeats { get; init; }
    public int RemainingSeats => Math.Max(0, Capacity - OccupiedSeats);
    public int OccupancyPercent => Capacity > 0 ? Math.Min(100, (int)Math.Round(100.0 * OccupiedSeats / Capacity)) : 0;
    public bool IsFull => RemainingSeats == 0;
    public string DeadlineLabel { get; init; } = string.Empty;
    public string AvailabilityLabel { get; init; } = string.Empty;
    public string AvailabilityTone { get; init; } = "available"; // available | queue | closed
    public string ImageUrl { get; init; } = string.Empty;
    public string ImageAlt { get; init; } = string.Empty;
}

public sealed class ParticipantReviewViewModel
{
    public int ReviewId { get; init; }
    public string ReviewerDisplayName { get; init; } = string.Empty;
    public string ReviewerInitials { get; init; } = string.Empty;
    public string ReviewerTrack { get; init; } = string.Empty;
    public string WorkshopTitle { get; init; } = string.Empty;
    public string WorkshopCategory { get; init; } = string.Empty;
    public int Rating { get; init; }
    public string Comment { get; init; } = string.Empty;
    public string SubmittedDateLabel { get; init; } = string.Empty;
}

public sealed class HeaderNavViewModel
{
    public string ActiveTab { get; init; } = "home";
    public int UnreadNotificationsCount { get; init; }
    public string Initials { get; init; } = string.Empty;
    public bool IsOrganiser { get; init; }
    public bool IsTrainer { get; init; }
}

public sealed class NavigationStubViewModel
{
    public string ActiveTab { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Eyebrow { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string AssignedOwner { get; init; } = string.Empty;
    public int? SelectedEventId { get; init; }
    public string? SelectedEventTitle { get; init; }
    public IReadOnlyList<string> PlannedScope { get; init; } = Array.Empty<string>();
}
