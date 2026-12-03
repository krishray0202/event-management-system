using BookMyEvent.Api.Data;
using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Api.Services;

public interface IReportService
{
    Task<ReportSummaryDto> GetSummaryAsync(int userId, string role);
}

public class ReportService : IReportService
{
    private readonly AppDbContext _db;

    public ReportService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ReportSummaryDto> GetSummaryAsync(int userId, string role)
    {
        var isAdmin = role == Roles.SuperAdmin;
        var query = isAdmin ? _db.Events.AsQueryable() : _db.Events.Where(e => e.OrganiserId == userId);

        var rows = await query
            .AsNoTracking()
            .OrderBy(e => e.StartDate)
            .Select(e => new
            {
                e.Id,
                e.Title,
                e.Category,
                e.Status,
                e.StartDate,
                e.Capacity,
                e.TicketPrice,
                Confirmed = e.Bookings.Count(b => b.Status == BookingStatus.Confirmed),
                Cancelled = e.Bookings.Count(b => b.Status == BookingStatus.Cancelled)
            })
            .ToListAsync();

        var events = rows.Select(r => new EventReportRow(
            r.Id, r.Title, r.Category, r.Status.ToString(), r.StartDate, r.Capacity, r.TicketPrice,
            r.Confirmed, r.Cancelled,
            Math.Max(0, r.Capacity - r.Confirmed),
            r.Capacity == 0 ? 0 : Math.Round(100.0 * r.Confirmed / r.Capacity, 1))).ToList();

        int? totalUsers = isAdmin ? await _db.Users.CountAsync() : null;

        return new ReportSummaryDto(
            TotalEvents: rows.Count,
            PublishedEvents: rows.Count(r => r.Status == EventStatus.Published),
            DraftEvents: rows.Count(r => r.Status == EventStatus.Draft),
            CancelledEvents: rows.Count(r => r.Status == EventStatus.Cancelled),
            TotalConfirmedBookings: rows.Sum(r => r.Confirmed),
            TotalCancelledBookings: rows.Sum(r => r.Cancelled),
            TotalUsers: totalUsers,
            Events: events);
    }
}
