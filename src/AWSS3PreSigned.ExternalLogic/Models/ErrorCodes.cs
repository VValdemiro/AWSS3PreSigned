namespace AWSS3PreSigned.ExternalLogic.Models;

/// <summary>
/// Fixed error codes returned in ErrorMessage outputs.
/// Messages are controlled — no credentials or internal details are exposed.
/// </summary>
public static class ErrorCodes
{
    /// <summary>Caller provided long-term IAM credentials (AKIA prefix) or omitted SessionToken.</summary>
    public const string InvalidCredentialsType = "INVALID_CREDENTIALS_TYPE";

    /// <summary>The STS session token has expired.</summary>
    public const string CredentialsExpired = "CREDENTIALS_EXPIRED";

    /// <summary>ExpiresInSeconds is outside the valid range (1–43200).</summary>
    public const string InvalidExpiry = "INVALID_EXPIRY";

    /// <summary>One or more input parameters failed validation.</summary>
    public const string InvalidInput = "INVALID_INPUT";

    /// <summary>AWS S3 returned an error. Followed by the AWS ErrorCode.</summary>
    public const string S3Error = "S3_ERROR";

    /// <summary>An unexpected non-AWS exception occurred. Details are in server logs.</summary>
    public const string UnexpectedError = "UNEXPECTED_ERROR";
}
