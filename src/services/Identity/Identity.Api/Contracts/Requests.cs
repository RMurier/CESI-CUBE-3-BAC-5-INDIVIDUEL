namespace Identity.Api.Contracts;

public sealed record RegisterRequest(string Email, string Password, string DisplayName);
public sealed record LoginRequest(string Email, string Password);
public sealed record DeleteAccountRequest(string? Password);
public sealed record RefreshRequest(string RefreshToken);
public sealed record ClientErrorRequest(string Message, string? Source, string? StackTrace, string? Url);
