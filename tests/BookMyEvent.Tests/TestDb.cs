using BookMyEvent.Api.Data;
using BookMyEvent.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Tests;

/// <summary>A throw-away in-memory SQLite database (real constraints, no files).</summary>
public sealed class TestDb : IDisposable
{
    private readonly SqliteConnection _connection;
    public AppDbContext Db { get; }

    public TestDb()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).Options;
        Db = new AppDbContext(options);
        Db.Database.EnsureCreated();
    }

    public User AddUser(string name, string role = Roles.Participant)
    {
        var user = new User
        {
            Name = name,
            Email = $"{name.ToLowerInvariant().Replace(' ', '.')}@test.com",
            PasswordHash = "not-used",
            Role = role
        };
        Db.Users.Add(user);
        Db.SaveChanges();
        return user;
    }

    public Event AddEvent(int organiserId, int capacity = 10, EventStatus status = EventStatus.Published, int startInDays = 7)
    {
        var ev = new Event
        {
            Title = "Test Event",
            Description = "desc",
            Venue = "Hall",
            StartDate = DateTime.UtcNow.AddDays(startInDays),
            EndDate = DateTime.UtcNow.AddDays(startInDays).AddHours(2),
            Capacity = capacity,
            Status = status,
            OrganiserId = organiserId
        };
        Db.Events.Add(ev);
        Db.SaveChanges();
        return ev;
    }

    public void Dispose()
    {
        Db.Dispose();
        _connection.Dispose();
    }
}
