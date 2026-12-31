using System.Globalization;
using System.Text.RegularExpressions;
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

    Task<EventDetailsViewModel?> GetEventDetailsAsync(
        int eventId,
        int? currentUserId = null,
        CancellationToken ct = default);
}

public sealed class ExploreService : IExploreService
{
    private static readonly HashSet<string> AcademicPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "dr.", "dr", "prof.", "prof", "ir.", "ir", "ts.", "ts", "assoc.", "mr.", "mrs.", "ms.", "encik", "puan"
    };

    private static readonly Regex AgendaLineRegex = new(
        @"^(?<time>\d{1,2}:\d{2}(?:\s*[AaPp][Mm])?\s*[–—-]\s*\d{1,2}:\d{2}(?:\s*[AaPp][Mm])?)\s+(?<activity>.+)$",
        RegexOptions.Compiled);

    private static readonly Regex BulletPrefixRegex = new(
        @"^(?:[-*•])\s+(?<text>.+)$",
        RegexOptions.Compiled);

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
                totalFreeCount++;
            else
                totalPaidCount++;
        }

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
                selectedEventTitle = selectedMeta.Title;
            else
                selectedEventId = null;
        }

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
                query = query.Where(e => e.FeeAmount > 0m);
            if (safeMinFee.HasValue)
                query = query.Where(e => e.FeeAmount >= safeMinFee.Value);
            if (safeMaxFee.HasValue)
                query = query.Where(e => e.FeeAmount <= safeMaxFee.Value);
        }

        if (safeMinCap.HasValue)
            query = query.Where(e => e.Capacity >= safeMinCap.Value);
        if (safeMaxCap.HasValue)
            query = query.Where(e => e.Capacity <= safeMaxCap.Value);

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
                InstructorName = e.Trainer != null ? e.Trainer.FullName : "To be announced"
            })
            .ToListAsync(ct);

        var bookingStats = await GetBookingStatsAsync(rows.Select(x => x.EventId).ToList(), ct);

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
                    TrainerName = ev.InstructorName,
                    TrainerInitials = ev.InstructorName == "To be announced" ? "—" : BuildInitials(ev.InstructorName),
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
                    SearchText = $"{ev.Title} {ev.Description} {venueLabel} {ev.InstructorName} {eventCategory}".ToLowerInvariant()
                },
                sortGroup,
                ev.EventDate,
                ev.StartTime));
        }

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

    public async Task<EventDetailsViewModel?> GetEventDetailsAsync(
        int eventId,
        int? currentUserId = null,
        CancellationToken ct = default)
    {
        if (eventId <= 0)
            return null;

        var nowUtc = DateTime.UtcNow;
        var todayUtc = nowUtc.Date;

        var ev = await _db.Events
            .AsNoTracking()
            .Where(e =>
                e.EventId == eventId &&
                e.Status != EventStatuses.Draft &&
                e.Status != EventStatuses.Cancelled)
            .Select(e => new
            {
                e.EventId,
                e.OrganiserId,
                e.Title,
                e.Description,
                e.EventDate,
                e.StartTime,
                e.EndTime,
                e.VenueOrMeetingUrl,
                e.FeeAmount,
                e.Capacity,
                e.RegistrationDeadline,
                e.Status,
                e.ImageUrl,
                InstructorName = e.Trainer != null ? e.Trainer.FullName : null
            })
            .FirstOrDefaultAsync(ct);

        if (ev is null)
            return null;

        var organizerName = await _db.Users
            .AsNoTracking()
            .Where(u => u.UserId == ev.OrganiserId)
            .Select(u => u.FullName)
            .FirstOrDefaultAsync(ct);

        var resolvedOrganizer = string.IsNullOrWhiteSpace(organizerName) ? "NexScholar" : organizerName.Trim();
        var hasInstructor = !string.IsNullOrWhiteSpace(ev.InstructorName);
        var resolvedInstructor = hasInstructor ? ev.InstructorName!.Trim() : "To be announced";

        var statsMap = await GetBookingStatsAsync(new[] { ev.EventId }, ct);
        var stats = statsMap.TryGetValue(ev.EventId, out var s) ? s : (Occupied: 0, Waitlisted: 0);

        var isOnline = HomeShowcaseService.IsOnlineVenue(ev.VenueOrMeetingUrl);
        var category = HomeShowcaseService.InferCategory(ev.Title, ev.Description);
        var remaining = Math.Max(0, ev.Capacity - stats.Occupied);
        var percentFull = ev.Capacity > 0
            ? Math.Min(100, (int)Math.Round(100.0 * stats.Occupied / ev.Capacity))
            : 0;

        var isCompleted = ev.Status == EventStatuses.Completed || ev.EventDate < todayUtc;
        var isClosed = !isCompleted && (ev.Status == EventStatuses.RegistrationClosed || ev.RegistrationDeadline < nowUtc);
        var isFull = remaining == 0;
        var isFree = ev.FeeAmount <= 0m;

        var (availabilityLabel, availabilityTone, _) = ResolveAvailabilityText(
            isCompleted, isClosed, isFull, stats.Occupied, ev.Capacity, stats.Waitlisted);

        var seatsSummary = isCompleted
             ? $"{stats.Occupied} of {ev.Capacity} attended"
             : isClosed
                 ? "Registration closed"
                 : isFull
                     ? (stats.Waitlisted > 0
                         ? $"Full · {stats.Waitlisted} in queue"
                         : "Full · Queue open")
                     : $"{remaining} {(remaining == 1 ? "seat" : "seats")} available";

        var occupancyLabel = isCompleted
            ? $"{percentFull}% attended"
            : $"{percentFull}% full";

        var deadlineText = ev.RegistrationDeadline.ToString("d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture);

        // Full paid workshops still require payment before entering the queue ("queue-payment")
        var (registrationFlow, ctaLabel, ctaTone, helperNote) = isCompleted
            ? ("none", "Event ended", "disabled", "Browse upcoming workshops below.")
            : isClosed
                ? ("none", "Registration closed", "disabled", "Registration deadline has passed.")
                : isFull
                    ? (!isFree
                        ? ("queue-payment", "Join queue", "waitlist", null)
                        : ("queue", "Join queue", "waitlist",
                            stats.Waitlisted > 0
                                ? $"{stats.Waitlisted} already in queue · Notified if a seat opens"
                                : "Queue open · Notified if a seat opens"))
                    : !isFree
                        ? ("payment", "Register for seat", "primary", $"Continues to payment · Closes {deadlineText}")
                        : ("free", "Register for seat", "primary", $"Free registration · Closes {deadlineText}");

        // Parse optional structured sections from Description without requiring extra DB columns
        var parsed = ParseDescription(ev.Description, ev.StartTime, ev.EndTime, isOnline, category);

        var tags = new List<EventTagViewModel>
        {
            new() { Label = category, Tone = "category", CategoryParam = category },
            new() { Label = isOnline ? "Online" : "Physical", Tone = "neutral", FormatParam = isOnline ? ExploreFilters.Online : ExploreFilters.Physical },
            new() { Label = isFree ? "Free" : "Paid", Tone = isFree ? "free" : "paid", FeeParam = isFree ? ExploreFilters.Free : ExploreFilters.Paid }
        };

        var relatedEvents = await GetRelatedEventsAsync(ev.EventId, category, todayUtc, nowUtc, ct);

        return new EventDetailsViewModel
        {
            EventId = ev.EventId,
            Title = ev.Title,
            SummaryLine = parsed.SummaryLine,
            Category = category,
            // Optional: bind directly when a Level column is added to Events
            LevelLabel = null,
            AboutParagraphs = parsed.AboutParagraphs,
            KeyTakeaways = parsed.KeyTakeaways,
            AgendaItems = parsed.AgendaItems,
            Prerequisites = parsed.Prerequisites,
            EventDateLabel = ev.EventDate.ToString("ddd, d MMM yyyy", CultureInfo.InvariantCulture),
            TimeRangeLabel = $"{HomeShowcaseService.FormatTime(ev.StartTime)} – {HomeShowcaseService.FormatTime(ev.EndTime)}",
            IsOnline = isOnline,
            LocationDisplay = isOnline ? "Online" : ev.VenueOrMeetingUrl.Trim(),
            LocationHint = isOnline ? "Link shared after registration" : null,
            DeadlineLabel = ev.RegistrationDeadline.ToString("d MMM yyyy, h:mm tt", CultureInfo.InvariantCulture),
            OrganizerName = resolvedOrganizer,
            OrganizerInitials = BuildInitials(resolvedOrganizer),
            InstructorName = resolvedInstructor,
            InstructorInitials = hasInstructor ? BuildInitials(resolvedInstructor) : "—",
            // Optional: bind directly when a Bio column is added to Users/Trainers
            InstructorBio = null,
            HasInstructor = hasInstructor,
            CanEdit = currentUserId.HasValue && currentUserId.Value == ev.OrganiserId,
            FeeAmount = ev.FeeAmount,
            Capacity = ev.Capacity,
            OccupiedSeats = stats.Occupied,
            WaitlistedCount = stats.Waitlisted,
            IsClosed = isClosed,
            IsCompleted = isCompleted,
            AvailabilityLabel = availabilityLabel,
            AvailabilityTone = availabilityTone,
            SeatsSummaryLabel = seatsSummary,
            OccupancyPercentLabel = occupancyLabel,
            RegistrationFlow = registrationFlow,
            RegisterButtonLabel = ctaLabel,
            RegisterButtonTone = ctaTone,
            RegisterHelperNote = helperNote,
            ImageUrl = HomeShowcaseService.ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, ev.EventId),
            ImageAlt = $"{ev.Title} workshop banner",
            Tags = tags,
            RelatedEvents = relatedEvents,
        };
    }

    public static string BuildInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "NX";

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

    private sealed record ParsedDescriptionContent(
        string? SummaryLine,
        IReadOnlyList<string> AboutParagraphs,
        IReadOnlyList<string> KeyTakeaways,
        IReadOnlyList<EventAgendaItemViewModel> AgendaItems,
        IReadOnlyList<string> Prerequisites);

    private static ParsedDescriptionContent ParseDescription(
        string? rawDescription,
        TimeSpan startTime,
        TimeSpan endTime,
        bool isOnline,
        string category)
    {
        var aboutParagraphs = new List<string>();
        var takeaways = new List<string>();
        var agenda = new List<EventAgendaItemViewModel>();
        var prerequisites = new List<string>();

        var cleanedDescription = HomeShowcaseService.StripCategoryMarker(rawDescription);
        if (!string.IsNullOrWhiteSpace(cleanedDescription))
        {
            var section = "about";
            var lines = cleanedDescription.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');

            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                var headingKey = line.TrimEnd(':').Trim().ToLowerInvariant();
                if (headingKey is "tentative" or "tentative schedule" or "schedule" or "agenda" or "schedule / agenda" or "program" or "programme")
                {
                    section = "agenda";
                    continue;
                }
                if (headingKey is "what to bring" or "prerequisites" or "what to bring / prerequisites" or "requirements")
                {
                    section = "prereq";
                    continue;
                }
                if (headingKey is "about" or "about this workshop" or "overview" or "key takeaways" or "takeaways" or "what you'll learn")
                {
                    section = "about";
                    continue;
                }

                var agendaMatch = AgendaLineRegex.Match(line);
                if (agendaMatch.Success && (section == "agenda" || agenda.Count > 0))
                {
                    agenda.Add(new EventAgendaItemViewModel
                    {
                        TimeLabel = agendaMatch.Groups["time"].Value.Trim(),
                        Activity = agendaMatch.Groups["activity"].Value.Trim()
                    });
                    continue;
                }

                var bulletMatch = BulletPrefixRegex.Match(line);
                if (bulletMatch.Success)
                {
                    var text = bulletMatch.Groups["text"].Value.Trim();
                    if (section == "prereq")
                        prerequisites.Add(text);
                    else
                        takeaways.Add(text);
                    continue;
                }

                if (section == "prereq")
                {
                    prerequisites.Add(line);
                }
                else
                {
                    aboutParagraphs.Add(line);
                }
            }
        }

        string? summaryLine = null;
        if (aboutParagraphs.Count > 0)
        {
            var first = aboutParagraphs[0];
            if (first.Length <= 150 && (aboutParagraphs.Count > 1 || takeaways.Count > 0))
            {
                summaryLine = first;
                aboutParagraphs.RemoveAt(0);
            }
            else
            {
                var sentenceEnd = first.IndexOfAny(new[] { '.', '!', '?' });
                if (sentenceEnd is >= 18 and <= 139 && sentenceEnd < first.Length - 1)
                {
                    summaryLine = first[..(sentenceEnd + 1)].Trim();
                }
            }
        }

        if (aboutParagraphs.Count == 0 && takeaways.Count == 0 && summaryLine is null)
        {
            aboutParagraphs.Add("No additional description has been provided for this workshop yet.");
        }

        // Generate a full tentative timeline fitted to the workshop's actual start/end times
        if (agenda.Count == 0)
        {
            agenda.AddRange(BuildDefaultTentative(startTime, endTime, isOnline, category));
        }

        return new ParsedDescriptionContent(summaryLine, aboutParagraphs, takeaways, agenda, prerequisites);
    }

    private static List<EventAgendaItemViewModel> BuildDefaultTentative(
        TimeSpan startTime,
        TimeSpan endTime,
        bool isOnline,
        string category)
    {
        var items = new List<EventAgendaItemViewModel>();
        var totalMinutes = (int)Math.Round((endTime - startTime).TotalMinutes);

        if (totalMinutes <= 20)
        {
            items.Add(new EventAgendaItemViewModel
            {
                TimeLabel = $"{HomeShowcaseService.FormatTime(startTime)} – {HomeShowcaseService.FormatTime(endTime)}",
                Activity = "Main workshop session"
            });
            return items;
        }

        var checkInLabel = isOnline
            ? "Online lobby opens & technical check"
            : "Registration & participant check-in";
        var breakLabel = isOnline ? "Short break" : "Refreshment break";

        var (session1Label, session2Label, session3Label) = category switch
        {
            "Research" => (
                "Research framework & methodology",
                "Guided writing & review clinic",
                "Manuscript refinement & peer feedback"),
            "Technology & Data" => (
                "Core concepts & environment setup",
                "Guided lab & hands-on exercises",
                "Mini-project build & troubleshooting"),
            "Design & Innovation" => (
                "Design principles & case studies",
                "Ideation & hands-on prototyping",
                "Prototype sprint & critique"),
            "Grants & Funding" => (
                "Funding landscape & proposal criteria",
                "Proposal structuring & budget clinic",
                "Pitch review & submission checklist"),
            _ => (
                "Core concepts & walkthrough",
                "Hands-on practice session",
                "Applied workshop activity")
        };

        // Full-day workshop (6+ hours)
        if (totalMinutes >= 360)
        {
            const int checkIn = 30;
            const int opening = 15;
            const int lunch = 60;
            const int closing = 30;

            var cursor = startTime;
            cursor = AddSlot(items, cursor, checkIn, checkInLabel);
            cursor = AddSlot(items, cursor, opening, "Opening remarks & workshop overview");

            var bodyTotal = totalMinutes - checkIn - opening - lunch - closing;
            var morningBody = Math.Clamp(RoundToNearest15(bodyTotal * 0.48), 60, bodyTotal - 60);

            if (morningBody >= 120)
            {
                const int morningBreak = 15;
                var m1 = RoundToNearest15((morningBody - morningBreak) * 0.45);
                var m2 = morningBody - morningBreak - m1;
                cursor = AddSlot(items, cursor, m1, session1Label);
                cursor = AddSlot(items, cursor, morningBreak, breakLabel);
                cursor = AddSlot(items, cursor, m2, session2Label);
            }
            else
            {
                cursor = AddSlot(items, cursor, morningBody, session1Label);
            }

            cursor = AddSlot(items, cursor, lunch, isOnline ? "Lunch & screen break" : "Lunch break & networking");

            var afternoonBody = bodyTotal - morningBody;
            if (afternoonBody >= 150)
            {
                const int afternoonBreak = 15;
                var a1 = RoundToNearest15((afternoonBody - afternoonBreak) * 0.62);
                var a2 = afternoonBody - afternoonBreak - a1;
                cursor = AddSlot(items, cursor, a1, session3Label);
                cursor = AddSlot(items, cursor, afternoonBreak, breakLabel);
                cursor = AddSlot(items, cursor, a2, "Group review & practical feedback");
            }
            else
            {
                cursor = AddSlot(items, cursor, afternoonBody, session3Label);
            }

            AddSlot(items, cursor, (int)Math.Round((endTime - cursor).TotalMinutes), "Q&A, feedback & closing");
            return items;
        }

        // Standard / half-day workshop (2.5 to < 6 hours)
        if (totalMinutes >= 150)
        {
            const int checkIn = 15;
            const int opening = 15;
            const int shortBreak = 15;
            var closing = totalMinutes >= 210 ? 30 : 15;
            var body = totalMinutes - checkIn - opening - shortBreak - closing;

            var s1 = body % 15 == 0
                ? RoundToNearest15(body * 0.46)
                : RoundToNearest5(body * 0.46);
            s1 = Math.Clamp(s1, 30, body - 30);

            var cursor = startTime;
            cursor = AddSlot(items, cursor, checkIn, checkInLabel);
            cursor = AddSlot(items, cursor, opening, "Opening remarks & workshop overview");
            cursor = AddSlot(items, cursor, s1, session1Label);
            cursor = AddSlot(items, cursor, shortBreak, breakLabel);
            cursor = AddSlot(items, cursor, body - s1, session2Label);
            AddSlot(items, cursor, (int)Math.Round((endTime - cursor).TotalMinutes), "Q&A, feedback & closing");
            return items;
        }

        // Short workshop (1.5 to < 2.5 hours)
        if (totalMinutes >= 90)
        {
            var checkIn = totalMinutes >= 120 ? 15 : 10;
            const int closing = 15;
            var body = totalMinutes - checkIn - closing;

            var s1 = body % 15 == 0
                ? RoundToNearest15(body * 0.5)
                : RoundToNearest5(body * 0.5);
            s1 = Math.Clamp(s1, 25, body - 25);

            var cursor = startTime;
            cursor = AddSlot(items, cursor, checkIn, isOnline ? "Lobby opens & quick introduction" : "Check-in & introduction");
            cursor = AddSlot(items, cursor, s1, session1Label);
            cursor = AddSlot(items, cursor, body - s1, session2Label);
            AddSlot(items, cursor, (int)Math.Round((endTime - cursor).TotalMinutes), "Q&A & closing");
            return items;
        }

        // Compact session (21 min to < 1.5 hours)
        var intro = RoundToNearest5(totalMinutes * 0.2);
        var wrapUp = RoundToNearest5(totalMinutes * 0.2);
        var main = totalMinutes - intro - wrapUp;

        var start = startTime;
        start = AddSlot(items, start, intro, "Welcome & session overview");
        start = AddSlot(items, start, main, session1Label);
        AddSlot(items, start, (int)Math.Round((endTime - start).TotalMinutes), "Q&A & closing");
        return items;
    }

    private static TimeSpan AddSlot(
        List<EventAgendaItemViewModel> items,
        TimeSpan start,
        int durationMinutes,
        string activity)
    {
        var end = start.Add(TimeSpan.FromMinutes(Math.Max(0, durationMinutes)));
        items.Add(new EventAgendaItemViewModel
        {
            TimeLabel = $"{HomeShowcaseService.FormatTime(start)} – {HomeShowcaseService.FormatTime(end)}",
            Activity = activity
        });
        return end;
    }

    private static int RoundToNearest5(double value) =>
        Math.Max(5, (int)Math.Round(value / 5.0, MidpointRounding.AwayFromZero) * 5);

    private static int RoundToNearest15(double value) =>
        Math.Max(15, (int)Math.Round(value / 15.0, MidpointRounding.AwayFromZero) * 15);

    private async Task<IReadOnlyList<ExploreEventCardViewModel>> GetRelatedEventsAsync(
        int currentEventId,
        string currentCategory,
        DateTime todayUtc,
        DateTime nowUtc,
        CancellationToken ct)
    {
        var candidates = await _db.Events
            .AsNoTracking()
            .Where(e =>
                e.EventId != currentEventId &&
                (e.Status == EventStatuses.Published || e.Status == EventStatuses.RegistrationClosed) &&
                e.EventDate >= todayUtc)
            .OrderBy(e => e.EventDate)
            .ThenBy(e => e.StartTime)
            .Take(12)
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
                InstructorName = e.Trainer != null ? e.Trainer.FullName : "To be announced"
            })
            .ToListAsync(ct);

        if (candidates.Count == 0)
            return Array.Empty<ExploreEventCardViewModel>();

        var selected = candidates
            .Select(c => new { Row = c, Category = HomeShowcaseService.InferCategory(c.Title, c.Description) })
            .OrderBy(x => string.Equals(x.Category, currentCategory, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(x => x.Row.EventDate)
            .ThenBy(x => x.Row.StartTime)
            .Take(3)
            .ToList();

        var statsMap = await GetBookingStatsAsync(selected.Select(x => x.Row.EventId).ToList(), ct);

        var cards = new List<ExploreEventCardViewModel>(selected.Count);
        for (int i = 0; i < selected.Count; i++)
        {
            var ev = selected[i].Row;
            var isOnline = HomeShowcaseService.IsOnlineVenue(ev.VenueOrMeetingUrl);
            var stats = statsMap.TryGetValue(ev.EventId, out var s) ? s : (Occupied: 0, Waitlisted: 0);
            var remaining = Math.Max(0, ev.Capacity - stats.Occupied);
            var isClosed = ev.Status == EventStatuses.RegistrationClosed || ev.RegistrationDeadline < nowUtc;
            var isFull = remaining == 0;

            var (label, tone, summary) = ResolveAvailabilityText(
                false, isClosed, isFull, stats.Occupied, ev.Capacity, stats.Waitlisted);

            cards.Add(new ExploreEventCardViewModel
            {
                EventId = ev.EventId,
                Title = ev.Title,
                Category = selected[i].Category,
                TrainerName = ev.InstructorName,
                TrainerInitials = ev.InstructorName == "To be announced" ? "—" : BuildInitials(ev.InstructorName),
                EventDateLabel = ev.EventDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                VenueLabel = isOnline ? "Online" : HomeShowcaseService.ShortenVenue(ev.VenueOrMeetingUrl),
                IsOnline = isOnline,
                FeeAmount = ev.FeeAmount,
                Capacity = ev.Capacity,
                OccupiedSeats = stats.Occupied,
                WaitlistedCount = stats.Waitlisted,
                IsClosed = isClosed,
                IsCompleted = false,
                CapacitySummaryLabel = summary,
                AvailabilityLabel = label,
                AvailabilityTone = tone,
                ImageUrl = HomeShowcaseService.ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, ev.EventId),
                ImageAlt = $"{ev.Title} workshop banner"
            });
        }

        return cards;
    }

    private async Task<Dictionary<int, (int Occupied, int Waitlisted)>> GetBookingStatsAsync(
        IReadOnlyCollection<int> eventIds,
        CancellationToken ct)
    {
        if (eventIds.Count == 0)
            return new Dictionary<int, (int Occupied, int Waitlisted)>();

        return (await _db.Bookings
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