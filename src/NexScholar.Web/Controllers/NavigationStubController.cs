using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Controllers;

/// <summary>
/// Redirectable placeholder endpoints for the remaining navigation tabs
/// (Explore, My Booking, Notifications, Profile) while teammates build each module.
/// </summary>
public sealed class NavigationStubController : Controller
{
    private readonly NexScholarDbContext _db;

    public NavigationStubController(NexScholarDbContext db)
    {
        _db = db;
    }

    [HttpGet("/Explore")]
    public async Task<IActionResult> Explore(int? eventId, CancellationToken ct)
    {
        string? selectedTitle = null;
        if (eventId is > 0)
        {
            selectedTitle = await _db.Events
                .AsNoTracking()
                .Where(e => e.EventId == eventId.Value && e.Status != EventStatuses.Draft)
                .Select(e => e.Title)
                .FirstOrDefaultAsync(ct);
        }

        ViewData["Title"] = "Explore";
        ViewData["ActiveTab"] = "explore";

        return View("ComingSoon", new NavigationStubViewModel
        {
            ActiveTab = "explore",
            Eyebrow = "Module Placeholder · Redirect Ready",
            Title = "Explore Workshops",
            Description = "The full workshop discovery directory with search, filters, fee tags, and live capacity cards will live here.",
            AssignedOwner = "Jay (Explore & Event Details)",
            SelectedEventId = selectedTitle is not null ? eventId : null,
            SelectedEventTitle = selectedTitle,
            PlannedScope = new[]
            {
                "Keyword search & multi-filter chips (Free, Paid, Online, Physical, Upcoming)",
                "Workshop grid cards with fee indicators & live seat capacity meters",
                "Detailed event view with speaker profile, tags, and registration action"
            }
        });
    }

    [HttpGet("/MyBookings")]
    public IActionResult MyBookings()
    {
        ViewData["Title"] = "My Booking";
        ViewData["ActiveTab"] = "mybooking";

        return View("ComingSoon", new NavigationStubViewModel
        {
            ActiveTab = "mybooking",
            Eyebrow = "Module Placeholder · Redirect Ready",
            Title = "My Bookings",
            Description = "Track active registrations, queue positions, check-in QR passes, learning materials, and refunds here.",
            AssignedOwner = "Joshua (My Booking & Event Access)",
            PlannedScope = new[]
            {
                "Tabbed views for Active, Queue, Past, Cancelled, and Refunds",
                "Event access panel with check-in QR pass & downloadable learning materials",
                "Post-workshop rating submission and verified PDF certificate unlock"
            }
        });
    }

    [HttpGet("/Notifications")]
    public IActionResult Notifications()
    {
        ViewData["Title"] = "Notifications";
        ViewData["ActiveTab"] = "notifications";

        return View("ComingSoon", new NavigationStubViewModel
        {
            ActiveTab = "notifications",
            Eyebrow = "Module Placeholder · Redirect Ready",
            Title = "Notifications",
            Description = "Real-time booking updates, waitlist promotions, refund alerts, event reminders, and cancellation notices.",
            AssignedOwner = "Team Synchron (Notifications)",
            PlannedScope = new[]
            {
                "Category filters for Booking updates, Queue changes, Refunds, and Reminders",
                "Unread badge counters synced with booking & queue status changes",
                "One-click mark individual or all notifications as read"
            }
        });
    }

    [HttpGet("/Profile")]
    public IActionResult Profile()
    {
        ViewData["Title"] = "Profile";
        ViewData["ActiveTab"] = "profile";

        return View("ComingSoon", new NavigationStubViewModel
        {
            ActiveTab = "profile",
            Eyebrow = "Module Placeholder · Redirect Ready",
            Title = "Profile & Account",
            Description = "Manage participant details, security preferences, academic affiliation, and certificate history in one place.",
            AssignedOwner = "Joshua (Profile & Account)",
            PlannedScope = new[]
            {
                "Account profile overview, role indicator, and contact preferences",
                "Password & session security controls",
                "Quick access to earned workshop certificates and attendance history"
            }
        });
    }
}
