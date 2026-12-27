using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.Services;
using NexScholar.Web.ViewModels;

namespace NexScholar.Tests;

public class ExploreServiceTests : IAsyncLifetime
{
    private readonly string _dbName = $"NexScholar_ExploreTest_{Guid.NewGuid():N}";
    private NexScholarDbContext _db = null!;

    public async Task InitializeAsync()
    {
        var connStr = $"Server=(localdb)\\MSSQLLocalDB;Database={_dbName};Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true";
        var opts = new DbContextOptionsBuilder<NexScholarDbContext>()
            .UseSqlServer(connStr)
            .Options;

        _db = new NexScholarDbContext(opts);
        await _db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        await _db.Database.EnsureDeletedAsync();
        await _db.DisposeAsync();
    }

    [Fact]
    public async Task ExploreService_ComputesScopeTabsCategoryDropdownAndTileData()
    {
        var org = new User { FullName = "Org", Email = "org@explore.test", PasswordHash = "hash", Role = UserRoles.Organiser };
        var trainerA = new User { FullName = "Dr. Sarah Tan", Email = "sarah@explore.test", PasswordHash = "hash", Role = UserRoles.Trainer };
        var p1 = new User { FullName = "Aina", Email = "p1@explore.test", PasswordHash = "hash", Role = UserRoles.Participant };
        var p2 = new User { FullName = "Daniel", Email = "p2@explore.test", PasswordHash = "hash", Role = UserRoles.Participant };
        _db.Users.AddRange(org, trainerA, p1, p2);
        await _db.SaveChangesAsync();

        var freePhysicalOpen = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainerA.UserId,
            Title = "Scopus Writing Clinic",
            Description = "Free literature review session.",
            EventDate = DateTime.UtcNow.Date.AddDays(10),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "UTM N28",
            FeeAmount = 0m,
            Capacity = 10,
            RegistrationDeadline = DateTime.UtcNow.AddDays(8),
            Status = EventStatuses.Published
        };

        var paidOnlineFull = new Event
        {
            OrganiserId = org.UserId,
            Title = "Python Data Lab",
            Description = "Paid online coding workshop.",
            EventDate = DateTime.UtcNow.Date.AddDays(12),
            StartTime = new TimeSpan(14, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            VenueOrMeetingUrl = "Online",
            FeeAmount = 50m,
            Capacity = 1,
            RegistrationDeadline = DateTime.UtcNow.AddDays(9),
            Status = EventStatuses.Published
        };

        var closedEvent = new Event
        {
            OrganiserId = org.UserId,
            Title = "Closed Grant Clinic",
            Description = "Already closed registration.",
            EventDate = DateTime.UtcNow.Date.AddDays(14),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(13, 0, 0),
            VenueOrMeetingUrl = "Hall A",
            FeeAmount = 80m,
            Capacity = 25,
            RegistrationDeadline = DateTime.UtcNow.AddDays(-1),
            Status = EventStatuses.RegistrationClosed
        };

        var pastEvent = new Event
        {
            OrganiserId = org.UserId,
            Title = "Completed Archive Session",
            Description = "Past session.",
            EventDate = DateTime.UtcNow.Date.AddDays(-10),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "Online",
            FeeAmount = 60m,
            Capacity = 30,
            RegistrationDeadline = DateTime.UtcNow.AddDays(-12),
            Status = EventStatuses.Completed
        };

        _db.Events.AddRange(freePhysicalOpen, paidOnlineFull, closedEvent, pastEvent);
        await _db.SaveChangesAsync();

        _db.Bookings.AddRange(
            new Booking { BookingReference = "NXS-E-01", EventId = paidOnlineFull.EventId, ParticipantId = p1.UserId, Status = BookingStatuses.OnHold },
            new Booking { BookingReference = "NXS-E-02", EventId = paidOnlineFull.EventId, ParticipantId = p2.UserId, Status = BookingStatuses.Waitlisted },
            new Booking { BookingReference = "NXS-E-03", EventId = freePhysicalOpen.EventId, ParticipantId = p1.UserId, Status = BookingStatuses.Confirmed },
            new Booking { BookingReference = "NXS-E-04", EventId = freePhysicalOpen.EventId, ParticipantId = p2.UserId, Status = BookingStatuses.Expired }
        );
        await _db.SaveChangesAsync();

        var svc = new ExploreService(_db);

        // Default 'All' shows upcoming + past and accurate counts across all 5 tabs
        var all = await svc.GetEventsAsync(null, null, null, null, null, null, null, null, null, null, null);
        Assert.Equal(4, all.TotalAllCount);
        Assert.Equal(3, all.TotalUpcomingCount);
        Assert.Equal(1, all.TotalFreeCount);
        Assert.Equal(3, all.TotalPaidCount);
        Assert.Equal(1, all.TotalPastCount);
        Assert.Contains(all.ScopeTabs, t => t.Key == ExploreScopes.All && t.IsActive && t.Count == 4);
        Assert.Equal("Completed Archive Session", all.Events[^1].Title);

        // Upcoming tab excludes Past
        var upcoming = await svc.GetEventsAsync(ExploreScopes.Upcoming, null, null, null, null, null, null, null, null, null, null);
        Assert.Equal(3, upcoming.TotalMatchingCount);
        Assert.Contains(upcoming.ScopeTabs, t => t.Key == ExploreScopes.Upcoming && t.IsActive);

        // Free radio syncs to Free tab and ignores stale minFee
        var freeOnly = await svc.GetEventsAsync(null, null, ExploreFilters.Free, null, null, null, null, null, 40m, null, null);
        Assert.Single(freeOnly.Events);
        Assert.Contains(freeOnly.ScopeTabs, t => t.Key == ExploreScopes.Free && t.IsActive);
        Assert.Equal("ST", freeOnly.Events[0].TrainerInitials);

        // Paid tab via scope parameter
        var paidOnly = await svc.GetEventsAsync(ExploreScopes.Paid, null, null, null, null, null, null, null, null, null, null);
        Assert.Equal(3, paidOnly.TotalMatchingCount);
        Assert.Contains(paidOnly.ScopeTabs, t => t.Key == ExploreScopes.Paid && t.IsActive);

        // Category dropdown filter
        var byCategory = await svc.GetEventsAsync(null, null, null, null, null, "Technology & Data", null, null, null, null, null);
        Assert.Single(byCategory.Events);
        Assert.Equal("Python Data Lab", byCategory.Events[0].Title);
        Assert.Equal("Full · 1 queued", byCategory.Events[0].CapacitySummaryLabel);

        // Past tab active state
        var pastOnly = await svc.GetEventsAsync(ExploreScopes.Past, null, null, null, null, null, null, null, null, null, null);
        Assert.Single(pastOnly.Events);
        Assert.Contains(pastOnly.ScopeTabs, t => t.Key == ExploreScopes.Past && t.IsActive);
    }

    [Fact]
    public async Task GetEventDetailsAsync_ParsesSectionsFormatsCapacityAndChecksOrganizerEdit()
    {
        var org = new User { FullName = "Faculty of Computing", Email = "org2@explore.test", PasswordHash = "hash", Role = UserRoles.Organiser };
        var instructor = new User { FullName = "Dr. Amir Hakim", Email = "fac@explore.test", PasswordHash = "hash", Role = UserRoles.Trainer };
        var users = Enumerable.Range(1, 19)
            .Select(i => new User { FullName = $"Learner {i}", Email = $"l{i}@explore.test", PasswordHash = "hash", Role = UserRoles.Participant })
            .ToList();

        _db.Users.AddRange(org, instructor);
        _db.Users.AddRange(users);
        await _db.SaveChangesAsync();

        var workshop = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = instructor.UserId,
            Title = "Applied SQL Analytics",
            Description = """
                Learn practical querying patterns you can apply directly in class.
                - Write clean multi-table joins
                - Build summary reports safely

                Schedule / Agenda
                10:00 - 10:30 Intro & setup
                10:30 - 13:00 Hands-on build

                What to bring / Prerequisites
                - Laptop with SQL client installed
                """,
            EventDate = new DateTime(2027, 1, 16),
            StartTime = new TimeSpan(10, 0, 0),
            EndTime = new TimeSpan(13, 0, 0),
            VenueOrMeetingUrl = "https://zoom.us/j/secret123",
            FeeAmount = 50m,
            Capacity = 25,
            RegistrationDeadline = DateTime.UtcNow.AddDays(5),
            Status = EventStatuses.Published
        };

        var draft = new Event
        {
            OrganiserId = org.UserId,
            Title = "Hidden Draft",
            Description = "Should never be returned.",
            EventDate = new DateTime(2027, 1, 20),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(11, 0, 0),
            VenueOrMeetingUrl = "Room 1",
            FeeAmount = 0m,
            Capacity = 15,
            RegistrationDeadline = DateTime.UtcNow.AddDays(6),
            Status = EventStatuses.Draft
        };

        _db.Events.AddRange(workshop, draft);
        await _db.SaveChangesAsync();

        _db.Bookings.AddRange(users.Select((u, idx) => new Booking
        {
            BookingReference = $"NXS-D-{idx + 1:00}",
            EventId = workshop.EventId,
            ParticipantId = u.UserId,
            Status = BookingStatuses.Confirmed
        }));
        await _db.SaveChangesAsync();

        var svc = new ExploreService(_db);

        // Organizer viewer sees Edit
        var asOrganizer = await svc.GetEventDetailsAsync(workshop.EventId, org.UserId);
        Assert.NotNull(asOrganizer);
        Assert.True(asOrganizer!.CanEdit);
        Assert.Equal("Faculty of Computing", asOrganizer.OrganizerName);
        Assert.Equal("Dr. Amir Hakim", asOrganizer.InstructorName);
        Assert.Equal("Online", asOrganizer.LocationDisplay); // private URL hidden
        Assert.Equal("Sat, 16 Jan 2027", asOrganizer.EventDateLabel);
        Assert.Equal("RM 50.00", asOrganizer.PriceLabel);
        Assert.Equal("6 seats available", asOrganizer.SeatsSummaryLabel);
        Assert.Equal("76% full", asOrganizer.OccupancyPercentLabel);
        Assert.Equal("Register for seat", asOrganizer.RegisterButtonLabel);
        Assert.Equal("payment", asOrganizer.RegistrationFlow);
        Assert.Contains(asOrganizer.Tags, t => t.Label == "Paid" && t.FeeParam == ExploreFilters.Paid);
        Assert.Contains(asOrganizer.Tags, t => t.Label == "Online" && t.FormatParam == ExploreFilters.Online);
        Assert.Equal("Learn practical querying patterns you can apply directly in class.", asOrganizer.SummaryLine);
        Assert.Equal(2, asOrganizer.KeyTakeaways.Count);
        Assert.Equal(2, asOrganizer.AgendaItems.Count);
        Assert.Equal("10:00 - 10:30", asOrganizer.AgendaItems[0].TimeLabel);
        Assert.Single(asOrganizer.Prerequisites);

        // Non-organizer / anonymous viewer never sees Edit, and drafts stay hidden
        var asParticipant = await svc.GetEventDetailsAsync(workshop.EventId, users[0].UserId);
        Assert.False(asParticipant!.CanEdit);
        Assert.Null(await svc.GetEventDetailsAsync(draft.EventId, org.UserId));
    }

    [Fact]
    public async Task GetEventDetailsAsync_FullWorkshopRoutesToQueueInsteadOfPayment()
    {
        var org = new User { FullName = "Org", Email = "org-q@explore.test", PasswordHash = "hash", Role = UserRoles.Organiser };
        var p1 = new User { FullName = "P1", Email = "pq1@explore.test", PasswordHash = "hash", Role = UserRoles.Participant };
        var p2 = new User { FullName = "P2", Email = "pq2@explore.test", PasswordHash = "hash", Role = UserRoles.Participant };
        var p3 = new User { FullName = "P3", Email = "pq3@explore.test", PasswordHash = "hash", Role = UserRoles.Participant };
        _db.Users.AddRange(org, p1, p2, p3);
        await _db.SaveChangesAsync();

        var fullPaid = new Event
        {
            OrganiserId = org.UserId,
            Title = "Full Paid Bootcamp",
            Description = "Hands-on session.",
            EventDate = DateTime.UtcNow.Date.AddDays(10),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "Room C",
            FeeAmount = 50m,
            Capacity = 2,
            RegistrationDeadline = DateTime.UtcNow.AddDays(8),
            Status = EventStatuses.Published
        };

        var openFree = new Event
        {
            OrganiserId = org.UserId,
            Title = "Open Free Clinic",
            Description = "Drop-in clinic.",
            EventDate = DateTime.UtcNow.Date.AddDays(11),
            StartTime = new TimeSpan(14, 0, 0),
            EndTime = new TimeSpan(16, 0, 0),
            VenueOrMeetingUrl = "Online",
            FeeAmount = 0m,
            Capacity = 20,
            RegistrationDeadline = DateTime.UtcNow.AddDays(9),
            Status = EventStatuses.Published
        };

        _db.Events.AddRange(fullPaid, openFree);
        await _db.SaveChangesAsync();

        _db.Bookings.AddRange(
            new Booking { BookingReference = "NXS-Q-01", EventId = fullPaid.EventId, ParticipantId = p1.UserId, Status = BookingStatuses.Confirmed },
            new Booking { BookingReference = "NXS-Q-02", EventId = fullPaid.EventId, ParticipantId = p2.UserId, Status = BookingStatuses.Confirmed },
            new Booking { BookingReference = "NXS-Q-03", EventId = fullPaid.EventId, ParticipantId = p3.UserId, Status = BookingStatuses.Waitlisted }
        );
        await _db.SaveChangesAsync();

        var svc = new ExploreService(_db);

        var fullDetails = await svc.GetEventDetailsAsync(fullPaid.EventId);
        Assert.NotNull(fullDetails);
        Assert.True(fullDetails!.IsFull);
        Assert.Equal("queue-payment", fullDetails.RegistrationFlow);
        Assert.Equal("Join queue", fullDetails.RegisterButtonLabel);
        Assert.Equal("Full · 1 in queue", fullDetails.SeatsSummaryLabel);
        Assert.Equal(2, fullDetails.NextQueuePosition);
        Assert.Null(fullDetails.RegisterHelperNote);

        var freeDetails = await svc.GetEventDetailsAsync(openFree.EventId);
        Assert.NotNull(freeDetails);
        Assert.Equal("free", freeDetails!.RegistrationFlow);
    }
}