# Requirements — AWSS3PreSigned (ODC External Library)

> **Versão:** 3.0 — arquitectura aprovada, implementação autorizada  
> **Data:** Dezembro 2026  
> **Target platform:** OutSystems Developer Cloud (ODC)  
> **Runtime:** .NET 10.0 (`net10.0`)  
> **Decisões:** DA-01 a DA-05 aprovadas e fixadas

---

## 1. Requisitos Funcionais

### RF-01 — Geração de URL pré-assinada para download (GET)

- Acção ODC: **`GetObjectPreSignedUrl`**
- Entradas obrigatórias: `BucketName`, `ObjectKey`, `ExpiresInSeconds`, `AwsRegion`, `AccessKeyId`, `SecretAccessKey`, `SessionToken`.
- Saídas: `PresignedUrl` (Text), `ExpiresAt` (Text — ISO 8601 UTC), `ErrorMessage` (Text).
- O URL gerado é utilizável por qualquer cliente HTTP sem credenciais AWS.

### RF-02 — Geração de URL pré-assinada para upload (PUT)

- Acção ODC: **`PutObjectPreSignedUrl`**
- Entradas obrigatórias: `BucketName`, `ObjectKey`, `ExpiresInSeconds`, `ContentType`, `AwsRegion`, `AccessKeyId`, `SecretAccessKey`, `SessionToken`.
- Saídas: `PresignedUrl` (Text), `ExpiresAt` (Text — ISO 8601 UTC), `ErrorMessage` (Text).
- `ContentType` **obrigatório e incluído na assinatura AWS SigV4** (DA-04).
- O cliente final deve enviar o header `Content-Type` com exactamente o mesmo valor no PUT request. Valor diferente resulta em HTTP 403 do S3.

### RF-03 — Autenticação exclusiva via credenciais STS temporárias (DA-02)

- O componente aceita **exclusivamente** credenciais temporárias AWS STS:
  - `AccessKeyId` — chave de acesso temporária (formato `ASIA…`).
  - `SecretAccessKey` — chave secreta temporária.
  - `SessionToken` — token de sessão STS. **Obrigatório. Nunca vazio.**
- **Credenciais IAM de longa duração (sem `SessionToken`) são explicitamente rejeitadas** com mensagem de erro.
- O componente não faz chamadas ao AWS STS — recebe as credenciais já obtidas externamente.

### RF-04 — Validação de expiração das credenciais STS

- Antes de gerar o URL, o componente valida que as credenciais não estão expiradas.
- **Mecanismo:** o `SessionToken` de credenciais STS codifica a expiração no próprio token (formato JWT/base64). O AWS SDK detecta tokens expirados ao tentar usar as credenciais e lança `AmazonServiceException`.
- **Comportamento:** Se o SDK lançar erro de token expirado, o componente retorna `ErrorMessage` com código `CREDENTIALS_EXPIRED` — sem expor o token.
- **Nota:** A validação de expiração prévia (antes de chamar o SDK) não é fiável sem chamar o STS `GetSessionToken` — essa responsabilidade é do caller ODC que deve renovar credenciais antes que expirem.

### RF-05 — Configuração de região AWS

- `AwsRegion` é parâmetro obrigatório de cada acção (ex.: `eu-west-1`, `us-east-1`).

### RF-06 — Validação de expiração do URL

- `ExpiresInSeconds` validado em runtime: mínimo 1, máximo 43 200 (12 horas — limite máximo de uma sessão STS, coerente com DA-02).
- Valores fora do intervalo → `ErrorMessage` com código `INVALID_EXPIRY`, `PresignedUrl` vazio.

### RF-07 — Aviso de expiração reduzida com credenciais STS

- O componente regista `LogWarning` quando o `SessionToken` está preenchido, indicando que o URL expira no mínimo entre `ExpiresInSeconds` e a expiração da sessão STS.

### RF-08 — Suporte a path-style e endpoint personalizado

- `ForcePathStyle` (bool, opcional, default `false`): activa path-style URL para endpoints S3-compatíveis.
- `ServiceUrl` (string, opcional, default vazio): endpoint alternativo (ex.: LocalStack em testes).

---

## 2. Requisitos Não Funcionais

### RNF-01 — Runtime .NET 10

**Confirmado por:**
1. Template oficial OutSystems (`OutSystems.ExternalLibraries.SDK-templates` GitHub) usa `net8.0;net10.0`.
2. Componentes Forge com `net10.0` explícito: `OKFParsingLibrary`, `ImageToolboxAdvanced`, `JsonataTools`.
3. `OutSystems.ExternalLibraries.SDK` v1.7.0 (Agosto 2026): compatível via `netstandard2.0`.
4. `AWSSDK.S3 4.1.2.1`: target nativo `net10.0` confirmado (NuGet.org).

**Critério obrigatório:** Validação de deployment real no ODC antes de considerar o componente concluído (CA-10).

**Comando de publish obrigatório:**
```
dotnet publish -c Release -r linux-x64 --self-contained false -f net10.0
```
O flag `-r linux-x64` é obrigatório — os containers ODC são Linux x64.

### RNF-02 — Tempo de execução

- Cada acção: < 5 segundos (geração de URL é operação local, sem I/O de rede).
- Limite ODC: 95 segundos por chamada External Logic.

### RNF-03 — Payload

- URLs pré-assinados são strings de texto, bem dentro do limite ODC de 5,5 MB.

### RNF-04 — Stateless

- Nenhum campo estático ou cache entre invocações.
- `AmazonS3Client` criado por invocação, eliminado no `finally`.

### RNF-05 — Observabilidade

- `ILogger<T>` injectado pelo ODC runtime — único mecanismo de logging.
- Nenhum `Console.WriteLine` ou logging estático.

### RNF-06 — Dependências NuGet (versões fixas)

| Pacote | Versão | Justificação |
|--------|--------|-------------|
| `OutSystems.ExternalLibraries.SDK` | `1.7.0` | Última versão estável; suporte `net10.0` via `netstandard2.0` |
| `AWSSDK.S3` | `4.1.2.1` | Versão mais recente estável (Nov 2026); target nativo `net10.0`; dependência transitiva inclui `AWSSDK.Core` com `SessionAWSCredentials` |
| `Microsoft.Extensions.Logging.Abstractions` | `10.0.*` | Alinhado com .NET 10 |

**`AWSSDK.SecurityToken` não é incluído** — justificação técnica em §RNF-06a.

#### RNF-06a — Justificação técnica: `AWSSDK.SecurityToken` não necessário

`AWSSDK.SecurityToken` fornece o cliente STS (.NET) para fazer chamadas `AssumeRole`, `GetSessionToken`, etc. Este componente **não faz chamadas ao STS** — recebe credenciais temporárias já obtidas externamente (RF-03). As classes `SessionAWSCredentials` e `BasicAWSCredentials` pertencem ao namespace `Amazon.Runtime` em **`AWSSDK.Core`**, que é dependência transitiva automática de `AWSSDK.S3`. Logo, `AWSSDK.SecurityToken` é desnecessário e é excluído para minimizar a superfície de dependências.

### RNF-07 — Empacotamento ODC

- `.zip` com DLLs compiladas e dependências na raiz (sem código-fonte).
- Erro `OS-ELG-MODL-05001`: causado por incluir a pasta `publish/` como raiz do zip — usar `./publish/*`.

### RNF-08 — Cobertura de testes

- Cobertura mínima: **80%** nos caminhos funcionais principais.
- Testes unitários: sem dependência de rede (mocking de `IAmazonS3`).

---

## 3. Requisitos de Segurança

### RS-01 — Credenciais exclusivamente STS temporárias (DA-02)

- `SessionToken` obrigatório e não vazio em todas as invocações.
- Credenciais de longa duração (sem `SessionToken`) são rejeitadas com código `INVALID_CREDENTIALS_TYPE`.
- Nunca armazenar, caches ou persistir credenciais entre invocações.

### RS-02 — Credenciais nunca em logs nem em outputs

- Nenhuma interpolação de `AccessKeyId`, `SecretAccessKey` ou `SessionToken` em strings de log.
- `ErrorMessage` usa apenas códigos e mensagens controladas (ver §RS-04).
- `s3Client.GetPreSignedURL()` não expõe credenciais no URL gerado em formato legível (são parte da assinatura codificada).

### RS-03 — HTTPS obrigatório para endpoints AWS

- `Protocol.HTTPS` definido explicitamente em todos os `GetPreSignedUrlRequest`.
- Excepção: `ServiceUrl` aponta para `localhost` em testes.

### RS-04 — Estratégia de erros seguros (SQ-01 revisto)

Não usar regex genérica para sanitização. Em vez disso, usar **mensagens controladas por código**:

| Código | Situação | Mensagem segura |
|--------|----------|----------------|
| `INVALID_CREDENTIALS_TYPE` | `SessionToken` vazio → credenciais não-STS rejeitadas | `"Only STS temporary credentials are accepted. SessionToken is required."` |
| `CREDENTIALS_EXPIRED` | AWS rejeita token expirado | `"The provided STS credentials have expired. Obtain new temporary credentials."` |
| `INVALID_EXPIRY` | `ExpiresInSeconds` fora do intervalo | `"ExpiresInSeconds must be between 1 and 43200."` |
| `INVALID_INPUT` | Outros erros de validação | `"Invalid input: {campo} {detalhe}"` — sem valores das credenciais |
| `S3_ERROR_{ErrorCode}` | `AmazonS3Exception` capturada | `"S3 operation failed: {ErrorCode}"` — apenas o código AWS, sem mensagem interna |
| `UNEXPECTED_ERROR` | Excepção não AWS | `"An unexpected error occurred. Check server logs for details."` |

**O que nunca entra em `ErrorMessage`:**
- Valor de `AccessKeyId`, `SecretAccessKey`, `SessionToken`.
- Stack traces.
- Mensagens internas do AWS SDK que possam conter fragmentos de credenciais.
- URLs pré-assinados completos.

### RS-05 — Assinatura SigV4

- Garantido pelo AWS SDK V4 por omissão.

### RS-06 — Princípio do menor privilégio (configuração AWS recomendada)

IAM Role S3 (assumida via STS pelo caller ODC):
```json
{
  "Effect": "Allow",
  "Action": ["s3:GetObject", "s3:PutObject"],
  "Resource": "arn:aws:s3:::BUCKET-NAME/*"
}
```
IAM User base (para `sts:AssumeRole`):
```json
{
  "Effect": "Allow",
  "Action": "sts:AssumeRole",
  "Resource": "arn:aws:iam::ACCOUNT-ID:role/ROLE-NAME"
}
```

### RS-07 — Validação de inputs antes de qualquer chamada SDK

- `BucketName`, `ObjectKey`, `ExpiresInSeconds`, `AwsRegion`, `ContentType`, `AccessKeyId`, `SecretAccessKey`, `SessionToken` validados pelo `InputValidator` antes de qualquer chamada ao SDK.

---

## 4. Critérios de Aceitação

| ID | Critério | Verificação |
|----|----------|-------------|
| CA-01 | `GetObjectPreSignedUrl` retorna URL válido (HTTP 200 ao fazer GET) | Teste integração / LocalStack |
| CA-02 | `PutObjectPreSignedUrl` retorna URL que permite upload (HTTP 200, `Content-Type` correcto) | Teste integração |
| CA-03 | PUT com `Content-Type` diferente do assinado → HTTP 403 do S3 | Teste integração |
| CA-04 | URL com `ExpiresInSeconds=5` expira após 5 segundos (GET → HTTP 403) | Teste integração com wait |
| CA-05 | `SessionToken` vazio → `ErrorMessage = "Only STS temporary credentials..."`, `PresignedUrl` vazio | Teste unitário |
| CA-06 | `ExpiresInSeconds=0` → `ErrorMessage` código `INVALID_EXPIRY` | Teste unitário |
| CA-07 | `ExpiresInSeconds=43201` → `ErrorMessage` código `INVALID_EXPIRY` | Teste unitário |
| CA-08 | `ErrorMessage` não contém `AccessKeyId`, `SecretAccessKey` nem `SessionToken` em nenhum cenário de erro | Teste unitário + revisão |
| CA-09 | `LogWarning` emitido quando `SessionToken` está preenchido | Teste unitário com mock `ILogger` |
| CA-10 | `.zip` aceite pelo ODC Portal sem erros | Deploy manual ODC dev |
| CA-11 | Acções `GetObjectPreSignedUrl` e `PutObjectPreSignedUrl` visíveis no ODC Studio com parâmetros correctos | Verificação visual |
| CA-12 | `AwsRegion` passado é respeitado (URL aponta para região correcta) | Inspecção do URL |

---

## 5. Como a App ODC deve gerir credenciais STS

### 5.1 Armazenamento de credenciais base

Na App ODC que usa este componente, criar em ODC Studio os seguintes **Secret Settings**:

| Setting | Tipo | Valor |
|---------|------|-------|
| `Aws_AccessKeyId_Base` | Secret Text | Access Key ID do IAM User base |
| `Aws_SecretAccessKey_Base` | Secret Text | Secret Access Key do IAM User base |
| `Aws_RoleArn` | Text | ARN da IAM Role S3 a assumir |
| `Aws_Region` | Text | Região AWS (ex.: `eu-west-1`) |

### 5.2 Obtenção de credenciais temporárias (fluxo recomendado)

```
Server Action ODC (ODC Studio):
  1. Ler Secret Settings: AccessKeyId_Base, SecretAccessKey_Base, RoleArn, Region
  2. Chamar AWS STS Connector (Forge) → AssumeRole(
         RoleArn          = Aws_RoleArn,
         RoleSessionName  = "ODC-" + CurrentUserId,   ← auditável no CloudTrail
         DurationSeconds  = 3600                       ← 1 hora máximo
     )
     → Retorna: TempAccessKeyId, TempSecretKey, TempSessionToken, Expiration

  3. [Recomendado] Guardar Expiration em variável de sessão para renovação proactiva

  4. Chamar GetObjectPreSignedUrl(
         BucketName      = "my-bucket",
         ObjectKey       = "uploads/" + FileName,
         ExpiresInSeconds = 300,          ← deve ser ≤ (Expiration - Now)
         AwsRegion       = Aws_Region,
         AccessKeyId     = TempAccessKeyId,
         SecretAccessKey = TempSecretKey,
         SessionToken    = TempSessionToken,   ← obrigatório
         ForcePathStyle  = False,
         ServiceUrl      = ""
     )
  5. Usar PresignedUrl no frontend
```

### 5.3 Renovação de credenciais

- Renovar antes de `Expiration`, não depois. Recomendado: renovar quando `Expiration - Now < 5 minutos`.
- Nunca reutilizar `SessionToken` após `Expiration`.
- O `ExpiresInSeconds` do URL pré-assinado deve ser ≤ tempo restante da sessão STS.

---

## 6. Questões Resolvidas e Encerradas

| Questão | Resolução |
|---------|-----------|
| .NET 10 no ODC | Aceite com evidências sólidas; validação real de deploy como critério obrigatório (CA-10) |
| OIDC automático ODC↔AWS | Fora do âmbito — não implementado nesta versão |
| Settings em External Logic | Confirmado: não acessíveis directamente; credenciais passadas como parâmetros de acção |
| `AWSSDK.SecurityToken` | Desnecessário — `SessionAWSCredentials` está em `AWSSDK.Core` (transitivo) |
| Sanitização de erros AWS | Resolvido com estratégia de mensagens controladas por código (RS-04) |
