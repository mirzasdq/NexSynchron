using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NexScholar.Web.Controllers;
using NexScholar.Web.Data;
using NexScholar.Web.Models;
using NexScholar.Web.Services;
using NexScholar.Web.ViewModels;

namespace NexScholar.Tests;

public class ProfileAndMyEventsTests : IAsyncLifetime
{
    private readonly string _dbName = $"NexScholar_MyEventsTest_{Guid.NewGuid():N}";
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
    public async Task MyEventsController_RequiresAuthAndBlocksNonOrganiserFromOverviewEventsCreateReports()
    {
        var authAttr = typeof(MyEventsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>()
            .FirstOrDefault();

        Assert.NotNull(authAttr);

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new MyEventsService(_db, new HomeShowcaseService(_db, cache));
        var controller = new MyEventsController(svc, new FakeWebHostEnvironment());

        var trainerIdentity = new ClaimsIdentity(new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "99"),
            new Claim(ClaimTypes.Role, UserRoles.Participant),
            new Claim(CustomClaimTypes.IsTrainer, "true")
        }, "TestAuth");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(trainerIdentity) }
        };

        Assert.IsType<ForbidResult>(await controller.Overview(CancellationToken.None));
        Assert.IsType<ForbidResult>(await controller.Events(null, null, CancellationToken.None));
        Assert.IsType<ForbidResult>(await controller.Create(CancellationToken.None));
        Assert.IsType<ForbidResult>(await controller.Reports(null, null, null, CancellationToken.None));
    }

    private sealed class FakeWebHostEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "NexScholar.Web";
        public Microsoft.Extensions.FileProviders.IFileProvider WebRootFileProvider { get; set; } = null!;
        public string WebRootPath { get; set; } = Path.GetTempPath();
        public string EnvironmentName { get; set; } = "Testing";
        public string ContentRootPath { get; set; } = Path.GetTempPath();
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }

    [Fact]
    public async Task MyEventsService_CreatesFreeEventWithoutTrainer_AndInvalidatesShowcaseCache()
    {
        var organiser = new User { FullName = "Org One", Email = "org1@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var participant = new User { FullName = "Part One", Email = "part1@test.my", PasswordHash = "hash", Role = UserRoles.Participant, IsTrainer = false };
        _db.Users.AddRange(organiser, participant);
        await _db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var showcase = new HomeShowcaseService(_db, cache);

        // No participants have IsTrainer == true yet
        var myEvents = new MyEventsService(_db, showcase);
        var trainers = await myEvents.GetTrainerSelectListAsync(null);
        Assert.Empty(trainers);

        var input = new EventFormInputModel
        {
            Title = "Open Thesis Writing Lab",
            Description = "Hands-on research writing workshop open to all postgraduate scholars.",
            EventDate = DateTime.UtcNow.Date.AddDays(15),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "UTM N28",
            RegistrationDeadline = DateTime.UtcNow.AddDays(10),
            TrainerId = null,
            Capacity = 40,
            FeeAmount = 0m,
            Status = EventStatuses.Published
        };

        int createdId = await myEvents.CreateEventAsync(organiser.UserId, input, "/uploads/events/sample.webp");
        Assert.True(createdId > 0);

        var created = await _db.Events.FirstAsync(e => e.EventId == createdId);
        Assert.Null(created.TrainerId);
        Assert.Equal(0m, created.FeeAmount);
        Assert.Equal("/uploads/events/sample.webp", created.ImageUrl);

        var homeData = await showcase.GetHomepageDataAsync();
        Assert.Contains(homeData.RecommendedEvents, e => e.EventId == createdId && e.IsFree && e.ImageUrl == "/uploads/events/sample.webp");
    }

    [Fact]
    public async Task MyEventsService_AttendanceAndReports_ScopeToOrganiserAndUpdateCheckIn()
    {
        var org1 = new User { FullName = "Organiser One", Email = "o1@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var org2 = new User { FullName = "Organiser Two", Email = "o2@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var participant = new User { FullName = "Aina", Email = "aina@test.my", PasswordHash = "hash", Role = UserRoles.Participant };
        _db.Users.AddRange(org1, org2, participant);
        await _db.SaveChangesAsync();

        var ev1 = new Event
        {
            OrganiserId = org1.UserId,
            Title = "Org1 Paid Workshop",
            Description = "Paid hands-on workshop.",
            EventDate = DateTime.UtcNow.Date.AddDays(7),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            VenueOrMeetingUrl = "Hall A",
            FeeAmount = 85m,
            Capacity = 20,
            RegistrationDeadline = DateTime.UtcNow.AddDays(5),
            Status = EventStatuses.Published
        };
        var ev2 = new Event
        {
            OrganiserId = org2.UserId,
            Title = "Org2 Other Workshop",
            Description = "Belongs to another organiser.",
            EventDate = DateTime.UtcNow.Date.AddDays(9),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            VenueOrMeetingUrl = "Hall B",
            FeeAmount = 60m,
            Capacity = 20,
            RegistrationDeadline = DateTime.UtcNow.AddDays(5),
            Status = EventStatuses.Published
        };
        _db.Events.AddRange(ev1, ev2);
        await _db.SaveChangesAsync();

        var b1 = new Booking
        {
            BookingReference = "NXS-QR-1001",
            EventId = ev1.EventId,
            ParticipantId = participant.UserId,
            Status = BookingStatuses.Confirmed
        };
        var b2 = new Booking
        {
            BookingReference = "NXS-QR-2002",
            EventId = ev2.EventId,
            ParticipantId = participant.UserId,
            Status = BookingStatuses.Confirmed
        };
        _db.Bookings.AddRange(b1, b2);
        await _db.SaveChangesAsync();

        _db.Payments.Add(new Payment
        {
            TransactionReference = "NP-9001",
            BookingId = b1.BookingId,
            EventId = ev1.EventId,
            Amount = 85m,
            Status = PaymentStatuses.Success,
            PaidAt = DateTime.UtcNow.AddDays(-1)
        });
        _db.Payments.Add(new Payment
        {
            TransactionReference = "NP-9002",
            BookingId = b2.BookingId,
            EventId = ev2.EventId,
            Amount = 60m,
            Status = PaymentStatuses.Success,
            PaidAt = DateTime.UtcNow.AddDays(-1)
        });
        await _db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new MyEventsService(_db, new HomeShowcaseService(_db, cache));

        // Org1 cannot check in Org2's booking
        var crossOrgAttempt = await svc.RecordAttendanceAsync(org1.UserId, "NXS-QR-2002", null);
        Assert.False(crossOrgAttempt.Success);

        // Org1 can check in their own booking
        var scanResult = await svc.RecordAttendanceAsync(org1.UserId, "NXS-QR-1001", null);
        Assert.True(scanResult.Success);
        Assert.NotNull(scanResult.Record);
        Assert.Equal("NXS-QR-1001", scanResult.Record!.BookingReference);

        var updatedBooking = await _db.Bookings.FirstAsync(b => b.BookingId == b1.BookingId);
        Assert.Equal(BookingStatuses.Attended, updatedBooking.Status);
        Assert.NotNull(updatedBooking.CheckedInAt);

        // Reports outside event block returns event blocks for Org1 only (without dumping all transactions)
        var reportOutside = await svc.GetReportsAsync(org1.UserId, null, "All");
        Assert.Null(reportOutside.SelectedEvent);
        Assert.Single(reportOutside.EventBlocks);
        Assert.Empty(reportOutside.Payments);
        Assert.Equal(ev1.EventId, reportOutside.EventBlocks[0].EventId);
        Assert.Equal(1, reportOutside.EventBlocks[0].TransactionCount);
        Assert.Equal(85m, reportOutside.EventBlocks[0].TotalReceived);
        Assert.Equal(85m, reportOutside.Summary.TotalReceived);
        Assert.Equal(85m, reportOutside.Summary.NetRevenue);

        // Reports inside event block returns only that event's payment transactions
        var reportInside = await svc.GetReportsAsync(org1.UserId, ev1.EventId, "All");
        Assert.NotNull(reportInside.SelectedEvent);
        Assert.Single(reportInside.Payments);
        Assert.Equal("NP-9001", reportInside.Payments[0].TransactionReference);
        Assert.Equal(85m, reportInside.Summary.TotalReceived);
    }

    [Fact]
    public async Task MyEventsService_OverviewLimitsToSixMostRecentEvents_AndAttendanceSplitsCheckedInAndPending()
    {
        var org = new User { FullName = "Organiser Main", Email = "orgmain@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var p1 = new User { FullName = "Aina Syafiqah", Email = "p1@test.my", PasswordHash = "hash", Role = UserRoles.Participant };
        var p2 = new User { FullName = "Daniel Krishnan", Email = "p2@test.my", PasswordHash = "hash", Role = UserRoles.Participant };
        _db.Users.AddRange(org, p1, p2);
        await _db.SaveChangesAsync();

        var createdEvents = new List<Event>();
        for (int i = 1; i <= 7; i++)
        {
            createdEvents.Add(new Event
            {
                OrganiserId = org.UserId,
                Title = $"Workshop {i}",
                Description = "Workshop description.",
                EventDate = DateTime.UtcNow.Date.AddDays(i),
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                VenueOrMeetingUrl = "Room 1",
                FeeAmount = 0m,
                Capacity = 30,
                RegistrationDeadline = DateTime.UtcNow.AddDays(i - 1),
                Status = EventStatuses.Published
            });
        }
        _db.Events.AddRange(createdEvents);
        await _db.SaveChangesAsync();

        var targetEvent = createdEvents[6]; // Workshop 7
        _db.Bookings.AddRange(
            new Booking
            {
                BookingReference = "NXS-ATT-01",
                EventId = targetEvent.EventId,
                ParticipantId = p1.UserId,
                Status = BookingStatuses.Attended,
                CheckedInAt = DateTime.UtcNow.AddMinutes(-15)
            },
            new Booking
            {
                BookingReference = "NXS-ATT-02",
                EventId = targetEvent.EventId,
                ParticipantId = p2.UserId,
                Status = BookingStatuses.Confirmed
            });
        await _db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new MyEventsService(_db, new HomeShowcaseService(_db, cache));

        // Overview limits to 6 most recent events and flags HasMoreEvents
        var overview = await svc.GetOverviewAsync(org.UserId, null);
        Assert.Equal(6, overview.Events.Count);
        Assert.Equal(7, overview.TotalEventsCount);
        Assert.True(overview.HasMoreEvents);
        Assert.Equal("Workshop 7", overview.Events[0].Title);

        // Attendance outside event block returns event blocks
        var outside = await svc.GetAttendancePageAsync(org.UserId, null, null);
        Assert.Null(outside.SelectedEvent);
        Assert.Equal(7, outside.EventBlocks.Count);

        // Searching event blocks outside filters matching events
        var filteredOutside = await svc.GetAttendancePageAsync(org.UserId, null, "Workshop 7");
        Assert.Single(filteredOutside.EventBlocks);
        Assert.Equal("Workshop 7", filteredOutside.EventBlocks[0].Title);

        // Attendance inside event block splits CheckedIn (top) vs Pending (bottom)
        var inside = await svc.GetAttendancePageAsync(org.UserId, targetEvent.EventId, null);
        Assert.NotNull(inside.SelectedEvent);
        Assert.Single(inside.CheckedInAttendees);
        Assert.Equal("Aina Syafiqah", inside.CheckedInAttendees[0].ParticipantName);
        Assert.NotNull(inside.CheckedInAttendees[0].CheckedInTimeLabel);
        Assert.Single(inside.PendingAttendees);
        Assert.Equal("Daniel Krishnan", inside.PendingAttendees[0].ParticipantName);
    }

    [Fact]
    public async Task MyEventsService_StructuredEventForm_MatchesExploreDetailsAndRoundTripsOnEdit()
    {
        var org = new User { FullName = "Organiser Studio", Email = "orgstudio@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var trainer = new User { FullName = "Aina Trainer", Email = "ainatrainer@test.my", PasswordHash = "hash", Role = UserRoles.Participant, IsTrainer = true };
        _db.Users.AddRange(org, trainer);
        await _db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var myEvents = new MyEventsService(_db, new HomeShowcaseService(_db, cache));
        var explore = new ExploreService(_db);

        var input = new EventFormInputModel
        {
            Title = "Cloud Pipeline Automation Workshop",
            Category = "Technology & Data",
            Format = "Online",
            VenueOrMeetingUrl = "https://zoom.us/j/123456",
            SummaryLine = "Master automated deployment workflows in three hours.",
            AboutDescription = "Hands-on lab walking through CI/CD pipelines and container builds.",
            KeyTakeawaysText = "Build clean pipeline workflows\nAutomate test gates",
            TentativeSlots = new List<TentativeSlotInputModel>
            {
                new() { TimeRange = "09:00 AM - 09:30 AM", Activity = "Lobby & Environment Setup" },
                new() { TimeRange = "09:30 AM - 12:00 PM", Activity = "Hands-on Pipeline Lab" }
            },
            PrerequisitesText = "Laptop with Docker installed",
            EventDate = DateTime.UtcNow.Date.AddDays(20),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            RegistrationDeadline = DateTime.UtcNow.AddDays(18),
            TrainerId = trainer.UserId,
            Capacity = 35,
            FeeAmount = 45m,
            Status = EventStatuses.Published
        };

        int id = await myEvents.CreateEventAsync(org.UserId, input, null);

        var details = await explore.GetEventDetailsAsync(id, org.UserId);
        Assert.NotNull(details);
        Assert.Equal("Technology & Data", details!.Category);
        Assert.True(details.IsOnline);
        Assert.Equal("Master automated deployment workflows in three hours.", details.SummaryLine);
        Assert.Contains("Hands-on lab walking through CI/CD pipelines and container builds.", details.AboutParagraphs);
        Assert.DoesNotContain(details.AboutParagraphs, p => p.Contains("[Category:"));
        Assert.Equal(2, details.KeyTakeaways.Count);
        Assert.Equal(2, details.AgendaItems.Count);
        Assert.Equal("Lobby & Environment Setup", details.AgendaItems[0].Activity);
        Assert.Single(details.Prerequisites);
        Assert.Equal("Laptop with Docker installed", details.Prerequisites[0]);
        Assert.Equal("Aina Trainer", details.InstructorName);
        Assert.True(details.CanEdit);

        var editModel = await myEvents.GetEventForEditAsync(org.UserId, id);
        Assert.NotNull(editModel);
        Assert.Equal("Technology & Data", editModel!.Category);
        Assert.Equal("Online", editModel.Format);
        Assert.Equal("Master automated deployment workflows in three hours.", editModel.SummaryLine);
        Assert.Equal(2, editModel.TentativeSlots.Count);
        Assert.Contains("Laptop with Docker installed", editModel.PrerequisitesText);
    }

    [Fact]
    public async Task MyEventsService_TrainerAttendance_ScopedOnlyToAssignedEvents()
    {
        var org = new User { FullName = "Organiser", Email = "orgtrn@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var trainerA = new User { FullName = "Trainer A", Email = "ta@test.my", PasswordHash = "hash", Role = UserRoles.Participant, IsTrainer = true };
        var trainerB = new User { FullName = "Trainer B", Email = "tb@test.my", PasswordHash = "hash", Role = UserRoles.Participant, IsTrainer = true };
        var participant = new User { FullName = "Learner One", Email = "learn1@test.my", PasswordHash = "hash", Role = UserRoles.Participant };
        _db.Users.AddRange(org, trainerA, trainerB, participant);
        await _db.SaveChangesAsync();

        var evA = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainerA.UserId,
            Title = "Assigned To Trainer A",
            Description = "Event A",
            EventDate = DateTime.UtcNow.Date.AddDays(5),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "Room A",
            FeeAmount = 0m,
            Capacity = 20,
            RegistrationDeadline = DateTime.UtcNow.AddDays(4),
            Status = EventStatuses.Published
        };
        var evB = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainerB.UserId,
            Title = "Assigned To Trainer B",
            Description = "Event B",
            EventDate = DateTime.UtcNow.Date.AddDays(6),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "Room B",
            FeeAmount = 0m,
            Capacity = 20,
            RegistrationDeadline = DateTime.UtcNow.AddDays(5),
            Status = EventStatuses.Published
        };
        _db.Events.AddRange(evA, evB);
        await _db.SaveChangesAsync();

        _db.Bookings.AddRange(
            new Booking { BookingReference = "NXS-TRN-01", EventId = evA.EventId, ParticipantId = participant.UserId, Status = BookingStatuses.Confirmed },
            new Booking { BookingReference = "NXS-TRN-02", EventId = evB.EventId, ParticipantId = participant.UserId, Status = BookingStatuses.Confirmed });
        await _db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new MyEventsService(_db, new HomeShowcaseService(_db, cache));

        var trainerAPage = await svc.GetAttendancePageAsync(trainerA.UserId, null, null, isOrganiser: false);
        Assert.Single(trainerAPage.EventBlocks);
        Assert.Equal("Assigned To Trainer A", trainerAPage.EventBlocks[0].Title);

        var forbiddenScan = await svc.RecordAttendanceAsync(trainerA.UserId, "NXS-TRN-02", null, isOrganiser: false);
        Assert.False(forbiddenScan.Success);

        var validScan = await svc.RecordAttendanceAsync(trainerA.UserId, "NXS-TRN-01", null, isOrganiser: false);
        Assert.True(validScan.Success);
    }

    [Fact]
    public async Task MyEventsService_FilesTab_AllowsOrganiserAndAssignedTrainer_BlocksOtherTrainerAndOtherOrganiser()
    {
        var org = new User { FullName = "Org Files", Email = "orgfiles@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var org2 = new User { FullName = "Org Two", Email = "org2files@test.my", PasswordHash = "hash", Role = UserRoles.Organiser };
        var trainerA = new User { FullName = "Trainer Alpha", Email = "tafiles@test.my", PasswordHash = "hash", Role = UserRoles.Participant, IsTrainer = true };
        var trainerB = new User { FullName = "Trainer Beta", Email = "tbfiles@test.my", PasswordHash = "hash", Role = UserRoles.Participant, IsTrainer = true };
        _db.Users.AddRange(org, org2, trainerA, trainerB);
        await _db.SaveChangesAsync();

        var evA = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainerA.UserId,
            Title = "Slides Workshop",
            Description = "Workshop with materials.",
            EventDate = DateTime.UtcNow.Date.AddDays(5),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "UTM N28",
            FeeAmount = 0m,
            Capacity = 25,
            RegistrationDeadline = DateTime.UtcNow.AddDays(4),
            Status = EventStatuses.Published
        };
        var evCompleted = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainerA.UserId,
            Title = "Past Archive Workshop",
            Description = "Completed event.",
            EventDate = DateTime.UtcNow.Date.AddDays(-5),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "Online",
            FeeAmount = 0m,
            Capacity = 25,
            RegistrationDeadline = DateTime.UtcNow.AddDays(-6),
            Status = EventStatuses.Completed
        };
        _db.Events.AddRange(evA, evCompleted);
        await _db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new MyEventsService(_db, new HomeShowcaseService(_db, cache));

        // Another organiser cannot manage, upload, or view files on org1's event
        Assert.False(await svc.CanManageEventFilesAsync(org2.UserId, evA.EventId, isOrganiser: true));
        Assert.Null(await svc.AddEventMaterialAsync(org2.UserId, evA.EventId, isOrganiser: true, "Other", "other.pdf", "materials/1/o.pdf", "application/pdf", 120));

        // Trainer B (not assigned to evA) cannot manage or upload files for evA
        Assert.False(await svc.CanManageEventFilesAsync(trainerB.UserId, evA.EventId, isOrganiser: false));
        var deniedInsert = await svc.AddEventMaterialAsync(trainerB.UserId, evA.EventId, isOrganiser: false, "Hack", "hack.pdf", "materials/1/h.pdf", "application/pdf", 120);
        Assert.Null(deniedInsert);

        // Trainer A (assigned) can upload files
        var materialId = await svc.AddEventMaterialAsync(trainerA.UserId, evA.EventId, isOrganiser: false, "Week 1 Slides", "slides.pdf", "materials/1/s.pdf", "application/pdf", 2048);
        Assert.NotNull(materialId);

        // Organiser of evA sees both events and can filter by status
        var orgAllBlocks = await svc.GetFilesPageAsync(org.UserId, null, null, isOrganiser: true);
        Assert.Equal(2, orgAllBlocks.EventBlocks.Count);

        var orgPublishedOnly = await svc.GetFilesPageAsync(org.UserId, null, null, isOrganiser: true, statusFilter: EventStatuses.Published);
        Assert.Single(orgPublishedOnly.EventBlocks);
        Assert.Equal(evA.EventId, orgPublishedOnly.EventBlocks[0].EventId);
        Assert.Equal(1, orgPublishedOnly.EventBlocks[0].FileCount);

        var orgInside = await svc.GetFilesPageAsync(org.UserId, evA.EventId, null, isOrganiser: true);
        Assert.Single(orgInside.Files);
        Assert.Equal("Week 1 Slides", orgInside.Files[0].Title);
        Assert.Equal("PDF", orgInside.Files[0].FileExtensionLabel);

        // Trainer B and Org2 still cannot fetch or delete material
        Assert.Null(await svc.GetEventMaterialForActorAsync(trainerB.UserId, materialId!.Value, isOrganiser: false));
        Assert.Null(await svc.GetEventMaterialForActorAsync(org2.UserId, materialId.Value, isOrganiser: true));

        // Organiser deletes material
        var (deleted, deletedEventId, storedPath) = await svc.DeleteEventMaterialAsync(org.UserId, materialId.Value, isOrganiser: true);
        Assert.True(deleted);
        Assert.Equal(evA.EventId, deletedEventId);
        Assert.Equal("materials/1/s.pdf", storedPath);
    }

    [Fact]
    public void HomeShowcaseService_RejectsUnsafeCustomImagePath()
    {
        var traversal = HomeShowcaseService.ResolveSafeImagePath("/uploads/events/../../etc/passwd", "Python", "Data", 0);
        Assert.Equal("/images/workshops/python.webp", traversal);

        var external = HomeShowcaseService.ResolveSafeImagePath("https://evil.example/img.png", "Research", "Scopus", 0);
        Assert.Equal("/images/workshops/research.webp", external);
    }
}
