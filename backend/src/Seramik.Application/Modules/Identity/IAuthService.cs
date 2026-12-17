namespace Seramik.Application.Modules.Identity;

public interface IAuthService
{
    Task RegisterAsync(RegisterRequest request, string? remoteIp, CancellationToken ct = default);
    Task<bool> ConfirmEmailAsync(ConfirmEmailRequest request, CancellationToken ct = default);
    Task ResendConfirmationAsync(ResendConfirmationRequest request, CancellationToken ct = default);
    Task<LoginResultDto> LoginAsync(LoginRequest request, string? remoteIp, CancellationToken ct = default);
    Task LogoutAsync(Guid? userId, string? email, string? remoteIp, CancellationToken ct = default);
    Task<UserInfoDto?> GetCurrentUserAsync(Guid userId, CancellationToken ct = default);
    Task ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task<bool> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
    Task ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default);

    Task<TwoFactorSetupDto> GetTwoFactorSetupAsync(Guid userId, CancellationToken ct = default);
    Task<TwoFactorRecoveryCodesDto> EnableTwoFactorAsync(Guid userId, EnableTwoFactorRequest request, CancellationToken ct = default);
    Task DisableTwoFactorAsync(Guid userId, CancellationToken ct = default);
    Task<TwoFactorRecoveryCodesDto> RegenerateRecoveryCodesAsync(Guid userId, CancellationToken ct = default);
}

public interface IUserAnonymizationService
{
    Task AnonymizeUserAsync(Guid targetUserId, Guid? actorUserId, string? remoteIp, CancellationToken ct = default);
    Task DeleteOwnAccountAsync(Guid userId, string password, string? remoteIp, CancellationToken ct = default);
}
