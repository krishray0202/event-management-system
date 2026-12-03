using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Tests;

public class EventServiceTests
{
    private static EventRequest ValidRequest(int capacity = 20) => new()
    {
        Title = "Workshop",
        Description = "Learn things",
        Venue = "Room 1",
        StartDate = DateTime.UtcNow.AddDays(5),
        EndDate = DateTime.UtcNow.AddDays(5).AddHours(3),
        Capacity = capacity
    };

    [Fact]
    public async Task Create_StartsAsDraft_AndIsHiddenFromPublicList()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var svc = new EventService(t.Db);

        var created = await svc.CreateAsync(org.Id, ValidRequest());
        var publicList = await svc.ListPublishedAsync(null);

        Assert.Equal("Draft", created.Status);
        Assert.Empty(publicList);
    }

    [Fact]
    public async Task Publish_MakesEventVisibleToEveryone()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var svc = new EventService(t.Db);
        var created = await svc.CreateAsync(org.Id, ValidRequest());

        await svc.PublishAsync(created.Id, org.Id, Roles.Organiser);
        var publicList = await svc.ListPublishedAsync(null);

        Assert.Single(publicList);
        Assert.Equal(20, publicList[0].SeatsLeft);
    }

    [Fact]
    public async Task Create_WithEndBeforeStart_IsRejected()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var request = ValidRequest();
        request.EndDate = request.StartDate.AddHours(-1);

        var ex = await Assert.ThrowsAsync<AppException>(() => new EventService(t.Db).CreateAsync(org.Id, request));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Update_ByAnotherOrganiser_IsForbidden()
    {
        using var t = new TestDb();
        var owner = t.AddUser("Owner", Roles.Organiser);
        var intruder = t.AddUser("Intruder", Roles.Organiser);
        var svc = new EventService(t.Db);
        var created = await svc.CreateAsync(owner.Id, ValidRequest());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            svc.UpdateAsync(created.Id, intruder.Id, Roles.Organiser, ValidRequest()));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Update_BySuperAdmin_IsAllowed()
    {
        using var t = new TestDb();
        var owner = t.AddUser("Owner", Roles.Organiser);
        var admin = t.AddUser("Admin", Roles.SuperAdmin);
        var svc = new EventService(t.Db);
        var created = await svc.CreateAsync(owner.Id, ValidRequest());

        var request = ValidRequest(capacity: 99);
        request.Title = "Renamed by admin";
        var updated = await svc.UpdateAsync(created.Id, admin.Id, Roles.SuperAdmin, request);

        Assert.Equal("Renamed by admin", updated.Title);
        Assert.Equal(99, updated.Capacity);
    }

    [Fact]
    public async Task Update_CapacityBelowConfirmedBookings_IsRejected()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var a = t.AddUser("Anil");
        var b = t.AddUser("Bela");
        var ev = t.AddEvent(org.Id, capacity: 10);
        var bookings = new BookingService(t.Db);
        await bookings.BookAsync(a.Id, ev.Id);
        await bookings.BookAsync(b.Id, ev.Id);

        var request = ValidRequest(capacity: 1);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new EventService(t.Db).UpdateAsync(ev.Id, org.Id, Roles.Organiser, request));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Cancel_Event_CancelsAllConfirmedBookings()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var a = t.AddUser("Anil");
        var ev = t.AddEvent(org.Id);
        await new BookingService(t.Db).BookAsync(a.Id, ev.Id);

        await new EventService(t.Db).CancelAsync(ev.Id, org.Id, Roles.Organiser);

        Assert.Equal(0, await t.Db.Bookings.CountAsync(x => x.Status == BookingStatus.Confirmed));
        Assert.Equal(EventStatus.Cancelled, (await t.Db.Events.SingleAsync()).Status);
    }

    [Fact]
    public async Task Delete_EventWithBookings_IsRejected()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var a = t.AddUser("Anil");
        var ev = t.AddEvent(org.Id);
        await new BookingService(t.Db).BookAsync(a.Id, ev.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new EventService(t.Db).DeleteAsync(ev.Id, org.Id, Roles.Organiser));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Report_CountsSeatsAndBookingsPerEvent()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var a = t.AddUser("Anil");
        var b = t.AddUser("Bela");
        var ev = t.AddEvent(org.Id, capacity: 4);
        var bookings = new BookingService(t.Db);
        await bookings.BookAsync(a.Id, ev.Id);
        var second = await bookings.BookAsync(b.Id, ev.Id);
        await bookings.CancelAsync(second.Id, b.Id, Roles.Participant);

        var report = await new ReportService(t.Db).GetSummaryAsync(org.Id, Roles.Organiser);

        Assert.Equal(1, report.TotalEvents);
        Assert.Equal(1, report.TotalConfirmedBookings);
        Assert.Equal(1, report.TotalCancelledBookings);
        Assert.Equal(3, report.Events[0].SeatsLeft);
        Assert.Equal(25.0, report.Events[0].FillPercent);
        Assert.Null(report.TotalUsers); // only SuperAdmin sees user totals
    }
}
