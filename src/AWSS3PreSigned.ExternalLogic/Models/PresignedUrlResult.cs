namespace AWSS3PreSigned.ExternalLogic.Models;

/// <summary>
/// The successful result of a presigned URL generation operation.
/// </summary>
/// <param name="Url">The generated presigned URL.</param>
/// <param name="ExpiresAt">ISO 8601 UTC expiry string, e.g. "2026-12-05T14:30:00Z".</param>
public sealed record PresignedUrlResult(string Url, string ExpiresAt);
