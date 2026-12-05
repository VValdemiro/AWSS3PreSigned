# AWSS3PreSigned — ODC External Library

<p align="center">
  <img src="icon.jpg" width="128" alt="AWSS3PreSigned icon" />
</p>

<p align="center">
  <strong>AWS S3 Presigned URL generator for OutSystems Developer Cloud (ODC)</strong><br/>
  Generate time-limited GET and PUT presigned URLs using STS temporary credentials.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/.NET-10.0-512BD4?logo=dotnet" alt=".NET 10"/>
  <img src="https://img.shields.io/badge/AWS_SDK-4.1.2.1-FF9900?logo=amazon-aws" alt="AWS SDK V4"/>
  <img src="https://img.shields.io/badge/ODC-External_Logic-red?logo=outsystems" alt="ODC"/>
  <img src="https://img.shields.io/badge/tests-63_passed-brightgreen" alt="63 tests"/>
  <img src="https://img.shields.io/badge/security-STS_only-blue" alt="STS only"/>
</p>

---

## Overview

**AWSS3PreSigned** is a C# External Logic library for OutSystems Developer Cloud (ODC) that exposes two server actions for generating AWS S3 presigned URLs directly from low-code flows:

| Action | Operation | Description |
|--------|-----------|-------------|
| `GetObjectPreSignedUrl` | GET | Generate a time-limited URL for downloading an S3 object |
| `PutObjectPreSignedUrl` | PUT | Generate a time-limited URL for uploading an S3 object |

The library accepts **only AWS STS temporary credentials** — permanent IAM keys are explicitly rejected. URL generation is a **local cryptographic operation** (SigV4 signature): no network call is made to S3 during URL creation.

---

## Features

- 🔐 **STS-only authentication** — `AccessKeyId + SecretAccessKey + SessionToken` required; long-term IAM keys (`AKIA*`) are rejected at input validation
- ⏱️ **Configurable expiry** — 1 second to 12 hours (43,200 s), aligned with the maximum STS session duration
- 📎 **Content-Type binding** — for PUT URLs, the MIME type is embedded in the SigV4 signature; the client must send the exact same `Content-Type` header
- 🌍 **Multi-region** — any AWS region via the `awsRegion` parameter
- 🔌 **S3-compatible endpoints** — `serviceUrl` + `forcePathStyle` for LocalStack, MinIO, etc.
- 🛡️ **Secure error messages** — controlled error codes; credentials never appear in logs or outputs
- 🧪 **63 unit tests** — full coverage of validation, credential logic, URL generation, embedded resource verification, and security invariants

---

## Requirements

### ODC environment
- OutSystems Developer Cloud (ODC) with External Logic upload permission
- AWS STS Connector (from ODC Forge) installed in the consuming app

### AWS infrastructure
- S3 bucket with the objects to access
- IAM Role with `s3:GetObject` and/or `s3:PutObject` on the bucket
- IAM User (or Role) with `sts:AssumeRole` permission for the above role

### Build environment (for contributors)
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- PowerShell 7+ (for `build.ps1`)

---

## Installation

### From the release ZIP (recommended)

1. Download `AWSS3PreSigned.zip` from [Releases](../../releases).
2. In the ODC Portal, go to your app → **External Logic** → **Upload**.
3. Upload the ZIP. The portal detects two actions: `GetObjectPreSignedUrl` and `PutObjectPreSignedUrl`.
4. Click **Publish**.
5. In ODC Studio, add the library actions as public elements.

### Build from source

```powershell
git clone https://github.com/VValdemiro/AWSS3PreSigned.git
cd AWSS3PreSigned
.\build.ps1
# Output: AWSS3PreSigned.zip (ready for ODC Portal upload)
```

---

## Usage

### ODC Studio flow

```
1. Read Secret Settings from your app:
   - Aws_AccessKeyId_Base    (Secret)
   - Aws_SecretAccessKey_Base (Secret)
   - Aws_RoleArn              (Text)
   - Aws_Region               (Text)

2. Call AWS STS Connector → AssumeRole(
       RoleArn         = Aws_RoleArn,
       RoleSessionName = "ODC-" + UserId,
       DurationSeconds = 3600
   )
   → Returns: TempKeyId, TempSecret, TempToken, Expiration

3. Call GetObjectPreSignedUrl(
       BucketName      = "my-bucket",
       ObjectKey       = "documents/report.pdf",
       ExpiresInSeconds = 300,
       AwsRegion       = Aws_Region,
       AccessKeyId     = TempKeyId,
       SecretAccessKey = TempSecret,
       SessionToken    = TempToken,
       ForcePathStyle  = False,
       ServiceUrl      = ""
   )
   → Returns: PresignedUrl, ExpiresAt, ErrorMessage

4. Use PresignedUrl in the frontend (browser fetch, mobile HTTP client, etc.)
```

### Action signatures

#### `GetObjectPreSignedUrl`

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `bucketName` | Text | ✅ | S3 bucket name (lowercase, 3–63 chars) |
| `objectKey` | Text | ✅ | Object path within the bucket |
| `expiresInSeconds` | Integer | ✅ | URL validity: 1–43200 seconds |
| `awsRegion` | Text | ✅ | AWS region (e.g. `eu-west-1`) |
| `accessKeyId` | Text | ✅ | STS temporary Access Key ID (`ASIA…`) |
| `secretAccessKey` | Text | ✅ | STS temporary Secret Access Key |
| `sessionToken` | Text | ✅ | STS Session Token — **must not be empty** |
| `forcePathStyle` | Boolean | ✅ | `True` for LocalStack/MinIO; `False` for AWS |
| `serviceUrl` | Text | ✅ | Custom endpoint URL; leave empty for AWS |
| `presignedUrl` *(out)* | Text | — | Generated URL, or empty on error |
| `expiresAt` *(out)* | Text | — | ISO 8601 UTC expiry, or empty on error |
| `errorMessage` *(out)* | Text | — | Error code + message, or empty on success |

#### `PutObjectPreSignedUrl`

Same parameters as `GetObjectPreSignedUrl`, plus:

| Parameter | Type | Required | Description |
|-----------|------|----------|-------------|
| `contentType` | Text | ✅ | MIME type embedded in signature (e.g. `image/jpeg`). The client **must** send this exact `Content-Type` header |

---

## Security model

### Credentials

| Credential type | Accepted | Reason |
|----------------|----------|--------|
| STS temporary (`ASIA…` prefix + `SessionToken`) | ✅ | Short-lived, auditable, least-privilege |
| IAM long-term (`AKIA…` prefix) | ❌ | Rejected by `InputValidator` |
| No `SessionToken` | ❌ | Rejected — STS is mandatory |

### Error codes

All error messages use controlled codes — credentials never appear in outputs or logs:

| Code | Trigger |
|------|---------|
| `INVALID_CREDENTIALS_TYPE` | Missing `SessionToken` or `AKIA` prefix detected |
| `CREDENTIALS_EXPIRED` | STS session token has expired |
| `INVALID_EXPIRY` | `ExpiresInSeconds` outside 1–43200 |
| `INVALID_INPUT` | Any other invalid parameter |
| `S3_ERROR:{ErrorCode}` | AWS S3 returned an error |
| `UNEXPECTED_ERROR` | Non-AWS exception (details in server logs only) |

### Recommended IAM setup

**IAM Role (assumed via STS — used by this library):**
```json
{
  "Effect": "Allow",
  "Action": ["s3:GetObject", "s3:PutObject"],
  "Resource": "arn:aws:s3:::YOUR-BUCKET/*"
}
```

**Trust policy (with ExternalId to prevent confused deputy):**
```json
{
  "Effect": "Allow",
  "Principal": { "AWS": "arn:aws:iam::ACCOUNT:user/IAM-USER" },
  "Action": "sts:AssumeRole",
  "Condition": { "StringEquals": { "sts:ExternalId": "YOUR-EXTERNAL-ID" } }
}
```

**IAM User (base credentials stored in ODC Secret Settings):**
```json
{
  "Effect": "Allow",
  "Action": "sts:AssumeRole",
  "Resource": "arn:aws:iam::ACCOUNT:role/ROLE-NAME"
}
```

---

## Project structure

```
AWSS3PreSigned/
├── src/
│   └── AWSS3PreSigned.ExternalLogic/
│       ├── AWSS3PreSigned.ExternalLogic.csproj
│       ├── IS3PreSignedService.cs          # ODC interface ([OSInterface]/[OSAction])
│       ├── S3PreSignedService.cs           # Orchestration + error handling
│       ├── InputValidator.cs               # All parameter validation
│       ├── CredentialsFactory.cs           # Creates SessionAWSCredentials
│       ├── S3ClientFactory.cs              # Configures AmazonS3Client
│       ├── PresignedUrlGenerator.cs        # Local SigV4 URL generation
│       ├── resources/
│       │   └── awss3presigned.png          # Library icon (embedded resource)
│       └── Models/
│           ├── ErrorCodes.cs
│           ├── PresignedUrlResult.cs
│           └── ValidationResult.cs
├── tests/
│   └── AWSS3PreSigned.Tests/
│       ├── InputValidatorTests.cs          # 38 tests
│       ├── CredentialsFactoryTests.cs      # 2 tests
│       ├── PresignedUrlGeneratorTests.cs   # 11 tests
│       ├── S3PreSignedServiceTests.cs      # 7 tests
│       └── EmbeddedResourceTests.cs        # 5 tests
├── AWSS3PreSigned.slnx
├── build.ps1                               # Build + package script
├── icon.jpg                                # Original icon (1024×1024)
├── requirements.md                         # Functional, non-functional, security requirements
├── design.md                               # Architecture, auth strategy, interface contracts
├── tasks.md                                # Implementation plan + test mapping
└── security-review.md                      # Threat model, risk analysis, IAM policy templates
```

---

## NuGet dependencies

| Package | Version | Purpose |
|---------|---------|---------|
| `OutSystems.ExternalLibraries.SDK` | 1.7.0 | ODC `[OSInterface]`, `[OSAction]`, `[OSParameter]` attributes |
| `AWSSDK.S3` | 4.1.2.1 | S3 presigned URL generation (`GetPreSignedURL`) |
| `Microsoft.Extensions.Logging.Abstractions` | 10.0.0 | Structured logging via `ILogger` injected by ODC runtime |

> `AWSSDK.SecurityToken` is **not required** — `SessionAWSCredentials` lives in `AWSSDK.Core`, which is a transitive dependency of `AWSSDK.S3`.

---

## Running tests

```powershell
dotnet test AWSS3PreSigned.slnx -c Release
```

Expected output:
```
Passed!  - Failed: 0, Passed: 63, Skipped: 0, Total: 63
```

---

## Building the deployment package

```powershell
.\build.ps1
```

This runs `dotnet publish` targeting `linux-x64 / net10.0` (ODC container runtime) and creates `AWSS3PreSigned.zip` with all DLLs at the root — the structure required by the ODC Portal.

---

## Important limitations

| Limitation | Detail |
|-----------|--------|
| **STS session expiry** | A presigned URL expires at `min(ExpiresInSeconds, STS session remaining time)`. If the STS session expires in 15 minutes but you request a 1-hour URL, the URL is only valid for 15 minutes. |
| **Content-Type binding (PUT)** | The `Content-Type` is part of the SigV4 signature. A PUT request with a different or missing `Content-Type` header returns HTTP 403 from S3. |
| **No OIDC federation** | Automatic OIDC/`AssumeRoleWithWebIdentity` between ODC and AWS is not supported in this version. Use the STS `AssumeRole` flow instead. |
| **External Logic Settings** | ODC External Libraries cannot read app Secret Settings directly. The consuming app must read credentials from its own Settings and pass them as action parameters. |

---

## Changelog

### v1.0.0
- Initial release
- `GetObjectPreSignedUrl` and `PutObjectPreSignedUrl` actions
- STS-only credential model (long-term IAM keys rejected)
- .NET 10 / `linux-x64` / AWS SDK V4.1.2.1
- 63 unit tests including embedded resource verification

---

## License

This project is licensed under the [MIT License](LICENSE).

---

## Author

**Valdemiro Viegas**  
[GitHub](https://github.com/VValdemiro) · [valdemiroviegas@yahoo.com](mailto:valdemiroviegas@yahoo.com)
