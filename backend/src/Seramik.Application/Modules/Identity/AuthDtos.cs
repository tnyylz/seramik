namespace Seramik.Application.Modules.Identity;

public sealed record RegisterRequest(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string Locale = "tr"
);

public sealed record LoginRequest(
    string Email,
    string Password,
    bool RememberMe = false,
    string? TwoFactorCode = null,
    string? RecoveryCode = null
);

public sealed record ConfirmEmailRequest(
    string UserId,
    string Token
);

public sealed record ResendConfirmationRequest(
    string Email,
    string Locale = "tr"
);

public sealed record ForgotPasswordRequest(
    string Email,
    string Locale = "tr"
);

public sealed record ResetPasswordRequest(
    string Email,
    string Token,
    string NewPassword
);

public sealed record ChangePasswordRequest(
    string CurrentPassword,
    string NewPassword
);

public sealed record EnableTwoFactorRequest(
    string Code
);

public sealed record DeleteAccountRequest(
    string Password
);

public sealed record UserInfoDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    IReadOnlyList<string> Roles,
    bool TwoFactorEnabled,
    bool RequiresTwoFactorSetup
);

public sealed record MeResponse(
    bool Authenticated,
    UserInfoDto? User
);

public sealed record LoginResultDto(
    bool Succeeded,
    bool RequiresTwoFactor,
    bool RequiresTwoFactorSetup,
    bool IsLockedOut,
    bool EmailNotConfirmed,
    UserInfoDto? User
);

public sealed record TwoFactorSetupDto(
    string SharedKey,
    string AuthenticatorUri,
    bool TwoFactorEnabled
);

public sealed record TwoFactorRecoveryCodesDto(
    IReadOnlyList<string> RecoveryCodes
);
