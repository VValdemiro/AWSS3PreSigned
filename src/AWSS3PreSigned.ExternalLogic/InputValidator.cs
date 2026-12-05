using System.Text;
using System.Text.RegularExpressions;
using AWSS3PreSigned.ExternalLogic.Models;

namespace AWSS3PreSigned.ExternalLogic;

/// <summary>
/// Validates all input parameters before any AWS SDK call.
/// Returns controlled error codes — never exposes credential values.
/// </summary>
public static partial class InputValidator
{
    // S3 bucket name: 3–63 chars, lowercase letters, digits, hyphens.
    // Must start and end with a letter or digit.
    [GeneratedRegex(@"^[a-z0-9][a-z0-9\-]{1,61}[a-z0-9]$", RegexOptions.Compiled)]
    private static partial Regex BucketNameRegex();

    // AWS region: e.g. eu-west-1, us-east-1, ap-southeast-2
    [GeneratedRegex(@"^[a-z]{2}-[a-z]+-\d+$", RegexOptions.Compiled)]
    private static partial Regex AwsRegionRegex();

    private const int MinExpiresSeconds = 1;
    private const int MaxExpiresSeconds = 43_200;    // 12 hours — max STS session
    private const int MaxObjectKeyBytes = 1_024;

    /// <summary>Validates inputs for the GetObjectPreSignedUrl action.</summary>
    public static ValidationResult ValidateGet(
        string? bucketName,
        string? objectKey,
        int expiresInSeconds,
        string? awsRegion,
        string? accessKeyId,
        string? secretAccessKey,
        string? sessionToken,
        string? serviceUrl)
    {
        var credResult = ValidateCredentials(accessKeyId, secretAccessKey, sessionToken);
        if (!credResult.IsValid) return credResult;

        var commonResult = ValidateCommon(bucketName, objectKey, expiresInSeconds, awsRegion);
        if (!commonResult.IsValid) return commonResult;

        return ValidationResult.Ok();
    }

    /// <summary>Validates inputs for the PutObjectPreSignedUrl action.</summary>
    public static ValidationResult ValidatePut(
        string? bucketName,
        string? objectKey,
        int expiresInSeconds,
        string? contentType,
        string? awsRegion,
        string? accessKeyId,
        string? secretAccessKey,
        string? sessionToken,
        string? serviceUrl)
    {
        var credResult = ValidateCredentials(accessKeyId, secretAccessKey, sessionToken);
        if (!credResult.IsValid) return credResult;

        var commonResult = ValidateCommon(bucketName, objectKey, expiresInSeconds, awsRegion);
        if (!commonResult.IsValid) return commonResult;

        if (string.IsNullOrWhiteSpace(contentType) || !contentType.Contains('/'))
            return ValidationResult.Fail(
                ErrorCodes.InvalidInput,
                "ContentType must be a valid MIME type (e.g. 'image/jpeg', 'application/pdf').");

        return ValidationResult.Ok();
    }

    // ── Private helpers ────────────────────────────────────────────────────────

    private static ValidationResult ValidateCredentials(
        string? accessKeyId,
        string? secretAccessKey,
        string? sessionToken)
    {
        // SessionToken is the primary STS guard — must be present
        if (string.IsNullOrWhiteSpace(sessionToken))
            return ValidationResult.Fail(
                ErrorCodes.InvalidCredentialsType,
                "Only STS temporary credentials are accepted. SessionToken is required.");

        if (string.IsNullOrWhiteSpace(accessKeyId))
            return ValidationResult.Fail(
                ErrorCodes.InvalidInput,
                "AccessKeyId is required.");

        // Heuristic: long-term IAM keys start with AKIA; STS keys start with ASIA
        if (accessKeyId.StartsWith("AKIA", StringComparison.OrdinalIgnoreCase))
            return ValidationResult.Fail(
                ErrorCodes.InvalidCredentialsType,
                "Only STS temporary credentials are accepted. " +
                "AccessKeyId starting with 'AKIA' indicates a long-term IAM key, which is not permitted.");

        if (string.IsNullOrWhiteSpace(secretAccessKey))
            return ValidationResult.Fail(
                ErrorCodes.InvalidInput,
                "SecretAccessKey is required.");

        return ValidationResult.Ok();
    }

    private static ValidationResult ValidateCommon(
        string? bucketName,
        string? objectKey,
        int expiresInSeconds,
        string? awsRegion)
    {
        if (string.IsNullOrWhiteSpace(bucketName) || !BucketNameRegex().IsMatch(bucketName))
            return ValidationResult.Fail(
                ErrorCodes.InvalidInput,
                "BucketName must be 3–63 lowercase alphanumeric characters or hyphens, " +
                "starting and ending with a letter or digit.");

        if (string.IsNullOrWhiteSpace(objectKey))
            return ValidationResult.Fail(ErrorCodes.InvalidInput, "ObjectKey is required.");

        if (Encoding.UTF8.GetByteCount(objectKey) > MaxObjectKeyBytes)
            return ValidationResult.Fail(
                ErrorCodes.InvalidInput,
                $"ObjectKey must not exceed {MaxObjectKeyBytes} bytes (UTF-8).");

        if (expiresInSeconds < MinExpiresSeconds || expiresInSeconds > MaxExpiresSeconds)
            return ValidationResult.Fail(
                ErrorCodes.InvalidExpiry,
                $"ExpiresInSeconds must be between {MinExpiresSeconds} and {MaxExpiresSeconds}.");

        if (string.IsNullOrWhiteSpace(awsRegion) || !AwsRegionRegex().IsMatch(awsRegion))
            return ValidationResult.Fail(
                ErrorCodes.InvalidInput,
                "AwsRegion must be a valid AWS region identifier (e.g. 'eu-west-1').");
        return ValidationResult.Ok();
    }
}
