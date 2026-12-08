using Amazon;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using AWSS3PreSigned.ExternalLogic;
using AWSS3PreSigned.ExternalLogic.Models;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace AWSS3PreSigned.Tests;

/// <summary>
/// Tests that verify the X-Amz-SignedHeaders value in generated presigned URLs.
///
/// These tests use the real AWS SDK to generate URLs with structurally valid
/// (but fake) STS credentials — no network calls are made.
///
/// They are distinct from real AWS browser tests: they confirm the SDK-generated
/// URL has the correct query-string parameters, but do not confirm S3 accepts them.
/// Real AWS integration results are documented separately in tasks.md.
/// </summary>
[TestFixture]
public class SignedHeadersTests
{
    // Structurally valid STS credentials (fake — no real AWS access).
    // The SDK accepts these for local URL generation without network calls.
    private const string FakeKeyId   = "ASIAIOSFODNN7EXAMPLE";
    private const string FakeSecret  = "wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY";
    private const string FakeToken   = "AQoDYXdzEJr//example-session-token";
    private const string BucketName  = "my-test-bucket";
    private const string Region      = "eu-west-1";

    private IAmazonS3 _s3Client = null!;

    [SetUp]
    public void SetUp()
    {
        var creds  = new SessionAWSCredentials(FakeKeyId, FakeSecret, FakeToken);
        var config = new AmazonS3Config { RegionEndpoint = RegionEndpoint.GetBySystemName(Region) };
        _s3Client  = new AmazonS3Client(creds, config);
    }

    [TearDown]
    public void TearDown() => _s3Client.Dispose();

    // ── Helpers ───────────────────────────────────────────────────────────────

    /// <summary>
    /// Returns the decoded value of X-Amz-SignedHeaders from a presigned URL,
    /// e.g. "host" or "content-type;host".
    /// </summary>
    private static string ExtractSignedHeaders(string url)
    {
        // The raw URL has X-Amz-SignedHeaders=host or X-Amz-SignedHeaders=content-type%3Bhost
        const string marker = "X-Amz-SignedHeaders=";
        var idx = url.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        Assert.That(idx, Is.GreaterThanOrEqualTo(0), "X-Amz-SignedHeaders not found in URL.");
        var start = idx + marker.Length;
        var end   = url.IndexOf('&', start);
        var raw   = end > 0 ? url[start..end] : url[start..];
        return Uri.UnescapeDataString(raw);
    }

    private static bool UrlContains(string url, string fragment) =>
        url.Contains(fragment, StringComparison.OrdinalIgnoreCase);

    // ── GET signed headers ────────────────────────────────────────────────────

    [Test]
    [Description("GET URL must only sign 'host' — browsers do not send Content-Type on GET")]
    public void GetUrl_SignedHeaders_IsHostOnly()
    {
        var result = PresignedUrlGenerator.GenerateGetUrl(
            _s3Client, BucketName, "docs/file.pdf", expiresInSeconds: 300);

        var signedHeaders = ExtractSignedHeaders(result.Url);
        Assert.That(signedHeaders, Is.EqualTo("host"),
            $"GET presigned URL must contain X-Amz-SignedHeaders=host, not '{signedHeaders}'. " +
            "Including content-type causes HTTP 403 SignatureDoesNotMatch when the URL is opened in a browser.");
    }

    [Test]
    [Description("GET URL must not include 'content-type' anywhere in the signed headers parameter")]
    public void GetUrl_SignedHeaders_DoesNotContainContentType()
    {
        var result = PresignedUrlGenerator.GenerateGetUrl(
            _s3Client, BucketName, "docs/file.pdf", expiresInSeconds: 300);

        var signedHeaders = ExtractSignedHeaders(result.Url);
        Assert.That(signedHeaders, Does.Not.Contain("content-type"),
            "GET URL must not have content-type in X-Amz-SignedHeaders.");
    }

    [Test]
    [Description("GET URL must include X-Amz-Security-Token (STS credentials)")]
    public void GetUrl_ContainsSecurityToken()
    {
        var result = PresignedUrlGenerator.GenerateGetUrl(
            _s3Client, BucketName, "docs/file.pdf", expiresInSeconds: 300);

        Assert.That(UrlContains(result.Url, "X-Amz-Security-Token"),
            Is.True,
            "GET presigned URL must include X-Amz-Security-Token when STS credentials are used.");
    }

    [Test]
    [Description("GET URL must include standard SigV4 query parameters")]
    public void GetUrl_ContainsSigV4Parameters()
    {
        var result = PresignedUrlGenerator.GenerateGetUrl(
            _s3Client, BucketName, "docs/file.pdf", expiresInSeconds: 300);

        Assert.Multiple(() =>
        {
            Assert.That(UrlContains(result.Url, "X-Amz-Algorithm=AWS4-HMAC-SHA256"), Is.True, "Missing X-Amz-Algorithm");
            Assert.That(UrlContains(result.Url, "X-Amz-Credential="),               Is.True, "Missing X-Amz-Credential");
            Assert.That(UrlContains(result.Url, "X-Amz-Date="),                     Is.True, "Missing X-Amz-Date");
            Assert.That(UrlContains(result.Url, "X-Amz-Expires="),                  Is.True, "Missing X-Amz-Expires");
            Assert.That(UrlContains(result.Url, "X-Amz-Signature="),                Is.True, "Missing X-Amz-Signature");
        });
    }

    // ── PUT signed headers ────────────────────────────────────────────────────

    [Test]
    [Description("PUT URL must sign 'content-type;host' — the client MUST send this exact Content-Type")]
    public void PutUrl_SignedHeaders_IsContentTypeAndHost()
    {
        var result = PresignedUrlGenerator.GeneratePutUrl(
            _s3Client, BucketName, "uploads/photo.jpg", expiresInSeconds: 300, contentType: "image/jpeg");

        var signedHeaders = ExtractSignedHeaders(result.Url);
        Assert.That(signedHeaders, Is.EqualTo("content-type;host"),
            $"PUT presigned URL must contain X-Amz-SignedHeaders=content-type;host, not '{signedHeaders}'.");
    }

    [Test]
    [Description("PUT URL must include X-Amz-Security-Token (STS credentials)")]
    public void PutUrl_ContainsSecurityToken()
    {
        var result = PresignedUrlGenerator.GeneratePutUrl(
            _s3Client, BucketName, "uploads/photo.jpg", expiresInSeconds: 300, contentType: "image/jpeg");

        Assert.That(UrlContains(result.Url, "X-Amz-Security-Token"),
            Is.True,
            "PUT presigned URL must include X-Amz-Security-Token when STS credentials are used.");
    }

    [Test]
    [Description("PUT URL must include standard SigV4 query parameters")]
    public void PutUrl_ContainsSigV4Parameters()
    {
        var result = PresignedUrlGenerator.GeneratePutUrl(
            _s3Client, BucketName, "uploads/photo.jpg", expiresInSeconds: 300, contentType: "application/pdf");

        Assert.Multiple(() =>
        {
            Assert.That(UrlContains(result.Url, "X-Amz-Algorithm=AWS4-HMAC-SHA256"), Is.True, "Missing X-Amz-Algorithm");
            Assert.That(UrlContains(result.Url, "X-Amz-Credential="),               Is.True, "Missing X-Amz-Credential");
            Assert.That(UrlContains(result.Url, "X-Amz-Signature="),                Is.True, "Missing X-Amz-Signature");
        });
    }

    // ── PUT Content-Type validation (via service layer) ───────────────────────

    [Test]
    [Description("PUT with null ContentType must be rejected by InputValidator")]
    public void PutUrl_NullContentType_RejectsBeforeSdk()
    {
        var svc = new S3PreSignedService(NullLogger<S3PreSignedService>.Instance);
        svc.PutObjectPreSignedUrl(
            BucketName, "file.pdf", 300, contentType: null!,
            Region, FakeKeyId, FakeSecret, FakeToken, false, "",
            out var url, out _, out var err);

        Assert.That(url, Is.Empty,  "No URL should be generated for null ContentType.");
        Assert.That(err, Does.StartWith(ErrorCodes.InvalidInput), $"Expected INVALID_INPUT, got: {err}");
    }

    [Test]
    [Description("PUT with empty ContentType must be rejected by InputValidator")]
    public void PutUrl_EmptyContentType_RejectsBeforeSdk()
    {
        var svc = new S3PreSignedService(NullLogger<S3PreSignedService>.Instance);
        svc.PutObjectPreSignedUrl(
            BucketName, "file.pdf", 300, contentType: "",
            Region, FakeKeyId, FakeSecret, FakeToken, false, "",
            out var url, out _, out var err);

        Assert.That(url, Is.Empty);
        Assert.That(err, Does.StartWith(ErrorCodes.InvalidInput), $"Expected INVALID_INPUT, got: {err}");
    }

    [Test]
    [Description("PUT with whitespace-only ContentType must be rejected by InputValidator")]
    public void PutUrl_WhitespaceContentType_RejectsBeforeSdk()
    {
        var svc = new S3PreSignedService(NullLogger<S3PreSignedService>.Instance);
        svc.PutObjectPreSignedUrl(
            BucketName, "file.pdf", 300, contentType: "   ",
            Region, FakeKeyId, FakeSecret, FakeToken, false, "",
            out var url, out _, out var err);

        Assert.That(url, Is.Empty);
        Assert.That(err, Does.StartWith(ErrorCodes.InvalidInput), $"Expected INVALID_INPUT, got: {err}");
    }

    // ── Query-string encoding — special object key characters ─────────────────

    [TestCase("uploads/my file with spaces.pdf",   Description = "Spaces in key")]
    [TestCase("uploads/café résumé.pdf",             Description = "Unicode characters")]
    [TestCase("uploads/file+name.pdf",               Description = "Plus sign")]
    [TestCase("uploads/path/to/file (1).pdf",        Description = "Parentheses")]
    [TestCase("uploads/file&name=value.pdf",         Description = "Ampersand and equals")]
    [Description("GET URL generation must succeed for keys with special characters (SDK handles encoding)")]
    public void GetUrl_SpecialCharactersInKey_SdkHandlesEncoding(string objectKey)
    {
        // Should not throw — the SDK handles RFC 3986 encoding
        Assert.DoesNotThrow(() =>
        {
            var result = PresignedUrlGenerator.GenerateGetUrl(
                _s3Client, BucketName, objectKey, expiresInSeconds: 300);

            Assert.That(result.Url, Is.Not.Empty, $"Expected non-empty URL for key: '{objectKey}'");
            // SignedHeaders must still be host-only regardless of key
            var sh = ExtractSignedHeaders(result.Url);
            Assert.That(sh, Is.EqualTo("host"),
                $"Special-character key must not change SignedHeaders. Got: '{sh}'");
        }, $"SDK threw for key: '{objectKey}'");
    }

    [TestCase("uploads/my file with spaces.pdf",   Description = "Spaces in key")]
    [TestCase("uploads/café résumé.pdf",             Description = "Unicode characters")]
    [TestCase("uploads/file+name.pdf",               Description = "Plus sign")]
    [Description("PUT URL generation must succeed for keys with special characters (SDK handles encoding)")]
    public void PutUrl_SpecialCharactersInKey_SdkHandlesEncoding(string objectKey)
    {
        Assert.DoesNotThrow(() =>
        {
            var result = PresignedUrlGenerator.GeneratePutUrl(
                _s3Client, BucketName, objectKey, expiresInSeconds: 300, contentType: "application/octet-stream");

            Assert.That(result.Url, Is.Not.Empty);
            var sh = ExtractSignedHeaders(result.Url);
            Assert.That(sh, Is.EqualTo("content-type;host"),
                $"Special-character key must not change PUT SignedHeaders. Got: '{sh}'");
        }, $"SDK threw for key: '{objectKey}'");
    }

    // ── Safety invariant in PresignedUrlGenerator ─────────────────────────────

    [Test]
    [Description("GenerateGetUrl must never assign ContentType on the SDK request object")]
    public void GetUrl_SdkRequest_ContentTypeIsNull()
    {
        // The SDK sets ContentType to null by default.
        // We verify this invariant holds by calling GenerateGetUrl with a real client
        // and confirming that content-type does NOT appear in SignedHeaders.
        // (The runtime guard in GenerateGetUrl would throw if ContentType were non-null.)
        var result = PresignedUrlGenerator.GenerateGetUrl(
            _s3Client, BucketName, "test.pdf", expiresInSeconds: 60);

        // Confirm via the generated URL — the SDK would include content-type in SignedHeaders
        // if ContentType were set, even to empty string.
        var sh = ExtractSignedHeaders(result.Url);
        Assert.That(sh, Is.EqualTo("host"),
            "ContentType must remain null on GET requests. " +
            $"X-Amz-SignedHeaders was '{sh}' instead of 'host'.");
    }
}
