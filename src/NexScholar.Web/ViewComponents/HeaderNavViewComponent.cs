using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.Services;
using NexScholar.Web.ViewModels;

namespace NexScholar.Web.ViewComponents;

public sealed class HeaderNavViewComponent : ViewComponent
{
    private readonly NexScholarDbContext _db;

    public HeaderNavViewComponent(NexScholarDbContext db)
    {
        _db = db;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var activeTab = ViewData["ActiveTab"] as string ?? "home";
        int unreadCount = 0;
        string initials = string.Empty;
        bool isOrganiser = false;
        bool isTrainer = false;

        if (HttpContext.User.Identity?.IsAuthenticated == true)
        {
            var rawId = HttpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(rawId, out var userId) && userId > 0)
            {
                unreadCount = await _db.Notifications
                    .AsNoTracking()
                    .CountAsync(n => n.UserId == userId && !n.IsRead, HttpContext.RequestAborted);
            }

            initials = HomeShowcaseService.ExtractInitials(HttpContext.User.Identity.Name);
            isOrganiser = HttpContext.User.IsInRole(UserRoles.Organiser);
            isTrainer = !isOrganiser &&
                        (HttpContext.User.IsInRole(UserRoles.Trainer) ||
                         string.Equals(
                             HttpContext.User.FindFirstValue(CustomClaimTypes.IsTrainer),
                             "true",
                             StringComparison.OrdinalIgnoreCase));
        }

        return View(new HeaderNavViewModel
        {
            ActiveTab = activeTab.ToLowerInvariant(),
            UnreadNotificationsCount = unreadCount,
            Initials = initials,
            IsOrganiser = isOrganiser,
            IsTrainer = isTrainer
        });
    }
}
