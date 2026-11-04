namespace ExamDesk.Core.Contracts;

/// <summary>Stable error codes shared by client and server. The desktop app localizes them as "Error.{Code}".</summary>
public enum ApiErrorCode
{
    Unknown,
    Unauthorized,
    SessionExpired,
    Forbidden,
    NotFound,
    Validation,
    Conflict,
    PasswordPolicy,
    InvalidCredentials,
    ActiveAttemptExists,
    AttemptLimitReached,
    TestNotAvailable,
    AccessCodeInvalid,
    AccessCodeExpired,
    AccessCodeUsed,
    AttemptClosed,
    TimeExpired,
    MfaInvalid,
    ReviewNotAllowed,
    ServerUnavailable,
    TooManyRequests
}

public sealed class ApiException : Exception
{
    public ApiErrorCode Code { get; }
    public string? Detail { get; }

    public ApiException(ApiErrorCode code, string? detail = null)
        : base(detail is null ? code.ToString() : $"{code}: {detail}")
    {
        Code = code;
        Detail = detail;
    }

    public int HttpStatus => Code switch
    {
        ApiErrorCode.Unauthorized or ApiErrorCode.SessionExpired or ApiErrorCode.InvalidCredentials => 401,
        ApiErrorCode.Forbidden or ApiErrorCode.ReviewNotAllowed => 403,
        ApiErrorCode.NotFound => 404,
        ApiErrorCode.Conflict or ApiErrorCode.ActiveAttemptExists or ApiErrorCode.AttemptClosed => 409,
        ApiErrorCode.TooManyRequests => 429,
        ApiErrorCode.ServerUnavailable => 503,
        ApiErrorCode.Unknown => 500,
        _ => 400
    };
}

/// <summary>JSON body returned by the server for any failed call.</summary>
public sealed class ApiErrorBody
{
    public ApiErrorCode Code { get; set; }
    public string? Detail { get; set; }
}
