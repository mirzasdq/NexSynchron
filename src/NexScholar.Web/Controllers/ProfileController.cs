using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.Services;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.Controllers;

public sealed class ProfileController : Controller
{
    private readonly NexScholarDbContext _db;

    public ProfileController(NexScholarDbContext db)
    {
        _db = db;
    }

    [HttpGet("/Profile")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Profile";
        ViewData["ActiveTab"] = "profile";

        var vm = await BuildProfileViewModelAsync(TempData["ProfileMessage"] as string, ct);
        return View(vm);
    }

    [HttpPost("/Profile/SwitchRole")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SwitchRole(string mode, CancellationToken ct)
    {
        var normalized = (mode ?? string.Empty).Trim().ToLowerInvariant();
        if (normalized is not ("participant" or "trainer" or "organiser"))
        {
            TempData["ProfileMessage"] = "Unsupported profile category selected.";
            return RedirectToAction(nameof(Index));
        }

        User? targetUser;
        bool isTrainerLabel = false;

        if (normalized == "organiser")
        {
            targetUser = await _db.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRoles.Organiser && u.IsActive)
                .OrderBy(u => u.UserId)
                .FirstOrDefaultAsync(ct);
        }
        else
        {
            targetUser = await _db.Users
                .AsNoTracking()
                .Where(u => u.Role == UserRoles.Participant && u.IsActive)
                .OrderBy(u => u.UserId)
                .FirstOrDefaultAsync(ct);
            isTrainerLabel = normalized == "trainer";
        }

        if (targetUser is null)
        {
            TempData["ProfileMessage"] = "No seeded account found for the selected category.";
            return RedirectToAction(nameof(Index));
        }

        await SignInUserAsync(targetUser, isTrainerLabel);

        TempData["ProfileMessage"] = normalized switch
        {
            "organiser" => $"Switched active profile to Organiser ({targetUser.FullName}). My Events is now available in the navigation bar.",
            "trainer" => $"Switched active profile to Participant with Trainer label ({targetUser.FullName}).",
            _ => $"Switched active profile to Participant ({targetUser.FullName})."
        };

        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/Profile/Update")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update([Bind(Prefix = "EditInput")] ProfileUpdateInputModel input, CancellationToken ct)
    {
        ViewData["Title"] = "Profile";
        ViewData["ActiveTab"] = "profile";

        var currentUser = await ResolveCurrentUserEntityAsync(trackChanges: true, ct);
        if (currentUser is null)
        {
            TempData["ProfileMessage"] = "Profile record could not be found.";
            return RedirectToAction(nameof(Index));
        }

        if (!ModelState.IsValid)
        {
            var invalidVm = await BuildProfileViewModelAsync(null, ct);
            invalidVm = new ProfileIndexViewModel
            {
                UserId = invalidVm.UserId,
                FullName = invalidVm.FullName,
                Email = invalidVm.Email,
                PhoneNumber = invalidVm.PhoneNumber,
                Initials = invalidVm.Initials,
                SystemRole = invalidVm.SystemRole,
                IsTrainer = invalidVm.IsTrainer,
                IsOrganiser = invalidVm.IsOrganiser,
                ActiveMode = invalidVm.ActiveMode,
                TotalBookingsCount = invalidVm.TotalBookingsCount,
                AttendedCount = invalidVm.AttendedCount,
                OrganisedEventsCount = invalidVm.OrganisedEventsCount,
                EditInput = input
            };
            return View("Index", invalidVm);
        }

        currentUser.FullName = input.FullName.Trim();
        currentUser.PhoneNumber = string.IsNullOrWhiteSpace(input.PhoneNumber) ? null : input.PhoneNumber.Trim();
        await _db.SaveChangesAsync(ct);

        bool isTrainer = currentUser.IsTrainer ||
                         string.Equals(User.FindFirstValue(CustomClaimTypes.IsTrainer), "true", StringComparison.OrdinalIgnoreCase);

        if (User.Identity?.IsAuthenticated == true)
        {
            await SignInUserAsync(currentUser, isTrainer);
        }

        TempData["ProfileMessage"] = "Profile details updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("/Profile/AccessDenied")]
    public IActionResult AccessDenied()
    {
        ViewData["Title"] = "Organiser Access Required";
        ViewData["ActiveTab"] = "profile";
        Response.StatusCode = StatusCodes.Status403Forbidden;
        return View();
    }

    private async Task SignInUserAsync(User user, bool isTrainerLabel)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new(CustomClaimTypes.IsTrainer, (user.IsTrainer || isTrainerLabel) ? "true" : "false")
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddDays(7)
            });
    }

    private async Task<User?> ResolveCurrentUserEntityAsync(bool trackChanges, CancellationToken ct)
    {
        var rawId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (int.TryParse(rawId, out var userId) && userId > 0)
        {
            var query = trackChanges ? _db.Users : _db.Users.AsNoTracking();
            var match = await query.FirstOrDefaultAsync(u => u.UserId == userId, ct);
            if (match is not null)
                return match;
        }

        var fallbackQuery = trackChanges ? _db.Users : _db.Users.AsNoTracking();
        return await fallbackQuery
            .Where(u => u.Role == UserRoles.Participant && u.IsActive)
            .OrderBy(u => u.UserId)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<ProfileIndexViewModel> BuildProfileViewModelAsync(string? statusMessage, CancellationToken ct)
    {
        var user = await ResolveCurrentUserEntityAsync(trackChanges: false, ct);
        if (user is null)
        {
            return new ProfileIndexViewModel { StatusMessage = statusMessage };
        }

        bool isOrganiser = string.Equals(user.Role, UserRoles.Organiser, StringComparison.OrdinalIgnoreCase);
        bool isTrainer = !isOrganiser && (user.IsTrainer ||
            string.Equals(User.FindFirstValue(CustomClaimTypes.IsTrainer), "true", StringComparison.OrdinalIgnoreCase));

        string activeMode = isOrganiser ? "organiser" : (isTrainer ? "trainer" : "participant");

        var totalBookings = await _db.Bookings
            .AsNoTracking()
            .CountAsync(b => b.ParticipantId == user.UserId && b.Status != BookingStatuses.Cancelled && b.Status != BookingStatuses.Expired, ct);

        var attendedCount = await _db.Bookings
            .AsNoTracking()
            .CountAsync(b => b.ParticipantId == user.UserId && (b.Status == BookingStatuses.Attended || b.Status == BookingStatuses.Certified), ct);

        var organisedCount = isOrganiser
            ? await _db.Events.AsNoTracking().CountAsync(e => e.OrganiserId == user.UserId, ct)
            : 0;

        return new ProfileIndexViewModel
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            Initials = HomeShowcaseService.ExtractInitials(user.FullName),
            SystemRole = user.Role,
            IsTrainer = isTrainer,
            IsOrganiser = isOrganiser,
            ActiveMode = activeMode,
            TotalBookingsCount = totalBookings,
            AttendedCount = attendedCount,
            OrganisedEventsCount = organisedCount,
            StatusMessage = statusMessage,
            EditInput = new ProfileUpdateInputModel
            {
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber
            }
        };
    }
}
