namespace Identity.Api.Contracts;

public sealed record RegisterRequest(string Email, string Password, string DisplayName);
public sealed record LoginRequest(string Email, string Password);
public sealed record DeleteAccountRequest(string? Password);
public sealed record ForgotPasswordRequest(string? Email);
public sealed record ResetPasswordRequest(string? Token, string? Password);
public sealed record ChangePasswordRequest(string? CurrentPassword, string? NewPassword);
public sealed record UpdateProfileRequest(string? DisplayName);
public sealed record RefreshRequest(string RefreshToken);
public sealed record ClientErrorRequest(string Message, string? Source, string? StackTrace, string? Url);
