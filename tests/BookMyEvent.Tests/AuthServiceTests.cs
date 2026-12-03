using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using Microsoft.Extensions.Configuration;

namespace BookMyEvent.Tests;

public class AuthServiceTests
{
    private static ITokenService Tokens() => new TokenService(new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Jwt:Key"] = "unit-test-secret-key-that-is-long-enough-123456",
            ["Jwt:Issuer"] = "test",
            ["Jwt:Audience"] = "test",
            ["Jwt:ExpiryMinutes"] = "10"
        }).Build());

    private static RegisterRequest Reg(string email = "new@test.com", string role = Roles.Participant) => new()
    {
        Name = "New User",
        Email = email,
        Password = "secret1",
        Role = role
    };

    [Fact]
    public async Task Register_ThenLogin_ReturnsJwt()
    {
        using var t = new TestDb();
        var svc = new AuthService(t.Db, Tokens());

        var registered = await svc.RegisterAsync(Reg());
        var loggedIn = await svc.LoginAsync(new LoginRequest { Email = "NEW@test.com", Password = "secret1" });

        Assert.False(string.IsNullOrEmpty(registered.Token));
        Assert.Equal(3, loggedIn.Token.Split('.').Length); // header.payload.signature
        Assert.Equal(Roles.Participant, loggedIn.User.Role);
    }

    [Fact]
    public async Task Register_DuplicateEmail_IsRejected()
    {
        using var t = new TestDb();
        var svc = new AuthService(t.Db, Tokens());
        await svc.RegisterAsync(Reg());

        var ex = await Assert.ThrowsAsync<AppException>(() => svc.RegisterAsync(Reg()));

        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Register_AsSuperAdmin_IsRejected()
    {
        using var t = new TestDb();
        var svc = new AuthService(t.Db, Tokens());

        var ex = await Assert.ThrowsAsync<AppException>(() => svc.RegisterAsync(Reg(role: Roles.SuperAdmin)));

        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task Login_WithWrongPassword_IsUnauthorized()
    {
        using var t = new TestDb();
        var svc = new AuthService(t.Db, Tokens());
        await svc.RegisterAsync(Reg());

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            svc.LoginAsync(new LoginRequest { Email = "new@test.com", Password = "wrong" }));

        Assert.Equal(401, ex.StatusCode);
    }

    [Fact]
    public async Task Login_WhenAccountDisabled_IsForbidden()
    {
        using var t = new TestDb();
        var svc = new AuthService(t.Db, Tokens());
        var registered = await svc.RegisterAsync(Reg());
        var user = t.Db.Users.Single(u => u.Id == registered.User.Id);
        user.IsActive = false;
        t.Db.SaveChanges();

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            svc.LoginAsync(new LoginRequest { Email = "new@test.com", Password = "secret1" }));

        Assert.Equal(403, ex.StatusCode);
    }
}
