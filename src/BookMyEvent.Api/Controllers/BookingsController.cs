using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Extensions;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookMyEvent.Api.Controllers;

[ApiController]
[Route("api/bookings")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookings;

    public BookingsController(IBookingService bookings)
    {
        _bookings = bookings;
    }

    /// <summary>Register for an event (Participants only).</summary>
    [HttpPost]
    [Authorize(Roles = Roles.Participant)]
    public async Task<ActionResult<BookingDto>> Book(CreateBookingRequest request)
    {
        var booking = await _bookings.BookAsync(User.GetUserId(), request.EventId);
        return StatusCode(StatusCodes.Status201Created, booking);
    }

    /// <summary>Cancel one of your bookings.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Cancel(int id)
    {
        await _bookings.CancelAsync(id, User.GetUserId(), User.GetRole()!);
        return NoContent();
    }

    /// <summary>Booking history of the logged-in user.</summary>
    [HttpGet("my")]
    public async Task<ActionResult<List<BookingDto>>> My() =>
        Ok(await _bookings.GetMyBookingsAsync(User.GetUserId()));
}
