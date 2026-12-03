using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Tests;

public class BookingServiceTests
{
    [Fact]
    public async Task Book_WithFreeSeat_CreatesConfirmedBooking()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var user = t.AddUser("Pia");
        var ev = t.AddEvent(org.Id, capacity: 5);

        var result = await new BookingService(t.Db).BookAsync(user.Id, ev.Id);

        Assert.Equal("Confirmed", result.Status);
        Assert.Equal(1, await t.Db.Bookings.CountAsync());
    }

    [Fact]
    public async Task Book_SameEventTwice_IsRejectedAsDuplicate()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var user = t.AddUser("Pia");
        var ev = t.AddEvent(org.Id);
        var svc = new BookingService(t.Db);

        await svc.BookAsync(user.Id, ev.Id);
        var ex = await Assert.ThrowsAsync<AppException>(() => svc.BookAsync(user.Id, ev.Id));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal(1, await t.Db.Bookings.CountAsync());
    }

    [Fact]
    public async Task Book_WhenEventIsFull_IsRejected()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var a = t.AddUser("Anil");
        var b = t.AddUser("Bela");
        var ev = t.AddEvent(org.Id, capacity: 1);
        var svc = new BookingService(t.Db);

        await svc.BookAsync(a.Id, ev.Id);
        var ex = await Assert.ThrowsAsync<AppException>(() => svc.BookAsync(b.Id, ev.Id));

        Assert.Equal(409, ex.StatusCode);
        Assert.Contains("full", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Cancel_FreesTheSeat_SoSomeoneElseCanBook()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var a = t.AddUser("Anil");
        var b = t.AddUser("Bela");
        var ev = t.AddEvent(org.Id, capacity: 1);
        var svc = new BookingService(t.Db);

        var first = await svc.BookAsync(a.Id, ev.Id);
        await svc.CancelAsync(first.Id, a.Id, Roles.Participant);
        var second = await svc.BookAsync(b.Id, ev.Id);

        Assert.Equal("Confirmed", second.Status);
    }

    [Fact]
    public async Task Rebooking_AfterCancel_ReusesTheSameRow()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var user = t.AddUser("Pia");
        var ev = t.AddEvent(org.Id);
        var svc = new BookingService(t.Db);

        var first = await svc.BookAsync(user.Id, ev.Id);
        await svc.CancelAsync(first.Id, user.Id, Roles.Participant);
        var again = await svc.BookAsync(user.Id, ev.Id);

        Assert.Equal(first.Id, again.Id);
        Assert.Equal(1, await t.Db.Bookings.CountAsync());
    }

    [Fact]
    public async Task Book_DraftEvent_IsRejected()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var user = t.AddUser("Pia");
        var ev = t.AddEvent(org.Id, status: EventStatus.Draft);

        var ex = await Assert.ThrowsAsync<AppException>(() => new BookingService(t.Db).BookAsync(user.Id, ev.Id));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Book_EventThatAlreadyStarted_IsRejected()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var user = t.AddUser("Pia");
        var ev = t.AddEvent(org.Id, startInDays: -1);

        var ex = await Assert.ThrowsAsync<AppException>(() => new BookingService(t.Db).BookAsync(user.Id, ev.Id));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Cancel_SomeoneElsesBooking_IsForbidden()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var owner = t.AddUser("Anil");
        var other = t.AddUser("Bela");
        var ev = t.AddEvent(org.Id);
        var svc = new BookingService(t.Db);

        var booking = await svc.BookAsync(owner.Id, ev.Id);
        var ex = await Assert.ThrowsAsync<AppException>(() => svc.CancelAsync(booking.Id, other.Id, Roles.Participant));

        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task Participants_OfAnotherOrganisersEvent_AreForbidden()
    {
        using var t = new TestDb();
        var owner = t.AddUser("Owner", Roles.Organiser);
        var intruder = t.AddUser("Intruder", Roles.Organiser);
        var ev = t.AddEvent(owner.Id);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            new BookingService(t.Db).GetParticipantsAsync(ev.Id, intruder.Id, Roles.Organiser));

        Assert.Equal(403, ex.StatusCode);
    }
}
