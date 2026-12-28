using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NexScholar.Web.Models;

namespace NexScholar.Web.Data;

public static class DatabaseSeeder
{
    public static async Task SeedAsync(NexScholarDbContext db)
    {
        await db.Database.EnsureCreatedAsync();
        await EnsureSchemaUpToDateAsync(db);

        if (!await db.Events.AnyAsync())
        {
            await SeedInitialEventsAndUsersAsync(db);
        }

        await SeedMissingPaymentsAndCheckInsAsync(db);

        await SeedTestAccountsAsync(db);
    }
private static async Task SeedTestAccountsAsync(NexScholarDbContext db)
    {
        static string HashPassword(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return $"PBKDF2$100000${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
        }

        var testAccounts = new (string FullName, string Email, string Password, string Role)[]
        {
        ("NexScholar Admin", "admin@nexscholar.test", "Admin@Nex2026!", UserRoles.Administrator),
        ("Dr. Aina Organiser", "organiser@nexscholar.test", "Organiser@Nex2026!", UserRoles.Organiser),
        ("Dr. Sarah Tan", "trainer@nexscholar.test", "Trainer@Nex2026!", UserRoles.Trainer),
        ("Aliff Researcher", "participant@nexscholar.test", "Participant@Nex2026!", UserRoles.Participant)
        };

        foreach (var acc in testAccounts)
        {
            var normalizedEmail = acc.Email.Trim().ToLowerInvariant();
            var exists = await db.Users.AnyAsync(u => u.Email.ToLower() == normalizedEmail);
            if (!exists)
            {
                db.Users.Add(new User
                {
                    FullName = acc.FullName,
                    Email = normalizedEmail,
                    PasswordHash = HashPassword(acc.Password),
                    Role = acc.Role,
                    IsTrainer = acc.Role == UserRoles.Trainer,
                    IsActive = true
                });
            }
        }

        await db.SaveChangesAsync();
    }
    

    private static async Task EnsureSchemaUpToDateAsync(NexScholarDbContext db)
    {
        const string schemaPatchSql = @"
IF COL_LENGTH('dbo.Users', 'IsTrainer') IS NULL
BEGIN
    ALTER TABLE dbo.Users ADD IsTrainer BIT NOT NULL CONSTRAINT DF_Users_IsTrainer DEFAULT (0);
END

IF COL_LENGTH('dbo.Events', 'ImageUrl') IS NULL
BEGIN
    ALTER TABLE dbo.Events ADD ImageUrl NVARCHAR(300) NULL;
END

IF EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.Events') AND name = 'TrainerId' AND is_nullable = 0
)
BEGIN
    ALTER TABLE dbo.Events ALTER COLUMN TrainerId INT NULL;
END

IF COL_LENGTH('dbo.Bookings', 'CheckedInAt') IS NULL
BEGIN
    ALTER TABLE dbo.Bookings ADD CheckedInAt DATETIME2 NULL;
END

IF OBJECT_ID('dbo.Payments', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Payments (
        PaymentId INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_Payments PRIMARY KEY,
        TransactionReference NVARCHAR(40) NOT NULL,
        BookingId INT NOT NULL,
        EventId INT NOT NULL,
        Amount DECIMAL(10,2) NOT NULL,
        Status NVARCHAR(25) NOT NULL,
        PaidAt DATETIME2 NOT NULL,
        RefundedAt DATETIME2 NULL,
        CONSTRAINT CK_Payments_Amount CHECK ([Amount] >= 0),
        CONSTRAINT FK_Payments_Bookings_BookingId FOREIGN KEY (BookingId) REFERENCES dbo.Bookings(BookingId),
        CONSTRAINT FK_Payments_Events_EventId FOREIGN KEY (EventId) REFERENCES dbo.Events(EventId)
    );
    CREATE UNIQUE INDEX IX_Payments_TransactionReference ON dbo.Payments(TransactionReference);
    CREATE UNIQUE INDEX IX_Payments_BookingId ON dbo.Payments(BookingId);
    CREATE INDEX IX_Payments_EventId ON dbo.Payments(EventId);
END";
        await db.Database.ExecuteSqlRawAsync(schemaPatchSql);
    }

    private static async Task SeedInitialEventsAndUsersAsync(NexScholarDbContext db)
    {

        string HashDemoPassword(string password)
        {
            var salt = RandomNumberGenerator.GetBytes(16);
            var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
            return $"PBKDF2$100000${Convert.ToBase64String(salt)}${Convert.ToBase64String(key)}";
        }

        var organiser = new User
        {
            FullName = "Encik Hafiz bin Azman",
            Email = "organiser@nexscholar.my",
            PasswordHash = HashDemoPassword("Organiser@123"),
            Role = UserRoles.Organiser
        };
        var trainerSarah = new User
        {
            FullName = "Dr. Sarah Tan",
            Email = "sarah.tan@nexscholar.my",
            PasswordHash = HashDemoPassword("Trainer@123"),
            Role = UserRoles.Trainer
        };
        var trainerAisha = new User
        {
            FullName = "Aisha Rahman",
            Email = "aisha.rahman@nexscholar.my",
            PasswordHash = HashDemoPassword("Trainer@123"),
            Role = UserRoles.Trainer
        };
        var trainerMarcus = new User
        {
            FullName = "Dr. Marcus Lee",
            Email = "marcus.lee@nexscholar.my",
            PasswordHash = HashDemoPassword("Trainer@123"),
            Role = UserRoles.Trainer
        };

        var participants = new List<User>
        {
            new() { FullName = "Nur Aina Syafiqah", Email = "aina@nexscholar.my", PasswordHash = HashDemoPassword("Participant@123"), Role = UserRoles.Participant },
            new() { FullName = "Amirul Hakim Razak", Email = "amirul@nexscholar.my", PasswordHash = HashDemoPassword("Participant@123"), Role = UserRoles.Participant },
            new() { FullName = "Tan Mei Ling", Email = "meiling@nexscholar.my", PasswordHash = HashDemoPassword("Participant@123"), Role = UserRoles.Participant },
            new() { FullName = "Daniel Krishnan", Email = "daniel@nexscholar.my", PasswordHash = HashDemoPassword("Participant@123"), Role = UserRoles.Participant },
            new() { FullName = "Hannah Yusuf", Email = "hannah@nexscholar.my", PasswordHash = HashDemoPassword("Participant@123"), Role = UserRoles.Participant },
            new() { FullName = "Faris Danial Azizi", Email = "faris@nexscholar.my", PasswordHash = HashDemoPassword("Participant@123"), Role = UserRoles.Participant }
        };

        db.Users.AddRange(organiser, trainerSarah, trainerAisha, trainerMarcus);
        db.Users.AddRange(participants);
        await db.SaveChangesAsync();

        // 1. Past Completed Workshops (Top Slideshow)
        var pastResearch = new Event
        {
            OrganiserId = organiser.UserId,
            TrainerId = trainerSarah.UserId,
            Title = "Research Writing & Scopus Publication Intensive",
            Description = "Hands-on cohort workshop guiding postgraduate scholars through manuscript structuring, reviewer rebuttal crafting, and Q1 journal submission readiness.",
            EventDate = DateTime.UtcNow.Date.AddDays(-24),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(16, 30, 0),
            VenueOrMeetingUrl = "Dewan Seminar N28, UTM Skudai",
            FeeAmount = 0.00m,
            Capacity = 40,
            RegistrationDeadline = DateTime.UtcNow.Date.AddDays(-27),
            Status = EventStatuses.Completed
        };

        var pastDesign = new Event
        {
            OrganiserId = organiser.UserId,
            TrainerId = trainerAisha.UserId,
            Title = "Design Thinking for Academic Innovation",
            Description = "Collaborative studio session where interdisciplinary teams framed real community challenges, ran rapid ideation sprints, and built testable research prototypes.",
            EventDate = DateTime.UtcNow.Date.AddDays(-42),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            VenueOrMeetingUrl = "Innovation Commons, Kuala Lumpur",
            FeeAmount = 85.00m,
            Capacity = 32,
            RegistrationDeadline = DateTime.UtcNow.Date.AddDays(-45),
            Status = EventStatuses.Completed
        };

        var pastPython = new Event
        {
            OrganiserId = organiser.UserId,
            TrainerId = trainerMarcus.UserId,
            Title = "Python for Reproducible Data Analysis",
            Description = "Practical lab workshop focused on clean data pipelines, exploratory visualization, statistical validation, and notebook reproducibility for thesis research.",
            EventDate = DateTime.UtcNow.Date.AddDays(-58),
            StartTime = new TimeSpan(14, 0, 0),
            EndTime = new TimeSpan(18, 0, 0),
            VenueOrMeetingUrl = "Online",
            FeeAmount = 60.00m,
            Capacity = 36,
            RegistrationDeadline = DateTime.UtcNow.Date.AddDays(-61),
            Status = EventStatuses.Completed
        };

        // 2. Upcoming Published Workshops (Recommended Events Section)
        var upcomingResearch = new Event
        {
            OrganiserId = organiser.UserId,
            TrainerId = trainerSarah.UserId,
            Title = "Academic Literature Review & Scopus Publishing Clinic",
            Description = "Hands-on clinic for postgraduate researchers covering systematic literature mapping, Scopus Q1/Q2 journal targeting, PRISMA screening workflows, and reviewer rebuttal strategies.",
            EventDate = DateTime.UtcNow.Date.AddDays(10),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(13, 0, 0),
            VenueOrMeetingUrl = "Dewan Seminar N28, Faculty of Computing, UTM Skudai",
            FeeAmount = 0.00m,
            Capacity = 25,
            RegistrationDeadline = DateTime.UtcNow.AddDays(8),
            Status = EventStatuses.Published
        };

        var upcomingMl = new Event
        {
            OrganiserId = organiser.UserId,
            TrainerId = trainerMarcus.UserId,
            Title = "Applied Machine Learning & Statistical Analysis for Researchers",
            Description = "Intensive full-day paid workshop demonstrating reproducible Python/R research pipelines, statistical hypothesis testing, model evaluation, and publication-grade visualization.",
            EventDate = DateTime.UtcNow.Date.AddDays(14),
            StartTime = new TimeSpan(9, 0, 0),
            EndTime = new TimeSpan(17, 0, 0),
            VenueOrMeetingUrl = "Makmal Siswazah 2, UTM Johor Bahru",
            FeeAmount = 50.00m,
            Capacity = 30,
            RegistrationDeadline = DateTime.UtcNow.AddDays(12),
            Status = EventStatuses.Published
        };

        var upcomingGrants = new Event
        {
            OrganiserId = organiser.UserId,
            TrainerId = trainerAisha.UserId,
            Title = "FRGS & Industry Matching Grant Proposal Masterclass",
            Description = "Structured proposal engineering workshop for lecturers and doctoral researchers preparing competitive national and industry-matched research grant applications.",
            EventDate = DateTime.UtcNow.Date.AddDays(21),
            StartTime = new TimeSpan(14, 0, 0),
            EndTime = new TimeSpan(17, 30, 0),
            VenueOrMeetingUrl = "Online",
            FeeAmount = 80.00m,
            Capacity = 20,
            RegistrationDeadline = DateTime.UtcNow.AddDays(18),
            Status = EventStatuses.Published
        };

        db.Events.AddRange(pastResearch, pastDesign, pastPython, upcomingResearch, upcomingMl, upcomingGrants);
        await db.SaveChangesAsync();

        // 3. Verified Participant Bookings & Reviews on Past Workshops
        var reviewSeeds = new (Event Workshop, User Participant, byte Rating, string Comment, int DaysAgo)[]
        {
            (pastResearch, participants[0], 5, "The manuscript clinic completely transformed how I structure my literature review and respond to Q1 journal reviewers. Clear templates and immediate feedback throughout.", 21),
            (pastDesign, participants[1], 5, "Every session felt hands-on and practical rather than passive slides. Our group walked out with a validated prototype framework we immediately applied to our capstone grant.", 39),
            (pastPython, participants[2], 5, "Dr. Marcus walked step-by-step through messy datasets and reproducible notebooks. Best statistical coding workshop I have attended as a postgraduate researcher.", 54),
            (pastResearch, participants[3], 5, "Well-paced, structured, and genuinely tailored for Malaysian academic publishing standards. The workshop resources and check-in workflow were super smooth too.", 20),
            (pastDesign, participants[4], 4, "Insightful facilitation and great cross-faculty discussions. Would love an extended part-two lab focused on user evaluation metrics next semester.", 38),
            (pastPython, participants[5], 5, "Clear visual explanations of hypothesis testing and clean Python patterns. I still reference the workshop handout every week while cleaning my thesis results.", 52)
        };

        for (int i = 0; i < reviewSeeds.Length; i++)
        {
            var seed = reviewSeeds[i];
            var booking = new Booking
            {
                BookingReference = $"NXS-PAST-{seed.Workshop.EventId}-{i + 1:D2}",
                EventId = seed.Workshop.EventId,
                ParticipantId = seed.Participant.UserId,
                Status = BookingStatuses.Certified,
                CreatedAt = DateTime.UtcNow.AddDays(-seed.DaysAgo - 5),
                UpdatedAt = DateTime.UtcNow.AddDays(-seed.DaysAgo)
            };
            db.Bookings.Add(booking);
            await db.SaveChangesAsync();

            booking.CheckedInAt = seed.Workshop.EventDate.Date.Add(seed.Workshop.StartTime).AddMinutes(-12 + i * 3);

            db.Feedbacks.Add(new Feedback
            {
                BookingId = booking.BookingId,
                EventId = seed.Workshop.EventId,
                Rating = seed.Rating,
                Comments = seed.Comment,
                SubmittedAt = DateTime.UtcNow.AddDays(-seed.DaysAgo)
            });
        }

        // 4. Sample seat reservations on upcoming workshops so capacity progress meters look realistic
        var upcomingList = new[] { upcomingResearch, upcomingMl, upcomingGrants };
        var seedCounts = new[] { 4, 5, 3 };
        for (int idx = 0; idx < upcomingList.Length; idx++)
        {
            var ev = upcomingList[idx];
            for (int j = 0; j < seedCounts[idx]; j++)
            {
                db.Bookings.Add(new Booking
                {
                    BookingReference = $"NXS-UP-{ev.EventId}-{j + 1:D2}",
                    EventId = ev.EventId,
                    ParticipantId = participants[j].UserId,
                    Status = BookingStatuses.Confirmed,
                    CreatedAt = DateTime.UtcNow.AddDays(-2).AddMinutes(j * 11),
                    UpdatedAt = DateTime.UtcNow.AddDays(-2).AddMinutes(j * 11)
                });
            }
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedMissingPaymentsAndCheckInsAsync(NexScholarDbContext db)
    {
        var pastCheckedInNeeded = await db.Bookings
            .Include(b => b.Event)
            .Where(b => b.Status == BookingStatuses.Certified && b.CheckedInAt == null && b.Event != null)
            .ToListAsync();

        foreach (var b in pastCheckedInNeeded)
        {
            b.CheckedInAt = b.Event!.EventDate.Date.Add(b.Event.StartTime).AddMinutes(-10);
        }

        if (!await db.Payments.AnyAsync())
        {
            var paidBookings = await db.Bookings
                .Include(b => b.Event)
                .Where(b => b.Event != null && b.Event.FeeAmount > 0m &&
                            BookingStatuses.ConfirmedEquivalent.Contains(b.Status))
                .OrderBy(b => b.BookingId)
                .ToListAsync();

            int seq = 1041;
            foreach (var booking in paidBookings)
            {
                db.Payments.Add(new Payment
                {
                    TransactionReference = $"NP-{seq++}",
                    BookingId = booking.BookingId,
                    EventId = booking.EventId,
                    Amount = booking.Event!.FeeAmount,
                    Status = PaymentStatuses.Success,
                    PaidAt = booking.CreatedAt
                });
            }
        }

        await db.SaveChangesAsync();
    }
}
