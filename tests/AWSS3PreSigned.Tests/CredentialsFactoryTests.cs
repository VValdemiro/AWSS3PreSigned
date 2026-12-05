using Amazon.Runtime;
using AWSS3PreSigned.ExternalLogic;
using NUnit.Framework;

namespace AWSS3PreSigned.Tests;

[TestFixture]
public class CredentialsFactoryTests
{
    [Test]
    public void Create_WithSessionToken_ReturnsSessionAWSCredentials()
    {
        var creds = CredentialsFactory.Create(
            "ASIAIOSFODNN7EXAMPLE",
            "wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY",
            "AQoDYXdzEJr//token");

        Assert.That(creds, Is.InstanceOf<SessionAWSCredentials>());
    }

    [Test]
    public void Create_ReturnsImmutableCredentialsWithCorrectValues()
    {
        const string keyId     = "ASIAIOSFODNN7EXAMPLE";
        const string secret    = "wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY";
        const string token     = "AQoDYXdzEJr//token";

        var creds    = CredentialsFactory.Create(keyId, secret, token);
        var immutable = creds.GetCredentials();

        Assert.That(immutable.AccessKey,    Is.EqualTo(keyId));
        Assert.That(immutable.SecretKey,    Is.EqualTo(secret));
        Assert.That(immutable.Token,        Is.EqualTo(token));
        Assert.That(immutable.UseToken,     Is.True);
    }
}
