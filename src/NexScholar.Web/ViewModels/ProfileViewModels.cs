using System.ComponentModel.DataAnnotations;

namespace NexScholar.Web.ViewModels;

public sealed class ProfileIndexViewModel
{
    public int UserId { get; init; }
    public string FullName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string Initials { get; init; } = "NS";

    /// <summary>
    /// Active system role ("Participant" or "Organiser").
    /// Trainers are Participants with IsTrainer == true.
    /// </summary>
    public string SystemRole { get; init; } = "Participant";
    public bool IsTrainer { get; init; }
    public bool IsOrganiser { get; init; }

    /// <summary>
    /// Active mode key for the UI switcher: "participant" | "trainer" | "organiser".
    /// </summary>
    public string ActiveMode { get; init; } = "participant";

    public int TotalBookingsCount { get; init; }
    public int AttendedCount { get; init; }
    public int OrganisedEventsCount { get; init; }
    public string? StatusMessage { get; init; }

    public ProfileUpdateInputModel EditInput { get; init; } = new();
}

public sealed class ProfileUpdateInputModel
{
    [Required(ErrorMessage = "Full name is required.")]
    [StringLength(120, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Please enter a valid phone number.")]
    [StringLength(30)]
    public string? PhoneNumber { get; set; }
}
