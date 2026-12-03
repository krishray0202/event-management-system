using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;

namespace BookMyEvent.Tests;

public class BookMyEventFeaturesTests
{
    [Fact]
    public async Task Book_GeneratesUniqueBookingCode()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var u1 = t.AddUser("Asha");
        var u2 = t.AddUser("Vikram");
        var ev = t.AddEvent(org.Id, capacity: 5);
        var svc = new BookingService(t.Db);

        var b1 = await svc.BookAsync(u1.Id, ev.Id);
        var b2 = await svc.BookAsync(u2.Id, ev.Id);

        Assert.StartsWith("BME-", b1.BookingCode);
        Assert.StartsWith("BME-", b2.BookingCode);
        Assert.NotEqual(b1.BookingCode, b2.BookingCode);
    }

    [Fact]
    public async Task ListPublished_FiltersByCategory()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var svc = new EventService(t.Db);

        var w = await svc.CreateAsync(org.Id, new EventRequest
        {
            Title = "DotNet Workshop",
            Category = "Workshop",
            Venue = "Lab 1",
            StartDate = DateTime.UtcNow.AddDays(5),
            EndDate = DateTime.UtcNow.AddDays(5).AddHours(3),
            Capacity = 20,
            TicketPrice = 0m
        });
        var c = await svc.CreateAsync(org.Id, new EventRequest
        {
            Title = "Cloud Conf",
            Category = "Conference",
            Venue = "Hall 2",
            StartDate = DateTime.UtcNow.AddDays(6),
            EndDate = DateTime.UtcNow.AddDays(6).AddHours(6),
            Capacity = 100,
            TicketPrice = 499m
        });
        await svc.PublishAsync(w.Id, org.Id, Roles.Organiser);
        await svc.PublishAsync(c.Id, org.Id, Roles.Organiser);

        var workshops = await svc.ListPublishedAsync(null, "Workshop");

        Assert.Single(workshops);
        Assert.Equal("DotNet Workshop", workshops[0].Title);
        Assert.Equal(0m, workshops[0].TicketPrice);
    }
}
