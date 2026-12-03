using BookMyEvent.Api.Models;

namespace BookMyEvent.Api.Data;

/// <summary>Creates demo users, events and bookings on an empty database.</summary>
public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any()) return;

        var admin = NewUser("Super Admin", "admin@bookmyevent.com", "Admin@123", Roles.SuperAdmin);
        var organiser = NewUser("Aarav Organiser", "organiser@bookmyevent.com", "Org@123", Roles.Organiser);
        var p1 = NewUser("Priya Participant", "participant@bookmyevent.com", "Part@123", Roles.Participant);
        var p2 = NewUser("Rohan Verma", "rohan@bookmyevent.com", "Part@123", Roles.Participant);
        db.Users.AddRange(admin, organiser, p1, p2);
        db.SaveChanges();

        var now = DateTime.UtcNow;
        var events = new[]
        {
            NewEvent("Full-Stack .NET & Cloud Bootcamp",
                "Hands-on workshop covering ASP.NET Core 8 Web APIs, EF Core, and GitHub Actions deployment.",
                "Workshop", "Tech Hub Auditorium, Bengaluru", now.AddDays(8), 4, 45, 0m, EventStatus.Published, organiser.Id),
            NewEvent("Founders & Builders Meetup",
                "Evening networking meetup with product builders and engineering mentors. Very limited seats!",
                "Meetup", "91Springboard, Pune", now.AddDays(12), 3, 2, 0m, EventStatus.Published, organiser.Id),
            NewEvent("India Cloud & AI Summit 2027",
                "Full-day conference featuring keynotes, live architecture clinics, and breakout tracks.",
                "Conference", "Jio World Convention Centre, Mumbai", now.AddDays(38), 8, 250, 499m, EventStatus.Published, organiser.Id),
            NewEvent("Weekend Buildathon: Smart Cities",
                "24-hour collaborative hackathon building civic-tech prototypes with open data.",
                "Hackathon", "T-Hub Innovation Campus, Hyderabad", now.AddDays(22), 24, 80, 199m, EventStatus.Published, organiser.Id),
            NewEvent("AI Architecture Live Q&A",
                "Draft webinar: not yet visible to participants.",
                "Webinar", "Online (Zoom)", now.AddDays(30), 2, 100, 0m, EventStatus.Draft, organiser.Id),
        };
        db.Events.AddRange(events);
        db.SaveChanges();

        db.Bookings.AddRange(
            new Booking { EventId = events[0].Id, UserId = p1.Id, BookingCode = "BME-1001A1" },
            new Booking { EventId = events[1].Id, UserId = p2.Id, BookingCode = "BME-1002B2" },
            new Booking { EventId = events[2].Id, UserId = p1.Id, BookingCode = "BME-1003C3" },
            new Booking { EventId = events[2].Id, UserId = p2.Id, BookingCode = "BME-1004D4" });
        db.SaveChanges();
    }

    private static User NewUser(string name, string email, string password, string role) => new()
    {
        Name = name,
        Email = email,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(password),
        Role = role
    };

    private static Event NewEvent(string title, string description, string category, string venue, DateTime start,
        int hours, int capacity, decimal ticketPrice, EventStatus status, int organiserId) => new()
    {
        Title = title,
        Description = description,
        Category = category,
        Venue = venue,
        StartDate = start,
        EndDate = start.AddHours(hours),
        Capacity = capacity,
        TicketPrice = ticketPrice,
        Status = status,
        OrganiserId = organiserId
    };
}
