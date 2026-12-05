# Design — AWSS3PreSigned (ODC External Library)

> **Versão:** 3.0 — arquitectura aprovada, implementação autorizada  
> **Data:** Dezembro 2026

---

## 1. Arquitectura

```
┌─────────────────────────────────────────────────────────────────┐
│                       ODC Application                           │
│                                                                 │
│  Secret Settings (configurados por ambiente no ODC Portal)      │
│  ├── Aws_AccessKeyId_Base     (Secret)                          │
│  ├── Aws_SecretAccessKey_Base (Secret)                          │
│  ├── Aws_RoleArn              (Text)                            │
│  └── Aws_Region               (Text)                            │
│           │                                                     │
│           ▼  lidos em ODC Studio Server Actions                 │
│  ┌────────────────────────────────────────────────────────┐     │
│  │  AWS STS Connector (Forge)                             │     │
│  │  AssumeRole → TempKeyId + TempSecret + SessionToken    │     │
│  └───────────────────────┬────────────────────────────────┘     │
│                          │ 3 credenciais temporárias            │
│                          ▼                                      │
│  ┌────────────────────────────────────────────────────────┐     │
│  │  External Logic: AWSS3PreSigned.ExternalLogic           │     │
│  │  .NET 10 · linux-x64 · AWSSDK.S3 4.1.2.1              │     │
│  │                                                        │     │
│  │  [OSInterface] IS3PreSignedService                     │     │
│  │  ├── GetObjectPreSignedUrl(...)  ← cálculo local       │     │
│  │  └── PutObjectPreSignedUrl(...)  ← cálculo local       │     │
│  │                                                        │     │
│  │  InputValidator → CredentialsFactory → S3ClientFactory │     │
│  │               → PresignedUrlGenerator                  │     │
│  └────────────────────────────────────────────────────────┘     │
└─────────────────────────────────────────────────────────────────┘
              │ URL pré-assinado (string)
              ▼
  Frontend (browser/app móvel)
  └── GET/PUT directo ao AWS S3 — sem credenciais
```

A geração de URL pré-assinado **não faz chamadas de rede**. O SDK calcula a assinatura SigV4 localmente com as credenciais fornecidas.

---

## 2. Assinatura definitiva das acções ODC

### `GetObjectPreSignedUrl`

```csharp
[OSInterface(Name = "AWSS3PreSigned",
    Description = "Generates AWS S3 presigned URLs for direct client access.")]
public interface IS3PreSignedService
{
    [OSAction(Description =
        "Generates a time-limited presigned URL for downloading (GET) an S3 object. " +
        "Requires STS temporary credentials (AccessKeyId + SecretAccessKey + SessionToken).")]
    void GetObjectPreSignedUrl(
        [OSParameter(Description = "S3 bucket name (lowercase, 3–63 chars).")]
        string bucketName,

        [OSParameter(Description = "S3 object key (path within the bucket, e.g. 'uploads/file.pdf').")]
        string objectKey,

        [OSParameter(Description = "URL validity in seconds. Min: 1. Max: 43200 (12 h). " +
            "Must not exceed the remaining STS session duration.")]
        int expiresInSeconds,

        [OSParameter(Description = "AWS region endpoint (e.g. 'eu-west-1', 'us-east-1').")]
        string awsRegion,

        [OSParameter(Description = "STS temporary Access Key ID (starts with ASIA).")]
        string accessKeyId,

        [OSParameter(Description = "STS temporary Secret Access Key.")]
        string secretAccessKey,

        [OSParameter(Description = "STS Session Token. Required — must not be empty.")]
        string sessionToken,

        [OSParameter(Description = "Set True to use path-style URLs (for S3-compatible endpoints like LocalStack). Default: False.")]
        bool forcePathStyle,

        [OSParameter(Description = "Custom S3-compatible endpoint URL (e.g. 'http://localhost:4566'). Leave empty for AWS.")]
        string serviceUrl,

        out string presignedUrl,   // The generated presigned URL, or empty on error.
        out string expiresAt,      // ISO 8601 UTC expiry (e.g. '2026-12-05T14:30:00Z'), or empty on error.
        out string errorMessage    // Error code + description, or empty on success.
    );
```

### `PutObjectPreSignedUrl`

```csharp
    [OSAction(Description =
        "Generates a time-limited presigned URL for uploading (PUT) an S3 object. " +
        "ContentType is embedded in the SigV4 signature — the client MUST send the " +
        "exact same Content-Type header or S3 will return HTTP 403. " +
        "Requires STS temporary credentials.")]
    void PutObjectPreSignedUrl(
        [OSParameter(Description = "S3 bucket name (lowercase, 3–63 chars).")]
        string bucketName,

        [OSParameter(Description = "S3 object key (destination path, e.g. 'uploads/photo.jpg').")]
        string objectKey,

        [OSParameter(Description = "URL validity in seconds. Min: 1. Max: 43200 (12 h). " +
            "Must not exceed the remaining STS session duration.")]
        int expiresInSeconds,

        [OSParameter(Description = "MIME type included in the SigV4 signature (e.g. 'image/jpeg', 'application/pdf'). " +
            "The client MUST send this exact value as the Content-Type header.")]
        string contentType,

        [OSParameter(Description = "AWS region endpoint (e.g. 'eu-west-1', 'us-east-1').")]
        string awsRegion,

        [OSParameter(Description = "STS temporary Access Key ID (starts with ASIA).")]
        string accessKeyId,

        [OSParameter(Description = "STS temporary Secret Access Key.")]
        string secretAccessKey,

        [OSParameter(Description = "STS Session Token. Required — must not be empty.")]
        string sessionToken,

        [OSParameter(Description = "Set True to use path-style URLs (for S3-compatible endpoints like LocalStack). Default: False.")]
        bool forcePathStyle,

        [OSParameter(Description = "Custom S3-compatible endpoint URL (e.g. 'http://localhost:4566'). Leave empty for AWS.")]
        string serviceUrl,

        out string presignedUrl,
        out string expiresAt,
        out string errorMessage
    );
}
```

---

## 3. Autenticação AWS — Decisão Final (DA-02)

### 3.1 Apenas credenciais STS temporárias

O componente aceita **exclusivamente** credenciais STS (os três campos juntos):
- `AccessKeyId` — começa com `ASIA` (credenciais temporárias STS).
- `SecretAccessKey` — chave secreta temporária.
- `SessionToken` — token de sessão. **Obrigatório. Não pode ser vazio.**

Se `SessionToken` for vazio ou nulo, o `InputValidator` rejeita imediatamente com código `INVALID_CREDENTIALS_TYPE` e nunca chama o SDK.

### 3.2 Porque `AWSSDK.SecurityToken` não é necessário

| Classe | Namespace | Pacote |
|--------|-----------|--------|
| `SessionAWSCredentials` | `Amazon.Runtime` | `AWSSDK.Core` (transitivo via `AWSSDK.S3`) |
| `BasicAWSCredentials` | `Amazon.Runtime` | `AWSSDK.Core` (transitivo via `AWSSDK.S3`) |
| `AssumeRoleRequest` | `Amazon.SecurityToken.Model` | `AWSSDK.SecurityToken` |
| `AmazonSecurityTokenServiceClient` | `Amazon.SecurityToken` | `AWSSDK.SecurityToken` |

Este componente usa apenas `SessionAWSCredentials` — disponível em `AWSSDK.Core`, que é dependência transitiva de `AWSSDK.S3 4.1.2.1`. Não há chamadas ao STS, logo `AWSSDK.SecurityToken` é excluído.

### 3.3 Validação do prefixo de credencial (defesa em profundidade)

```csharp
// Heurística: credenciais STS temporárias têm AccessKeyId a começar com "ASIA"
// Credenciais IAM de longa duração começam com "AKIA"
// Esta verificação não é exaustiva mas detecta o erro mais comum
if (accessKeyId.StartsWith("AKIA", StringComparison.OrdinalIgnoreCase))
{
    return ValidationResult.Fail(
        "INVALID_CREDENTIALS_TYPE",
        "Only STS temporary credentials are accepted. " +
        "AccessKeyId starting with 'AKIA' indicates a long-term IAM key, which is not permitted.");
}
```

---

## 4. Content-Type na Assinatura PUT (DA-04)

```csharp
var request = new GetPreSignedUrlRequest
{
    BucketName  = bucketName,
    Key         = objectKey,
    Verb        = HttpVerb.PUT,
    Expires     = DateTime.UtcNow.AddSeconds(expiresInSeconds),
    Protocol    = Protocol.HTTPS,
    ContentType = contentType,   // incluído na assinatura SigV4 — obrigatório no PUT do cliente
};
```

**Consequência:** O cliente (browser, app) que usa o URL pré-assinado para fazer PUT **deve** enviar o header `Content-Type: <valor>` exactamente. Um valor diferente ou omitido resulta em HTTP 403 do S3.

---

## 5. Estratégia de Erros Seguros (SQ-01)

Nenhuma regex genérica. Mensagens controladas por código:

```csharp
public static class ErrorCodes
{
    public const string InvalidCredentialsType = "INVALID_CREDENTIALS_TYPE";
    public const string CredentialsExpired     = "CREDENTIALS_EXPIRED";
    public const string InvalidExpiry          = "INVALID_EXPIRY";
    public const string InvalidInput           = "INVALID_INPUT";
    public const string S3Error                = "S3_ERROR";
    public const string UnexpectedError        = "UNEXPECTED_ERROR";
}
```

Cada código tem uma mensagem fixa que nunca inclui valores de credenciais, stack traces, nem URLs pré-assinados.

---

## 6. Fluxo interno de execução

```
GetObjectPreSignedUrl / PutObjectPreSignedUrl:

  presignedUrl = ""
  expiresAt    = ""
  errorMessage = ""

  [1] InputValidator.ValidateGet/Put(params)
        → se !IsValid: errorMessage = resultado; return

  [2] logger.LogWarning("STS credentials used for presigned URL generation.")

  [3] creds = CredentialsFactory.Create(accessKeyId, secretAccessKey, sessionToken)
      // SessionAWSCredentials — sessionToken garantidamente não vazio (passo 1)

  [4] s3Client = S3ClientFactory.Create(creds, awsRegion, forcePathStyle, serviceUrl)

  [5] try:
        result = PresignedUrlGenerator.GenerateGet/PutUrl(s3Client, ...)
        presignedUrl = result.Url
        expiresAt    = result.ExpiresAt

      catch AmazonServiceException ex quando ex.Message contém "expired":
        errorMessage = "CREDENTIALS_EXPIRED: The provided STS credentials have expired."
        logger.LogWarning("STS credentials expired.")

      catch AmazonS3Exception ex:
        errorMessage = $"S3_ERROR: {ex.ErrorCode}"   // apenas o código AWS
        logger.LogError(ex, "S3 presigned URL generation failed. ErrorCode={ErrorCode}", ex.ErrorCode)

      catch Exception ex:
        errorMessage = "UNEXPECTED_ERROR: An unexpected error occurred."
        logger.LogError(ex, "Unexpected error in {Action}.", actionName)

      finally:
        s3Client?.Dispose()
```

---

## 7. Estrutura definitiva do projecto

```
AWSS3PreSigned/
├── src/
│   └── AWSS3PreSigned.ExternalLogic/
│       ├── AWSS3PreSigned.ExternalLogic.csproj
│       ├── IS3PreSignedService.cs          ← interface OSInterface/OSAction
│       ├── S3PreSignedService.cs           ← implementação; orquestra os internos
│       ├── InputValidator.cs               ← valida todos os parâmetros
│       ├── CredentialsFactory.cs           ← cria SessionAWSCredentials
│       ├── S3ClientFactory.cs              ← cria IAmazonS3
│       ├── PresignedUrlGenerator.cs        ← gera GET e PUT URL (sem I/O)
│       └── Models/
│           ├── PresignedUrlResult.cs       ← record (Url, ExpiresAt)
│           ├── ValidationResult.cs         ← record (IsValid, Code, Message)
│           └── ErrorCodes.cs              ← constantes de códigos de erro
├── tests/
│   └── AWSS3PreSigned.Tests/
│       ├── AWSS3PreSigned.Tests.csproj
│       ├── InputValidatorTests.cs
│       ├── CredentialsFactoryTests.cs
│       ├── S3ClientFactoryTests.cs
│       ├── PresignedUrlGeneratorTests.cs
│       └── S3PreSignedServiceTests.cs
├── AWSS3PreSigned.sln
├── build.ps1
├── requirements.md
├── design.md
├── tasks.md
└── security-review.md
```

### `.csproj` definitivo

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <RootNamespace>AWSS3PreSigned.ExternalLogic</RootNamespace>
    <AssemblyName>AWSS3PreSigned.ExternalLogic</AssemblyName>
    <Optimize>true</Optimize>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="OutSystems.ExternalLibraries.SDK" Version="1.7.0"   />
    <PackageReference Include="AWSSDK.S3"                        Version="4.1.2.1" />
    <PackageReference Include="Microsoft.Extensions.Logging.Abstractions" Version="10.0.*" />
  </ItemGroup>
</Project>
```

---

## 8. Empacotamento para ODC

```powershell
# Publish para linux-x64 (containers ODC)
dotnet publish src/AWSS3PreSigned.ExternalLogic/AWSS3PreSigned.ExternalLogic.csproj `
    -c Release -r linux-x64 --self-contained false -f net10.0 -o ./publish

# Zip — conteúdo na raiz (não a pasta)
Compress-Archive -Path ./publish/* -DestinationPath ./AWSS3PreSigned.zip -Force
```

**Checklist obrigatória do `.zip`:**
```
raiz do .zip:
├── AWSS3PreSigned.ExternalLogic.dll         ← obrigatório
├── AWSS3PreSigned.ExternalLogic.deps.json
├── AWSS3PreSigned.ExternalLogic.runtimeconfig.json
├── AWSSDK.S3.dll
├── AWSSDK.Core.dll
├── Microsoft.Extensions.Logging.Abstractions.dll
└── [outras dependências transitivas do SDK]
```
Sem `.cs`, `.csproj`, `.sln` ou qualquer código-fonte.

---

## 9. Decisões Arquitecturais Finais

| DA | Decisão | Estado | Fonte |
|----|---------|--------|-------|
| DA-01 | `net10.0` | ✅ Aprovado | Template oficial OS GitHub; Forge; SDK v1.7.0 |
| DA-02 | Apenas STS temporárias; `SessionToken` obrigatório; parâmetros de acção; sem OIDC | ✅ Aprovado | Fórum OS; análise OIDC AWS; confirmação do utilizador |
| DA-03 | `GetObjectPreSignedUrl` + `PutObjectPreSignedUrl` | ✅ Aprovado | Decisão do utilizador |
| DA-04 | `ContentType` obrigatório e na assinatura SigV4 do PUT | ✅ Aprovado | Documentação AWS S3; decisão do utilizador |
| DA-05 | `AWSSDK.S3 4.1.2.1`; `AWSSDK.SecurityToken` excluído | ✅ Aprovado | NuGet.org; análise de dependências |
| SQ-01 | Mensagens de erro por código controlado; sem regex genérica | ✅ Aprovado | Decisão do utilizador |
