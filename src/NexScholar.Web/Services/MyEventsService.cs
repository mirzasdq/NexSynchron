using System.Globalization;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Services;

public interface IMyEventsService
{
    Task<MyEventsOverviewViewModel> GetOverviewAsync(int organiserId, string? statusMessage, CancellationToken ct = default);
    Task<MyEventsListViewModel> GetEventsListAsync(int organiserId, string? search, string? statusFilter, string? statusMessage, CancellationToken ct = default);
    Task<IReadOnlyList<SelectListItem>> GetTrainerSelectListAsync(int? selectedTrainerId, CancellationToken ct = default);
    Task<EventFormInputModel?> GetEventForEditAsync(int organiserId, int eventId, CancellationToken ct = default);
    Task<int> CreateEventAsync(int organiserId, EventFormInputModel input, string? savedImageUrl, CancellationToken ct = default);
    Task<bool> UpdateEventAsync(int organiserId, EventFormInputModel input, string? savedImageUrl, CancellationToken ct = default);
    Task<ManageEventViewModel?> GetManageEventAsync(int organiserId, int eventId, string? statusMessage, CancellationToken ct = default);
    Task<bool> UpdateEventStatusAsync(int organiserId, int eventId, string newStatus, CancellationToken ct = default);
    Task<AttendancePageViewModel> GetAttendancePageAsync(int organiserId, int? eventId, string? search, CancellationToken ct = default);
    Task<AttendanceScanResponse> RecordAttendanceAsync(int organiserId, string checkInCode, int? eventIdFilter, CancellationToken ct = default);
    Task<ReportsPageViewModel> GetReportsAsync(int organiserId, int? eventId, string? statusFilter, string? search = null, CancellationToken ct = default);
}

public sealed class MyEventsService : IMyEventsService
{
    private readonly NexScholarDbContext _db;
    private readonly IHomeShowcaseService _homeShowcaseService;

    public MyEventsService(NexScholarDbContext db, IHomeShowcaseService homeShowcaseService)
    {
        _db = db;
        _homeShowcaseService = homeShowcaseService;
    }

    public async Task<MyEventsOverviewViewModel> GetOverviewAsync(int organiserId, string? statusMessage, CancellationToken ct = default)
    {
        var summary = await BuildSummaryMetricsAsync(organiserId, null, ct);
        var allEvents = await QueryOrganiserEventsAsync(organiserId, null, "All", ct);
        const int overviewLimit = 6;

        return new MyEventsOverviewViewModel
        {
            Summary = summary,
            Events = allEvents.Take(overviewLimit).ToList(),
            TotalEventsCount = allEvents.Count,
            HasMoreEvents = allEvents.Count > overviewLimit,
            StatusMessage = statusMessage
        };
    }

    public async Task<MyEventsListViewModel> GetEventsListAsync(int organiserId, string? search, string? statusFilter, string? statusMessage, CancellationToken ct = default)
    {
        var normalizedFilter = string.IsNullOrWhiteSpace(statusFilter) ? "All" : statusFilter.Trim();
        var events = await QueryOrganiserEventsAsync(organiserId, search, normalizedFilter, ct);

        return new MyEventsListViewModel
        {
            SearchQuery = search,
            StatusFilter = normalizedFilter,
            Events = events,
            StatusMessage = statusMessage
        };
    }

    public async Task<IReadOnlyList<SelectListItem>> GetTrainerSelectListAsync(int? selectedTrainerId, CancellationToken ct = default)
    {
        var trainers = await _db.Users
            .AsNoTracking()
            .Where(u => u.IsActive && u.Role == UserRoles.Participant && u.IsTrainer)
            .OrderBy(u => u.FullName)
            .Select(u => new SelectListItem
            {
                Value = u.UserId.ToString(),
                Text = u.FullName,
                Selected = selectedTrainerId.HasValue && u.UserId == selectedTrainerId.Value
            })
            .ToListAsync(ct);

        return trainers;
    }

    public async Task<EventFormInputModel?> GetEventForEditAsync(int organiserId, int eventId, CancellationToken ct = default)
    {
        var ev = await _db.Events
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.EventId == eventId && e.OrganiserId == organiserId, ct);

        if (ev is null)
            return null;

        var trainerOptions = await GetTrainerSelectListAsync(ev.TrainerId, ct);

        return new EventFormInputModel
        {
            EventId = ev.EventId,
            Title = ev.Title,
            Description = ev.Description,
            ExistingImageUrl = ev.ImageUrl,
            EventDate = ev.EventDate,
            StartTime = ev.StartTime,
            EndTime = ev.EndTime,
            VenueOrMeetingUrl = ev.VenueOrMeetingUrl,
            RegistrationDeadline = ev.RegistrationDeadline,
            TrainerId = ev.TrainerId,
            Capacity = ev.Capacity,
            FeeAmount = ev.FeeAmount,
            Status = ev.Status,
            TrainerOptions = trainerOptions
        };
    }

    public async Task<int> CreateEventAsync(int organiserId, EventFormInputModel input, string? savedImageUrl, CancellationToken ct = default)
    {
        int? validTrainerId = await ValidateTrainerIdAsync(input.TrainerId, ct);

        var status = input.Status is EventStatuses.Draft or EventStatuses.Published
            ? input.Status
            : EventStatuses.Published;

        var ev = new Event
        {
            OrganiserId = organiserId,
            TrainerId = validTrainerId,
            Title = input.Title.Trim(),
            Description = input.Description.Trim(),
            EventDate = input.EventDate.Date,
            StartTime = input.StartTime,
            EndTime = input.EndTime,
            VenueOrMeetingUrl = input.VenueOrMeetingUrl.Trim(),
            FeeAmount = input.FeeAmount,
            Capacity = input.Capacity,
            RegistrationDeadline = input.RegistrationDeadline,
            Status = status,
            ImageUrl = savedImageUrl
        };

        _db.Events.Add(ev);
        await _db.SaveChangesAsync(ct);
        _homeShowcaseService.InvalidateCache();
        return ev.EventId;
    }

    public async Task<bool> UpdateEventAsync(int organiserId, EventFormInputModel input, string? savedImageUrl, CancellationToken ct = default)
    {
        if (!input.EventId.HasValue)
            return false;

        var ev = await _db.Events
            .FirstOrDefaultAsync(e => e.EventId == input.EventId.Value && e.OrganiserId == organiserId, ct);

        if (ev is null)
            return false;

        ev.Title = input.Title.Trim();
        ev.Description = input.Description.Trim();
        ev.EventDate = input.EventDate.Date;
        ev.StartTime = input.StartTime;
        ev.EndTime = input.EndTime;
        ev.VenueOrMeetingUrl = input.VenueOrMeetingUrl.Trim();
        ev.RegistrationDeadline = input.RegistrationDeadline;
        ev.Capacity = input.Capacity;
        ev.FeeAmount = input.FeeAmount;
        ev.TrainerId = await ValidateTrainerIdAsync(input.TrainerId, ct);

        if (!string.IsNullOrWhiteSpace(savedImageUrl))
        {
            ev.ImageUrl = savedImageUrl;
        }

        if (input.Status is EventStatuses.Draft or EventStatuses.Published or EventStatuses.RegistrationClosed or EventStatuses.Completed or EventStatuses.Cancelled)
        {
            ev.Status = input.Status;
        }

        await _db.SaveChangesAsync(ct);
        _homeShowcaseService.InvalidateCache();
        return true;
    }

    public async Task<ManageEventViewModel?> GetManageEventAsync(int organiserId, int eventId, string? statusMessage, CancellationToken ct = default)
    {
        var events = await QueryOrganiserEventsAsync(organiserId, null, "All", ct, eventId);
        var eventRow = events.FirstOrDefault();
        if (eventRow is null)
            return null;

        var bookings = await _db.Bookings
            .AsNoTracking()
            .Where(b => b.EventId == eventId)
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new
            {
                b.BookingId,
                b.BookingReference,
                ParticipantName = b.Participant != null ? b.Participant.FullName : "Participant",
                ParticipantEmail = b.Participant != null ? b.Participant.Email : string.Empty,
                b.Status,
                b.CreatedAt,
                b.CheckedInAt,
                PaymentAmount = b.Payment != null ? (decimal?)b.Payment.Amount : null,
                PaymentStatus = b.Payment != null ? b.Payment.Status : null
            })
            .ToListAsync(ct);

        var rows = bookings.Select(b => new ManageEventBookingRowViewModel
        {
            BookingId = b.BookingId,
            BookingReference = b.BookingReference,
            ParticipantName = b.ParticipantName,
            ParticipantEmail = b.ParticipantEmail,
            Status = b.Status,
            PaymentSummary = b.PaymentAmount.HasValue
                ? $"RM {b.PaymentAmount.Value:N2} ({b.PaymentStatus})"
                : (eventRow.IsFree ? "Free" : "Unpaid"),
            CreatedAtLabel = b.CreatedAt.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture),
            CheckedInAtLabel = b.CheckedInAt?.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture),
            CanCheckIn = b.Status == BookingStatuses.Confirmed
        }).ToList();

        return new ManageEventViewModel
        {
            Event = eventRow,
            Bookings = rows,
            StatusMessage = statusMessage
        };
    }

    public async Task<bool> UpdateEventStatusAsync(int organiserId, int eventId, string newStatus, CancellationToken ct = default)
    {
        if (newStatus is not (EventStatuses.Published or EventStatuses.Draft or EventStatuses.RegistrationClosed or EventStatuses.Completed or EventStatuses.Cancelled))
            return false;

        var ev = await _db.Events.FirstOrDefaultAsync(e => e.EventId == eventId && e.OrganiserId == organiserId, ct);
        if (ev is null)
            return false;

        ev.Status = newStatus;
        await _db.SaveChangesAsync(ct);
        _homeShowcaseService.InvalidateCache();
        return true;
    }

    public async Task<AttendancePageViewModel> GetAttendancePageAsync(int organiserId, int? eventId, string? search, CancellationToken ct = default)
    {
        var eventsQuery = _db.Events
            .AsNoTracking()
            .Where(e => e.OrganiserId == organiserId);

        if ((eventId is null or <= 0) && !string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            eventsQuery = eventsQuery.Where(e => e.Title.Contains(term) || e.VenueOrMeetingUrl.Contains(term));
        }

        var organiserEvents = await eventsQuery
            .OrderByDescending(e => e.EventDate)
            .ThenByDescending(e => e.EventId)
            .Select(e => new
            {
                e.EventId,
                e.Title,
                e.Description,
                e.ImageUrl,
                e.EventDate,
                e.StartTime,
                e.VenueOrMeetingUrl,
                e.Capacity,
                e.Status,
                e.RegistrationDeadline
            })
            .ToListAsync(ct);

        var eventIds = organiserEvents.Select(e => e.EventId).ToList();

        Dictionary<int, (int CheckedIn, int Expected)> bookingStats = eventIds.Count == 0
            ? new Dictionary<int, (int CheckedIn, int Expected)>()
            : (await _db.Bookings
                .AsNoTracking()
                .Where(b => eventIds.Contains(b.EventId) && BookingStatuses.ConfirmedEquivalent.Contains(b.Status))
                .GroupBy(b => b.EventId)
                .Select(g => new
                {
                    EventId = g.Key,
                    CheckedIn = g.Count(b => b.Status == BookingStatuses.Attended || b.Status == BookingStatuses.Certified),
                    Expected = g.Count()
                })
                .ToListAsync(ct))
                .ToDictionary(x => x.EventId, x => (CheckedIn: x.CheckedIn, Expected: x.Expected));

        var nowUtc = DateTime.UtcNow;
        var eventBlocks = organiserEvents.Select((ev, index) =>
        {
            var stats = bookingStats.TryGetValue(ev.EventId, out var s) ? s : (CheckedIn: 0, Expected: 0);
            var lowerVenue = (ev.VenueOrMeetingUrl ?? string.Empty).Trim().ToLowerInvariant();
            var isOnline = lowerVenue.StartsWith("http://") || lowerVenue.StartsWith("https://") ||
                           lowerVenue == "online" || lowerVenue.Contains("zoom") ||
                           lowerVenue.Contains("webex") || lowerVenue.Contains("microsoft teams");

            var (statusLabel, statusTone) = ev.Status switch
            {
                EventStatuses.Draft => ("Draft", "closed"),
                EventStatuses.Cancelled => ("Cancelled", "closed"),
                EventStatuses.Completed => ("Completed", "closed"),
                EventStatuses.RegistrationClosed => ("Registration Closed", "closed"),
                _ when ev.RegistrationDeadline < nowUtc => ("Registration Closed", "closed"),
                _ => ("Active Event", "available")
            };

            return new AttendanceEventBlockViewModel
            {
                EventId = ev.EventId,
                Title = ev.Title,
                ImageUrl = HomeShowcaseService.ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, index),
                EventDateLabel = ev.EventDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                TimeLabel = DateTime.Today.Add(ev.StartTime).ToString("h:mm tt", CultureInfo.InvariantCulture),
                VenueLabel = isOnline ? "Online" : (ev.VenueOrMeetingUrl ?? string.Empty),
                IsOnline = isOnline,
                CheckedInCount = stats.CheckedIn,
                ExpectedCount = stats.Expected,
                Capacity = ev.Capacity,
                StatusLabel = statusLabel,
                StatusTone = statusTone
            };
        }).ToList();

        AttendanceEventBlockViewModel? selectedEvent = null;
        var checkedInList = new List<AttendanceAttendeeItemViewModel>();
        var pendingList = new List<AttendanceAttendeeItemViewModel>();

        if (eventId is > 0)
        {
            selectedEvent = eventBlocks.FirstOrDefault(e => e.EventId == eventId.Value);
            if (selectedEvent is not null)
            {
                var attendeeQuery = _db.Bookings
                    .AsNoTracking()
                    .Where(b => b.EventId == selectedEvent.EventId && BookingStatuses.ConfirmedEquivalent.Contains(b.Status));

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var term = search.Trim();
                    attendeeQuery = attendeeQuery.Where(b =>
                        b.BookingReference.Contains(term) ||
                        (b.Participant != null && b.Participant.FullName.Contains(term)));
                }

                var attendees = await attendeeQuery
                    .Select(b => new
                    {
                        b.BookingId,
                        b.BookingReference,
                        ParticipantName = b.Participant != null ? b.Participant.FullName : "Participant",
                        b.Status,
                        b.CheckedInAt,
                        b.UpdatedAt
                    })
                    .ToListAsync(ct);

                checkedInList = attendees
                    .Where(a => a.Status == BookingStatuses.Attended || a.Status == BookingStatuses.Certified || a.CheckedInAt != null)
                    .OrderByDescending(a => a.CheckedInAt ?? a.UpdatedAt)
                    .ThenBy(a => a.ParticipantName)
                    .Select(a => new AttendanceAttendeeItemViewModel
                    {
                        BookingId = a.BookingId,
                        BookingReference = a.BookingReference,
                        ParticipantName = a.ParticipantName,
                        Initials = HomeShowcaseService.ExtractInitials(a.ParticipantName),
                        Status = a.Status,
                        IsCheckedIn = true,
                        CheckedInTimeLabel = (a.CheckedInAt ?? a.UpdatedAt).ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture)
                    })
                    .ToList();

                pendingList = attendees
                    .Where(a => a.Status == BookingStatuses.Confirmed && a.CheckedInAt == null)
                    .OrderBy(a => a.ParticipantName)
                    .Select(a => new AttendanceAttendeeItemViewModel
                    {
                        BookingId = a.BookingId,
                        BookingReference = a.BookingReference,
                        ParticipantName = a.ParticipantName,
                        Initials = HomeShowcaseService.ExtractInitials(a.ParticipantName),
                        Status = a.Status,
                        IsCheckedIn = false,
                        CheckedInTimeLabel = null
                    })
                    .ToList();
            }
        }

        var pendingSampleQuery = _db.Bookings
            .AsNoTracking()
            .Where(b => b.Event != null && b.Event.OrganiserId == organiserId && b.Status == BookingStatuses.Confirmed);

        if (selectedEvent is not null)
        {
            pendingSampleQuery = pendingSampleQuery.Where(b => b.EventId == selectedEvent.EventId);
        }

        var pendingSampleCodes = await pendingSampleQuery
            .OrderBy(b => b.Event!.EventDate)
            .ThenBy(b => b.BookingId)
            .Select(b => b.BookingReference)
            .Take(4)
            .ToListAsync(ct);

        return new AttendancePageViewModel
        {
            SelectedEventId = selectedEvent?.EventId,
            SelectedEvent = selectedEvent,
            SearchQuery = search,
            EventBlocks = eventBlocks,
            CheckedInAttendees = checkedInList,
            PendingAttendees = pendingList,
            SampleCheckInCodes = pendingSampleCodes
        };
    }

    public async Task<AttendanceScanResponse> RecordAttendanceAsync(int organiserId, string checkInCode, int? eventIdFilter, CancellationToken ct = default)
    {
        var code = (checkInCode ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(code))
        {
            return new AttendanceScanResponse { Success = false, Message = "Please scan a QR code or enter a booking reference." };
        }

        // Support either raw booking reference (e.g. NXS-UP-4-01) or simple prefix payloads like "NXS:NXS-UP-4-01"
        if (code.StartsWith("NXS:", StringComparison.OrdinalIgnoreCase))
        {
            code = code[4..].Trim();
        }

        var booking = await _db.Bookings
            .Include(b => b.Event)
            .Include(b => b.Participant)
            .FirstOrDefaultAsync(b =>
                b.BookingReference == code &&
                b.Event != null &&
                b.Event.OrganiserId == organiserId, ct);

        if (booking is null)
        {
            return new AttendanceScanResponse
            {
                Success = false,
                Message = $"No booking matching \"{code}\" was found for your events."
            };
        }

        if (eventIdFilter is > 0 && booking.EventId != eventIdFilter.Value)
        {
            return new AttendanceScanResponse
            {
                Success = false,
                Message = $"Booking {booking.BookingReference} belongs to \"{booking.Event?.Title}\", not the selected event filter."
            };
        }

        if (booking.Status == BookingStatuses.Attended || booking.Status == BookingStatuses.Certified)
        {
            var existingTime = (booking.CheckedInAt ?? booking.UpdatedAt).ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
            return new AttendanceScanResponse
            {
                Success = true,
                Message = $"{booking.Participant?.FullName ?? "Participant"} ({booking.BookingReference}) was already checked in at {existingTime}.",
                Record = new AttendanceRecordRowViewModel
                {
                    BookingId = booking.BookingId,
                    BookingReference = booking.BookingReference,
                    ParticipantName = booking.Participant?.FullName ?? "Participant",
                    Initials = HomeShowcaseService.ExtractInitials(booking.Participant?.FullName),
                    EventTitle = booking.Event?.Title ?? "Workshop",
                    EventId = booking.EventId,
                    Status = booking.Status,
                    CheckedInTimeLabel = existingTime
                }
            };
        }

        if (booking.Status != BookingStatuses.Confirmed)
        {
            return new AttendanceScanResponse
            {
                Success = false,
                Message = $"Booking {booking.BookingReference} has status \"{booking.Status}\" and cannot be checked in."
            };
        }

        var nowUtc = DateTime.UtcNow;
        booking.Status = BookingStatuses.Attended;
        booking.CheckedInAt = nowUtc;
        booking.UpdatedAt = nowUtc;
        await _db.SaveChangesAsync(ct);

        var timeLabel = nowUtc.ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
        return new AttendanceScanResponse
        {
            Success = true,
            Message = $"Attendance recorded for {booking.Participant?.FullName ?? "Participant"} ({booking.BookingReference}).",
            Record = new AttendanceRecordRowViewModel
            {
                BookingId = booking.BookingId,
                BookingReference = booking.BookingReference,
                ParticipantName = booking.Participant?.FullName ?? "Participant",
                Initials = HomeShowcaseService.ExtractInitials(booking.Participant?.FullName),
                EventTitle = booking.Event?.Title ?? "Workshop",
                EventId = booking.EventId,
                Status = booking.Status,
                CheckedInTimeLabel = timeLabel
            }
        };
    }

    public async Task<ReportsPageViewModel> GetReportsAsync(int organiserId, int? eventId, string? statusFilter, string? search = null, CancellationToken ct = default)
    {
        var normalizedFilter = string.IsNullOrWhiteSpace(statusFilter) ? "All" : statusFilter.Trim();

        var eventsQuery = _db.Events
            .AsNoTracking()
            .Where(e => e.OrganiserId == organiserId);

        if ((eventId is null or <= 0) && !string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            eventsQuery = eventsQuery.Where(e => e.Title.Contains(term) || e.VenueOrMeetingUrl.Contains(term));
        }

        var organiserEvents = await eventsQuery
            .OrderByDescending(e => e.EventDate)
            .ThenByDescending(e => e.EventId)
            .Select(e => new
            {
                e.EventId,
                e.Title,
                e.Description,
                e.ImageUrl,
                e.EventDate,
                e.StartTime,
                e.VenueOrMeetingUrl,
                e.FeeAmount,
                e.Status,
                e.RegistrationDeadline
            })
            .ToListAsync(ct);

        var eventIds = organiserEvents.Select(e => e.EventId).ToList();

        var paymentAggregates = eventIds.Count == 0
            ? new Dictionary<int, (int Count, decimal Received, decimal Refunded)>()
            : (await _db.Payments
                .AsNoTracking()
                .Where(p => eventIds.Contains(p.EventId))
                .GroupBy(p => p.EventId)
                .Select(g => new
                {
                    EventId = g.Key,
                    Count = g.Count(),
                    Received = g.Where(p => p.Status == PaymentStatuses.Success || p.Status == PaymentStatuses.Refunded).Sum(p => p.Amount),
                    Refunded = g.Where(p => p.Status == PaymentStatuses.Refunded).Sum(p => p.Amount)
                })
                .ToListAsync(ct))
                .ToDictionary(x => x.EventId, x => (Count: x.Count, Received: x.Received, Refunded: x.Refunded));

        var confirmedAggregates = eventIds.Count == 0
            ? new Dictionary<int, int>()
            : await _db.Bookings
                .AsNoTracking()
                .Where(b => eventIds.Contains(b.EventId) && BookingStatuses.ConfirmedEquivalent.Contains(b.Status))
                .GroupBy(b => b.EventId)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EventId, x => x.Count, ct);

        var nowUtc = DateTime.UtcNow;
        var eventBlocks = organiserEvents.Select((ev, index) =>
        {
            var pay = paymentAggregates.TryGetValue(ev.EventId, out var p) ? p : (Count: 0, Received: 0m, Refunded: 0m);
            var confirmedCount = confirmedAggregates.GetValueOrDefault(ev.EventId, 0);
            var lowerVenue = (ev.VenueOrMeetingUrl ?? string.Empty).Trim().ToLowerInvariant();
            var isOnline = lowerVenue.StartsWith("http://") || lowerVenue.StartsWith("https://") ||
                           lowerVenue == "online" || lowerVenue.Contains("zoom") ||
                           lowerVenue.Contains("webex") || lowerVenue.Contains("microsoft teams");

            var (statusLabel, statusTone) = ev.Status switch
            {
                EventStatuses.Draft => ("Draft", "closed"),
                EventStatuses.Cancelled => ("Cancelled", "closed"),
                EventStatuses.Completed => ("Completed", "closed"),
                EventStatuses.RegistrationClosed => ("Registration Closed", "closed"),
                _ when ev.RegistrationDeadline < nowUtc => ("Registration Closed", "closed"),
                _ => ("Active Event", "available")
            };

            return new ReportEventBlockViewModel
            {
                EventId = ev.EventId,
                Title = ev.Title,
                ImageUrl = HomeShowcaseService.ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, index),
                EventDateLabel = ev.EventDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                TimeLabel = DateTime.Today.Add(ev.StartTime).ToString("h:mm tt", CultureInfo.InvariantCulture),
                VenueLabel = isOnline ? "Online" : (ev.VenueOrMeetingUrl ?? string.Empty),
                FeeAmount = ev.FeeAmount,
                StatusLabel = statusLabel,
                StatusTone = statusTone,
                ConfirmedBookingsCount = confirmedCount,
                TransactionCount = pay.Count,
                TotalReceived = pay.Received,
                TotalRefunded = pay.Refunded
            };
        }).ToList();

        ReportEventBlockViewModel? selectedEvent = null;
        var paymentRows = new List<PaymentReportRowViewModel>();

        if (eventId is > 0)
        {
            selectedEvent = eventBlocks.FirstOrDefault(e => e.EventId == eventId.Value);
            if (selectedEvent is not null)
            {
                var query = _db.Payments
                    .AsNoTracking()
                    .Where(p => p.EventId == selectedEvent.EventId && p.Event != null && p.Event.OrganiserId == organiserId);

                if (!string.Equals(normalizedFilter, "All", StringComparison.OrdinalIgnoreCase))
                {
                    query = query.Where(p => p.Status == normalizedFilter);
                }

                if (!string.IsNullOrWhiteSpace(search))
                {
                    var term = search.Trim();
                    query = query.Where(p =>
                        p.TransactionReference.Contains(term) ||
                        (p.Booking != null && p.Booking.BookingReference.Contains(term)) ||
                        (p.Booking != null && p.Booking.Participant != null && p.Booking.Participant.FullName.Contains(term)));
                }

                var rows = await query
                    .OrderByDescending(p => p.PaidAt)
                    .Select(p => new
                    {
                        p.PaymentId,
                        p.TransactionReference,
                        BookingReference = p.Booking != null ? p.Booking.BookingReference : "-",
                        ParticipantName = p.Booking != null && p.Booking.Participant != null ? p.Booking.Participant.FullName : "Participant",
                        p.EventId,
                        EventTitle = p.Event != null ? p.Event.Title : "Workshop",
                        p.Amount,
                        p.Status,
                        p.PaidAt,
                        p.RefundedAt
                    })
                    .Take(200)
                    .ToListAsync(ct);

                paymentRows = rows.Select(p => new PaymentReportRowViewModel
                {
                    PaymentId = p.PaymentId,
                    TransactionReference = p.TransactionReference,
                    BookingReference = p.BookingReference,
                    ParticipantName = p.ParticipantName,
                    EventId = p.EventId,
                    EventTitle = p.EventTitle,
                    Amount = p.Amount,
                    Status = p.Status,
                    StatusTone = p.Status switch
                    {
                        PaymentStatuses.Success => "available",
                        PaymentStatuses.Refunded => "closed",
                        _ => "queue"
                    },
                    TimestampLabel = (p.RefundedAt ?? p.PaidAt).ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture)
                }).ToList();
            }
        }

        var summary = await BuildSummaryMetricsAsync(organiserId, selectedEvent?.EventId, ct);

        return new ReportsPageViewModel
        {
            SelectedEventId = selectedEvent?.EventId,
            SelectedEvent = selectedEvent,
            SearchQuery = search,
            StatusFilter = normalizedFilter,
            Summary = summary,
            EventBlocks = eventBlocks,
            Payments = paymentRows
        };
    }

    private async Task<int?> ValidateTrainerIdAsync(int? trainerId, CancellationToken ct)
    {
        if (!trainerId.HasValue || trainerId.Value <= 0)
            return null;

        bool exists = await _db.Users
            .AsNoTracking()
            .AnyAsync(u => u.UserId == trainerId.Value && u.IsActive && u.Role == UserRoles.Participant && u.IsTrainer, ct);

        return exists ? trainerId.Value : null;
    }

    private async Task<MyEventsSummaryMetricsViewModel> BuildSummaryMetricsAsync(int organiserId, int? eventId, CancellationToken ct)
    {
        var eventQuery = _db.Events.AsNoTracking().Where(e => e.OrganiserId == organiserId);
        if (eventId is > 0)
            eventQuery = eventQuery.Where(e => e.EventId == eventId.Value);

        var totalEvents = await eventQuery.CountAsync(ct);

        var bookingQuery = _db.Bookings.AsNoTracking().Where(b => b.Event != null && b.Event.OrganiserId == organiserId);
        if (eventId is > 0)
            bookingQuery = bookingQuery.Where(b => b.EventId == eventId.Value);

        var bookingCounts = await bookingQuery
            .GroupBy(b => b.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int confirmed = bookingCounts
            .Where(x => BookingStatuses.ConfirmedEquivalent.Contains(x.Status))
            .Sum(x => x.Count);
        int onHold = bookingCounts
            .Where(x => x.Status == BookingStatuses.OnHold)
            .Sum(x => x.Count);
        int waitlisted = bookingCounts
            .Where(x => x.Status == BookingStatuses.Waitlisted)
            .Sum(x => x.Count);

        var paymentQuery = _db.Payments.AsNoTracking().Where(p => p.Event != null && p.Event.OrganiserId == organiserId);
        if (eventId is > 0)
            paymentQuery = paymentQuery.Where(p => p.EventId == eventId.Value);

        var paymentTotals = await paymentQuery
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Total = g.Sum(x => x.Amount) })
            .ToListAsync(ct);

        decimal received = paymentTotals
            .Where(x => x.Status == PaymentStatuses.Success || x.Status == PaymentStatuses.Refunded)
            .Sum(x => x.Total);
        decimal refunded = paymentTotals
            .Where(x => x.Status == PaymentStatuses.Refunded)
            .Sum(x => x.Total);

        return new MyEventsSummaryMetricsViewModel
        {
            TotalEventsCount = totalEvents,
            ConfirmedBookingsCount = confirmed,
            SeatsOnHoldCount = onHold,
            WaitlistCount = waitlisted,
            TotalReceived = received,
            TotalRefunded = refunded
        };
    }

    private async Task<IReadOnlyList<OrganiserEventRowViewModel>> QueryOrganiserEventsAsync(
        int organiserId,
        string? search,
        string statusFilter,
        CancellationToken ct,
        int? singleEventId = null)
    {
        var query = _db.Events
            .AsNoTracking()
            .Where(e => e.OrganiserId == organiserId);

        if (singleEventId.HasValue)
        {
            query = query.Where(e => e.EventId == singleEventId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.Title.Contains(term) || e.VenueOrMeetingUrl.Contains(term));
        }

        if (!string.Equals(statusFilter, "All", StringComparison.OrdinalIgnoreCase))
        {
            query = query.Where(e => e.Status == statusFilter);
        }

        var eventRows = await query
            .OrderByDescending(e => e.EventDate)
            .ThenByDescending(e => e.EventId)
            .Select(e => new
            {
                e.EventId,
                e.Title,
                e.Description,
                e.ImageUrl,
                e.EventDate,
                e.StartTime,
                e.EndTime,
                e.VenueOrMeetingUrl,
                e.FeeAmount,
                e.Capacity,
                e.RegistrationDeadline,
                e.Status,
                TrainerName = e.Trainer != null ? e.Trainer.FullName : "Unassigned"
            })
            .ToListAsync(ct);

        var ids = eventRows.Select(x => x.EventId).ToList();

        var occupiedMap = ids.Count == 0
            ? new Dictionary<int, int>()
            : await _db.Bookings
                .AsNoTracking()
                .Where(b => ids.Contains(b.EventId) && BookingStatuses.OccupyingSeat.Contains(b.Status))
                .GroupBy(b => b.EventId)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EventId, x => x.Count, ct);

        var waitlistMap = ids.Count == 0
            ? new Dictionary<int, int>()
            : await _db.Bookings
                .AsNoTracking()
                .Where(b => ids.Contains(b.EventId) && b.Status == BookingStatuses.Waitlisted)
                .GroupBy(b => b.EventId)
                .Select(g => new { EventId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.EventId, x => x.Count, ct);

        var revenueMap = ids.Count == 0
            ? new Dictionary<int, decimal>()
            : await _db.Payments
                .AsNoTracking()
                .Where(p => ids.Contains(p.EventId) && p.Status == PaymentStatuses.Success)
                .GroupBy(p => p.EventId)
                .Select(g => new { EventId = g.Key, Total = g.Sum(x => x.Amount) })
                .ToDictionaryAsync(x => x.EventId, x => x.Total, ct);

        var nowUtc = DateTime.UtcNow;

        return eventRows.Select((ev, index) =>
        {
            var occupied = occupiedMap.GetValueOrDefault(ev.EventId, 0);
            var waitlisted = waitlistMap.GetValueOrDefault(ev.EventId, 0);
            var revenue = revenueMap.GetValueOrDefault(ev.EventId, 0m);
            var isFull = occupied >= ev.Capacity;

            var (badgeLabel, badgeTone) = ev.Status switch
            {
                EventStatuses.Draft => ("Draft", "closed"),
                EventStatuses.Cancelled => ("Cancelled", "closed"),
                EventStatuses.Completed => ("Completed", "closed"),
                EventStatuses.RegistrationClosed => ("Registration Closed", "closed"),
                _ when ev.RegistrationDeadline < nowUtc => ("Registration Closed", "closed"),
                _ when isFull => ("Full – Queue Open", "queue"),
                _ => ("Places Available", "available")
            };

            return new OrganiserEventRowViewModel
            {
                EventId = ev.EventId,
                Title = ev.Title,
                Description = ev.Description,
                ImageUrl = HomeShowcaseService.ResolveSafeImagePath(ev.ImageUrl, ev.Title, ev.Description, index),
                EventDateLabel = ev.EventDate.ToString("d MMM yyyy", CultureInfo.InvariantCulture),
                TimeRangeLabel = $"{DateTime.Today.Add(ev.StartTime):h:mm tt} – {DateTime.Today.Add(ev.EndTime):h:mm tt}",
                VenueLabel = ev.VenueOrMeetingUrl,
                TrainerName = ev.TrainerName,
                FeeAmount = ev.FeeAmount,
                Capacity = ev.Capacity,
                OccupiedSeats = occupied,
                WaitlistedSeats = waitlisted,
                EventRevenue = revenue,
                Status = ev.Status,
                RegistrationBadgeLabel = badgeLabel,
                RegistrationBadgeTone = badgeTone
            };
        }).ToList();
    }
}
