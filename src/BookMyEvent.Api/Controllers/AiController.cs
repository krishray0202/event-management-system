using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Extensions;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services.Ai;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace BookMyEvent.Api.Controllers;

[ApiController]
[Route("api/ai")]
[EnableRateLimiting("ai")]
public class AiController : ControllerBase
{
    private readonly IAiAssistantService _ai;

    public AiController(IAiAssistantService ai)
    {
        _ai = ai;
    }

    /// <summary>Draft an event description from a title (organiser / admin).</summary>
    [HttpPost("describe")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<AiTextResponse>> Describe(AiDescriptionRequest request, CancellationToken ct) =>
        Ok(await _ai.GenerateDescriptionAsync(request, ct));

    /// <summary>Ask the BookMyEvent assistant about upcoming events (public).</summary>
    [HttpPost("chat")]
    [AllowAnonymous]
    public async Task<ActionResult<AiTextResponse>> Chat(AiChatRequest request, CancellationToken ct) =>
        Ok(await _ai.ChatAsync(User.TryGetUserId(), request, ct));

    /// <summary>Plain-English insights about the caller's report numbers.</summary>
    [HttpGet("insights")]
    [Authorize(Roles = Roles.OrganiserOrAdmin)]
    public async Task<ActionResult<AiTextResponse>> Insights(CancellationToken ct) =>
        Ok(await _ai.ReportInsightsAsync(User.GetUserId(), User.GetRole()!, ct));
}
