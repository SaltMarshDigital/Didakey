using LearnGreekAPI.Models;
using LearnGreekAPI.Models.Data;
using LearnGreekAPI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LearnGreekAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public class AuthController : ControllerBase
{
    private const string DuplicateUsernameMessage = "Username already exists";

    private readonly IUserService _userService;

    public AuthController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpPost("register")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest("Username and password are required");
        }

        if (request.Password.Length < 8)
        {
            return BadRequest("Password must be at least 8 characters long");
        }

        var username = request.Username.Trim();

        var existingUser = await _userService.GetUserByUsername(username);
        if (existingUser != null)
        {
            return BadRequest(DuplicateUsernameMessage);
        }

        User user;
        try
        {
            user = await _userService.CreateUser(username, request.Password);
        }
        catch (DuplicateUsernameException)
        {
            // Lost a race with a simultaneous registration of the same name;
            // answer exactly as the pre-check does.
            return BadRequest(DuplicateUsernameMessage);
        }
        var token = _userService.GenerateJwtToken(user);

        return Ok(new AuthResponse
        {
            Token = token,
            Username = user.Username
        });
    }

    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return BadRequest("Username and password are required");
        }

        var user = await _userService.GetUserByUsername(request.Username);
        if (user == null)
        {
            return Unauthorized("Invalid username or password");
        }

        var isValidPassword = await _userService.ValidatePassword(user, request.Password);
        if (!isValidPassword)
        {
            return Unauthorized("Invalid username or password");
        }

        var token = _userService.GenerateJwtToken(user);

        return Ok(new AuthResponse
        {
            Token = token,
            Username = user.Username
        });
    }
}
