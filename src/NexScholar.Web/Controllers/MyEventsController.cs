using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NexScholar.Web.Models;
using NexScholar.Web.Services;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Controllers;

[Authorize]
[Route("MyEvents")]
public sealed class MyEventsController : Controller
{
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly HashSet<string> BlockedMaterialExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".bat", ".cmd", ".com", ".msi", ".scr", ".pif", ".ps1", ".vbs", ".vbe",
        ".js", ".jse", ".wsf", ".wsh", ".hta", ".cpl", ".dll", ".sys",
        ".html", ".htm", ".svg", ".asp", ".aspx", ".cshtml", ".php"
    };

    private const long MaxImageBytes = 5 * 1024 * 1024;
    private const long MaxMaterialBytes = 25 * 1024 * 1024;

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
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

        ViewData["Title"] = "My Events · Overview";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "overview";

        var vm = await _myEventsService.GetOverviewAsync(organiserId, TempData["MyEventsMessage"] as string, ct);
        return View(vm);
    }

    [HttpGet("Events")]
    public async Task<IActionResult> Events(string? q, string? status, CancellationToken ct)
    {
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

        ViewData["Title"] = "My Events · Events";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        var vm = await _myEventsService.GetEventsListAsync(organiserId, q, status, TempData["MyEventsMessage"] as string, ct);
        return View(vm);
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create(CancellationToken ct)
    {
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

        ViewData["Title"] = "Add Event · My Events";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "events";

        var vm = new EventFormInputModel
        {
            Category = "Research",
            Format = "Physical",
            EventDate = DateTime.Today.AddDays(14),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(13, 0, 0),
            RegistrationDeadline = DateTime.Today.AddDays(12).AddHours(17),
            Capacity = 30,
            FeeAmount = 0m,
            Status = EventStatuses.Published,
            TentativeSlots = new List<TentativeSlotInputModel>
            {
                new() { TimeRange = "09:00 AM - 09:30 AM", Activity = "Registration & check-in" },
                new() { TimeRange = "09:30 AM - 12:30 PM", Activity = "Main workshop session" },
                new() { TimeRange = "12:30 PM - 01:00 PM", Activity = "Q&A & closing" }
            },
            TrainerOptions = await _myEventsService.GetTrainerSelectListAsync(null, ct),
            CategoryOptions = _myEventsService.GetCategorySelectList("Research")
        };

        return View("EventForm", vm);
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EventFormInputModel input, CancellationToken ct)
    {
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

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
            input.CategoryOptions = _myEventsService.GetCategorySelectList(input.Category);
            return View("EventForm", input);
        }

        await _myEventsService.CreateEventAsync(organiserId, input, savedImageUrl, ct);
        TempData["MyEventsMessage"] = $"Event \"{input.Title.Trim()}\" has been created.";
        return RedirectToAction(nameof(Events));
    }

    [HttpGet("Edit/{id:int}")]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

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
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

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
            input.CategoryOptions = _myEventsService.GetCategorySelectList(input.Category);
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
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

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
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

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
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

        var result = await _myEventsService.RecordAttendanceAsync(organiserId, bookingReference, id, isOrganiser: true, ct);
        TempData["MyEventsMessage"] = result.Message;
        return RedirectToAction(nameof(Manage), new { id });
    }

    [HttpGet("Attendance")]
    public async Task<IActionResult> Attendance(int? eventId, string? q, CancellationToken ct)
    {
        bool isOrganiser = IsOrganiser();
        if (!isOrganiser && !IsTrainer())
            return Forbid();

        var actorUserId = GetCurrentUserId();
        if (actorUserId <= 0)
            return Forbid();

        ViewData["Title"] = "My Events · Attendance";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "attendance";

        var vm = await _myEventsService.GetAttendancePageAsync(actorUserId, eventId, q, isOrganiser, ct);
        return View(vm);
    }

    [HttpPost("RecordAttendance")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordAttendance([FromForm] string checkInCode, [FromForm] int? eventId, CancellationToken ct)
    {
        bool isOrganiser = IsOrganiser();
        if (!isOrganiser && !IsTrainer())
            return Json(new AttendanceScanResponse { Success = false, Message = "Organiser or Trainer access required." });

        var actorUserId = GetCurrentUserId();
        if (actorUserId <= 0)
            return Json(new AttendanceScanResponse { Success = false, Message = "Organiser or Trainer access required." });

        var result = await _myEventsService.RecordAttendanceAsync(actorUserId, checkInCode, eventId, isOrganiser, ct);
        return Json(result);
    }

    [HttpGet("Reports")]
    public async Task<IActionResult> Reports(int? eventId, string? status, string? q, CancellationToken ct)
    {
        if (!IsOrganiser())
            return Forbid();

        var organiserId = GetCurrentUserId();
        if (organiserId <= 0)
            return Forbid();

        ViewData["Title"] = "My Events · Reports";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "reports";

        var vm = await _myEventsService.GetReportsAsync(organiserId, eventId, status, q, ct);
        return View(vm);
    }

    [HttpGet("Files")]
    public async Task<IActionResult> Files(int? eventId, string? q, string? status, CancellationToken ct)
    {
        bool isOrganiser = IsOrganiser();
        if (!isOrganiser && !IsTrainer())
            return Forbid();

        var actorUserId = GetCurrentUserId();
        if (actorUserId <= 0)
            return Forbid();

        if (eventId is > 0 && !await _myEventsService.CanManageEventFilesAsync(actorUserId, eventId.Value, isOrganiser, ct))
            return Forbid();

        ViewData["Title"] = "My Events · Files";
        ViewData["ActiveTab"] = "myevents";
        ViewData["MyEventsSubTab"] = "files";

        var vm = await _myEventsService.GetFilesPageAsync(
            actorUserId,
            eventId,
            q,
            isOrganiser,
            TempData["MyEventsMessage"] as string,
            TempData["MyEventsError"] as string,
            status,
            ct);

        return View(vm);
    }

    [HttpPost("UploadFile")]
    [ValidateAntiForgeryToken]
    [RequestFormLimits(MultipartBodyLengthLimit = 26_214_400)]
    public async Task<IActionResult> UploadFile(int eventId, string? title, IFormFile? file, CancellationToken ct)
    {
        bool isOrganiser = IsOrganiser();
        if (!isOrganiser && !IsTrainer())
            return Forbid();

        var actorUserId = GetCurrentUserId();
        if (actorUserId <= 0)
            return Forbid();

        if (!await _myEventsService.CanManageEventFilesAsync(actorUserId, eventId, isOrganiser, ct))
            return Forbid();

        if (file is null || file.Length <= 0)
        {
            TempData["MyEventsError"] = "Please choose a file to upload.";
            return RedirectToAction(nameof(Files), new { eventId });
        }

        if (file.Length > MaxMaterialBytes)
        {
            TempData["MyEventsError"] = "File size must not exceed 25 MB.";
            return RedirectToAction(nameof(Files), new { eventId });
        }

        var originalName = Path.GetFileName(file.FileName);
        var ext = Path.GetExtension(originalName);
        if (!string.IsNullOrWhiteSpace(ext) && BlockedMaterialExtensions.Contains(ext))
        {
            TempData["MyEventsError"] = $"File type \"{ext}\" is blocked for security reasons.";
            return RedirectToAction(nameof(Files), new { eventId });
        }

        var resolvedTitle = string.IsNullOrWhiteSpace(title)
            ? Path.GetFileNameWithoutExtension(originalName)
            : title.Trim();

        if (string.IsNullOrWhiteSpace(resolvedTitle))
            resolvedTitle = originalName;

        if (resolvedTitle.Length > 180)
            resolvedTitle = resolvedTitle[..180];

        var safeExt = string.IsNullOrWhiteSpace(ext) ? string.Empty : ext.ToLowerInvariant();
        var storedFileName = $"{Guid.NewGuid():N}{safeExt}";
        var relativeStoredPath = $"materials/{eventId}/{storedFileName}";

        var baseDir = GetMaterialsBaseDirectory();
        var eventDir = Path.Combine(baseDir, eventId.ToString());
        Directory.CreateDirectory(eventDir);

        var fullPath = Path.Combine(eventDir, storedFileName);
        await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write))
        {
            await file.CopyToAsync(target, ct);
        }

        await _myEventsService.AddEventMaterialAsync(
            actorUserId,
            eventId,
            isOrganiser,
            resolvedTitle,
            originalName,
            relativeStoredPath,
            file.ContentType,
            file.Length,
            ct);

        TempData["MyEventsMessage"] = $"File \"{resolvedTitle}\" uploaded for participants.";
        return RedirectToAction(nameof(Files), new { eventId });
    }

    [HttpGet("DownloadFile/{materialId:int}")]
    public async Task<IActionResult> DownloadFile(int materialId, CancellationToken ct)
    {
        bool isOrganiser = IsOrganiser();
        if (!isOrganiser && !IsTrainer())
            return Forbid();

        var actorUserId = GetCurrentUserId();
        if (actorUserId <= 0)
            return Forbid();

        var material = await _myEventsService.GetEventMaterialForActorAsync(actorUserId, materialId, isOrganiser, ct);
        if (material is null)
            return NotFound();

        var fullPath = ResolveSafeMaterialFullPath(material.StoredPath);
        if (fullPath is null || !System.IO.File.Exists(fullPath))
            return NotFound();

        return PhysicalFile(fullPath, "application/octet-stream", material.OriginalFileName);
    }

    [HttpPost("DeleteFile/{materialId:int}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFile(int materialId, CancellationToken ct)
    {
        bool isOrganiser = IsOrganiser();
        if (!isOrganiser && !IsTrainer())
            return Forbid();

        var actorUserId = GetCurrentUserId();
        if (actorUserId <= 0)
            return Forbid();

        var (deleted, eventId, storedPath) = await _myEventsService.DeleteEventMaterialAsync(actorUserId, materialId, isOrganiser, ct);
        if (!deleted || !eventId.HasValue)
            return NotFound();

        if (!string.IsNullOrWhiteSpace(storedPath))
        {
            var fullPath = ResolveSafeMaterialFullPath(storedPath);
            if (fullPath is not null && System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }

        TempData["MyEventsMessage"] = "File removed.";
        return RedirectToAction(nameof(Files), new { eventId = eventId.Value });
    }

    private string GetMaterialsBaseDirectory()
    {
        var contentRoot = string.IsNullOrWhiteSpace(_env.ContentRootPath)
            ? Directory.GetCurrentDirectory()
            : _env.ContentRootPath;

        return Path.GetFullPath(Path.Combine(contentRoot, "App_Data", "materials"));
    }

    private string? ResolveSafeMaterialFullPath(string relativeStoredPath)
    {
        if (string.IsNullOrWhiteSpace(relativeStoredPath))
            return null;

        var normalized = relativeStoredPath.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
        if (normalized.StartsWith($"materials{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[($"materials{Path.DirectorySeparatorChar}").Length..];
        }

        var baseDir = GetMaterialsBaseDirectory();
        var candidate = Path.GetFullPath(Path.Combine(baseDir, normalized));
        return candidate.StartsWith(baseDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? candidate
            : null;
    }

    private bool IsOrganiser() => User.IsInRole(UserRoles.Organiser);

    private bool IsTrainer() =>
        !IsOrganiser() &&
        (User.IsInRole(UserRoles.Trainer) ||
         (User.IsInRole(UserRoles.Participant) &&
          string.Equals(User.FindFirstValue(CustomClaimTypes.IsTrainer), "true", StringComparison.OrdinalIgnoreCase)));

    private int GetCurrentUserId()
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
