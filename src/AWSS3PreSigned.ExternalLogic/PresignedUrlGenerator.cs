using Amazon.S3;
using Amazon.S3.Model;
using AWSS3PreSigned.ExternalLogic.Models;

namespace AWSS3PreSigned.ExternalLogic;

/// <summary>
/// Generates AWS S3 presigned URLs using the AWS SDK.
/// No network calls are made — signatures are computed locally via SigV4.
/// </summary>
public static class PresignedUrlGenerator
{
    private const string ExpiresAtFormat = "yyyy-MM-ddTHH:mm:ssZ";

    /// <summary>
    /// Generates a presigned GET URL for downloading an S3 object.
    /// </summary>
    /// <remarks>
    /// <para>
    /// ContentType is intentionally never set on the SDK request for GET operations.
    /// </para>
    /// <para>
    /// Root cause of the browser-GET bug: when <c>GetPreSignedUrlRequest.ContentType</c>
    /// is set to any non-null value — including an empty string — the AWS SDK for .NET
    /// adds <c>content-type</c> to <c>X-Amz-SignedHeaders</c>.  A browser navigating
    /// directly to a presigned GET URL does not send a <c>Content-Type</c> request header,
    /// so S3 computes a different signature and returns HTTP 403 SignatureDoesNotMatch.
    /// </para>
    /// <para>
    /// Keeping <c>ContentType = null</c> (the SDK default) results in
    /// <c>X-Amz-SignedHeaders=host</c> only, which is the correct and only safe value
    /// for browser-accessible GET presigned URLs.
    /// </para>
    /// </remarks>
    public static PresignedUrlResult GenerateGetUrl(
        IAmazonS3 s3Client,
        string bucketName,
        string objectKey,
        int expiresInSeconds)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = bucketName,
            Key        = objectKey,
            Verb       = HttpVerb.GET,
            Expires    = DateTime.UtcNow.AddSeconds(expiresInSeconds),
            Protocol   = Protocol.HTTPS,
            // ContentType is NOT assigned here — intentional.
            // Any non-null value (including "") causes the SDK to include
            // content-type in SignedHeaders, breaking browser-direct access.
        };

        // Safety invariant: verify ContentType is null before signing.
        // This guards against future refactors that might inadvertently set it.
        if (request.ContentType != null)
            throw new InvalidOperationException(
                "BUG: ContentType must not be set on a GET presigned URL request. " +
                "It would include content-type in X-Amz-SignedHeaders and break browser access.");

        var url = s3Client.GetPreSignedURL(request);
        return new PresignedUrlResult(url, FormatExpiry(request.Expires ?? DateTime.UtcNow.AddSeconds(expiresInSeconds)));
    }

    /// <summary>
    /// Generates a presigned PUT URL for uploading an S3 object.
    /// </summary>
    /// <remarks>
    /// ContentType is mandatory and is embedded in the SigV4 signature.
    /// The client that uses the URL to upload MUST send the exact same
    /// <c>Content-Type</c> header value. A different or missing value causes
    /// S3 to return HTTP 403 SignatureDoesNotMatch.
    /// </remarks>
    public static PresignedUrlResult GeneratePutUrl(
        IAmazonS3 s3Client,
        string bucketName,
        string objectKey,
        int expiresInSeconds,
        string contentType)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName  = bucketName,
            Key         = objectKey,
            Verb        = HttpVerb.PUT,
            Expires     = DateTime.UtcNow.AddSeconds(expiresInSeconds),
            Protocol    = Protocol.HTTPS,
            ContentType = contentType,   // Mandatory — included in SigV4 signature
        };

        var url = s3Client.GetPreSignedURL(request);
        return new PresignedUrlResult(url, FormatExpiry(request.Expires ?? DateTime.UtcNow.AddSeconds(expiresInSeconds)));
    }

    private static string FormatExpiry(DateTime expiry) =>
        expiry.ToUniversalTime().ToString(ExpiresAtFormat, System.Globalization.CultureInfo.InvariantCulture);
}
