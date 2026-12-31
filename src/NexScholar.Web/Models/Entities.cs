using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace NexScholar.Web.Models;

[Table("Users")]
public class User
{
    [Key]
    public int UserId { get; set; }

    [Required, MaxLength(120)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(180)]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(256)]
    public string PasswordHash { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? PhoneNumber { get; set; }

    [Required, MaxLength(20)]
    public string Role { get; set; } = UserRoles.Participant;

    public bool IsTrainer { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Event> OrganisedEvents { get; set; } = new List<Event>();
    public ICollection<Event> TrainedEvents { get; set; } = new List<Event>();
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
}

[Table("Events")]
public class Event
{
    [Key]
    public int EventId { get; set; }

    public int OrganiserId { get; set; }
    public int? TrainerId { get; set; }

    [Required, MaxLength(180)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(2000)]
    public string Description { get; set; } = string.Empty;

    [Column(TypeName = "date")]
    public DateTime EventDate { get; set; }

    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }

    [Required, MaxLength(250)]
    public string VenueOrMeetingUrl { get; set; } = string.Empty;

    [Column(TypeName = "decimal(10,2)")]
    public decimal FeeAmount { get; set; }

    public int Capacity { get; set; }
    public DateTime RegistrationDeadline { get; set; }

    [Required, MaxLength(25)]
    public string Status { get; set; } = EventStatuses.Published;

    [MaxLength(300)]
    public string? ImageUrl { get; set; }

    public User? Organiser { get; set; }
    public User? Trainer { get; set; }
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<Payment> Payments { get; set; } = new List<Payment>();
    public ICollection<EventMaterial> Materials { get; set; } = new List<EventMaterial>();
}

[Table("Bookings")]
public class Booking
{
    [Key]
    public int BookingId { get; set; }

    [Required, MaxLength(40)]
    public string BookingReference { get; set; } = string.Empty;

    public int EventId { get; set; }
    public int ParticipantId { get; set; }

    [Required, MaxLength(25)]
    public string Status { get; set; } = BookingStatuses.Confirmed;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CheckedInAt { get; set; }

    public Event? Event { get; set; }
    public User? Participant { get; set; }
    public Feedback? Feedback { get; set; }
    public Payment? Payment { get; set; }
}

[Table("Feedbacks")]
public class Feedback
{
    [Key]
    public int FeedbackId { get; set; }

    public int BookingId { get; set; }
    public int EventId { get; set; }
    public byte Rating { get; set; }

    [MaxLength(1000)]
    public string? Comments { get; set; }

    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    public Booking? Booking { get; set; }
    public Event? Event { get; set; }
}

[Table("Notifications")]
public class Notification
{
    [Key]
    public int NotificationId { get; set; }

    public int UserId { get; set; }
    public int? EventId { get; set; }

    [Required, MaxLength(30)]
    public string Category { get; set; } = NotificationCategories.EventReminder;

    [Required, MaxLength(140)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(500)]
    public string Message { get; set; } = string.Empty;

    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User? User { get; set; }
    public Event? Event { get; set; }
}

[Table("Payments")]
public class Payment
{
    [Key]
    public int PaymentId { get; set; }

    [Required, MaxLength(40)]
    public string TransactionReference { get; set; } = string.Empty;

    public int BookingId { get; set; }
    public int EventId { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }

    [Required, MaxLength(25)]
    public string Status { get; set; } = PaymentStatuses.Success;

    public DateTime PaidAt { get; set; } = DateTime.UtcNow;
    public DateTime? RefundedAt { get; set; }

    public Booking? Booking { get; set; }
    public Event? Event { get; set; }
}

[Table("EventMaterials")]
public class EventMaterial
{
    [Key]
    public int MaterialId { get; set; }

    public int EventId { get; set; }
    public int UploadedByUserId { get; set; }

    [Required, MaxLength(180)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(260)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required, MaxLength(300)]
    public string StoredPath { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string ContentType { get; set; } = "application/octet-stream";

    public long FileSizeBytes { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    public Event? Event { get; set; }
    public User? UploadedByUser { get; set; }
}
