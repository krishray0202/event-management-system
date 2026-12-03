using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;

namespace BookMyEvent.Api.Services;

public static class Mappers
{
    public static EventDto ToDto(Event e, int confirmed, string organiserName) => new(
        e.Id, e.Title, e.Description, e.Category, e.Venue, e.StartDate, e.EndDate,
        e.Capacity, e.TicketPrice, confirmed, Math.Max(0, e.Capacity - confirmed),
        e.Status.ToString(), e.OrganiserId, organiserName);

    public static UserDto ToDto(User u) => new(u.Id, u.Name, u.Email, u.Role, u.IsActive);

    public static BookingDto ToDto(Booking b, Event e) => new(
        b.Id, e.Id, b.BookingCode, e.Title, e.Category, e.Venue, e.StartDate,
        e.TicketPrice, e.Status.ToString(), b.Status.ToString(), b.BookedAt, b.CancelledAt);
}

public static class Access
{
    /// <summary>SuperAdmin can manage everything; an Organiser only their own events.</summary>
    public static void EnsureCanManage(Event ev, int userId, string role)
    {
        if (role == Roles.SuperAdmin) return;
        if (role == Roles.Organiser && ev.OrganiserId == userId) return;
        throw AppException.Forbidden("You can only manage your own events.");
    }
}
