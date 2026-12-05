using Amazon.S3;
using Amazon.S3.Model;
using AWSS3PreSigned.ExternalLogic;
using Moq;
using NUnit.Framework;

namespace AWSS3PreSigned.Tests;

[TestFixture]
public class PresignedUrlGeneratorTests
{
    private const string FakeUrl    = "https://my-bucket.s3.eu-west-1.amazonaws.com/key?X-Amz-Signature=abc";
    private const string BucketName = "my-bucket";
    private const string ObjectKey  = "uploads/file.pdf";
    private const int    Expiry     = 300;

    private Mock<IAmazonS3> _s3Mock = null!;

    [SetUp]
    public void SetUp()
    {
        _s3Mock = new Mock<IAmazonS3>(MockBehavior.Strict);
        _s3Mock
            .Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Returns(FakeUrl);
    }

    // ── GenerateGetUrl ────────────────────────────────────────────────────────

    [Test]
    public void GenerateGetUrl_ReturnsNonEmptyUrl()
    {
        var result = PresignedUrlGenerator.GenerateGetUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry);
        Assert.That(result.Url, Is.EqualTo(FakeUrl));
    }

    [Test]
    public void GenerateGetUrl_SetsVerbToGet()
    {
        GetPreSignedUrlRequest? captured = null;
        _s3Mock.Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback<GetPreSignedUrlRequest>(r => captured = r)
            .Returns(FakeUrl);

        PresignedUrlGenerator.GenerateGetUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry);

        Assert.That(captured, Is.Not.Null);
        Assert.That(captured!.Verb, Is.EqualTo(HttpVerb.GET));
    }

    [Test]
    public void GenerateGetUrl_SetsProtocolToHttps()
    {
        GetPreSignedUrlRequest? captured = null;
        _s3Mock.Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback<GetPreSignedUrlRequest>(r => captured = r)
            .Returns(FakeUrl);

        PresignedUrlGenerator.GenerateGetUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry);

        Assert.That(captured!.Protocol, Is.EqualTo(Protocol.HTTPS));
    }

    [Test]
    public void GenerateGetUrl_ExpiresAt_IsInFuture()
    {
        var before = DateTime.UtcNow;
        var result = PresignedUrlGenerator.GenerateGetUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry);
        var parsed = DateTime.Parse(result.ExpiresAt, null, System.Globalization.DateTimeStyles.RoundtripKind);
        Assert.That(parsed, Is.GreaterThan(before));
    }

    [Test]
    public void GenerateGetUrl_ExpiresAt_HasIso8601Format()
    {
        var result = PresignedUrlGenerator.GenerateGetUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry);
        // Should parse without exception and be UTC
        var parsed = DateTime.Parse(result.ExpiresAt, null, System.Globalization.DateTimeStyles.RoundtripKind);
        Assert.That(parsed.Kind, Is.EqualTo(DateTimeKind.Utc).Or.EqualTo(DateTimeKind.Unspecified));
    }

    [Test]
    public void GenerateGetUrl_DoesNotSetContentType()
    {
        GetPreSignedUrlRequest? captured = null;
        _s3Mock.Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback<GetPreSignedUrlRequest>(r => captured = r)
            .Returns(FakeUrl);

        PresignedUrlGenerator.GenerateGetUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry);

        Assert.That(captured!.ContentType, Is.Null.Or.Empty);
    }

    // ── GeneratePutUrl ────────────────────────────────────────────────────────

    [Test]
    public void GeneratePutUrl_SetsVerbToPut()
    {
        GetPreSignedUrlRequest? captured = null;
        _s3Mock.Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback<GetPreSignedUrlRequest>(r => captured = r)
            .Returns(FakeUrl);

        PresignedUrlGenerator.GeneratePutUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry, "image/jpeg");

        Assert.That(captured!.Verb, Is.EqualTo(HttpVerb.PUT));
    }

    [Test]
    public void GeneratePutUrl_SetsContentType()
    {
        GetPreSignedUrlRequest? captured = null;
        _s3Mock.Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback<GetPreSignedUrlRequest>(r => captured = r)
            .Returns(FakeUrl);

        PresignedUrlGenerator.GeneratePutUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry, "image/jpeg");

        Assert.That(captured!.ContentType, Is.EqualTo("image/jpeg"));
    }

    [Test]
    public void GeneratePutUrl_SetsProtocolToHttps()
    {
        GetPreSignedUrlRequest? captured = null;
        _s3Mock.Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>()))
            .Callback<GetPreSignedUrlRequest>(r => captured = r)
            .Returns(FakeUrl);

        PresignedUrlGenerator.GeneratePutUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry, "application/pdf");

        Assert.That(captured!.Protocol, Is.EqualTo(Protocol.HTTPS));
    }

    [Test]
    public void GeneratePutUrl_ReturnsNonEmptyUrl()
    {
        var result = PresignedUrlGenerator.GeneratePutUrl(
            _s3Mock.Object, BucketName, ObjectKey, Expiry, "application/octet-stream");
        Assert.That(result.Url, Is.EqualTo(FakeUrl));
    }

    [Test]
    public void GeneratePutUrl_ExpiresAt_IsInFuture()
    {
        var before = DateTime.UtcNow;
        var result = PresignedUrlGenerator.GeneratePutUrl(_s3Mock.Object, BucketName, ObjectKey, Expiry, "text/plain");
        var parsed = DateTime.Parse(result.ExpiresAt, null, System.Globalization.DateTimeStyles.RoundtripKind);
        Assert.That(parsed, Is.GreaterThan(before));
    }
}
