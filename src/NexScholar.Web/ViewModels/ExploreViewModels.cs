namespace NexScholar.Web.ViewModels;

public static class ExploreScopes
{
    public const string All = "all";
    public const string Upcoming = "upcoming";
    public const string Free = "free";
    public const string Paid = "paid";
    public const string Past = "past";
}

public static class ExploreFilters
{
    public const string All = "all";

    // Fee
    public const string Free = "free";
    public const string Paid = "paid";

    // Format
    public const string Online = "online";
    public const string Physical = "physical";

    // Availability
    public const string Available = "available";
    public const string Queue = "queue";
    public const string Closed = "closed";
    public const string Past = "past";

    public static readonly IReadOnlyList<string> Categories = new[]
    {
        "Research",
        "Technology & Data",
        "Design & Innovation",
        "Grants & Funding"
    };
}

public sealed class ExploreScopeTabViewModel
{
    public string Key { get; init; } = ExploreScopes.All;
    public string Label { get; init; } = string.Empty;
    public int Count { get; init; }
    public bool IsActive { get; init; }
}

public sealed class ExploreIndexViewModel
{
    public string ScopeFilter { get; init; } = ExploreScopes.All;
    public string? SearchQuery { get; init; }
    public string FeeFilter { get; init; } = ExploreFilters.All;
    public string FormatFilter { get; init; } = ExploreFilters.All;
    public string AvailabilityFilter { get; init; } = ExploreFilters.All;
    public string CategoryFilter { get; init; } = ExploreFilters.All;
    public int? MinCapacity { get; init; }
    public int? MaxCapacity { get; init; }
    public decimal? MinFee { get; init; }
    public decimal? MaxFee { get; init; }

    public int? SelectedEventId { get; init; }
    public string? SelectedEventTitle { get; init; }
    public bool SelectedEventVisible { get; init; }

    public int TotalAllCount { get; init; }
    public int TotalUpcomingCount { get; init; }
    public int TotalFreeCount { get; init; }
    public int TotalPaidCount { get; init; }
    public int TotalPastCount { get; init; }
    public int TotalMatchingCount => Events.Count;
    public bool HasActiveFilters { get; init; }

    public IReadOnlyList<string> AvailableCategories { get; init; } = ExploreFilters.Categories;
    public IReadOnlyList<ExploreScopeTabViewModel> ScopeTabs { get; init; } = Array.Empty<ExploreScopeTabViewModel>();
    public IReadOnlyList<ExploreEventCardViewModel> Events { get; init; } = Array.Empty<ExploreEventCardViewModel>();
}

public sealed class ExploreEventCardViewModel
{
    public int EventId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string TrainerName { get; init; } = string.Empty;
    public string TrainerInitials { get; init; } = "NT";
    public string EventDateLabel { get; init; } = string.Empty;
    public string VenueLabel { get; init; } = string.Empty;
    public bool IsOnline { get; init; }
    public string FormatLabel => IsOnline ? "Online" : "Physical";

    // Free / Paid display
    public decimal FeeAmount { get; init; }
    public bool IsFree => FeeAmount <= 0m;
    public string PriceLabel => IsFree ? "Free" : $"RM {FeeAmount:N2}";

    // Capacity & availability display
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
    public string CapacitySummaryLabel { get; init; } = string.Empty;
    public string AvailabilityLabel { get; init; } = string.Empty;
    public string AvailabilityTone { get; init; } = "available"; // available | queue | closed

    // UI metadata
    public string ImageUrl { get; init; } = string.Empty;
    public string ImageAlt { get; init; } = string.Empty;
    public bool IsSelected { get; init; }
    public string SearchText { get; init; } = string.Empty;
}