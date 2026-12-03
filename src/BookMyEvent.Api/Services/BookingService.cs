using System.Data;
using BookMyEvent.Api.Data;
using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Api.Services;

public interface IBookingService
{
    Task<BookingDto> BookAsync(int userId, int eventId);
    Task CancelAsync(int bookingId, int userId, string role);
    Task<List<BookingDto>> GetMyBookingsAsync(int userId);
    Task<List<ParticipantDto>> GetParticipantsAsync(int eventId, int userId, string role);
}

public class BookingService : IBookingService
{
    private readonly AppDbContext _db;

    public BookingService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<BookingDto> BookAsync(int userId, int eventId)
    {
        // Serializable transaction: two people can't grab the last seat at the same time.
        await using var tx = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var ev = await _db.Events.FirstOrDefaultAsync(e => e.Id == eventId)
                 ?? throw AppException.NotFound("Event not found.");

        if (ev.Status != EventStatus.Published)
            throw AppException.BadRequest("This event is not open for registration.");
        if (ev.StartDate <= DateTime.UtcNow)
            throw AppException.BadRequest("Registration is closed because the event has already started.");

        var existing = await _db.Bookings.FirstOrDefaultAsync(b => b.EventId == eventId && b.UserId == userId);
        if (existing is { Status: BookingStatus.Confirmed })
            throw AppException.Conflict("You are already registered for this event.");

        var confirmed = await _db.Bookings.CountAsync(b => b.EventId == eventId && b.Status == BookingStatus.Confirmed);
        if (confirmed >= ev.Capacity)
            throw AppException.Conflict("Sorry, this event is full.");

        Booking booking;
        if (existing is not null)
        {
            // Previously cancelled: re-activate the same row (keeps the unique index happy).
            existing.Status = BookingStatus.Confirmed;
            existing.BookedAt = DateTime.UtcNow;
            existing.CancelledAt = null;
            if (string.IsNullOrWhiteSpace(existing.BookingCode))
                existing.BookingCode = GenerateCode();
            booking = existing;
        }
        else
        {
            booking = new Booking
            {
                EventId = eventId,
                UserId = userId,
                BookingCode = GenerateCode(),
                Status = BookingStatus.Confirmed
            };
            _db.Bookings.Add(booking);
        }

        try
        {
            await _db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch (DbUpdateException)
        {
            throw AppException.Conflict("You are already registered for this event.");
        }

        return Mappers.ToDto(booking, ev);
    }

    public async Task CancelAsync(int bookingId, int userId, string role)
    {
        var booking = await _db.Bookings.Include(b => b.Event).FirstOrDefaultAsync(b => b.Id == bookingId)
                      ?? throw AppException.NotFound("Booking not found.");

        if (booking.UserId != userId && role != Roles.SuperAdmin)
            throw AppException.Forbidden("You can only cancel your own bookings.");
        if (booking.Status == BookingStatus.Cancelled)
            throw AppException.BadRequest("This booking is already cancelled.");
        if (booking.Event!.StartDate <= DateTime.UtcNow)
            throw AppException.BadRequest("You cannot cancel after the event has started.");

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
    }

    public async Task<List<BookingDto>> GetMyBookingsAsync(int userId)
    {
        var bookings = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.Event)
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.BookedAt)
            .ToListAsync();

        return bookings.Select(b => Mappers.ToDto(b, b.Event!)).ToList();
    }

    public async Task<List<ParticipantDto>> GetParticipantsAsync(int eventId, int userId, string role)
    {
        var ev = await _db.Events.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId)
                 ?? throw AppException.NotFound("Event not found.");
        Access.EnsureCanManage(ev, userId, role);

        var bookings = await _db.Bookings
            .AsNoTracking()
            .Include(b => b.User)
            .Where(b => b.EventId == eventId)
            .OrderBy(b => b.BookedAt)
            .ToListAsync();

        return bookings
            .Select(b => new ParticipantDto(b.Id, b.BookingCode, b.UserId, b.User!.Name, b.User.Email, b.Status.ToString(), b.BookedAt))
            .ToList();
    }

    private static string GenerateCode() =>
        $"BME-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}";
}
