using AWSS3PreSigned.ExternalLogic;
using AWSS3PreSigned.ExternalLogic.Models;
using NUnit.Framework;

namespace AWSS3PreSigned.Tests;

[TestFixture]
public class InputValidatorTests
{
    // ── Valid baseline values ─────────────────────────────────────────────────
    private const string ValidBucket      = "my-bucket-01";
    private const string ValidKey         = "uploads/file.pdf";
    private const string ValidRegion      = "eu-west-1";
    private const string ValidAccessKeyId = "ASIAIOSFODNN7EXAMPLE";   // STS prefix
    private const string ValidSecretKey   = "wJalrXUtnFEMI/K7MDENG/bPxRfiCYEXAMPLEKEY";
    private const string ValidToken       = "AQoDYXdzEJr//some-session-token";
    private const string ValidContentType = "image/jpeg";
    private const int    ValidExpiry      = 300;

    // ── BucketName ────────────────────────────────────────────────────────────
    [Test] public void BucketName_Null_ReturnsInvalidInput() =>
        AssertGetFail(bucketName: null, expectedCode: ErrorCodes.InvalidInput);

    [Test] public void BucketName_Empty_ReturnsInvalidInput() =>
        AssertGetFail(bucketName: "", expectedCode: ErrorCodes.InvalidInput);

    [Test] public void BucketName_TwoChars_ReturnsInvalidInput() =>
        AssertGetFail(bucketName: "ab", expectedCode: ErrorCodes.InvalidInput);

    [Test] public void BucketName_64Chars_ReturnsInvalidInput() =>
        AssertGetFail(bucketName: new string('a', 64), expectedCode: ErrorCodes.InvalidInput);

    [Test] public void BucketName_Uppercase_ReturnsInvalidInput() =>
        AssertGetFail(bucketName: "MyBucket", expectedCode: ErrorCodes.InvalidInput);

    [Test] public void BucketName_StartsWithHyphen_ReturnsInvalidInput() =>
        AssertGetFail(bucketName: "-bucket", expectedCode: ErrorCodes.InvalidInput);

    [Test] public void BucketName_Valid_IsValid() =>
        AssertGetOk(bucketName: ValidBucket);

    [Test] public void BucketName_MinLength3_IsValid() =>
        AssertGetOk(bucketName: "abc");

    // ── ObjectKey ─────────────────────────────────────────────────────────────
    [Test] public void ObjectKey_Null_ReturnsInvalidInput() =>
        AssertGetFail(objectKey: null, expectedCode: ErrorCodes.InvalidInput);

    [Test] public void ObjectKey_Empty_ReturnsInvalidInput() =>
        AssertGetFail(objectKey: "", expectedCode: ErrorCodes.InvalidInput);

    // ── ExpiresInSeconds ─────────────────────────────────────────────────────
    [Test] public void Expiry_Zero_ReturnsInvalidExpiry() =>
        AssertGetFail(expires: 0, expectedCode: ErrorCodes.InvalidExpiry);

    [Test] public void Expiry_Negative_ReturnsInvalidExpiry() =>
        AssertGetFail(expires: -1, expectedCode: ErrorCodes.InvalidExpiry);

    [Test] public void Expiry_43201_ReturnsInvalidExpiry() =>
        AssertGetFail(expires: 43_201, expectedCode: ErrorCodes.InvalidExpiry);

    [Test] public void Expiry_1_IsValid() =>
        AssertGetOk(expires: 1);

    [Test] public void Expiry_43200_IsValid() =>
        AssertGetOk(expires: 43_200);

    // ── AwsRegion ─────────────────────────────────────────────────────────────
    [Test] public void Region_Null_ReturnsInvalidInput() =>
        AssertGetFail(region: null, expectedCode: ErrorCodes.InvalidInput);

    [Test] public void Region_Underscore_ReturnsInvalidInput() =>
        AssertGetFail(region: "us_east_1", expectedCode: ErrorCodes.InvalidInput);

    [Test] public void Region_Valid_EuWest1_IsValid() =>
        AssertGetOk(region: "eu-west-1");

    [Test] public void Region_Valid_UsEast1_IsValid() =>
        AssertGetOk(region: "us-east-1");

    [Test] public void Region_Valid_ApSoutheast2_IsValid() =>
        AssertGetOk(region: "ap-southeast-2");

    // ── Credentials — SessionToken (primary STS guard) ────────────────────────
    [Test] public void SessionToken_Empty_ReturnsInvalidCredentialsType()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            ValidAccessKeyId, ValidSecretKey, sessionToken: "", serviceUrl: "");
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Code, Is.EqualTo(ErrorCodes.InvalidCredentialsType));
    }

    [Test] public void SessionToken_Null_ReturnsInvalidCredentialsType()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            ValidAccessKeyId, ValidSecretKey, sessionToken: null!, serviceUrl: "");
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Code, Is.EqualTo(ErrorCodes.InvalidCredentialsType));
    }

    [Test] public void SessionToken_Whitespace_ReturnsInvalidCredentialsType()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            ValidAccessKeyId, ValidSecretKey, sessionToken: "   ", serviceUrl: "");
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Code, Is.EqualTo(ErrorCodes.InvalidCredentialsType));
    }

    // ── Credentials — AKIA prefix detection ──────────────────────────────────
    [Test] public void AccessKeyId_AkiaPrefix_ReturnsInvalidCredentialsType()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            accessKeyId: "AKIAIOSFODNN7EXAMPLE", ValidSecretKey, ValidToken, serviceUrl: "");
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Code, Is.EqualTo(ErrorCodes.InvalidCredentialsType));
    }

    [Test] public void AccessKeyId_AsiaPrefix_IsValid()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            accessKeyId: "ASIAIOSFODNN7EXAMPLE", ValidSecretKey, ValidToken, serviceUrl: "");
        Assert.That(result.IsValid, Is.True);
    }

    [Test] public void AccessKeyId_Empty_ReturnsInvalidInput()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            accessKeyId: "", ValidSecretKey, ValidToken, serviceUrl: "");
        Assert.That(result.IsValid, Is.False);
        // SessionToken check runs first — empty accessKeyId check runs second
        // But token is valid here, so INVALID_INPUT
        Assert.That(result.Code, Is.EqualTo(ErrorCodes.InvalidInput));
    }

    [Test] public void SecretAccessKey_Empty_ReturnsInvalidInput()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            ValidAccessKeyId, secretAccessKey: "", ValidToken, serviceUrl: "");
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Code, Is.EqualTo(ErrorCodes.InvalidInput));
    }

    // ── ContentType (PUT only) ────────────────────────────────────────────────
    [Test] public void ContentType_NoSlash_ReturnsInvalidInput()
    {
        var result = InputValidator.ValidatePut(ValidBucket, ValidKey, ValidExpiry,
            contentType: "imagejpeg", ValidRegion, ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.False);
        Assert.That(result.Code, Is.EqualTo(ErrorCodes.InvalidInput));
    }

    [Test] public void ContentType_Null_ReturnsInvalidInput()
    {
        var result = InputValidator.ValidatePut(ValidBucket, ValidKey, ValidExpiry,
            contentType: null!, ValidRegion, ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.False);
    }

    [Test] public void ContentType_ImageJpeg_IsValid()
    {
        var result = InputValidator.ValidatePut(ValidBucket, ValidKey, ValidExpiry,
            contentType: "image/jpeg", ValidRegion, ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.True);
    }

    [Test] public void ContentType_ApplicationPdf_IsValid()
    {
        var result = InputValidator.ValidatePut(ValidBucket, ValidKey, ValidExpiry,
            contentType: "application/pdf", ValidRegion, ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.True);
    }

    // ── All valid ─────────────────────────────────────────────────────────────
    [Test] public void AllValid_Get_ReturnsOk()
    {
        var result = InputValidator.ValidateGet(ValidBucket, ValidKey, ValidExpiry, ValidRegion,
            ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.True);
        Assert.That(result.Code, Is.Empty);
    }

    [Test] public void AllValid_Put_ReturnsOk()
    {
        var result = InputValidator.ValidatePut(ValidBucket, ValidKey, ValidExpiry, ValidContentType,
            ValidRegion, ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.True);
    }

    // ── ErrorMessage never contains credential values ─────────────────────────
    [Test] public void ErrorMessage_NeverContainsSecretAccessKey()
    {
        var result = InputValidator.ValidatePut(ValidBucket, ValidKey, ValidExpiry, ValidContentType,
            ValidRegion, accessKeyId: "AKIAIOSFODNN7EXAMPLE",
            secretAccessKey: ValidSecretKey, ValidToken, "");
        Assert.That(result.ToErrorMessage(), Does.Not.Contain(ValidSecretKey));
    }

    // ── Helpers ───────────────────────────────────────────────────────────────
    private static void AssertGetFail(
        string? bucketName   = "USE_DEFAULT",
        string? objectKey    = "USE_DEFAULT",
        int     expires      = -999,
        string? region       = "USE_DEFAULT",
        string  expectedCode = ErrorCodes.InvalidInput)
    {
        var result = InputValidator.ValidateGet(
            bucketName == "USE_DEFAULT" ? ValidBucket : bucketName,
            objectKey  == "USE_DEFAULT" ? ValidKey    : objectKey,
            expires == -999 ? ValidExpiry : expires,
            region     == "USE_DEFAULT" ? ValidRegion : region,
            ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.False, $"Expected IsValid=false but got true. Code={result.Code}");
        Assert.That(result.Code, Is.EqualTo(expectedCode));
    }

    private static void AssertGetOk(
        string? bucketName = "USE_DEFAULT",
        string? objectKey  = "USE_DEFAULT",
        int     expires    = -999,
        string? region     = "USE_DEFAULT")
    {
        var result = InputValidator.ValidateGet(
            bucketName == "USE_DEFAULT" ? ValidBucket : bucketName,
            objectKey  == "USE_DEFAULT" ? ValidKey    : objectKey,
            expires == -999 ? ValidExpiry : expires,
            region     == "USE_DEFAULT" ? ValidRegion : region,
            ValidAccessKeyId, ValidSecretKey, ValidToken, "");
        Assert.That(result.IsValid, Is.True, $"Expected IsValid=true. Code={result.Code}, Msg={result.Message}");
    }
}
