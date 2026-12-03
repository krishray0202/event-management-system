using System.Text;
using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Extensions;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookMyEvent.Api.Controllers;

[ApiController]
[Route("api/reports")]
[Authorize(Roles = Roles.OrganiserOrAdmin)]
public class ReportsController : ControllerBase
{
    private readonly IReportService _reports;
    private readonly IBookingService _bookings;

    public ReportsController(IReportService reports, IBookingService bookings)
    {
        _reports = reports;
        _bookings = bookings;
    }

    /// <summary>Dashboard numbers + per-event seat usage.</summary>
    [HttpGet("summary")]
    public async Task<ActionResult<ReportSummaryDto>> Summary() =>
        Ok(await _reports.GetSummaryAsync(User.GetUserId(), User.GetRole()!));

    /// <summary>Everyone who booked (or cancelled) a given event.</summary>
    [HttpGet("events/{id:int}/participants")]
    public async Task<ActionResult<List<ParticipantDto>>> Participants(int id) =>
        Ok(await _bookings.GetParticipantsAsync(id, User.GetUserId(), User.GetRole()!));

    /// <summary>Same list as CSV, for Excel.</summary>
    [HttpGet("events/{id:int}/participants/export")]
    public async Task<IActionResult> ExportParticipants(int id)
    {
        var list = await _bookings.GetParticipantsAsync(id, User.GetUserId(), User.GetRole()!);

        var sb = new StringBuilder("BookingId,BookingCode,Name,Email,Status,BookedAtUtc\r\n");
        foreach (var p in list)
        {
            sb.Append(p.BookingId).Append(',')
              .Append(Csv(p.BookingCode)).Append(',')
              .Append(Csv(p.Name)).Append(',')
              .Append(Csv(p.Email)).Append(',')
              .Append(p.Status).Append(',')
              .Append(p.BookedAt.ToString("yyyy-MM-dd HH:mm:ss")).Append("\r\n");
        }

        return File(Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"event-{id}-participants.csv");
    }

    // Quote the value and neutralise spreadsheet formulas (=, +, -, @).
    private static string Csv(string value)
    {
        if (value.Length > 0 && "=+-@".Contains(value[0])) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
}
