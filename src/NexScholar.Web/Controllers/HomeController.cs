using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using NexScholar.Web.Models;
using NexScholar.Web.Services;

namespace NexScholar.Web.Controllers;

public sealed class HomeController : Controller
{
    private readonly IHomeShowcaseService _showcaseService;

    public HomeController(IHomeShowcaseService showcaseService)
    {
        _showcaseService = showcaseService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Home";
        ViewData["ActiveTab"] = "home";

        var model = await _showcaseService.GetHomepageDataAsync(ct);
        return View(model);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        ViewData["Title"] = "Error";
        ViewData["ActiveTab"] = string.Empty;
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
