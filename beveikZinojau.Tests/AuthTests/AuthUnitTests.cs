using System.Security.Claims;
using System.Text.Json;
using beveikZinojau.lt.Controllers;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Services;
using beveikZinojau.lt.Services.ServiceHelpers.Authentication;
using beveikZinojau.lt.Services.ServiceInterfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using IdentitySignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace beveikZinojau.Tests.AuthTests;

public class AuthUnitTests
{
    private static Mock<UserManager<AppUser>> CreateUserManagerMock()
    {
        var store = new Mock<IUserStore<AppUser>>();
        return new Mock<UserManager<AppUser>>(
            store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
    }

    private static Mock<SignInManager<AppUser>> CreateSignInManagerMock(UserManager<AppUser> userManager)
    {
        var contextAccessor = new Mock<IHttpContextAccessor>();
        var claimsFactory = new Mock<IUserClaimsPrincipalFactory<AppUser>>();
        return new Mock<SignInManager<AppUser>>(
            userManager, contextAccessor.Object, claimsFactory.Object, null!, null!, null!, null!);
    }

    // AuthController

    [Fact]
    public async Task AuthController_RegisterLoginLogoutAndMe_ReturnExpectedResults()
    {
        var authMock = new Mock<IAuthService>();
        var regReq = new RegisterRequest("Greta", "g@test.lt", "StrongPass123!");
        var loginReq = new LoginRequest("Greta", "StrongPass123!");

        authMock.Setup(s => s.Register(regReq)).ReturnsAsync(AuthResponse.Ok("ok", "Greta"));
        authMock.Setup(s => s.Login(loginReq)).ReturnsAsync(AuthResponse.Ok("ok", "Greta"));
        authMock.Setup(s => s.Logout()).Returns(Task.CompletedTask);

        var controller = new AuthController(authMock.Object)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "Greta")], "TestAuth"))
                }
            }
        };

        Assert.IsType<OkObjectResult>(await controller.Register(regReq));
        Assert.IsType<OkObjectResult>(await controller.Login(loginReq));
        Assert.IsType<OkResult>(await controller.Logout());
        authMock.Verify(s => s.Logout(), Times.Once);

        var meOk = Assert.IsType<OkObjectResult>(controller.Me());
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(meOk.Value));
        Assert.Equal("Greta", doc.RootElement.GetProperty("username").GetString());
    }

    [Fact]
    public async Task AuthController_FailedRegisterAndLogin_ReturnBadRequestAndUnauthorized()
    {
        var authMock = new Mock<IAuthService>();
        var regReq = new RegisterRequest("", "g@test.lt", "123");
        var loginReq = new LoginRequest("Greta", "wrong");

        authMock.Setup(s => s.Register(regReq)).ReturnsAsync(AuthResponse.Fail("bad"));
        authMock.Setup(s => s.Login(loginReq)).ReturnsAsync(AuthResponse.Fail("nope"));

        var controller = new AuthController(authMock.Object);

        Assert.IsType<BadRequestObjectResult>(await controller.Register(regReq));
        Assert.IsType<UnauthorizedObjectResult>(await controller.Login(loginReq));
    }

    // AuthService

    [Fact]
    public async Task AuthService_Register_ValidationFailureAndSuccess_Works()
    {
        var userManagerMock = CreateUserManagerMock();
        var signInManagerMock = CreateSignInManagerMock(userManagerMock.Object);
        var service = new AuthService(userManagerMock.Object, signInManagerMock.Object);

        var noUser = await service.Register(new RegisterRequest("", "a@b.lt", "Password1234!"));
        Assert.False(noUser.Success);
        Assert.Equal("Username is required.", noUser.Message);

        var noEmail = await service.Register(new RegisterRequest("Greta", "", "Password1234!"));
        Assert.False(noEmail.Success);
        Assert.Equal("Email is required.", noEmail.Message);

        var noPass = await service.Register(new RegisterRequest("Greta", "a@b.lt", ""));
        Assert.False(noPass.Success);
        Assert.Equal("Password is required.", noPass.Message);

        userManagerMock
            .Setup(m => m.CreateAsync(It.IsAny<AppUser>(), "weak"))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Too short" }));

        var failed = await service.Register(new RegisterRequest("Greta", "a@b.lt", "weak"));
        Assert.False(failed.Success);
        Assert.Contains("Too short", failed.Message);

        userManagerMock
            .Setup(m => m.CreateAsync(It.IsAny<AppUser>(), "StrongPass123!"))
            .ReturnsAsync(IdentityResult.Success);

        var ok = await service.Register(new RegisterRequest("Greta", "a@b.lt", "StrongPass123!"));
        Assert.True(ok.Success);
        Assert.Equal("Greta", ok.Username);
    }

    [Fact]
    public async Task AuthService_LoginAndLogout_AllOutcomes_Work()
    {
        var userManagerMock = CreateUserManagerMock();
        var signInManagerMock = CreateSignInManagerMock(userManagerMock.Object);
        var service = new AuthService(userManagerMock.Object, signInManagerMock.Object);

        var missing = await service.Login(new LoginRequest("", "pass"));
        Assert.False(missing.Success);

        userManagerMock.Setup(m => m.FindByNameAsync("Ghost")).ReturnsAsync((AppUser?)null);
        var unknown = await service.Login(new LoginRequest("Ghost", "pass"));
        Assert.False(unknown.Success);

        var user = new AppUser { Id = "u1", UserName = "Greta" };
        userManagerMock.Setup(m => m.FindByNameAsync("Greta")).ReturnsAsync(user);

        signInManagerMock
            .Setup(s => s.PasswordSignInAsync(user, "locked", true, true))
            .ReturnsAsync(IdentitySignInResult.LockedOut);
        var locked = await service.Login(new LoginRequest("Greta", "locked"));
        Assert.False(locked.Success);
        Assert.Contains("Too many failed attempts", locked.Message);

        signInManagerMock
            .Setup(s => s.PasswordSignInAsync(user, "wrong", true, true))
            .ReturnsAsync(IdentitySignInResult.Failed);
        var wrong = await service.Login(new LoginRequest("Greta", "wrong"));
        Assert.False(wrong.Success);

        signInManagerMock
            .Setup(s => s.PasswordSignInAsync(user, "right", true, true))
            .ReturnsAsync(IdentitySignInResult.Success);
        var ok = await service.Login(new LoginRequest("Greta", "right"));
        Assert.True(ok.Success);
        Assert.Equal("Greta", ok.Username);

        signInManagerMock.Setup(s => s.SignOutAsync()).Returns(Task.CompletedTask);
        await service.Logout();
        signInManagerMock.Verify(s => s.SignOutAsync(), Times.Once);
    }
}