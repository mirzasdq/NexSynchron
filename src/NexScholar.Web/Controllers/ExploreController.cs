using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using NexScholar.Web.Services;

namespace NexScholar.Web.Controllers;

[Route("Explore")]
public sealed class ExploreController : Controller
{
    private readonly IExploreService _exploreService;

    public ExploreController(IExploreService exploreService)
    {
        _exploreService = exploreService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(
        string? scope,
        string? q,
        string? fee,
        string? format,
        string? availability,
        string? category,
        int? minCapacity,
        int? maxCapacity,
        decimal? minFee,
        decimal? maxFee,
        int? eventId,
        CancellationToken ct)
    {
        ViewData["Title"] = "Explore";
        ViewData["ActiveTab"] = "explore";

        var model = await _exploreService.GetEventsAsync(
            scope, q, fee, format, availability, category,
            minCapacity, maxCapacity, minFee, maxFee,
            eventId, ct);

        return View(model);
    }

    [HttpGet("Details/{id:int}")]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var model = await _exploreService.GetEventDetailsAsync(id, TryGetCurrentUserId(User), ct);
        if (model is null)
            return NotFound();

        ViewData["Title"] = model.Title;
        ViewData["ActiveTab"] = "explore";
        return View(model);
    }

    [HttpPost("Details/{id:int}/Register")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(int id, CancellationToken ct)
    {
        var model = await _exploreService.GetEventDetailsAsync(id, TryGetCurrentUserId(User), ct);
        if (model is null)
            return NotFound();

        if (!model.CanRegister)
        {
            TempData["DetailsNoticeTone"] = "warn";
            TempData["DetailsNotice"] = model.IsCompleted
                ? "This workshop has already ended."
                : "Registration for this workshop is closed.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // TODO: Once your teammates' modules are merged, swap the TempData block below
        // with the matching redirect for each RegistrationFlow value:
        //
        // return model.RegistrationFlow switch
        // {
        //     "queue-payment" => RedirectToAction("Checkout", "Payments", new { eventId = id, isQueue = true }), // Full & Paid -> Payment first, then queue
        //     "queue"         => RedirectToAction("JoinQueue", "Queue", new { eventId = id }),                   // Full & Free -> Queue directly
        //     "payment"       => RedirectToAction("Checkout", "Payments", new { eventId = id }),                 // Open & Paid -> Payment
        //     "free"          => RedirectToAction("Create", "Bookings", new { eventId = id }),                   // Open & Free -> Confirmation
        //     _               => RedirectToAction(nameof(Details), new { id })
        // };

        switch (model.RegistrationFlow)
        {
            case "queue-payment":
                TempData["DetailsNoticeTone"] = "queue";
                TempData["DetailsNotice"] =
                    $"Payment & queue placeholder: This workshop is full, so you'll be redirected to the Payment page ({model.PriceLabel}) first before entering the queue at #{model.NextQueuePosition} once those modules are linked.";
                break;

            case "queue":
                TempData["DetailsNoticeTone"] = "queue";
                TempData["DetailsNotice"] =
                    $"Queue placeholder: This free workshop is full, so you'll be redirected to the Queue page (#{model.NextQueuePosition} in queue) once that module is linked.";
                break;

            case "payment":
                TempData["DetailsNoticeTone"] = "info";
                TempData["DetailsNotice"] =
                    $"Payment placeholder: Seats are available ({model.PriceLabel}), so you'll be redirected to the Payment page once that module is linked.";
                break;

            default:
                TempData["DetailsNoticeTone"] = "info";
                TempData["DetailsNotice"] =
                    "Registration placeholder: This free workshop has seats available — ready to redirect to the booking confirmation page.";
                break;
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet("Details/{id:int}/Edit")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var model = await _exploreService.GetEventDetailsAsync(id, TryGetCurrentUserId(User), ct);
        if (model is null)
            return NotFound();

        if (!model.CanEdit)
            return Forbid();

        // TODO: Redirect to your team's Organiser Event Edit action once merged.
        TempData["DetailsNoticeTone"] = "info";
        TempData["DetailsNotice"] = "Organizer edit view isn't connected yet — ready to link to the Event Management module.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private static int? TryGetCurrentUserId(ClaimsPrincipal user)
    {
        if (user.Identity?.IsAuthenticated != true)
            return null;

        var rawId =
            user.FindFirstValue(ClaimTypes.NameIdentifier) ??
            user.FindFirstValue("UserId") ??
            user.FindFirstValue("sub");

        return int.TryParse(rawId, out var id) && id > 0 ? id : null;
    }
}