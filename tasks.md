# Implementation Plan — AWSS3PreSigned (ODC External Library)

> **Versão:** 3.0 — implementação autorizada, sem necessidade de nova aprovação  
> **Data:** Dezembro 2026

---

## Fases

```
Fase 0 — Setup e scaffolding
Fase 1 — Modelos e validação de inputs
Fase 2 — Autenticação e factory do cliente S3
Fase 3 — Geração de URLs pré-assinados
Fase 4 — Interface ODC e orquestração
Fase 5 — Testes, packaging e deployment
```

---

## Fase 0 — Setup e Scaffolding

### TASK-01 — Criar solução .NET 10 e estrutura de directórios

```powershell
dotnet new classlib -n AWSS3PreSigned.ExternalLogic -f net10.0 -o src/AWSS3PreSigned.ExternalLogic
dotnet new nunit    -n AWSS3PreSigned.Tests         -f net10.0 -o tests/AWSS3PreSigned.Tests
dotnet new sln -n AWSS3PreSigned
dotnet sln add src/AWSS3PreSigned.ExternalLogic/AWSS3PreSigned.ExternalLogic.csproj
dotnet sln add tests/AWSS3PreSigned.Tests/AWSS3PreSigned.Tests.csproj
dotnet add tests/AWSS3PreSigned.Tests reference src/AWSS3PreSigned.ExternalLogic/AWSS3PreSigned.ExternalLogic.csproj
```

Criar sub-pasta: `src/AWSS3PreSigned.ExternalLogic/Models/`

**Concluído quando:** `dotnet build AWSS3PreSigned.sln` sem erros.

---

### TASK-02 — Configurar dependências NuGet

**ExternalLogic:**
```powershell
dotnet add src/AWSS3PreSigned.ExternalLogic package OutSystems.ExternalLibraries.SDK --version 1.7.0
dotnet add src/AWSS3PreSigned.ExternalLogic package AWSSDK.S3                        --version 4.1.2.1
dotnet add src/AWSS3PreSigned.ExternalLogic package Microsoft.Extensions.Logging.Abstractions --version 10.0.0
```

**Tests:**
```powershell
dotnet add tests/AWSS3PreSigned.Tests package Microsoft.NET.Test.Sdk --version 17.12.0
dotnet add tests/AWSS3PreSigned.Tests package NUnit                  --version 4.3.2
dotnet add tests/AWSS3PreSigned.Tests package NUnit3TestAdapter       --version 4.6.0
dotnet add tests/AWSS3PreSigned.Tests package Moq                     --version 4.20.72
dotnet add tests/AWSS3PreSigned.Tests package coverlet.collector       --version 6.0.4
```

**Concluído quando:** `dotnet restore` sem erros; `AWSSDK.S3 4.1.2.1` resolve `net10.0`.

---

## Fase 1 — Modelos e Validação de Inputs

### TASK-03 — Implementar modelos (`Models/`)

**`Models/ValidationResult.cs`**
```csharp
namespace AWSS3PreSigned.ExternalLogic.Models;

public record ValidationResult(bool IsValid, string Code, string Message)
{
    public static ValidationResult Ok() =>
        new(true, string.Empty, string.Empty);

    public static ValidationResult Fail(string code, string message) =>
        new(false, code, message);
}
```

**`Models/PresignedUrlResult.cs`**
```csharp
namespace AWSS3PreSigned.ExternalLogic.Models;

public record PresignedUrlResult(string Url, string ExpiresAt);
```

**`Models/ErrorCodes.cs`**
```csharp
namespace AWSS3PreSigned.ExternalLogic.Models;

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

**Concluído quando:** Compilação sem erros.

---

### TASK-04 — Implementar `InputValidator`

**Ficheiro:** `src/AWSS3PreSigned.ExternalLogic/InputValidator.cs`

Regras de validação:

| Campo | Regra | Código de erro |
|-------|-------|---------------|
| `BucketName` | não nulo/vazio; 3–63 chars; `^[a-z0-9][a-z0-9\-]{1,61}[a-z0-9]$` | `INVALID_INPUT` |
| `ObjectKey` | não nulo/vazio; ≤ 1024 bytes UTF-8 | `INVALID_INPUT` |
| `ExpiresInSeconds` | 1 ≤ valor ≤ 43 200 | `INVALID_EXPIRY` |
| `AwsRegion` | não nulo/vazio; `^[a-z]{2}-[a-z]+-\d+$` | `INVALID_INPUT` |
| `ContentType` (PUT) | não nulo/vazio; contém `/` | `INVALID_INPUT` |
| `AccessKeyId` | não nulo/vazio | `INVALID_INPUT` |
| `AccessKeyId` | **não começa com `AKIA`** (long-term key detectada) | `INVALID_CREDENTIALS_TYPE` |
| `SecretAccessKey` | não nulo/vazio | `INVALID_INPUT` |
| `SessionToken` | não nulo/vazio — obrigatório | `INVALID_CREDENTIALS_TYPE` |

Mensagem para `SessionToken` vazio: `"Only STS temporary credentials are accepted. SessionToken is required."`  
Mensagem para `AccessKeyId` AKIA: `"Only STS temporary credentials are accepted. AccessKeyId starting with 'AKIA' indicates a long-term IAM key, which is not permitted."`

**Concluído quando:** TASK-05 passa.

---

### TASK-05 — Testes unitários de `InputValidator`

**Ficheiro:** `tests/AWSS3PreSigned.Tests/InputValidatorTests.cs`

| Teste | Esperado |
|-------|----------|
| BucketName nulo | `IsValid=false`, Code=`INVALID_INPUT` |
| BucketName com 2 chars | `IsValid=false` |
| BucketName com uppercase | `IsValid=false` |
| BucketName com 64 chars | `IsValid=false` |
| BucketName válido `"my-bucket-01"` | `IsValid=true` |
| `ExpiresInSeconds=0` | `IsValid=false`, Code=`INVALID_EXPIRY` |
| `ExpiresInSeconds=43201` | `IsValid=false`, Code=`INVALID_EXPIRY` |
| `ExpiresInSeconds=1` | `IsValid=true` |
| `ExpiresInSeconds=43200` | `IsValid=true` |
| `ContentType="imagejpeg"` | `IsValid=false` |
| `ContentType="image/jpeg"` | `IsValid=true` |
| `AwsRegion="us_east_1"` | `IsValid=false` |
| `AwsRegion="eu-west-1"` | `IsValid=true` |
| `SessionToken=""` | `IsValid=false`, Code=`INVALID_CREDENTIALS_TYPE` |
| `SessionToken=null` | `IsValid=false`, Code=`INVALID_CREDENTIALS_TYPE` |
| `AccessKeyId="AKIAIOSFODNN7EXAMPLE"` | `IsValid=false`, Code=`INVALID_CREDENTIALS_TYPE` |
| `AccessKeyId="ASIAIOSFODNN7EXAMPLE"` (STS) | `IsValid=true` |
| Todos válidos (GET) | `IsValid=true` |
| Todos válidos (PUT, com ContentType) | `IsValid=true` |

**Concluído quando:** todos os testes passam; cobertura de `InputValidator` ≥ 95%.

---

## Fase 2 — Autenticação e Factory do Cliente S3

### TASK-06 — Implementar `CredentialsFactory`

**Ficheiro:** `src/AWSS3PreSigned.ExternalLogic/CredentialsFactory.cs`

```csharp
using Amazon.Runtime;

namespace AWSS3PreSigned.ExternalLogic;

public static class CredentialsFactory
{
    // SessionToken é garantidamente não vazio aqui (validado pelo InputValidator)
    public static AWSCredentials Create(
        string accessKeyId,
        string secretAccessKey,
        string sessionToken) =>
        new SessionAWSCredentials(accessKeyId, secretAccessKey, sessionToken);
}
```

Dado que `SessionToken` é agora obrigatório (RF-03), `BasicAWSCredentials` nunca é usado — `CredentialsFactory` cria sempre `SessionAWSCredentials`.

**Concluído quando:** TASK-07 passa.

---

### TASK-07 — Implementar `S3ClientFactory`

**Ficheiro:** `src/AWSS3PreSigned.ExternalLogic/S3ClientFactory.cs`

```csharp
using Amazon;
using Amazon.Runtime;
using Amazon.S3;

namespace AWSS3PreSigned.ExternalLogic;

public static class S3ClientFactory
{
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
```

**Concluído quando:** TASK-08 passa.

---

### TASK-08 — Testes unitários de `CredentialsFactory` e `S3ClientFactory`

**Ficheiros:** `tests/.../CredentialsFactoryTests.cs` e `S3ClientFactoryTests.cs`

| Teste | Esperado |
|-------|----------|
| `CredentialsFactory.Create` com sessionToken | retorna `SessionAWSCredentials` |
| `S3ClientFactory` com `AwsRegion="eu-west-1"` | `RegionEndpoint.EUWest1` |
| `ForcePathStyle=true` | config com `ForcePathStyle=true` |
| `ServiceUrl="http://localhost:4566"` | `config.ServiceURL` definido |
| `ServiceUrl=""` | `config.ServiceURL` não alterado |

**Concluído quando:** todos os testes passam.

---

## Fase 3 — Geração de URLs Pré-Assinados

### TASK-09 — Implementar `PresignedUrlGenerator`

**Ficheiro:** `src/AWSS3PreSigned.ExternalLogic/PresignedUrlGenerator.cs`

```csharp
using Amazon.S3;
using Amazon.S3.Model;
using AWSS3PreSigned.ExternalLogic.Models;

namespace AWSS3PreSigned.ExternalLogic;

public static class PresignedUrlGenerator
{
    public static PresignedUrlResult GenerateGetUrl(
        IAmazonS3 s3Client, string bucketName, string objectKey, int expiresInSeconds)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = bucketName,
            Key        = objectKey,
            Verb       = HttpVerb.GET,
            Expires    = DateTime.UtcNow.AddSeconds(expiresInSeconds),
            Protocol   = Protocol.HTTPS,
        };
        return new PresignedUrlResult(
            s3Client.GetPreSignedURL(request),
            request.Expires.ToString("yyyy-MM-ddTHH:mm:ssZ"));
    }

    public static PresignedUrlResult GeneratePutUrl(
        IAmazonS3 s3Client, string bucketName, string objectKey,
        int expiresInSeconds, string contentType)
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
        return new PresignedUrlResult(
            s3Client.GetPreSignedURL(request),
            request.Expires.ToString("yyyy-MM-ddTHH:mm:ssZ"));
    }
}
```

**Concluído quando:** TASK-10 passa; nenhuma chamada de rede feita.

---

### TASK-10 — Testes unitários de `PresignedUrlGenerator`

**Ficheiro:** `tests/.../PresignedUrlGeneratorTests.cs`

| Teste | Esperado |
|-------|----------|
| `GenerateGetUrl` → retorna URL não nulo | `Url != ""` |
| `GenerateGetUrl` → `Verb=GET`, `Protocol=HTTPS` | capturado via callback do mock |
| `GenerateGetUrl` → `ExpiresAt` está no futuro | `DateTime.Parse(result.ExpiresAt) > DateTime.UtcNow` |
| `GeneratePutUrl` → `Verb=PUT` | capturado via callback |
| `GeneratePutUrl` → `ContentType` correcto | `request.ContentType == "image/jpeg"` |
| `GeneratePutUrl` → `Protocol=HTTPS` | capturado via callback |

Mock: `Mock<IAmazonS3>` com `.Setup(x => x.GetPreSignedURL(It.IsAny<GetPreSignedUrlRequest>())).Returns("https://bucket.s3.amazonaws.com/key?...")`.

**Concluído quando:** todos os testes passam sem chamadas de rede.

---

## Fase 4 — Interface ODC e Orquestração

### TASK-11 — Implementar `IS3PreSignedService`

**Ficheiro:** `src/AWSS3PreSigned.ExternalLogic/IS3PreSignedService.cs`

Definir a interface com os atributos `[OSInterface]`, `[OSAction]`, `[OSParameter]` conforme a assinatura definitiva em `design.md §2`.

**Concluído quando:** compila; nomes das acções são `GetObjectPreSignedUrl` e `PutObjectPreSignedUrl`.

---

### TASK-12 — Implementar `S3PreSignedService`

**Ficheiro:** `src/AWSS3PreSigned.ExternalLogic/S3PreSignedService.cs`

Implementar `IS3PreSignedService` seguindo o fluxo de execução em `design.md §6`.

Pontos críticos:
- Inicializar `presignedUrl = ""; expiresAt = ""; errorMessage = ""` no início.
- Usar `ErrorCodes.*` para todos os `errorMessage`.
- Capturar `AmazonServiceException` com mensagem "expired" → código `CREDENTIALS_EXPIRED`.
- `s3Client?.Dispose()` sempre no `finally`.
- Nenhuma interpolação de `accessKeyId`, `secretAccessKey`, `sessionToken` em strings de log ou erro.

**Concluído quando:** TASK-13 passa; nenhuma excepção não tratada.

---

### TASK-13 — Testes de `S3PreSignedService`

**Ficheiro:** `tests/.../S3PreSignedServiceTests.cs`

| Teste | Esperado |
|-------|----------|
| `SessionToken` vazio → `ErrorMessage` contém `INVALID_CREDENTIALS_TYPE` | SDK não chamado |
| `AccessKeyId="AKIA..."` → `ErrorMessage` contém `INVALID_CREDENTIALS_TYPE` | SDK não chamado |
| `ExpiresInSeconds=0` → `ErrorMessage` contém `INVALID_EXPIRY` | SDK não chamado |
| `AmazonS3Exception` simulada → `ErrorMessage` contém `S3_ERROR` | Sem `AccessKeyId` no output |
| `AmazonServiceException` com "expired" → `ErrorMessage` = `CREDENTIALS_EXPIRED` | `LogWarning` chamado |
| `Exception` genérica → `ErrorMessage` = `UNEXPECTED_ERROR` | `LogError` chamado |
| GET válido → `PresignedUrl` não vazio; `ErrorMessage` vazio | `expiresAt` no futuro |
| PUT válido com ContentType → `PresignedUrl` não vazio | `ErrorMessage` vazio |
| `SessionToken` preenchido → `LogWarning` sobre STS chamado | mock `ILogger` verificado |
| `s3Client.Dispose()` chamado | verificar via mock ou factoryinjection |

**Concluído quando:** todos os testes passam; cobertura geral ≥ 80%.

---

## Fase 5 — Packaging e Deployment

### TASK-14 — Script de packaging `build.ps1`

**Ficheiro:** `build.ps1` (raiz do workspace)

```powershell
param(
    [string]$OutputDir = "./publish",
    [string]$ZipPath   = "./AWSS3PreSigned.zip"
)
if (Test-Path $OutputDir) { Remove-Item -Recurse -Force $OutputDir }
if (Test-Path $ZipPath)   { Remove-Item -Force $ZipPath }

dotnet publish "src/AWSS3PreSigned.ExternalLogic/AWSS3PreSigned.ExternalLogic.csproj" `
    -c Release -r linux-x64 --self-contained false -f net10.0 -o $OutputDir

if ($LASTEXITCODE -ne 0) { Write-Error "Build falhou."; exit 1 }

Compress-Archive -Path "$OutputDir/*" -DestinationPath $ZipPath -Force

$sizeMB = [math]::Round((Get-Item $ZipPath).Length / 1MB, 2)
Write-Host "Pacote: $ZipPath ($sizeMB MB)"
```

**Concluído quando:** `.zip` gerado com DLLs na raiz; tamanho < 50 MB.

---

### TASK-15 — Upload e validação no ODC Portal (CA-10, CA-11)

1. ODC Portal → External Logic → Upload → `AWSS3PreSigned.zip`.
2. Confirmar que o ODC detecta `IS3PreSignedService`.
3. Confirmar `GetObjectPreSignedUrl` e `PutObjectPreSignedUrl` com parâmetros correctos.
4. **Confirmar que o ícone da biblioteca aparece** — ícone PNG 128×128.
5. Publicar.

**Estado:** Acções detectadas ✅ · Ícone — aguarda reimportação do ZIP actualizado ⏳

**Structures = 0 — comportamento esperado e intencional.**
As acções retornam resultados via parâmetros `out` individuais. Os types internos não são expostos.

---

### TASK-16 — Smoke tests end-to-end com AWS real

**Pré-condições:**
- Bucket S3 de teste em AWS dev.
- IAM Role S3 com `s3:GetObject` + `s3:PutObject` no bucket.
- IAM User base com `sts:AssumeRole` para o role S3.
- Secret Settings configurados na App ODC de teste.
- AWS STS Connector instalado na App ODC de teste.

**Cenários:**

| # | Cenário | Resultado esperado |
|---|---------|-------------------|
| 1 | App assume role → gera GET URL → `Invoke-WebRequest` | HTTP 200 |
| 2 | App assume role → gera PUT URL (`ContentType=text/plain`) → PUT com header correcto | HTTP 200 |
| 3 | PUT URL com `ContentType=text/plain` → PUT com `Content-Type: application/json` | HTTP 403 |
| 4 | `ExpiresInSeconds=5` → aguardar 10s → GET | HTTP 403 |
| 5 | `AccessKeyId="AKIAIOSFODNN7"` (long-term) → acção | `ErrorMessage` = `INVALID_CREDENTIALS_TYPE` |
| 6 | `SessionToken=""` → acção | `ErrorMessage` = `INVALID_CREDENTIALS_TYPE` |
| 7 | Credenciais STS expiradas → acção | `ErrorMessage` = `CREDENTIALS_EXPIRED` |
| 8 | Verificar logs ODC | Nenhum log com `AccessKeyId`, `SecretAccessKey`, `SessionToken` |

**Concluído quando:** todos os cenários passam; CA-01 a CA-12 satisfeitos.

---

## Ordem de execução

```
TASK-01 → TASK-02
                 ↓
         TASK-03 → TASK-04 → TASK-05
                                    ↓
                   TASK-06 → TASK-07 → TASK-08
                                             ↓
                             TASK-09 → TASK-10
                                             ↓
                             TASK-11 → TASK-12 → TASK-13
                                                       ↓
                                       TASK-14 → TASK-15 → TASK-16
```

---

## Mapeamento Testes → Critérios de Aceitação

| CA | Descrição | Tarefa |
|----|-----------|--------|
| CA-01 | GET URL → HTTP 200 | TASK-16 |
| CA-02 | PUT URL → HTTP 200 | TASK-16 |
| CA-03 | PUT ContentType errado → HTTP 403 | TASK-16 |
| CA-04 | URL expirado → HTTP 403 | TASK-16 |
| CA-05 | SessionToken vazio → `INVALID_CREDENTIALS_TYPE` | TASK-05 + TASK-13 |
| CA-06 | ExpiresInSeconds=0 → `INVALID_EXPIRY` | TASK-05 + TASK-13 |
| CA-07 | ExpiresInSeconds=43201 → `INVALID_EXPIRY` | TASK-05 + TASK-13 |
| CA-08 | Credenciais nunca em outputs/logs | TASK-13 + revisão |
| CA-09 | STS → LogWarning | TASK-13 |
| CA-10 | .zip aceite no ODC Portal | TASK-15 |
| CA-11 | Acções visíveis no ODC Studio | TASK-15 |
| CA-12 | Região respeitada | TASK-16 |

---

## Hotfix — GET Presigned URL SignedHeaders Bug

### Contexto

Durante testes de integração reais com AWS S3, foi identificado que alguns URLs GET continham `X-Amz-SignedHeaders=content-type;host`. Um browser que abre o URL directamente não envia o header `Content-Type`, fazendo com que o S3 calcule uma assinatura diferente e retorne HTTP 403 SignatureDoesNotMatch.

### Root cause (confirmado experimentalmente)

O AWS SDK for .NET V4 inclui `content-type` em `X-Amz-SignedHeaders` quando `GetPreSignedUrlRequest.ContentType` é definido como qualquer valor **não nulo**, incluindo string vazia `""`. O ODC pode passar strings vazias para parâmetros `Text` não preenchidos.

| `ContentType` no request | `X-Amz-SignedHeaders` resultante |
|--------------------------|----------------------------------|
| `null` (SDK default) | `host` ✅ |
| `""` (string vazia) | `content-type;host` ❌ **BUG** |
| `"image/jpeg"` | `content-type;host` ✅ (correcto para PUT) |

### Correcção aplicada

**Ficheiro alterado:** `src/AWSS3PreSigned.ExternalLogic/PresignedUrlGenerator.cs`

- `GenerateGetUrl`: `ContentType` explicitamente nunca atribuído no `GetPreSignedUrlRequest` (mantém `null`). Adicionada invariante em runtime que lança `InvalidOperationException` se `ContentType != null` antes de chamar o SDK — protege contra regressões futuras.
- `GeneratePutUrl`: sem alteração — `ContentType` obrigatório e correctamente incluído na assinatura.
- Nenhuma alteração à interface pública ODC.
- Nenhuma alteração aos parâmetros das acções.

### Testes adicionados

**Novo ficheiro:** `tests/AWSS3PreSigned.Tests/SignedHeadersTests.cs` (19 testes novos)

Usando o SDK real com credenciais STS fictícias estruturalmente válidas (sem rede):
- GET `X-Amz-SignedHeaders` é exactamente `host`
- GET não contém `content-type` nos SignedHeaders
- GET contém `X-Amz-Security-Token` (STS)
- GET contém todos os parâmetros SigV4 obrigatórios
- PUT `X-Amz-SignedHeaders` é exactamente `content-type;host`
- PUT contém `X-Amz-Security-Token` (STS)
- PUT ContentType nulo/vazio/whitespace → rejeitado pelo InputValidator antes do SDK
- Chaves com espaços, Unicode, `+`, `()`, `&=` → SDK gera URL válido (encoding correcto)

### Resultado dos testes unitários

**82/82 testes passam.** (63 anteriores + 19 novos)

### Estado da validação

| Verificação | Método | Estado |
|-------------|--------|--------|
| GET `X-Amz-SignedHeaders=host` | Teste unitário com SDK real | ✅ Verificado |
| PUT `X-Amz-SignedHeaders=content-type;host` | Teste unitário com SDK real | ✅ Verificado |
| GET browser directo sem HTTP 403 | Teste de integração AWS real | ⏳ Aguarda re-teste com novo ZIP |
| PUT com Content-Type correcto → HTTP 200 | Teste de integração AWS real | ⏳ Aguarda re-teste |
| PUT com Content-Type diferente → HTTP 403 | Teste de integração AWS real | ⏳ Aguarda re-teste |

**Nota:** Os testes unitários confirmam o comportamento do SDK. A confirmação definitiva de que o browser-GET funciona sem HTTP 403 requer re-teste com o novo ZIP no ambiente AWS real.
