using Microsoft.AspNetCore.Mvc;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Controllers;

/// <summary>
/// Redirectable placeholder endpoints for the remaining navigation tabs
/// (My Booking, Notifications) while teammates build each module.
/// </summary>
public sealed class NavigationStubController : Controller
{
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
}