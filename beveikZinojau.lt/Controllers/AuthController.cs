using System.Runtime.CompilerServices;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.ServiceHelpers.Authentication;
using beveikZinojau.lt.Services.ServiceInterfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;


namespace beveikZinojau.lt.Controllers;



[ApiController, Route("api")]
public class AuthController : ControllerBase
{

    private IAuthService _authenticationService;


    public AuthController(IAuthService service)
    {
        _authenticationService = service;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {

        var result = await _authenticationService.Register(request);
        if (result.Success == false)
        {
            return BadRequest(result);
        }
        else
        {
            return Ok(result);
        }

    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var result = await _authenticationService.Login(request);
        if (result.Success == false)
        {
            return Unauthorized(result);
        }
        else
        {
            return Ok(result);
        }
    }
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await _authenticationService.Logout();
        return Ok();

    }

    [AllowAnonymous, HttpGet("me")]
    public IActionResult Me()
    {
        if (User.Identity?.IsAuthenticated != true)
        {
            return Ok(new { authenticated = false, username = (string?)null });
        }

        return Ok(new { authenticated = true, username = User.Identity.Name });
    }
}
