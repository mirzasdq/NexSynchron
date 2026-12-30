using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Services;

public interface IMyBookingsService
{
    Task<MyBookingsIndexViewModel> GetMyBookingsAsync(int participantId, string? tab);
    Task<BookingDetailsViewModel?> GetBookingDetailsAsync(int participantId, int bookingId);
    Task<(bool Success, string Message)> LeaveQueueAsync(int participantId, int bookingId);
    Task<(bool Success, string Message)> SubmitFeedbackAsync(int participantId, SubmitFeedbackInputModel input);
}

public class MyBookingsService : IMyBookingsService
{
    private readonly NexScholarDbContext _db;

    public MyBookingsService(NexScholarDbContext db)
    {
        _db = db;
    }

    public async Task<MyBookingsIndexViewModel> GetMyBookingsAsync(int participantId, string? tab)
    {
        var activeTab = NormalizeTab(tab);

        var bookings = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Event)
                .ThenInclude(e => e.Trainer)
            .Where(b => b.ParticipantId == participantId)
            .OrderByDescending(b => b.BookingId)
            .ToListAsync();

        var payments = await _db.Payments
            .AsNoTracking()
            .Include(p => p.Booking)
                .ThenInclude(b => b.Event)
            .Where(p => p.Booking.ParticipantId == participantId)
            .ToListAsync();

        var cards = new List<BookingCardViewModel>();
        foreach (var b in bookings)
        {
            int? queuePos = null;
            if (b.Status == BookingStatuses.Waitlisted)
            {
                queuePos = await _db.Bookings
                    .AsNoTracking()
                    .CountAsync(x => x.EventId == b.EventId
                        && x.Status == BookingStatuses.Waitlisted
                        && x.BookingId <= b.BookingId);
            }

            cards.Add(MapToCard(b, queuePos));
        }

        var activeList = cards.Where(c =>
            c.Status is BookingStatuses.Confirmed or BookingStatuses.OnHold or "PendingPayment").ToList();
        var queueList = cards.Where(c => c.Status == BookingStatuses.Waitlisted).ToList();
        var pastList = cards.Where(c =>
            c.Status is BookingStatuses.Attended or BookingStatuses.Certified).ToList();
        var cancelledList = cards.Where(c =>
            c.Status is BookingStatuses.Cancelled or BookingStatuses.Expired
            or "HoldExpired" or "PaymentDeclined" or "PaymentFailed").ToList();

        var refunds = payments
            .Where(p => p.Status is "RefundPending" or "Refunded")
            .Select(p => new RefundRecordViewModel
            {
                BookingReference = p.Booking.BookingReference,
                EventTitle = p.Booking.Event.Title,
                Amount = p.Amount,
                Reason = p.Booking.Status == BookingStatuses.Cancelled ? "Left queue / cancelled" : "Automatic refund",
                Status = p.Status == "Refunded" ? "Completed" : "Pending",
                StatusBadgeClass = p.Status == "Refunded" ? "nxs-badge-success" : "nxs-badge-info",
                DateLabel = p.PaidAt.ToString("dd MMM yyyy, HH:mm")
            })
            .ToList();

        return new MyBookingsIndexViewModel
        {
            ActiveTab = activeTab,
            ActiveCount = activeList.Count,
            QueueCount = queueList.Count,
            PastCount = pastList.Count,
            CancelledCount = cancelledList.Count,
            RefundCount = refunds.Count,
            Bookings = activeTab switch
            {
                MyBookingsTabs.Queue => queueList,
                MyBookingsTabs.Past => pastList,
                MyBookingsTabs.Cancelled => cancelledList,
                MyBookingsTabs.Refunds => [],
                _ => activeList
            },
            Refunds = refunds
        };
    }

    public async Task<BookingDetailsViewModel?> GetBookingDetailsAsync(int participantId, int bookingId)
    {
        var booking = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Event)
                .ThenInclude(e => e.Trainer)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId && b.ParticipantId == participantId);

        if (booking is null) return null;

        int? queuePos = null;
        if (booking.Status == BookingStatuses.Waitlisted)
        {
            queuePos = await _db.Bookings
                .AsNoTracking()
                .CountAsync(x => x.EventId == booking.EventId
                    && x.Status == BookingStatuses.Waitlisted
                    && x.BookingId <= booking.BookingId);
        }

        var feedback = await _db.Feedbacks
            .AsNoTracking()
            .FirstOrDefaultAsync(f => f.BookingId == booking.BookingId);

        bool hasAttended = booking.CheckedInAt.HasValue
            || booking.Status is BookingStatuses.Attended or BookingStatuses.Certified;
        bool hasFeedback = feedback is not null;

        return new BookingDetailsViewModel
        {
            Booking = MapToCard(booking, queuePos),
            HasAttended = hasAttended,
            CheckedInAtLabel = booking.CheckedInAt?.ToString("dd MMM yyyy, HH:mm"),
            HasSubmittedFeedback = hasFeedback,
            ExistingRating = feedback?.Rating,
            ExistingComments = feedback?.Comments,
            CanDownloadCertificate = hasAttended && hasFeedback,
            Materials = [] // Plug in trainer-uploaded materials query when Trainer module is merged
        };
    }

    public async Task<(bool Success, string Message)> LeaveQueueAsync(int participantId, int bookingId)
    {
        var booking = await _db.Bookings
            .Include(b => b.Event)
            .FirstOrDefaultAsync(b => b.BookingId == bookingId && b.ParticipantId == participantId);

        if (booking is null)
            return (false, "Booking not found.");

        if (booking.Status != BookingStatuses.Waitlisted)
            return (false, "Only queued bookings can be left using this action.");

        booking.Status = BookingStatuses.Cancelled;

        if (booking.Event.FeeAmount > 0m)
        {
            var payment = await _db.Payments.FirstOrDefaultAsync(p => p.BookingId == booking.BookingId);
            if (payment is not null)
                payment.Status = "RefundPending";
        }

        await _db.SaveChangesAsync();
        return (true, booking.Event.FeeAmount > 0m
            ? "You have left the queue. A full refund has been initiated."
            : "You have left the queue.");
    }

    public async Task<(bool Success, string Message)> SubmitFeedbackAsync(int participantId, SubmitFeedbackInputModel input)
    {
        var booking = await _db.Bookings
            .FirstOrDefaultAsync(b => b.BookingId == input.BookingId && b.ParticipantId == participantId);

        if (booking is null)
            return (false, "Booking not found.");

        bool hasAttended = booking.CheckedInAt.HasValue
            || booking.Status is BookingStatuses.Attended or BookingStatuses.Certified;
        if (!hasAttended)
            return (false, "Feedback can only be submitted after your attendance is recorded.");

        var exists = await _db.Feedbacks.AnyAsync(f => f.BookingId == booking.BookingId);
        if (exists)
            return (false, "You have already submitted feedback for this event.");

        _db.Feedbacks.Add(new Feedback
        {
            BookingId = booking.BookingId,
            EventId = booking.EventId,
            Rating = (byte)Math.Clamp(input.Rating, 1, 5),
            Comments = input.Comments?.Trim() ?? string.Empty,
            SubmittedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        return (true, "Thank you! Your feedback has been submitted and your certificate is now unlocked.");
    }

    private static string NormalizeTab(string? tab) => tab switch
    {
        MyBookingsTabs.Queue => MyBookingsTabs.Queue,
        MyBookingsTabs.Past => MyBookingsTabs.Past,
        MyBookingsTabs.Cancelled => MyBookingsTabs.Cancelled,
        MyBookingsTabs.Refunds => MyBookingsTabs.Refunds,
        _ => MyBookingsTabs.Active
    };

    private static BookingCardViewModel MapToCard(Booking b, int? queuePos)
    {
        var (badgeText, badgeClass) = b.Status switch
        {
            BookingStatuses.Confirmed => ("Confirmed", "nxs-badge-success"),
            BookingStatuses.Attended => ("Attended", "nxs-badge-success"),
            BookingStatuses.Certified => ("Certified", "nxs-badge-success"),
            BookingStatuses.Waitlisted => ($"In Queue · #{queuePos ?? 1}", "nxs-badge-lavender"),
            BookingStatuses.OnHold => ("On Hold", "nxs-badge-warning"),
            "PendingPayment" => ("Pending Payment", "nxs-badge-warning"),
            "PaymentDeclined" => ("Payment Declined", "nxs-badge-danger"),
            "PaymentFailed" => ("Payment Failed", "nxs-badge-danger"),
            BookingStatuses.Expired or "HoldExpired" => ("Hold Expired", "nxs-badge-neutral"),
            _ => ("Cancelled", "nxs-badge-neutral")
        };

        var isConfirmedOrPast = b.Status is BookingStatuses.Confirmed or BookingStatuses.Attended or BookingStatuses.Certified;
        var timeline = new List<BookingTimelineStepViewModel>
        {
            new() { Label = "Created", IsCompleted = true },
            new() { Label = b.Event.FeeAmount > 0m ? "Paid" : "Registered", IsCompleted = isConfirmedOrPast || b.Status == BookingStatuses.Waitlisted },
            new() { Label = b.Status == BookingStatuses.Waitlisted ? "In Queue" : "Confirmed", IsCompleted = isConfirmedOrPast }
        };

        return new BookingCardViewModel
        {
            BookingId = b.BookingId,
            BookingReference = b.BookingReference,
            EventId = b.EventId,
            EventTitle = b.Event.Title,
            EventImageUrl = HomeShowcaseService.ResolveSafeImagePath(b.Event.ImageUrl, b.Event.Title, b.Event.Description, b.EventId),
            TrainerName = b.Event.Trainer?.FullName ?? "TBA",
            EventDateLabel = b.Event.EventDate.ToString("ddd, dd MMM yyyy"),
            TimeLabel = $"{b.Event.StartTime:hh\\:mm} – {b.Event.EndTime:hh\\:mm}",
            LocationDisplay = b.Event.VenueOrMeetingUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? "Online" : b.Event.VenueOrMeetingUrl,
            FeeAmount = b.Event.FeeAmount,
            Status = b.Status,
            StatusBadgeText = badgeText,
            StatusBadgeClass = badgeClass,
            QueuePosition = queuePos,
            CanLeaveQueue = b.Status == BookingStatuses.Waitlisted,
            CanAccessEvent = isConfirmedOrPast,
            Timeline = timeline
        };
    }
}
