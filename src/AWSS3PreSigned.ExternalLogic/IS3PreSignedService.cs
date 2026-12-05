using OutSystems.ExternalLibraries.SDK;

namespace AWSS3PreSigned.ExternalLogic;

/// <summary>
/// ODC External Logic interface for generating AWS S3 presigned URLs.
/// Accepts only STS temporary credentials (AccessKeyId + SecretAccessKey + SessionToken).
/// </summary>
[OSInterface(
    Name             = "AWSS3PreSigned",
    IconResourceName = "AWSS3PreSigned.ExternalLogic.resources.awss3presigned.png",
    Description = "Generates AWS S3 presigned URLs for direct client GET (download) and PUT (upload) " +
                  "operations. Only STS temporary credentials are accepted.")]
public interface IS3PreSignedService
{
    /// <summary>
    /// Generates a time-limited presigned URL for downloading (GET) an S3 object.
    /// The returned URL can be used directly by any HTTP client without AWS credentials.
    /// </summary>
    [OSAction(
        Description =
            "Generates a time-limited presigned URL for downloading (GET) an S3 object. " +
            "Requires STS temporary credentials (AccessKeyId + SecretAccessKey + SessionToken). " +
            "The URL is valid for ExpiresInSeconds seconds or until the STS session expires, " +
            "whichever comes first.")]
    void GetObjectPreSignedUrl(
        [OSParameter(Description = "S3 bucket name. Lowercase, 3–63 chars, letters/digits/hyphens.")]
        string bucketName,

        [OSParameter(Description = "S3 object key (path within the bucket, e.g. 'documents/report.pdf').")]
        string objectKey,

        [OSParameter(Description = "URL validity in seconds. Min: 1. Max: 43200 (12 h). " +
            "Must not exceed the remaining STS session duration.")]
        int expiresInSeconds,

        [OSParameter(Description = "AWS region (e.g. 'eu-west-1', 'us-east-1').")]
        string awsRegion,

        [OSParameter(Description = "STS temporary Access Key ID (typically starts with 'ASIA'). " +
            "Obtain via AssumeRole using the AWS STS Connector.")]
        string accessKeyId,

        [OSParameter(Description = "STS temporary Secret Access Key.")]
        string secretAccessKey,

        [OSParameter(Description = "STS Session Token. Required — must not be empty. " +
            "Obtain via AssumeRole using the AWS STS Connector.")]
        string sessionToken,

        [OSParameter(Description = "Set True to use path-style URLs " +
            "(required for S3-compatible endpoints such as LocalStack). Default: False.")]
        bool forcePathStyle,

        [OSParameter(Description = "Custom S3-compatible endpoint URL " +
            "(e.g. 'http://localhost:4566' for LocalStack). Leave empty for AWS.")]
        string serviceUrl,

        out string presignedUrl,
        out string expiresAt,
        out string errorMessage
    );

    /// <summary>
    /// Generates a time-limited presigned URL for uploading (PUT) an S3 object.
    /// ContentType is embedded in the SigV4 signature. The client MUST send the exact
    /// same Content-Type header — a different value will result in HTTP 403 from S3.
    /// </summary>
    [OSAction(
        Description =
            "Generates a time-limited presigned URL for uploading (PUT) an S3 object. " +
            "ContentType is embedded in the AWS SigV4 signature — the client MUST send the " +
            "exact same Content-Type header or S3 returns HTTP 403. " +
            "Requires STS temporary credentials.")]
    void PutObjectPreSignedUrl(
        [OSParameter(Description = "S3 bucket name. Lowercase, 3–63 chars, letters/digits/hyphens.")]
        string bucketName,

        [OSParameter(Description = "S3 object key (destination path, e.g. 'uploads/photo.jpg').")]
        string objectKey,

        [OSParameter(Description = "URL validity in seconds. Min: 1. Max: 43200 (12 h). " +
            "Must not exceed the remaining STS session duration.")]
        int expiresInSeconds,

        [OSParameter(Description = "MIME type included in the SigV4 signature " +
            "(e.g. 'image/jpeg', 'application/pdf', 'application/octet-stream'). " +
            "The client MUST use this exact value as the Content-Type header when uploading.")]
        string contentType,

        [OSParameter(Description = "AWS region (e.g. 'eu-west-1', 'us-east-1').")]
        string awsRegion,

        [OSParameter(Description = "STS temporary Access Key ID (typically starts with 'ASIA'). " +
            "Obtain via AssumeRole using the AWS STS Connector.")]
        string accessKeyId,

        [OSParameter(Description = "STS temporary Secret Access Key.")]
        string secretAccessKey,

        [OSParameter(Description = "STS Session Token. Required — must not be empty. " +
            "Obtain via AssumeRole using the AWS STS Connector.")]
        string sessionToken,

        [OSParameter(Description = "Set True to use path-style URLs " +
            "(required for S3-compatible endpoints such as LocalStack). Default: False.")]
        bool forcePathStyle,

        [OSParameter(Description = "Custom S3-compatible endpoint URL " +
            "(e.g. 'http://localhost:4566' for LocalStack). Leave empty for AWS.")]
        string serviceUrl,

        out string presignedUrl,
        out string expiresAt,
        out string errorMessage
    );
}
