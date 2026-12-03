using BookMyEvent.Api.Data;
using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Api.Services;

public interface IUserAdminService
{
    Task<List<UserDto>> ListAsync();
    Task<UserDto> ChangeRoleAsync(int id, string role, int currentUserId);
    Task<UserDto> SetActiveAsync(int id, bool isActive, int currentUserId);
}

public class UserAdminService : IUserAdminService
{
    private readonly AppDbContext _db;

    public UserAdminService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<List<UserDto>> ListAsync()
    {
        var users = await _db.Users.AsNoTracking().OrderBy(u => u.Name).ToListAsync();
        return users.Select(Mappers.ToDto).ToList();
    }

    public async Task<UserDto> ChangeRoleAsync(int id, string role, int currentUserId)
    {
        if (!Roles.All.Contains(role))
            throw AppException.BadRequest("Invalid role.");
        if (id == currentUserId)
            throw AppException.BadRequest("You cannot change your own role.");

        var user = await _db.Users.FindAsync(id) ?? throw AppException.NotFound("User not found.");
        user.Role = role;
        await _db.SaveChangesAsync();
        return Mappers.ToDto(user);
    }

    public async Task<UserDto> SetActiveAsync(int id, bool isActive, int currentUserId)
    {
        if (id == currentUserId)
            throw AppException.BadRequest("You cannot disable your own account.");

        var user = await _db.Users.FindAsync(id) ?? throw AppException.NotFound("User not found.");
        user.IsActive = isActive;
        await _db.SaveChangesAsync();
        return Mappers.ToDto(user);
    }
}
