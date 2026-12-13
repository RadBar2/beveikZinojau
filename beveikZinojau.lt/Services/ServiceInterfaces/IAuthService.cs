using beveikZinojau.lt.Services.ServiceHelpers.Authentication;

namespace beveikZinojau.lt.Services.ServiceInterfaces;

public interface IAuthService
{
    Task<AuthResponse> Login(LoginRequest request);
    Task Logout();
    Task<AuthResponse> Register(RegisterRequest request);
}
