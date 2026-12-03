using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Extensions;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookMyEvent.Api.Controllers;

[ApiController]
[Route("api/events")]
public class EventsController : ControllerBase
{
    private readonly IEventService _events;

    public EventsController(IEventService events)
    {
        _events = events;
    }

    /// <summary>Public list of published, upcoming events with optional search and category filter.</summary>
    [HttpGet]
    public async Task<ActionResult<List<EventDto>>> List([FromQuery] string? search, [FromQuery] string? category) =>
        Ok(await _events.ListPublishedAsync(search, category));

    /// <summary>Events the caller can manage (own events for Organiser, all for SuperAdmin).</summary>
    [HttpGet("manage")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<List<EventDto>>> Manage() =>
        Ok(await _events.ListManagedAsync(User.GetUserId(), User.GetRole()!));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<EventDto>> Get(int id) =>
        Ok(await _events.GetAsync(id, User.TryGetUserId(), User.GetRole()));

    [HttpPost]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Create(EventRequest request)
    {
        var created = await _events.CreateAsync(User.GetUserId(), request);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Update(int id, EventRequest request) =>
        Ok(await _events.UpdateAsync(id, User.GetUserId(), User.GetRole()!, request));

    /// <summary>Move a draft event to Published so participants can see and book it.</summary>
    [HttpPost("{id:int}/publish")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Publish(int id) =>
        Ok(await _events.PublishAsync(id, User.GetUserId(), User.GetRole()!));

    /// <summary>Cancel an event and release all confirmed bookings.</summary>
    [HttpPost("{id:int}/cancel")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<EventDto>> Cancel(int id) =>
        Ok(await _events.CancelAsync(id, User.GetUserId(), User.GetRole()!));

    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<IActionResult> Delete(int id)
    {
        await _events.DeleteAsync(id, User.GetUserId(), User.GetRole()!);
        return NoContent();
    }
}
