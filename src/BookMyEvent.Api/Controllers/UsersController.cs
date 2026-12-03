using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Extensions;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookMyEvent.Api.Controllers;

/// <summary>User administration: SuperAdmin only.</summary>
[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.SuperAdmin)]
public class UsersController : ControllerBase
{
    private readonly IUserAdminService _users;

    public UsersController(IUserAdminService users)
    {
        _users = users;
    }

    [HttpGet]
    public async Task<ActionResult<List<UserDto>>> List() => Ok(await _users.ListAsync());

    [HttpPut("{id:int}/role")]
    public async Task<ActionResult<UserDto>> ChangeRole(int id, ChangeRoleRequest request) =>
        Ok(await _users.ChangeRoleAsync(id, request.Role, User.GetUserId()));

    [HttpPut("{id:int}/active")]
    public async Task<ActionResult<UserDto>> SetActive(int id, SetActiveRequest request) =>
        Ok(await _users.SetActiveAsync(id, request.IsActive, User.GetUserId()));
}
