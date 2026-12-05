using Amazon.Runtime;

namespace AWSS3PreSigned.ExternalLogic;

/// <summary>
/// Creates AWS credentials objects from validated STS temporary credentials.
/// SessionToken is guaranteed non-empty by InputValidator before this is called.
/// </summary>
public static class CredentialsFactory
{
    /// <summary>
    /// Creates <see cref="SessionAWSCredentials"/> from the three STS credential components.
    /// </summary>
    /// <param name="accessKeyId">STS temporary Access Key ID.</param>
    /// <param name="secretAccessKey">STS temporary Secret Access Key.</param>
    /// <param name="sessionToken">STS Session Token (required).</param>
    public static AWSCredentials Create(
        string accessKeyId,
        string secretAccessKey,
        string sessionToken) =>
        new SessionAWSCredentials(accessKeyId, secretAccessKey, sessionToken);
}
