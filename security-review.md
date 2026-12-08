# Security Review — AWSS3PreSigned (ODC External Library)

> **Versão:** 2.0  
> **Data:** Dezembro 2026  
> **Estado:** Revisão final — arquitectura aprovada

---

## 1. Decisões de Segurança Aprovadas

| Decisão | Implementação |
|---------|--------------|
| Apenas credenciais STS temporárias | `SessionToken` obrigatório; `AKIA` explicitamente rejeitado |
| Credenciais nunca em logs | Nenhuma interpolação de `accessKeyId`/`secretAccessKey`/`sessionToken` em log strings |
| Credenciais nunca em outputs | `ErrorMessage` usa apenas códigos e mensagens controladas |
| Sem stack traces expostos | `catch Exception` retorna `UNEXPECTED_ERROR` apenas |
| Sem regex genérica de sanitização | Substituído por mensagens por código (SQ-01 revisto) |
| `AWSSDK.SecurityToken` excluído | Não necessário — sem chamadas STS; `SessionAWSCredentials` em `AWSSDK.Core` |

---

## 2. Modelo de Ameaças

### Activos

| Activo | Risco | Protecção |
|--------|-------|-----------|
| `AccessKeyId` + `SecretAccessKey` + `SessionToken` | Crítico | Nunca em logs/outputs; vida curta (STS) |
| URL pré-assinado GET | Médio | Expiração curta recomendada (< 300s para download) |
| URL pré-assinado PUT | Alto | Expiração curta (< 300s); `ContentType` na assinatura restringe tipo |
| Objectos S3 | Variável | Fora do âmbito — responsabilidade do bucket owner |

### Superfície de ataque e mitigações

| Ponto | Mitigação |
|-------|-----------|
| Parâmetros de acção ODC | Passados internamente na lógica ODC Studio; Secret Settings cifrados pelo ODC |
| Código C# do componente | Sem persistência de credenciais; sem static state |
| Mensagens de erro retornadas | Códigos controlados sem dados sensíveis |
| Logs do container ODC | Sem interpolação de credenciais; `LogWarning` para STS sem valores |
| AWS API calls | HTTPS obrigatório; SigV4 |

---

## 3. Estratégia de Erros Seguros (SQ-01 Final)

### Princípios

1. **Mensagens por código** — cada cenário de erro tem um código constante e uma mensagem fixa.
2. **Nada de valores sensíveis** — `AccessKeyId`, `SecretAccessKey`, `SessionToken` nunca aparecem em nenhuma string de saída.
3. **Nada de internals AWS** — a mensagem interna de `AmazonS3Exception` não é exposta; apenas o `ErrorCode` AWS (que é um código de operação, não uma credencial).
4. **URLs pré-assinados nunca em logs** — um URL pré-assinado é funcionalmente um segredo temporário.
5. **Stack traces nunca expostos** — `LogError` recebe a excepção para logging interno, mas o `errorMessage` retornado ao caller é sempre genérico.

### Implementação

```csharp
// Padrão correcto para todos os catch em S3PreSignedService:

catch (AmazonServiceException ex) when (IsExpiredCredentials(ex))
{
    errorMessage = $"{ErrorCodes.CredentialsExpired}: The provided STS credentials have expired.";
    _logger.LogWarning("STS credentials expired during presigned URL generation.");
    // NÃO: _logger.LogWarning(ex, "Expired: {Token}", sessionToken);
}
catch (AmazonS3Exception ex)
{
    errorMessage = $"{ErrorCodes.S3Error}: {ex.ErrorCode}";
    // ErrorCode = "AccessDenied", "NoSuchBucket", etc. — não contém credenciais
    _logger.LogError(ex, "S3 error during presigned URL generation. ErrorCode={ErrorCode}", ex.ErrorCode);
    // NÃO: _logger.LogError(ex.Message) se Message puder conter fragmentos de credenciais
}
catch (Exception ex)
{
    errorMessage = $"{ErrorCodes.UnexpectedError}: An unexpected error occurred.";
    _logger.LogError(ex, "Unexpected error in {Action}.", nameof(GetObjectPreSignedUrl));
    // NÃO: errorMessage = ex.Message ou ex.ToString()
}

private static bool IsExpiredCredentials(AmazonServiceException ex) =>
    ex.ErrorCode is "ExpiredToken" or "ExpiredTokenException"
    || ex.Message.Contains("expired", StringComparison.OrdinalIgnoreCase);
```

---

## 4. Validação de Credenciais STS

### Heurística de prefixo (defesa em profundidade)

```csharp
// IAM long-term keys: AKIA...
// STS temporary keys: ASIA...
// Outros prefixos: AROA (role), AIDA (user), etc.
if (accessKeyId.StartsWith("AKIA", StringComparison.OrdinalIgnoreCase))
    return ValidationResult.Fail(
        ErrorCodes.InvalidCredentialsType,
        "Only STS temporary credentials are accepted. " +
        "AccessKeyId starting with 'AKIA' indicates a long-term IAM key.");
```

Esta heurística **não é exaustiva** — existem outros prefixos de credenciais não-STS. A validação primária é a presença de `SessionToken`.

### Validação primária: `SessionToken` obrigatório

```csharp
if (string.IsNullOrWhiteSpace(sessionToken))
    return ValidationResult.Fail(
        ErrorCodes.InvalidCredentialsType,
        "Only STS temporary credentials are accepted. SessionToken is required.");
```

---

## 5. IAM Mínimo Recomendado

### IAM Role S3 (assumida via STS para este componente)

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Sid": "S3PresignedUrlGetObject",
      "Effect": "Allow",
      "Action": ["s3:GetObject"],
      "Resource": "arn:aws:s3:::BUCKET-NAME/*"
    },
    {
      "Sid": "S3PresignedUrlPutObject",
      "Effect": "Allow",
      "Action": ["s3:PutObject"],
      "Resource": "arn:aws:s3:::BUCKET-NAME/*"
    }
  ]
}
```

### Trust policy da IAM Role S3

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Principal": {
        "AWS": "arn:aws:iam::ACCOUNT-ID:user/IAM-USER-BASE-NAME"
      },
      "Action": "sts:AssumeRole",
      "Condition": {
        "StringEquals": {
          "sts:ExternalId": "ODC-UNIQUE-EXTERNAL-ID"
        }
      }
    }
  ]
}
```

O `ExternalId` previne o [confused deputy problem](https://docs.aws.amazon.com/IAM/latest/UserGuide/confused-deputy.html).

### IAM User base (para `sts:AssumeRole`)

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": "sts:AssumeRole",
      "Resource": "arn:aws:iam::ACCOUNT-ID:role/ROLE-NAME"
    }
  ]
}
```

---

## 6. Checklist de Segurança (a executar antes de cada release)

### Revisão de código
- [ ] Grep `accessKeyId` em strings de log → 0 resultados com valores interpolados.
- [ ] Grep `secretAccessKey` em strings de log → 0 resultados.
- [ ] Grep `sessionToken` em strings de log → 0 resultados.
- [ ] Grep `presignedUrl` em log statements → 0 resultados.
- [ ] `s3Client?.Dispose()` está em bloco `finally` em todos os métodos públicos.
- [ ] `Protocol.HTTPS` definido em todos os `GetPreSignedUrlRequest`.
- [ ] `ContentType` definido em todos os `HttpVerb.PUT` requests.
- [ ] Nenhum campo `static` armazena credenciais ou URLs.

### Build
- [ ] `dotnet list package --vulnerable --include-transitive` → 0 vulnerabilidades críticas/altas.
- [ ] `.zip` não contém `.cs`, `.csproj`, `.sln`.
- [ ] Build para `-r linux-x64 --self-contained false`.
- [ ] DLL publicada contém o recurso embebido `AWSS3PreSigned.ExternalLogic.resources.awss3presigned.png` (verificado por `EmbeddedResourceTests`).

### Testes de segurança
- [ ] CA-05: `SessionToken=""` → `INVALID_CREDENTIALS_TYPE`.
- [ ] CA-05: `AccessKeyId="AKIA..."` → `INVALID_CREDENTIALS_TYPE`.
- [ ] CA-08: `ErrorMessage` não contém `AccessKeyId`/`SecretAccessKey`/`SessionToken` em nenhum cenário.
- [ ] CA-09: `LogWarning` emitido com STS credentials (sem valores das credenciais na mensagem).
- [ ] CA-03: PUT com `ContentType` diferente do assinado → HTTP 403 no S3 real.
- [ ] **[HOTFIX]** GET URL com `X-Amz-SignedHeaders=host` (não `content-type;host`) — verificado por `SignedHeadersTests`.
- [ ] **[HOTFIX]** PUT URL com `X-Amz-SignedHeaders=content-type;host` — verificado por `SignedHeadersTests`.

---

## 7. Questões de Segurança Encerradas

| Questão | Resolução |
|---------|-----------|
| SQ-01: sanitização de erros AWS | Resolvido com mensagens por código; sem regex genérica |
| SQ-02: URL pré-assinado como segredo | Documentado; `ExpiresInSeconds` curto recomendado; nunca em logs |
| Confused deputy | Mitigado com `ExternalId` na trust policy (recomendação IAM) |
| Long-term credentials | Rejeitadas explicitamente pelo `InputValidator` (prefixo AKIA + SessionToken obrigatório) |
