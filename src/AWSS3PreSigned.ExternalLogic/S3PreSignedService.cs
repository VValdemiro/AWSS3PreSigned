using Amazon.Runtime;
using Amazon.S3;
using AWSS3PreSigned.ExternalLogic.Models;
using Microsoft.Extensions.Logging;

namespace AWSS3PreSigned.ExternalLogic;

/// <summary>
/// Implements <see cref="IS3PreSignedService"/> for ODC External Logic.
/// Orchestrates validation, credential creation, S3 client setup, and URL generation.
/// </summary>
public sealed class S3PreSignedService : IS3PreSignedService
{
    private readonly ILogger<S3PreSignedService> _logger;

    /// <summary>
    /// ODC runtime injects ILogger via this constructor.
    /// </summary>
    public S3PreSignedService(ILogger<S3PreSignedService> logger)
    {
        _logger = logger;
    }

    /// <inheritdoc/>
    public void GetObjectPreSignedUrl(
        string bucketName,
        string objectKey,
        int expiresInSeconds,
        string awsRegion,
        string accessKeyId,
        string secretAccessKey,
        string sessionToken,
        bool forcePathStyle,
        string serviceUrl,
        out string presignedUrl,
        out string expiresAt,
        out string errorMessage)
    {
        presignedUrl = string.Empty;
        expiresAt    = string.Empty;
        errorMessage = string.Empty;

        // [1] Validate inputs — no SDK calls with invalid data
        var validation = InputValidator.ValidateGet(
            bucketName, objectKey, expiresInSeconds, awsRegion,
            accessKeyId, secretAccessKey, sessionToken, serviceUrl);

        if (!validation.IsValid)
        {
            errorMessage = validation.ToErrorMessage();
            _logger.LogWarning("GetObjectPreSignedUrl validation failed. Code={Code}", validation.Code);
            return;
        }

        // [2] Log STS credential usage (no credential values in log)
        _logger.LogWarning(
            "GetObjectPreSignedUrl: STS temporary credentials in use. " +
            "URL validity is bounded by both ExpiresInSeconds and the STS session expiry.");

        ExecutePresignedUrlGeneration(
            bucketName, objectKey, expiresInSeconds, contentType: null,
            awsRegion, accessKeyId, secretAccessKey, sessionToken,
            forcePathStyle, serviceUrl, isGetOperation: true,
            out presignedUrl, out expiresAt, out errorMessage);
    }

    /// <inheritdoc/>
    public void PutObjectPreSignedUrl(
        string bucketName,
        string objectKey,
        int expiresInSeconds,
        string contentType,
        string awsRegion,
        string accessKeyId,
        string secretAccessKey,
        string sessionToken,
        bool forcePathStyle,
        string serviceUrl,
        out string presignedUrl,
        out string expiresAt,
        out string errorMessage)
    {
        presignedUrl = string.Empty;
        expiresAt    = string.Empty;
        errorMessage = string.Empty;

        // [1] Validate inputs
        var validation = InputValidator.ValidatePut(
            bucketName, objectKey, expiresInSeconds, contentType, awsRegion,
            accessKeyId, secretAccessKey, sessionToken, serviceUrl);

        if (!validation.IsValid)
        {
            errorMessage = validation.ToErrorMessage();
            _logger.LogWarning("PutObjectPreSignedUrl validation failed. Code={Code}", validation.Code);
            return;
        }

        // [2] Log STS credential usage
        _logger.LogWarning(
            "PutObjectPreSignedUrl: STS temporary credentials in use. " +
            "URL validity is bounded by both ExpiresInSeconds and the STS session expiry.");

        ExecutePresignedUrlGeneration(
            bucketName, objectKey, expiresInSeconds, contentType,
            awsRegion, accessKeyId, secretAccessKey, sessionToken,
            forcePathStyle, serviceUrl, isGetOperation: false,
            out presignedUrl, out expiresAt, out errorMessage);
    }

    // ── Core execution ─────────────────────────────────────────────────────────

    private void ExecutePresignedUrlGeneration(
        string bucketName,
        string objectKey,
        int expiresInSeconds,
        string? contentType,
        string awsRegion,
        string accessKeyId,
        string secretAccessKey,
        string sessionToken,
        bool forcePathStyle,
        string serviceUrl,
        bool isGetOperation,
        out string presignedUrl,
        out string expiresAt,
        out string errorMessage)
    {
        presignedUrl = string.Empty;
        expiresAt    = string.Empty;
        errorMessage = string.Empty;

        IAmazonS3? s3Client = null;
        try
        {
            // [3] Build credentials — SessionToken guaranteed non-empty by validator
            var creds = CredentialsFactory.Create(accessKeyId, secretAccessKey, sessionToken);

            // [4] Build S3 client
            s3Client = S3ClientFactory.Create(creds, awsRegion, forcePathStyle, serviceUrl);

            // [5] Generate URL — no network call
            PresignedUrlResult result = isGetOperation
                ? PresignedUrlGenerator.GenerateGetUrl(s3Client, bucketName, objectKey, expiresInSeconds)
                : PresignedUrlGenerator.GeneratePutUrl(s3Client, bucketName, objectKey, expiresInSeconds, contentType!);

            presignedUrl = result.Url;
            expiresAt    = result.ExpiresAt;
        }
        catch (AmazonServiceException ex) when (IsExpiredCredentials(ex))
        {
            // STS token expired — controlled message, no token value exposed
            errorMessage = $"{ErrorCodes.CredentialsExpired}: The provided STS credentials have expired. " +
                           "Obtain new temporary credentials via AssumeRole.";
            _logger.LogWarning(
                "STS credentials expired during presigned URL generation. ErrorCode={ErrorCode}",
                ex.ErrorCode);
        }
        catch (AmazonS3Exception ex)
        {
            // AWS S3 error — only expose the ErrorCode (not the full message which may contain internals)
            errorMessage = $"{ErrorCodes.S3Error}: {ex.ErrorCode}";
            _logger.LogError(
                ex,
                "S3 error during presigned URL generation. ErrorCode={ErrorCode}",
                ex.ErrorCode);
        }
        catch (AmazonServiceException ex)
        {
            // Other AWS service errors
            errorMessage = $"{ErrorCodes.S3Error}: {ex.ErrorCode}";
            _logger.LogError(
                ex,
                "AWS service error during presigned URL generation. ErrorCode={ErrorCode}",
                ex.ErrorCode);
        }
        catch (Exception ex)
        {
            // Unexpected error — generic message to caller, full details only in logs
            errorMessage = $"{ErrorCodes.UnexpectedError}: An unexpected error occurred. " +
                           "Check server logs for details.";
            _logger.LogError(ex, "Unexpected error during presigned URL generation.");
        }
        finally
        {
            s3Client?.Dispose();
        }
    }

    private static bool IsExpiredCredentials(AmazonServiceException ex) =>
        ex.ErrorCode is "ExpiredToken" or "ExpiredTokenException"
        || (ex.Message?.Contains("expired", StringComparison.OrdinalIgnoreCase) ?? false);
}
