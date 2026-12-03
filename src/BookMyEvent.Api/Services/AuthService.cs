using BookMyEvent.Api.Data;
using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace BookMyEvent.Api.Services;

public interface IAuthService
{
    Task<AuthResponse> RegisterAsync(RegisterRequest request);
    Task<AuthResponse> LoginAsync(LoginRequest request);
    Task<UserDto> GetUserAsync(int userId);
}

public class AuthService : IAuthService
{
    private readonly AppDbContext _db;
    private readonly ITokenService _tokens;

    public AuthService(AppDbContext db, ITokenService tokens)
    {
        _db = db;
        _tokens = tokens;
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var role = string.IsNullOrWhiteSpace(request.Role) ? Roles.Participant : request.Role.Trim();
        if (role != Roles.Participant && role != Roles.Organiser)
            throw AppException.BadRequest("Role must be Participant or Organiser.");

        var email = request.Email.Trim().ToLowerInvariant();
        if (await _db.Users.AnyAsync(u => u.Email == email))
            throw AppException.Conflict("An account with this email already exists.");

        var user = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            Role = role
        };
        _db.Users.Add(user);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Two simultaneous registrations with the same email: unique index wins.
            throw AppException.Conflict("An account with this email already exists.");
        }

        return BuildResponse(user);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            throw AppException.Unauthorized("Invalid email or password.");

        if (!user.IsActive)
            throw AppException.Forbidden("Your account has been disabled. Contact the administrator.");

        return BuildResponse(user);
    }

    public async Task<UserDto> GetUserAsync(int userId)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId)
                   ?? throw AppException.NotFound("User not found.");
        return Mappers.ToDto(user);
    }

    private AuthResponse BuildResponse(User user)
    {
        var (token, expires) = _tokens.Create(user);
        return new AuthResponse(token, expires, Mappers.ToDto(user));
    }
}
