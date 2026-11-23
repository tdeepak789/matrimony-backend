namespace Matrimony.Application.Auth;

public interface IAuthService
{
    Task<RegisterResponse> RegisterAsync(RegisterRequest request, CancellationToken ct);
    Task<AuthSession> VerifyRegistrationAsync(VerifyRegistrationRequest request, CancellationToken ct);
    Task ResendOtpAsync(ResendOtpRequest request, CancellationToken ct);

    Task<AuthSession> LoginAsync(LoginRequest request, CancellationToken ct);
    Task<AuthSession> RefreshAsync(string? refreshToken, CancellationToken ct);
    Task LogoutAsync(string? refreshToken, CancellationToken ct);

    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct);

    Task DeactivateAsync(Guid userId, CancellationToken ct);
    Task<CurrentUser> GetCurrentUserAsync(Guid userId, CancellationToken ct);
}
