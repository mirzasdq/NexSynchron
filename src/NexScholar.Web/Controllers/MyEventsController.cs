using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexScholar.Web.Models;
using NexScholar.Web.Services;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Controllers;

[Authorize(Roles = UserRoles.Organiser)]
[Route("MyEvents")]
public sealed class MyEventsController : Controller
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private const long MaxImageBytes = 5 * 1024 * 1024;

    private readonly IMyEventsService _myEventsService;
    private readonly IWebHostEnvironment _env;

    public MyEventsController(IMyEventsService myEventsService, IWebHostEnvironment env)
    {
        _myEventsService = myEventsService;
        _env = env;
    }

    [HttpGet("")]
    [HttpGet("Overview")]
    public async Task<IActionResult> Overview(CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        ViewData["Title"] = "My Events · Overview";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "overview";

        var vm = await _myEventsService.GetOverviewAsync(organiserId, TempData["MyEventsMessage"] as string, ct);
        return View(vm);
    }

    [HttpGet("Events")]
    public async Task<IActionResult> Events(string? q, string? status, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        ViewData["Title"] = "My Events · Events";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        var vm = await _myEventsService.GetEventsListAsync(organiserId, q, status, TempData["MyEventsMessage"] as string, ct);
        return View(vm);
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        ViewData["Title"] = "Add Event · My Events";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        var vm = new EventFormInputModel
        {
            EventDate = DateTime.Today.AddDays(14),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(13, 0, 0),
            RegistrationDeadline = DateTime.Today.AddDays(12).AddHours(17),
            Capacity = 30,
            FeeAmount = 0m,
            Status = EventStatuses.Published,
            TrainerOptions = await _myEventsService.GetTrainerSelectListAsync(null, ct)
        };

        return View("EventForm", vm);
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EventFormInputModel input, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        ViewData["Title"] = "Add Event · My Events";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        string? savedImageUrl = null;
        if (input.ImageFile is not null && input.ImageFile.Length > 0)
        {
            var (ok, url, error) = await SaveUploadedImageAsync(input.ImageFile, ct);
            if (!ok)
            {
                ModelState.AddModelError(nameof(input.ImageFile), error!);
            }
            else
            {
                savedImageUrl = url;
            }
        }

        if (!ModelState.IsValid)
        {
            input.TrainerOptions = await _myEventsService.GetTrainerSelectListAsync(input.TrainerId, ct);
            return View("EventForm", input);
        }

        await _myEventsService.CreateEventAsync(organiserId, input, savedImageUrl, ct);
        TempData["MyEventsMessage"] = $"Event \"{input.Title.Trim()}\" has been created.";
        return RedirectToAction(nameof(Events));
    }

    [HttpGet("Edit/{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        var vm = await _myEventsService.GetEventForEditAsync(organiserId, id, ct);
        if (vm is null)
            return NotFound();

        ViewData["Title"] = "Edit Event · My Events";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        return View("EventForm", vm);
    }

    [HttpPost("Edit/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EventFormInputModel input, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        input.EventId = id;
        ViewData["Title"] = "Edit Event · My Events";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        string? savedImageUrl = null;
        if (input.ImageFile is not null && input.ImageFile.Length > 0)
        {
            var (ok, url, error) = await SaveUploadedImageAsync(input.ImageFile, ct);
            if (!ok)
            {
                ModelState.AddModelError(nameof(input.ImageFile), error!);
            }
            else
            {
                savedImageUrl = url;
            }
        }

        if (!ModelState.IsValid)
        {
            input.TrainerOptions = await _myEventsService.GetTrainerSelectListAsync(input.TrainerId, ct);
            return View("EventForm", input);
        }

        var updated = await _myEventsService.UpdateEventAsync(organiserId, input, savedImageUrl, ct);
        if (!updated)
            return NotFound();

        TempData["MyEventsMessage"] = $"Event \"{input.Title.Trim()}\" has been updated.";
        return RedirectToAction(nameof(Events));
    }

    [HttpGet("Manage/{id:int}")]
    public async Task<IActionResult> Manage(int id, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        var vm = await _myEventsService.GetManageEventAsync(organiserId, id, TempData["MyEventsMessage"] as string, ct);
        if (vm is null)
            return NotFound();

        ViewData["Title"] = $"Manage · {vm.Event.Title}";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        return View(vm);
    }

    [HttpPost("UpdateStatus/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, string status, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        var updated = await _myEventsService.UpdateEventStatusAsync(organiserId, id, status, ct);
        if (!updated)
            return NotFound();

        TempData["MyEventsMessage"] = $"Event status updated to {status}.";
        return RedirectToAction(nameof(Manage), new { id });
    }

    [HttpPost("CheckInFromManage/{id:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckInFromManage(int id, string bookingReference, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        var result = await _myEventsService.RecordAttendanceAsync(organiserId, bookingReference, id, ct);
        TempData["MyEventsMessage"] = result.Message;
        return RedirectToAction(nameof(Manage), new { id });
    }

    [HttpGet("Attendance")]
    public async Task<IActionResult> Attendance(int? eventId, string? q, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        ViewData["Title"] = "My Events · Attendance";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "attendance";

        var vm = await _myEventsService.GetAttendancePageAsync(organiserId, eventId, q, ct);
        return View(vm);
    }

    [HttpPost("RecordAttendance")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordAttendance([FromForm] string checkInCode, [FromForm] int? eventId, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return Json(new AttendanceScanResponse { Success = false, Message = "Organiser access required." });

        var result = await _myEventsService.RecordAttendanceAsync(organiserId, checkInCode, eventId, ct);
        return Json(result);
    }

    [HttpGet("Reports")]
    public async Task<IActionResult> Reports(int? eventId, string? status, string? q, CancellationToken ct)
    {
        var organiserId = GetCurrentOrganiserId();
        if (organiserId <= 0)
            return RedirectToAction("AccessDenied", "Profile");

        ViewData["Title"] = "My Events · Reports";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "reports";

        var vm = await _myEventsService.GetReportsAsync(organiserId, eventId, status, q, ct);
        return View(vm);
    }

    private int GetCurrentOrganiserId()
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(rawId, out var id) ? id : 0;
    }

    private async Task<(bool Ok, string? RelativeUrl, string? Error)> SaveUploadedImageAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length > MaxImageBytes)
            return (false, null, "Image size must not exceed 5 MB.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedImageExtensions.Contains(ext))
            return (false, null, "Only .jpg, .jpeg, .png, or .webp images are allowed.");

        byte[] header = new byte[12];
        await using (var readStream = file.OpenReadStream())
        {
            var bytesRead = await readStream.ReadAsync(header.AsMemory(0, header.Length), ct);
            if (!IsValidImageHeader(header, bytesRead, ext))
                return (false, null, "Uploaded file content does not match a supported image format.");
        }

        var webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
            ? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot")
            : _env.WebRootPath;

        var uploadDir = Path.Combine(webRoot, "uploads", "events");
        Directory.CreateDirectory(uploadDir);

        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        var fullPath = Path.Combine(uploadDir, fileName);

        await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write))
        {
            await file.CopyToAsync(target, ct);
        }

        return (true, $"/uploads/events/{fileName}", null);
    }

    private static bool IsValidImageHeader(byte[] header, int length, string ext)
    {
        if (length < 4)
            return false;

        if (ext.Equals(".png", StringComparison.OrdinalIgnoreCase))
            return header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47;

        if (ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) || ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
            return header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF;

        if (ext.Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            return length >= 12 &&
                   header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F' &&
                   header[8] == 'W' && header[9] == 'E' && header[10] == 'B' && header[11] == 'P';
        }

        return false;
    }
}
