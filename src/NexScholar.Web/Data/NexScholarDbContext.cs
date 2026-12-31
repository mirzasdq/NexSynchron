using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Models;

namespace NexScholar.Web.Data;

public sealed class NexScholarDbContext : DbContext
{
    public NexScholarDbContext(DbContextOptions<NexScholarDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<EventMaterial> EventMaterials => Set<EventMaterial>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(u => u.Email).IsUnique();
        });

        modelBuilder.Entity<Event>(e =>
        {
            e.Property(x => x.FeeAmount).HasPrecision(10, 2);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Events_FeeAmount", "[FeeAmount] >= 0");
                t.HasCheckConstraint("CK_Events_Capacity", "[Capacity] > 0");
            });
            e.HasOne(x => x.Organiser)
                .WithMany(u => u.OrganisedEvents)
                .HasForeignKey(x => x.OrganiserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Trainer)
                .WithMany(u => u.TrainedEvents)
                .HasForeignKey(x => x.TrainerId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Booking>(e =>
        {
            e.HasIndex(x => x.BookingReference).IsUnique();
            e.HasIndex(x => new { x.EventId, x.ParticipantId })
                .IsUnique()
                .HasDatabaseName("UQ_Bookings_ActivePerUserEvent")
                .HasFilter("[Status] IN ('OnHold','Confirmed','Waitlisted','Attended','Certified')");
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.Bookings)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Participant)
                .WithMany(u => u.Bookings)
                .HasForeignKey(x => x.ParticipantId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Feedback>(e =>
        {
            e.HasIndex(x => x.BookingId).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Feedbacks_Rating", "[Rating] BETWEEN 1 AND 5"));
            e.HasOne(x => x.Booking)
                .WithOne(b => b.Feedback)
                .HasForeignKey<Feedback>(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Event)
                .WithMany()
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Notification>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
            e.HasOne(x => x.User)
                .WithMany(u => u.Notifications)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Event)
                .WithMany()
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Payment>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(10, 2);
            e.HasIndex(x => x.TransactionReference).IsUnique();
            e.HasIndex(x => x.BookingId).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Payments_Amount", "[Amount] >= 0"));
            e.HasOne(x => x.Booking)
                .WithOne(b => b.Payment)
                .HasForeignKey<Payment>(x => x.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.Payments)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<EventMaterial>(e =>
        {
            e.HasIndex(x => new { x.EventId, x.UploadedAt });
            e.HasOne(x => x.Event)
                .WithMany(ev => ev.Materials)
                .HasForeignKey(x => x.EventId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.UploadedByUser)
                .WithMany()
                .HasForeignKey(x => x.UploadedByUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
