using FinanceTracker.Models;
using FinanceTracker.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FinanceTracker.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly FinanceRepository _repo;
    private readonly PasswordService _passwords;
    private readonly JwtService _jwt;

    public AuthController(FinanceRepository repo, PasswordService passwords, JwtService jwt)
    {
        _repo = repo;
        _passwords = passwords;
        _jwt = jwt;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
    {
        var hash = _passwords.Hash(request.Password);
        var user = await _repo.CreateUserAsync(request.FullName, request.Email, hash, request.Currency);
        if (user is null)
        {
            return Conflict(new { message = "An account with this email already exists." });
        }

        var (token, expiresAt) = _jwt.CreateToken(user);
        return CreatedAtAction(nameof(Me), new AuthResponse
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = user
        });
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        var found = await _repo.GetUserByEmailAsync(request.Email);
        if (found is null || !_passwords.Verify(request.Password, found.Value.PasswordHash))
        {
            return Unauthorized(new { message = "Invalid email or password." });
        }

        var user = found.Value.User;
        var (token, expiresAt) = _jwt.CreateToken(user);
        return Ok(new AuthResponse
        {
            Token = token,
            ExpiresAt = expiresAt,
            User = user
        });
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<AppUser>> Me()
    {
        var user = await _repo.GetUserByIdAsync(this.GetUserId());
        return user is null ? NotFound() : Ok(user);
    }

    [Authorize]
    [HttpPut("profile")]
    public async Task<ActionResult<AppUser>> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        var updated = await _repo.UpdateUserProfileAsync(this.GetUserId(), request.FullName, request.Currency);
        return updated is null ? NotFound() : Ok(updated);
    }
}
