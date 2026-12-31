using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Services;

public interface IHomeShowcaseService
{
    Task<HomeIndexViewModel> GetHomepageDataAsync(CancellationToken ct = default);
    void InvalidateCache();
}

/// <summary>
/// Read-optimized showcase service for the NexScholar Homepage.
/// Uses AsNoTracking() SQL projections (zero N+1 queries), short-lived IMemoryCache,
/// strict PII masking for participant reviews, and whitelisted local workshop imagery.
/// </summary>
public sealed class HomeShowcaseService : IHomeShowcaseService
{
    public const string CacheKey = "NexScholar.HomeShowcase.v1";
    private static readonly TimeSpan CacheTtl = TimeSpan.FromSeconds(60);

    private static readonly Regex CategoryMarkerRegex = new(
        @"^\[Category:\s*(?<cat>[^\]]+)\]\s*",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly string[] AllowedWorkshopImages =
    {
        "/images/workshops/research.webp",
        "/images/workshops/design.webp",
        "/images/workshops/python.webp"
    };

    private readonly NexScholarDbContext _db;
    private readonly IMemoryCache _cache;

    public HomeShowcaseService(NexScholarDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public void InvalidateCache() => _cache.Remove(CacheKey);

    public async Task<HomeIndexViewModel> GetHomepageDataAsync(CancellationToken ct = default)
    {
        if (_cache.TryGetValue(CacheKey, out HomeIndexViewModel? cached) && cached is not null)
            return cached;

        var nowUtc = DateTime.UtcNow;
        var todayUtc = nowUtc.Date;

        // 1. Past Workshops for the top slideshow (Completed or past-dated, never Draft/Cancelled)
        var pastEventRows = await _db.Events
            .AsNoTracking()
            .Where(e =>
                e.Status != EventStatuses.Draft &&
                e.Status != EventStatuses.Cancelled &&
                (e.Status == EventStatuses.Completed || e.EventDate < todayUtc))
            .OrderByDescending(e => e.EventDate)
            .ThenByDescending(e => e.EventId)
            .Select(e => new
            {
                e.EventId,
                e.Title,
                e.Description,
                e.EventDate,
                e.VenueOrMeetingUrl,
                e.Capacity,
                e.ImageUrl,
                TrainerName = e.Trainer != null ? e.Trainer.FullName : "NexScholar Faculty"
            })
            .Take(5)
            .ToListAsync(ct);

        var pastIds = pastEventRows.Select(x => x.EventId).ToList();

        var pastAttendeeCounts = pastIds.Count == 0
            ? new Dictionary<int, int>()
            : await _db.Bookings
                .AsNoTracking()
                .Where(b => pastIds.Contains(b.EventId) && BookingStatuses.ConfirmedEquivalent.Contains(b.Status))
                .GroupBy(b => b.EventId)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EventId, x => x.Count, ct);

        var pastRatingMap = pastIds.Count == 0
            ? new Dictionary<int, double>()
            : await _db.Feedbacks
                .AsNoTracking()
                .Where(f => pastIds.Contains(f.EventId))
                .GroupBy(f => f.EventId)
                .Select(g => new { EventId = g.Key, Avg = g.Average(x => (double)x.Rating) })
                .ToDictionaryAsync(x => x.EventId, x => x.Avg, ct);

        var pastSlides = pastEventRows.Select((ev, index) =>
        {
            var isOnline = IsOnlineVenue(ev.VenueOrMeetingUrl);
            var category = InferCategory(ev.Title, ev.Description);
            var imgUrl = ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, index);
            var cohortSize = pastAttendeeCounts.TryGetValue(ev.EventId, out var c) && c >= 10
                ? c
                : ev.Capacity;
            double? avgRating = pastRatingMap.TryGetValue(ev.EventId, out var r)
                ? Math.Round(r, 1)
                : null;

            return new PastWorkshopSlideViewModel
            {
                EventId = ev.EventId,
                Title = ev.Title,
                Category = category,
                Summary = TruncateClean(StripCategoryMarker(ev.Description), 155),
                TrainerName = ev.TrainerName,
                EventDateLabel = ev.EventDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                VenueLabel = isOnline ? "Online Workshop" : ShortenVenue(ev.VenueOrMeetingUrl),
                IsOnline = isOnline,
                AttendeeCount = cohortSize,
                AverageRating = avgRating,
                ImageUrl = imgUrl,
                ImageAlt = $"{ev.Title} past workshop highlight"
            };
        }).ToList();

        // 2. Recommended Upcoming Events (Published/RegistrationClosed upcoming, never Draft/Cancelled)
        var upcomingRows = await _db.Events
            .AsNoTracking()
            .Where(e =>
                (e.Status == EventStatuses.Published || e.Status == EventStatuses.RegistrationClosed) &&
                e.EventDate >= todayUtc)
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
            .Take(12)
            .ToListAsync(ct);

        var upcomingIds = upcomingRows.Select(x => x.EventId).ToList();

        var occupiedMap = upcomingIds.Count == 0
            ? new Dictionary<int, int>()
            : await _db.Bookings
                .AsNoTracking()
                .Where(b => upcomingIds.Contains(b.EventId) && BookingStatuses.OccupyingSeat.Contains(b.Status))
                .GroupBy(b => b.EventId)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EventId, x => x.Count, ct);

        var recommendedEvents = upcomingRows
            .Select((ev, index) =>
            {
                var occupied = occupiedMap.GetValueOrDefault(ev.EventId, 0);
                var isClosed = ev.Status == EventStatuses.RegistrationClosed || ev.RegistrationDeadline < nowUtc;
                var isFull = occupied >= ev.Capacity;
                var isOnline = IsOnlineVenue(ev.VenueOrMeetingUrl);
                var category = InferCategory(ev.Title, ev.Description);

                var (availabilityLabel, availabilityTone) = isClosed
                    ? ("Registration Closed", "closed")
                    : isFull
                        ? ("Full – Join Queue", "queue")
                        : ("Places Available", "available");

                return new
                {
                    Priority = isClosed ? 2 : (isFull ? 1 : 0),
                    EventDate = ev.EventDate,
                    Card = new RecommendedEventCardViewModel
                    {
                        EventId = ev.EventId,
                        Title = ev.Title,
                        Category = category,
                        TrainerName = ev.TrainerName,
                        EventDateLabel = ev.EventDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                        TimeLabel = FormatTime(ev.StartTime),
                        VenueLabel = isOnline ? "Online" : ShortenVenue(ev.VenueOrMeetingUrl),
                        IsOnline = isOnline,
                        FeeAmount = ev.FeeAmount,
                        Capacity = ev.Capacity,
                        OccupiedSeats = occupied,
                        DeadlineLabel = ev.RegistrationDeadline.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                        AvailabilityLabel = availabilityLabel,
                        AvailabilityTone = availabilityTone,
                        ImageUrl = ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, index),
                        ImageAlt = $"{ev.Title} workshop banner"
                    }
                };
            })
            .OrderBy(x => x.Priority)
            .ThenBy(x => x.EventDate)
            .Take(6)
            .Select(x => x.Card)
            .ToList();

        // 3. Verified Participant Reviews (Strictly projected — ZERO email/phone/bookingRef exposed)
        var reviewStats = await _db.Feedbacks
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Average = g.Average(x => (double)x.Rating)
            })
            .FirstOrDefaultAsync(ct);

        var reviewRows = await _db.Feedbacks
            .AsNoTracking()
            .Where(f => f.Comments != null && f.Comments != string.Empty)
            .OrderByDescending(f => f.Rating)
            .ThenByDescending(f => f.SubmittedAt)
            .Select(f => new
            {
                f.FeedbackId,
                f.Rating,
                f.Comments,
                f.SubmittedAt,
                WorkshopTitle = f.Event != null ? f.Event.Title : "NexScholar Workshop",
                WorkshopDescription = f.Event != null ? f.Event.Description : string.Empty,
                ParticipantFullName = f.Booking != null && f.Booking.Participant != null
                    ? f.Booking.Participant.FullName
                    : "Verified Participant"
            })
            .Take(6)
            .ToListAsync(ct);

        var reviews = reviewRows.Select(r => new ParticipantReviewViewModel
        {
            ReviewId = r.FeedbackId,
            ReviewerDisplayName = FormatPrivacyDisplayName(r.ParticipantFullName),
            ReviewerInitials = ExtractInitials(r.ParticipantFullName),
            ReviewerTrack = "Verified Participant",
            WorkshopTitle = r.WorkshopTitle,
            WorkshopCategory = InferCategory(r.WorkshopTitle, r.WorkshopDescription),
            Rating = Math.Clamp((int)r.Rating, 1, 5),
            Comment = TruncateClean(r.Comments ?? string.Empty, 240),
            SubmittedDateLabel = r.SubmittedAt.ToString("MMM yyyy", CultureInfo.InvariantCulture)
        }).ToList();

        var totalPastCount = await _db.Events
            .AsNoTracking()
            .CountAsync(e =>
                e.Status != EventStatuses.Draft &&
                e.Status != EventStatuses.Cancelled &&
                (e.Status == EventStatuses.Completed || e.EventDate < todayUtc), ct);

        var vm = new HomeIndexViewModel
        {
            PastWorkshops = pastSlides,
            RecommendedEvents = recommendedEvents,
            ParticipantReviews = reviews,
            OverallAverageRating = reviewStats is not null ? Math.Round(reviewStats.Average, 1) : 0.0,
            TotalVerifiedReviews = reviewStats?.Total ?? 0,
            TotalPastWorkshopsCount = totalPastCount,
            TotalUpcomingEventsCount = upcomingRows.Count
        };

        _cache.Set(CacheKey, vm, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = CacheTtl
        });

        return vm;
    }

    public static string FormatPrivacyDisplayName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "Verified Participant";

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1)
            return parts[0];

        if (parts.Length == 2)
            return $"{parts[0]} {char.ToUpperInvariant(parts[1][0])}.";

        return $"{parts[0]} {parts[1]} {char.ToUpperInvariant(parts[^1][0])}.";
    }

    public static string ExtractInitials(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "NS";

        var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 1)
            return parts[0][..Math.Min(2, parts[0].Length)].ToUpperInvariant();

        return $"{char.ToUpperInvariant(parts[0][0])}{char.ToUpperInvariant(parts[^1][0])}";
    }

    public static string ResolveSafeImagePath(string? customImageUrl, string title, string description, int fallbackIndex)
    {
        if (!string.IsNullOrWhiteSpace(customImageUrl))
        {
            var trimmed = customImageUrl.Trim();
            if (AllowedWorkshopImages.Contains(trimmed, StringComparer.Ordinal))
                return trimmed;

            if (trimmed.StartsWith("/uploads/events/", StringComparison.Ordinal) &&
                !trimmed.Contains("..", StringComparison.Ordinal) &&
                !trimmed.Contains('\\', StringComparison.Ordinal))
            {
                return trimmed;
            }
        }

        return ResolveSafeImagePath(title, description, fallbackIndex);
    }

    public static string ResolveSafeImagePath(string title, string description, int fallbackIndex)
    {
        var combined = $"{title} {description}".ToLowerInvariant();
        string candidate;
        if (combined.Contains("python") || combined.Contains("machine learning") || combined.Contains("data") || combined.Contains("statistical") || combined.Contains("code"))
            candidate = "/images/workshops/python.webp";
        else if (combined.Contains("design") || combined.Contains("innovation") || combined.Contains("grant") || combined.Contains("prototype") || combined.Contains("proposal"))
            candidate = "/images/workshops/design.webp";
        else if (combined.Contains("research") || combined.Contains("scopus") || combined.Contains("literature") || combined.Contains("writing") || combined.Contains("academic"))
            candidate = "/images/workshops/research.webp";
        else
            candidate = AllowedWorkshopImages[Math.Abs(fallbackIndex) % AllowedWorkshopImages.Length];

        return AllowedWorkshopImages.Contains(candidate, StringComparer.Ordinal)
            ? candidate
            : AllowedWorkshopImages[0];
    }

    public static string StripCategoryMarker(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
            return string.Empty;

        return CategoryMarkerRegex.Replace(description.TrimStart(), string.Empty).TrimStart();
    }

    public static string InferCategory(string title, string description)
    {
        if (!string.IsNullOrWhiteSpace(description))
        {
            var match = CategoryMarkerRegex.Match(description.TrimStart());
            if (match.Success)
            {
                var explicitCat = match.Groups["cat"].Value.Trim();
                if (explicitCat.Equals("Technology & Data", StringComparison.OrdinalIgnoreCase))
                    return "Technology & Data";
                if (explicitCat.Equals("Design & Innovation", StringComparison.OrdinalIgnoreCase))
                    return "Design & Innovation";
                if (explicitCat.Equals("Grants & Funding", StringComparison.OrdinalIgnoreCase))
                    return "Grants & Funding";
                if (explicitCat.Equals("Research", StringComparison.OrdinalIgnoreCase))
                    return "Research";
            }
        }

        var text = $"{title} {description}".ToLowerInvariant();
        if (text.Contains("python") || text.Contains("machine learning") || text.Contains("statistical") || text.Contains("data"))
            return "Technology & Data";
        if (text.Contains("design") || text.Contains("innovation") || text.Contains("prototype"))
            return "Design & Innovation";
        if (text.Contains("grant") || text.Contains("proposal") || text.Contains("industry"))
            return "Grants & Funding";
        return "Research";
    }

    public static bool IsOnlineVenue(string? venue)
    {
        if (string.IsNullOrWhiteSpace(venue)) return false;
        var lower = venue.Trim().ToLowerInvariant();
        return lower.StartsWith("http://") ||
               lower.StartsWith("https://") ||
               lower == "online" ||
               lower.StartsWith("online ") ||
               lower.StartsWith("online·") ||
               lower.StartsWith("online ·") ||
               lower.Contains("webex") ||
               lower.Contains("zoom") ||
               lower.Contains("google meet") ||
               lower.Contains("microsoft teams");
    }

    public static string ShortenVenue(string venue)
    {
        if (string.IsNullOrWhiteSpace(venue)) return "NexScholar Campus";
        var cleaned = venue.Split('(')[0].Trim();
        return TruncateClean(cleaned, 48);
    }

    public static string FormatTime(TimeSpan time)
        => DateTime.Today.Add(time).ToString("h:mm tt", CultureInfo.InvariantCulture);

    public static string TruncateClean(string value, int maxLen)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var trimmed = value.Trim();
        if (trimmed.Length <= maxLen) return trimmed;
        var cut = trimmed[..maxLen];
        var lastSpace = cut.LastIndexOf(' ');
        if (lastSpace > maxLen / 2) cut = cut[..lastSpace];
        return cut.TrimEnd(',', '.', ';', ':') + "…";
    }
}
