using Amazon;
using Amazon.Runtime;
using Amazon.S3;

namespace AWSS3PreSigned.ExternalLogic;

/// <summary>
/// Creates and configures <see cref="IAmazonS3"/> instances.
/// Returns the interface to allow mocking in tests.
/// </summary>
public static class S3ClientFactory
{
    /// <summary>
    /// Creates an <see cref="IAmazonS3"/> configured for the given region and options.
    /// </summary>
    /// <param name="credentials">STS temporary credentials.</param>
    /// <param name="awsRegion">AWS region identifier (e.g. "eu-west-1").</param>
    /// <param name="forcePathStyle">True to use path-style URLs (for S3-compatible endpoints).</param>
    /// <param name="serviceUrl">Custom endpoint URL; empty string or null for AWS.</param>
    public static IAmazonS3 Create(
        AWSCredentials credentials,
        string awsRegion,
        bool forcePathStyle,
        string? serviceUrl)
    {
        var config = new AmazonS3Config
        {
            RegionEndpoint = RegionEndpoint.GetBySystemName(awsRegion),
            ForcePathStyle  = forcePathStyle,
        };

        if (!string.IsNullOrWhiteSpace(serviceUrl))
            config.ServiceURL = serviceUrl;

        return new AmazonS3Client(credentials, config);
    }
}
