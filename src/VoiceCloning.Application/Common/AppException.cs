namespace VoiceCloning.Application.Common;

public enum ErrorKind
{
    Validation,
    Unauthorized,
    PaymentRequired,
    Forbidden,
    NotFound,
    Conflict,
    Unavailable,
}

/// <summary>An expected failure. The code is stable and is what clients translate for the user.</summary>
public sealed class AppException(ErrorKind kind, string code, string message) : Exception(message)
{
    public ErrorKind Kind { get; } = kind;
    public string Code { get; } = code;

    public static AppException Validation(string code, string message) => new(ErrorKind.Validation, code, message);

    public static AppException NotFound(string what) => new(ErrorKind.NotFound, "not_found", $"{what} was not found.");
}
