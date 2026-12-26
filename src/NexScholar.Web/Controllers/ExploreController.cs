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
}