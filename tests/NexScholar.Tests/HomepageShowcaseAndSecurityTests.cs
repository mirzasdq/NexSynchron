using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using NexScholar.Web.Data;
using NexScholar.Web.Middleware;
using NexScholar.Web.Models;
using NexScholar.Web.Services;

namespace NexScholar.Tests;

public class HomepageShowcaseAndSecurityTests : IAsyncLifetime
{
    private readonly string _dbName = $"NexScholar_HomeTest_{Guid.NewGuid():N}";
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
    public async Task HomeShowcaseService_FiltersDraftAndCancelled_MasksPii_AndCachesResults()
    {
        var org = new User { FullName = "Encik Hafiz", Email = "org@home.test", PasswordHash = "hash", Role = UserRoles.Organiser };
        var trainer = new User { FullName = "Dr. Sarah Tan", Email = "trn@home.test", PasswordHash = "hash", Role = UserRoles.Trainer };
        var participant = new User { FullName = "Nur Aina Syafiqah", Email = "secret.email@home.test", PhoneNumber = "+60199999999", PasswordHash = "hash", Role = UserRoles.Participant };
        _db.Users.AddRange(org, trainer, participant);
        await _db.SaveChangesAsync();

        var pastCompleted = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainer.UserId,
            Title = "Scopus Publishing Intensive",
            Description = "Completed research writing clinic.",
            EventDate = DateTime.UtcNow.Date.AddDays(-15),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(16, 0, 0),
            VenueOrMeetingUrl = "UTM N28",
            FeeAmount = 0m,
            Capacity = 30,
            RegistrationDeadline = DateTime.UtcNow.AddDays(-18),
            Status = EventStatuses.Completed
        };

        var upcomingPublished = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainer.UserId,
            Title = "Python Data Lab",
            Description = "Upcoming Python workshop.",
            EventDate = DateTime.UtcNow.Date.AddDays(10),
            StartTime = new TimeSpan(10, 0, 0),
            EndTime = new TimeSpan(15, 0, 0),
            VenueOrMeetingUrl = "Online",
            FeeAmount = 50m,
            Capacity = 25,
            RegistrationDeadline = DateTime.UtcNow.AddDays(8),
            Status = EventStatuses.Published
        };

        var draftEvent = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainer.UserId,
            Title = "SECRET DRAFT EVENT",
            Description = "Should never appear on public homepage.",
            EventDate = DateTime.UtcNow.Date.AddDays(5),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "Private Room",
            FeeAmount = 0m,
            Capacity = 10,
            RegistrationDeadline = DateTime.UtcNow.AddDays(3),
            Status = EventStatuses.Draft
        };

        var cancelledEvent = new Event
        {
            OrganiserId = org.UserId,
            TrainerId = trainer.UserId,
            Title = "CANCELLED EVENT",
            Description = "Should never appear on public homepage.",
            EventDate = DateTime.UtcNow.Date.AddDays(-5),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(12, 0, 0),
            VenueOrMeetingUrl = "Hall B",
            FeeAmount = 0m,
            Capacity = 10,
            RegistrationDeadline = DateTime.UtcNow.AddDays(-7),
            Status = EventStatuses.Cancelled
        };

        _db.Events.AddRange(pastCompleted, upcomingPublished, draftEvent, cancelledEvent);
        await _db.SaveChangesAsync();

        var booking = new Booking
        {
            BookingReference = "NXS-HOME-TEST-01",
            EventId = pastCompleted.EventId,
            ParticipantId = participant.UserId,
            Status = BookingStatuses.Certified
        };
        _db.Bookings.Add(booking);
        await _db.SaveChangesAsync();

        _db.Feedbacks.Add(new Feedback
        {
            BookingId = booking.BookingId,
            EventId = pastCompleted.EventId,
            Rating = 5,
            Comments = "Super practical Scopus guidance!",
            SubmittedAt = DateTime.UtcNow.AddDays(-12)
        });
        await _db.SaveChangesAsync();

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var svc = new HomeShowcaseService(_db, cache);

        var first = await svc.GetHomepageDataAsync();
        Assert.Single(first.PastWorkshops);
        Assert.Equal("Scopus Publishing Intensive", first.PastWorkshops[0].Title);
        Assert.StartsWith("/images/workshops/", first.PastWorkshops[0].ImageUrl);

        Assert.Single(first.RecommendedEvents);
        Assert.Equal("Python Data Lab", first.RecommendedEvents[0].Title);
        Assert.DoesNotContain(first.RecommendedEvents, e => e.Title.Contains("DRAFT") || e.Title.Contains("CANCELLED"));
        Assert.DoesNotContain(first.PastWorkshops, e => e.Title.Contains("DRAFT") || e.Title.Contains("CANCELLED"));

        Assert.Single(first.ParticipantReviews);
        Assert.Equal("Nur Aina S.", first.ParticipantReviews[0].ReviewerDisplayName);
        Assert.Equal("NS", first.ParticipantReviews[0].ReviewerInitials);
        Assert.DoesNotContain("secret.email", first.ParticipantReviews[0].ReviewerDisplayName);

        var second = await svc.GetHomepageDataAsync();
        Assert.Same(first, second);

        svc.InvalidateCache();
        var third = await svc.GetHomepageDataAsync();
        Assert.NotSame(first, third);
    }

    [Theory]
    [InlineData("Nur Aina Syafiqah", "Nur Aina S.", "NS")]
    [InlineData("Daniel Krishnan", "Daniel K.", "DK")]
    [InlineData("Mirza", "Mirza", "MI")]
    [InlineData("", "Verified Participant", "NS")]
    public void PrivacyHelpers_MaskDisplayNamesAndInitialsSafely(string rawName, string expectedMasked, string expectedInitials)
    {
        Assert.Equal(expectedMasked, HomeShowcaseService.FormatPrivacyDisplayName(rawName));
        Assert.Equal(expectedInitials, HomeShowcaseService.ExtractInitials(rawName));
    }

    [Fact]
    public void ResolveSafeImagePath_AlwaysReturnsWhitelistedLocalWebp()
    {
        var malicious = HomeShowcaseService.ResolveSafeImagePath("javascript:alert(1)", "http://evil.example/x.png", 99);
        Assert.StartsWith("/images/workshops/", malicious);
        Assert.EndsWith(".webp", malicious);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/Explore")]
    [InlineData("/MyBookings")]
    [InlineData("/Notifications")]
    [InlineData("/Profile")]
    public async Task SecurityHeadersMiddleware_EnforcesStrictCspOnAllRoutes(string path)
    {
        var context = new DefaultHttpContext();
        context.Request.Path = path;

        Func<Task>? onStartingCallback = null;
        var feature = new TestResponseFeature(cb => onStartingCallback = cb);
        context.Features.Set<Microsoft.AspNetCore.Http.Features.IHttpResponseFeature>(feature);

        var middleware = new SecurityHeadersMiddleware(_ => Task.CompletedTask);
        await middleware.InvokeAsync(context);

        Assert.NotNull(onStartingCallback);
        await onStartingCallback!();

        Assert.Equal("nosniff", context.Response.Headers["X-Content-Type-Options"].ToString());
        Assert.Equal("DENY", context.Response.Headers["X-Frame-Options"].ToString());
        Assert.Equal("strict-origin-when-cross-origin", context.Response.Headers["Referrer-Policy"].ToString());

        var csp = context.Response.Headers["Content-Security-Policy"].ToString();
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.Contains("object-src 'none'", csp);
        Assert.DoesNotContain("'unsafe-inline'", csp);
    }

    private sealed class TestResponseFeature : Microsoft.AspNetCore.Http.Features.IHttpResponseFeature
    {
        private readonly Action<Func<Task>> _capture;
        public TestResponseFeature(Action<Func<Task>> capture) => _capture = capture;

        public int StatusCode { get; set; } = 200;
        public string? ReasonPhrase { get; set; }
        public IHeaderDictionary Headers { get; set; } = new HeaderDictionary();
        public Stream Body { get; set; } = Stream.Null;
        public bool HasStarted => false;

        public void OnStarting(Func<object, Task> callback, object state) => _capture(() => callback(state));
        public void OnCompleted(Func<object, Task> callback, object state) { }
    }
}
