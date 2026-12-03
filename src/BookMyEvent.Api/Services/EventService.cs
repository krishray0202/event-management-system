using BookMyEvent.Api.Data;
using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Api.Services;

public interface IEventService
{
    Task<List<EventDto>> ListPublishedAsync(string? search, string? category = null);
    Task<List<EventDto>> ListManagedAsync(int userId, string role);
    Task<EventDto> GetAsync(int id, int? userId, string? role);
    Task<EventDto> CreateAsync(int userId, EventRequest request);
    Task<EventDto> UpdateAsync(int id, int userId, string role, EventRequest request);
    Task<EventDto> PublishAsync(int id, int userId, string role);
    Task<EventDto> CancelAsync(int id, int userId, string role);
    Task DeleteAsync(int id, int userId, string role);
}

public class EventService : IEventService
{
    private readonly AppDbContext _db;

    public EventService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<EventDto>> ListPublishedAsync(string? search, string? category = null)
    {
        var now = DateTime.UtcNow;
        var query = _db.Events.Where(e => e.Status == EventStatus.Published && e.EndDate >= now);

        if (!string.IsNullOrWhiteSpace(category) && !category.Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            var cat = category.Trim();
            query = query.Where(e => e.Category == cat);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(e => e.Title.Contains(term) || e.Venue.Contains(term) || e.Category.Contains(term));
        }

        return await ProjectAsync(query);
    }

    public Task<List<EventDto>> ListManagedAsync(int userId, string role)
    {
        var query = role == Roles.SuperAdmin
            ? _db.Events.AsQueryable()
            : _db.Events.Where(e => e.OrganiserId == userId);
        return ProjectAsync(query);
    }

    public async Task<EventDto> GetAsync(int id, int? userId, string? role)
    {
        var dto = (await ProjectAsync(_db.Events.Where(e => e.Id == id))).FirstOrDefault()
                  ?? throw AppException.NotFound("Event not found.");

        var isManager = userId.HasValue &&
                        (role == Roles.SuperAdmin || (role == Roles.Organiser && dto.OrganiserId == userId));

        if (dto.Status != nameof(EventStatus.Published) && !isManager)
            throw AppException.NotFound("Event not found.");

        return dto;
    }

    public async Task<EventDto> CreateAsync(int userId, EventRequest request)
    {
        ValidateDates(request);
        if (request.StartDate <= DateTime.UtcNow)
            throw AppException.BadRequest("Start date must be in the future.");

        var ev = new Event
        {
            Title = request.Title.Trim(),
            Description = request.Description?.Trim() ?? "",
            Category = string.IsNullOrWhiteSpace(request.Category) ? "General" : request.Category.Trim(),
            Venue = request.Venue.Trim(),
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            Capacity = request.Capacity,
            TicketPrice = request.TicketPrice,
            Status = EventStatus.Draft,
            OrganiserId = userId
        };
        _db.Events.Add(ev);
        await _db.SaveChangesAsync();
        return await GetAsync(ev.Id, userId, Roles.Organiser);
    }

    public async Task<EventDto> UpdateAsync(int id, int userId, string role, EventRequest request)
    {
        var ev = await LoadForManagementAsync(id, userId, role);
        if (ev.Status == EventStatus.Cancelled)
            throw AppException.BadRequest("Cancelled events cannot be edited.");

        ValidateDates(request);

        var confirmed = await CountConfirmedAsync(id);
        if (request.Capacity < confirmed)
            throw AppException.BadRequest($"Capacity cannot be lower than the {confirmed} confirmed bookings.");

        ev.Title = request.Title.Trim();
        ev.Description = request.Description?.Trim() ?? "";
        ev.Category = string.IsNullOrWhiteSpace(request.Category) ? "General" : request.Category.Trim();
        ev.Venue = request.Venue.Trim();
        ev.StartDate = request.StartDate;
        ev.EndDate = request.EndDate;
        ev.Capacity = request.Capacity;
        ev.TicketPrice = request.TicketPrice;
        await _db.SaveChangesAsync();

        return await GetAsync(id, userId, role);
    }

    public async Task<EventDto> PublishAsync(int id, int userId, string role)
    {
        var ev = await LoadForManagementAsync(id, userId, role);
        if (ev.Status != EventStatus.Draft)
            throw AppException.BadRequest("Only draft events can be published.");
        if (ev.EndDate <= DateTime.UtcNow)
            throw AppException.BadRequest("An event that has already ended cannot be published.");

        ev.Status = EventStatus.Published;
        await _db.SaveChangesAsync();
        return await GetAsync(id, userId, role);
    }

    public async Task<EventDto> CancelAsync(int id, int userId, string role)
    {
        var ev = await LoadForManagementAsync(id, userId, role);
        if (ev.Status == EventStatus.Cancelled)
            throw AppException.BadRequest("Event is already cancelled.");

        ev.Status = EventStatus.Cancelled;

        var bookings = await _db.Bookings
            .Where(b => b.EventId == id && b.Status == BookingStatus.Confirmed)
            .ToListAsync();
        foreach (var b in bookings)
        {
            b.Status = BookingStatus.Cancelled;
            b.CancelledAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        return await GetAsync(id, userId, role);
    }

    public async Task DeleteAsync(int id, int userId, string role)
    {
        var ev = await LoadForManagementAsync(id, userId, role);
        if (await _db.Bookings.AnyAsync(b => b.EventId == id))
            throw AppException.Conflict("This event has bookings. Cancel it instead of deleting.");

        _db.Events.Remove(ev);
        await _db.SaveChangesAsync();
    }

    private async Task<Event> LoadForManagementAsync(int id, int userId, string role)
    {
        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == id)
                 ?? throw AppException.NotFound("Event not found.");
        Access.EnsureCanManage(ev, userId, role);
        return ev;
    }

    private Task<int> CountConfirmedAsync(int eventId) =>
        _db.Bookings.CountAsync(b => b.EventId == eventId && b.Status == BookingStatus.Confirmed);

    private static void ValidateDates(EventRequest request)
    {
        if (request.EndDate <= request.StartDate)
            throw AppException.BadRequest("End date must be after the start date.");
    }

    private static async Task<List<EventDto>> ProjectAsync(IQueryable<Event> query)
    {
        var rows = await query
            .AsNoTracking()
            .OrderBy(e => e.StartDate)
            .Select(e => new
            {
                Event = e,
                Confirmed = e.Bookings.Count(b => b.Status == BookingStatus.Confirmed),
                Organiser = e.Organiser!.Name
            })
            .ToListAsync();

        return rows.Select(r => Mappers.ToDto(r.Event, r.Confirmed, r.Organiser)).ToList();
    }
}
