using System.Globalization;
using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Services;

public interface IExploreService
{
    Task<ExploreIndexViewModel> GetEventsAsync(
        string? scope,
        string? search,
        string? fee,
        string? format,
        string? availability,
        string? category,
        int? minCapacity,
        int? maxCapacity,
        decimal? minFee,
        decimal? maxFee,
        int? selectedEventId,
        CancellationToken ct = default);
}

public sealed class ExploreService : IExploreService
{
    private static readonly HashSet<string> AcademicPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "dr.", "dr", "prof.", "prof", "ir.", "ir", "ts.", "ts", "assoc.", "mr.", "mrs.", "ms.", "encik", "puan"
    };

    private readonly NexScholarDbContext _db;

    public ExploreService(NexScholarDbContext db)
    {
        _db = db;
    }

    public async Task<ExploreIndexViewModel> GetEventsAsync(
        string? scope,
        string? search,
        string? fee,
        string? format,
        string? availability,
        string? category,
        int? minCapacity,
        int? maxCapacity,
        decimal? minFee,
        decimal? maxFee,
        int? selectedEventId,
        CancellationToken ct = default)
    {
        var nowUtc = DateTime.UtcNow;
        var todayUtc = nowUtc.Date;

        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        var rawScope = NormalizeChoice(scope, ExploreScopes.Upcoming, ExploreScopes.Past, ExploreScopes.Free, ExploreScopes.Paid);
        var normalizedFee = NormalizeChoice(fee, ExploreFilters.Free, ExploreFilters.Paid);
        var normalizedFormat = NormalizeChoice(format, ExploreFilters.Online, ExploreFilters.Physical);
        var normalizedAvailability = NormalizeChoice(
            availability,
            ExploreFilters.Available,
            ExploreFilters.Queue,
            ExploreFilters.Closed,
            ExploreFilters.Past);
        var normalizedCategory = NormalizeCategory(category);

        // Allow direct ?scope=free or ?scope=paid URLs while keeping sidebar radio buttons in sync
        if (rawScope == ExploreScopes.Free)
        {
            normalizedFee = ExploreFilters.Free;
            rawScope = ExploreScopes.All;
        }
        else if (rawScope == ExploreScopes.Paid)
        {
            normalizedFee = ExploreFilters.Paid;
            rawScope = ExploreScopes.All;
        }

        // Resolve scope against explicit availability dropdown choices
        var effectiveScope = rawScope;
        if (normalizedAvailability == ExploreFilters.Past)
        {
            effectiveScope = ExploreScopes.Past;
        }
        else if (normalizedAvailability is ExploreFilters.Available or ExploreFilters.Queue or ExploreFilters.Closed &&
                 effectiveScope == ExploreScopes.Past)
        {
            effectiveScope = ExploreScopes.Upcoming;
        }

        var safeMinCap = minCapacity is >= 0 ? minCapacity : null;
        var safeMaxCap = maxCapacity is >= 0 ? maxCapacity : null;
        var safeMinFee = minFee is >= 0m ? minFee : null;
        var safeMaxFee = maxFee is >= 0m ? maxFee : null;

        // Live badge counts across all public workshops (excludes Draft & Cancelled)
        var tabSource = await _db.Events
            .AsNoTracking()
            .Where(e => e.Status != EventStatuses.Draft && e.Status != EventStatuses.Cancelled)
            .Select(e => new { e.Status, e.EventDate, e.FeeAmount })
            .ToListAsync(ct);

        int totalAllCount = tabSource.Count;
        int totalUpcomingCount = 0;
        int totalFreeCount = 0;
        int totalPaidCount = 0;
        int totalPastCount = 0;

        foreach (var item in tabSource)
        {
            bool isPastItem = item.Status == EventStatuses.Completed || item.EventDate < todayUtc;
            if (isPastItem)
            {
                totalPastCount++;
            }
            else if (item.Status == EventStatuses.Published || item.Status == EventStatuses.RegistrationClosed)
            {
                totalUpcomingCount++;
            }

            if (item.FeeAmount <= 0m)
            {
                totalFreeCount++;
            }
            else
            {
                totalPaidCount++;
            }
        }

        // Resolve optional /Explore?eventId=X highlight coming from Home
        string? selectedEventTitle = null;
        if (selectedEventId is > 0)
        {
            var selectedMeta = await _db.Events
                .AsNoTracking()
                .Where(e =>
                    e.EventId == selectedEventId.Value &&
                    e.Status != EventStatuses.Draft &&
                    e.Status != EventStatuses.Cancelled)
                .Select(e => new { e.Title })
                .FirstOrDefaultAsync(ct);

            if (selectedMeta is not null)
            {
                selectedEventTitle = selectedMeta.Title;
            }
            else
            {
                selectedEventId = null;
            }
        }

        // Determine active top tab so tabs and sidebar fee radios always stay aligned
        var activeTabKey = effectiveScope switch
        {
            ExploreScopes.Past => ExploreScopes.Past,
            ExploreScopes.Upcoming => ExploreScopes.Upcoming,
            _ when normalizedFee == ExploreFilters.Free => ExploreScopes.Free,
            _ when normalizedFee == ExploreFilters.Paid => ExploreScopes.Paid,
            _ => ExploreScopes.All
        };

        var scopeTabs = new List<ExploreScopeTabViewModel>
        {
            new() { Key = ExploreScopes.All,      Label = "All",      Count = totalAllCount,      IsActive = activeTabKey == ExploreScopes.All },
            new() { Key = ExploreScopes.Upcoming, Label = "Upcoming", Count = totalUpcomingCount, IsActive = activeTabKey == ExploreScopes.Upcoming },
            new() { Key = ExploreScopes.Free,     Label = "Free",     Count = totalFreeCount,     IsActive = activeTabKey == ExploreScopes.Free },
            new() { Key = ExploreScopes.Paid,     Label = "Paid",     Count = totalPaidCount,     IsActive = activeTabKey == ExploreScopes.Paid },
            new() { Key = ExploreScopes.Past,     Label = "Past",     Count = totalPastCount,     IsActive = activeTabKey == ExploreScopes.Past }
        };

        // Base public query
        var query = _db.Events
            .AsNoTracking()
            .Where(e => e.Status != EventStatuses.Draft && e.Status != EventStatuses.Cancelled);

        if (effectiveScope == ExploreScopes.Past)
        {
            query = query.Where(e => e.Status == EventStatuses.Completed || e.EventDate < todayUtc);
        }
        else if (effectiveScope == ExploreScopes.Upcoming)
        {
            query = query.Where(e =>
                (e.Status == EventStatuses.Published || e.Status == EventStatuses.RegistrationClosed) &&
                e.EventDate >= todayUtc);
        }

        if (normalizedFee == ExploreFilters.Free)
        {
            query = query.Where(e => e.FeeAmount <= 0m);
        }
        else
        {
            if (normalizedFee == ExploreFilters.Paid)
            {
                query = query.Where(e => e.FeeAmount > 0m);
            }
            if (safeMinFee.HasValue)
            {
                query = query.Where(e => e.FeeAmount >= safeMinFee.Value);
            }
            if (safeMaxFee.HasValue)
            {
                query = query.Where(e => e.FeeAmount <= safeMaxFee.Value);
            }
        }

        if (safeMinCap.HasValue)
        {
            query = query.Where(e => e.Capacity >= safeMinCap.Value);
        }
        if (safeMaxCap.HasValue)
        {
            query = query.Where(e => e.Capacity <= safeMaxCap.Value);
        }

        if (normalizedSearch is not null)
        {
            query = query.Where(e =>
                e.Title.Contains(normalizedSearch) ||
                e.Description.Contains(normalizedSearch) ||
                e.VenueOrMeetingUrl.Contains(normalizedSearch) ||
                (e.Trainer != null && e.Trainer.FullName.Contains(normalizedSearch)));
        }

        var rows = await query
            .OrderBy(e => e.EventDate)
            .ThenBy(e => e.StartTime)
            .Select(e => new
            {
                e.EventId,
                e.Title,
                e.Description,
                e.EventDate,
                e.StartTime,
                e.VenueOrMeetingUrl,
                e.FeeAmount,
                e.Capacity,
                e.RegistrationDeadline,
                e.Status,
                e.ImageUrl,
                TrainerName = e.Trainer != null ? e.Trainer.FullName : "NexScholar Trainer"
            })
            .ToListAsync(ct);

        var eventIds = rows.Select(x => x.EventId).ToList();

        var bookingStats = eventIds.Count == 0
            ? new Dictionary<int, (int Occupied, int Waitlisted)>()
            : (await _db.Bookings
                .AsNoTracking()
                .Where(b => eventIds.Contains(b.EventId) &&
                            (BookingStatuses.OccupyingSeat.Contains(b.Status) ||
                             b.Status == BookingStatuses.Waitlisted))
                .GroupBy(b => b.EventId)
                .Select(g => new
                {
                    EventId = g.Key,
                    Occupied = g.Count(b =>
                        b.Status == BookingStatuses.OnHold ||
                        b.Status == BookingStatuses.Confirmed ||
                        b.Status == BookingStatuses.Attended ||
                        b.Status == BookingStatuses.Certified),
                    Waitlisted = g.Count(b => b.Status == BookingStatuses.Waitlisted)
                })
                .ToListAsync(ct))
                .ToDictionary(x => x.EventId, x => (Occupied: x.Occupied, Waitlisted: x.Waitlisted));

        var sortableCards = new List<(ExploreEventCardViewModel Card, int SortGroup, DateTime EventDate, TimeSpan StartTime)>(rows.Count);
        for (int i = 0; i < rows.Count; i++)
        {
            var ev = rows[i];
            var isOnline = HomeShowcaseService.IsOnlineVenue(ev.VenueOrMeetingUrl);
            var eventCategory = HomeShowcaseService.InferCategory(ev.Title, ev.Description);

            if (normalizedFormat == ExploreFilters.Online && !isOnline)
                continue;
            if (normalizedFormat == ExploreFilters.Physical && isOnline)
                continue;
            if (normalizedCategory != ExploreFilters.All &&
                !string.Equals(eventCategory, normalizedCategory, StringComparison.OrdinalIgnoreCase))
                continue;

            var stats = bookingStats.TryGetValue(ev.EventId, out var s) ? s : (Occupied: 0, Waitlisted: 0);
            var remaining = Math.Max(0, ev.Capacity - stats.Occupied);
            var isCompleted = ev.Status == EventStatuses.Completed || ev.EventDate < todayUtc;
            var isClosed = !isCompleted && (ev.Status == EventStatuses.RegistrationClosed || ev.RegistrationDeadline < nowUtc);
            var isFull = remaining == 0;

            if (normalizedAvailability == ExploreFilters.Available && (isCompleted || isClosed || isFull))
                continue;
            if (normalizedAvailability == ExploreFilters.Queue && (isCompleted || isClosed || !isFull))
                continue;
            if (normalizedAvailability == ExploreFilters.Closed && !isClosed)
                continue;

            var (availabilityLabel, availabilityTone, capacitySummary) = ResolveAvailabilityText(
                isCompleted, isClosed, isFull, stats.Occupied, ev.Capacity, stats.Waitlisted);

            var venueLabel = isOnline ? "Online" : HomeShowcaseService.ShortenVenue(ev.VenueOrMeetingUrl);

            var sortGroup = isCompleted ? 3 : availabilityTone switch
            {
                "available" => 0,
                "queue" => 1,
                _ => 2
            };

            sortableCards.Add((
                new ExploreEventCardViewModel
                {
                    EventId = ev.EventId,
                    Title = ev.Title,
                    Category = eventCategory,
                    TrainerName = ev.TrainerName,
                    TrainerInitials = BuildInitials(ev.TrainerName),
                    EventDateLabel = ev.EventDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                    VenueLabel = venueLabel,
                    IsOnline = isOnline,
                    FeeAmount = ev.FeeAmount,
                    Capacity = ev.Capacity,
                    OccupiedSeats = stats.Occupied,
                    WaitlistedCount = stats.Waitlisted,
                    IsClosed = isClosed,
                    IsCompleted = isCompleted,
                    CapacitySummaryLabel = capacitySummary,
                    AvailabilityLabel = availabilityLabel,
                    AvailabilityTone = availabilityTone,
                    ImageUrl = HomeShowcaseService.ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, i),
                    ImageAlt = $"{ev.Title} workshop banner",
                    IsSelected = selectedEventId.HasValue && ev.EventId == selectedEventId.Value,
                    SearchText = $"{ev.Title} {ev.Description} {venueLabel} {ev.TrainerName} {eventCategory}".ToLowerInvariant()
                },
                sortGroup,
                ev.EventDate,
                ev.StartTime));
        }

        // Order: Available -> Full/Queue -> Closed (soonest first), then Past (most recent first)
        var sortedCards = sortableCards
            .OrderBy(x => x.SortGroup)
            .ThenBy(x => x.SortGroup == 3 ? DateTime.MinValue : x.EventDate)
            .ThenByDescending(x => x.SortGroup == 3 ? x.EventDate : DateTime.MinValue)
            .ThenBy(x => x.StartTime)
            .Select(x => x.Card)
            .ToList();

        bool hasActiveFilters =
            effectiveScope != ExploreScopes.All ||
            normalizedSearch is not null ||
            normalizedFee != ExploreFilters.All ||
            normalizedFormat != ExploreFilters.All ||
            normalizedAvailability != ExploreFilters.All ||
            normalizedCategory != ExploreFilters.All ||
            safeMinCap.HasValue ||
            safeMaxCap.HasValue ||
            (normalizedFee != ExploreFilters.Free && (safeMinFee.HasValue || safeMaxFee.HasValue));

        return new ExploreIndexViewModel
        {
            ScopeFilter = effectiveScope,
            SearchQuery = normalizedSearch,
            FeeFilter = normalizedFee,
            FormatFilter = normalizedFormat,
            AvailabilityFilter = normalizedAvailability,
            CategoryFilter = normalizedCategory,
            MinCapacity = safeMinCap,
            MaxCapacity = safeMaxCap,
            MinFee = normalizedFee == ExploreFilters.Free ? null : safeMinFee,
            MaxFee = normalizedFee == ExploreFilters.Free ? null : safeMaxFee,
            SelectedEventId = selectedEventId,
            SelectedEventTitle = selectedEventTitle,
            SelectedEventVisible = selectedEventId.HasValue && sortedCards.Any(c => c.EventId == selectedEventId.Value),
            TotalAllCount = totalAllCount,
            TotalUpcomingCount = totalUpcomingCount,
            TotalFreeCount = totalFreeCount,
            TotalPaidCount = totalPaidCount,
            TotalPastCount = totalPastCount,
            HasActiveFilters = hasActiveFilters,
            AvailableCategories = ExploreFilters.Categories,
            ScopeTabs = scopeTabs,
            Events = sortedCards
        };
    }

    public static string BuildInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "NT";

        var parts = fullName
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(p => !AcademicPrefixes.Contains(p))
            .ToArray();

        if (parts.Length == 0)
            parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (parts.Length == 1)
            return parts[0][..1].ToUpperInvariant();

        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    private static (string Label, string Tone, string CapacitySummary) ResolveAvailabilityText(
        bool isCompleted,
        bool isClosed,
        bool isFull,
        int occupied,
        int capacity,
        int waitlisted)
    {
        if (isCompleted)
            return ("Completed", "closed", $"{occupied} / {capacity} attended");

        if (isClosed)
            return ("Closed", "closed", $"{occupied} / {capacity} booked");

        if (isFull)
        {
            var queueText = waitlisted > 0
                ? $"Full · {waitlisted} queued"
                : $"{occupied} / {capacity} full";
            return ("Full · Queue", "queue", queueText);
        }

        return ("Available", "available", $"{occupied} / {capacity} booked");
    }

    private static string NormalizeChoice(string? raw, params string[] allowed)
    {
        var value = (raw ?? string.Empty).Trim().ToLowerInvariant();
        return allowed.Contains(value, StringComparer.Ordinal) ? value : ExploreFilters.All;
    }

    private static string NormalizeCategory(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return ExploreFilters.All;

        var trimmed = raw.Trim();
        var match = ExploreFilters.Categories.FirstOrDefault(c =>
            string.Equals(c, trimmed, StringComparison.OrdinalIgnoreCase));

        return match ?? ExploreFilters.All;
    }
}