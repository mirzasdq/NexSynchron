using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexScholar.Web.Services;
using NexScholar.Web.ViewModels;
using QRCoder;

namespace NexScholar.Web.Controllers;

[Authorize]
public class MyBookingsController : Controller
{
    private readonly IMyBookingsService _myBookingsService;

    public MyBookingsController(IMyBookingsService myBookingsService)
    {
        _myBookingsService = myBookingsService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? tab)
    {
        var userId = GetCurrentUserId();
        var vm = await _myBookingsService.GetMyBookingsAsync(userId, tab);
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var userId = GetCurrentUserId();
        var vm = await _myBookingsService.GetBookingDetailsAsync(userId, id);
        if (vm is null) return NotFound();
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> QrCode(int id)
    {
        var userId = GetCurrentUserId();
        var vm = await _myBookingsService.GetBookingDetailsAsync(userId, id);
        if (vm is null || !vm.Booking.CanAccessEvent)
            return NotFound();

        using var qrGenerator = new QRCodeGenerator();
        using var qrData = qrGenerator.CreateQrCode(vm.Booking.BookingReference, QRCodeGenerator.ECCLevel.M);
        var svgQr = new SvgQRCode(qrData);
        string svg = svgQr.GetGraphic(
            pixelsPerModule: 6,
            darkColorHex: "#0F1B4D",
            lightColorHex: "#FFFFFF",
            drawQuietZones: true);

        return Content(svg, "image/svg+xml");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LeaveQueue(int id)
    {
        var userId = GetCurrentUserId();
        var (success, message) = await _myBookingsService.LeaveQueueAsync(userId, id);
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Index), new { tab = MyBookingsTabs.Queue });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitFeedback(SubmitFeedbackInputModel input)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Please select a valid star rating (1–5).";
            return RedirectToAction(nameof(Details), new { id = input.BookingId });
        }

        var userId = GetCurrentUserId();
        var (success, message) = await _myBookingsService.SubmitFeedbackAsync(userId, input);
        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Details), new { id = input.BookingId });
    }

    private int GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(raw, out var id) ? id : 0;
    }
}
