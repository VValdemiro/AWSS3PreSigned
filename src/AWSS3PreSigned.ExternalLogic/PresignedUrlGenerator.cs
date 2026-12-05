using Amazon.S3;
using Amazon.S3.Model;
using AWSS3PreSigned.ExternalLogic.Models;

namespace AWSS3PreSigned.ExternalLogic;

/// <summary>
/// Generates AWS S3 presigned URLs using the AWS SDK.
/// No network calls are made — signatures are computed locally.
/// </summary>
public static class PresignedUrlGenerator
{
    private const string ExpiresAtFormat = "yyyy-MM-ddTHH:mm:ssZ";

    /// <summary>
    /// Generates a presigned GET URL for downloading an S3 object.
    /// </summary>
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
        };

        var url = s3Client.GetPreSignedURL(request);
        return new PresignedUrlResult(url, FormatExpiry(request.Expires ?? DateTime.UtcNow.AddSeconds(expiresInSeconds)));
    }

    /// <summary>
    /// Generates a presigned PUT URL for uploading an S3 object.
    /// ContentType is embedded in the SigV4 signature — the client MUST send the
    /// exact same Content-Type header or S3 will return HTTP 403.
    /// </summary>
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
            ContentType = contentType,
        };

        var url = s3Client.GetPreSignedURL(request);
        return new PresignedUrlResult(url, FormatExpiry(request.Expires ?? DateTime.UtcNow.AddSeconds(expiresInSeconds)));
    }

    private static string FormatExpiry(DateTime expiry) =>
        expiry.ToUniversalTime().ToString(ExpiresAtFormat, System.Globalization.CultureInfo.InvariantCulture);
}
