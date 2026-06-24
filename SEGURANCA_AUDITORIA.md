# Auditoria de Segurança — Click Manager API
**Data:** 2026-06-24  
**Escopo:** ASP.NET Core 8 Web API (multi-tenant SaaS para fotógrafos)  
**Status:** Relatório inicial — aguardando aprovação para correções

---

## Resumo Executivo

O sistema possui uma base sólida: autenticação JWT bem configurada, isolamento de tenant correto na grande maioria dos endpoints, e hashing de senha com BCrypt. Porém, há **três vulnerabilidades críticas de acesso a dados** (IDOR) que permitem que um usuário autenticado manipule dados de outro, além de **credenciais reais em arquivo versionado** — os dois bloqueadores para entrada em produção.

---

## Índice de Achados

| # | Severidade | Descrição | Arquivo |
|---|------------|-----------|---------|
| 1 | **CRÍTICO** | Credenciais hardcoded no appsettings.json versionado | appsettings.json |
| 2 | **CRÍTICO** | IDOR — PATCH /contratos/{id}/assinar sem validação de dono | ContratosController.cs |
| 3 | **CRÍTICO** | IDOR — POST /pagamentos sem validação de dono do ensaio | PagamentosController.cs |
| 4 | **CRÍTICO** | IDOR — PATCH /pagamentos/{id}/confirmar sem validação | PagamentosController.cs |
| 5 | **ALTO** | Sem rate limiting no login (vulnerável a brute force) | Program.cs |
| 6 | **ALTO** | URL arbitrária aceita sem validação no portfólio | PortfolioController.cs |
| 7 | **ALTO** | TrustServerCertificate=True (vulnerável a MITM) | appsettings.json |
| 8 | **ALTO** | SMTP sem TLS (emails em texto plano) | appsettings.json |
| 9 | **ALTO** | Sem redirecionamento HTTPS nem HSTS | Program.cs |
| 10 | **ALTO** | CORS permissivo demais (AllowAnyMethod, AllowAnyHeader) | Program.cs |
| 11 | **MÉDIO** | Sem Global Query Filter — isolamento depende de cada dev | ApplicationDbContext.cs |
| 12 | **MÉDIO** | Sem logging de segurança (logins, falhas, operações sensíveis) | Program.cs / Controllers |
| 13 | **MÉDIO** | Sem validação de força de senha no registro | AuthController.cs |
| 14 | **MÉDIO** | int.Parse() em FotografoId sem tratamento de exceção | Todos os controllers |
| 15 | **MÉDIO** | AllowedHosts = "*" (host header injection) | appsettings.json |
| 16 | **BAIXO** | Seed data com IDs fixos e hash de demonstração em produção | ApplicationDbContext.cs |
| 17 | **BAIXO** | Validação de email fraca no ContactController | ContactController.cs |
| 18 | **BAIXO** | Sem soft-delete (dados excluídos irrecuperáveis) | Entidades / DbContext |
| 19 | **BAIXO** | Sem trilha de auditoria nos registros | Entidades |

---

## Achados Detalhados

---

### #1 — CRÍTICO: Credenciais hardcoded no appsettings.json versionado

**Arquivo:** `ClickManagerApi/appsettings.json`  
**Risco:** Qualquer pessoa com acesso ao repositório pode pegar a connection string, a senha do email SMTP e a JWT key. Em repositórios públicos ou com colaboradores, isso é uma exposição direta de credenciais de produção.

**O que foi encontrado:**
```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost\\SQLEXPRESS;...;User Id=your_db_user;Password=your_db_password;..."
  },
  "EmailSettings": {
    "SenderPassword": "your_email_password"
  },
  "Jwt": {
    "Key": "SUA_CHAVE_JWT_COM_PELO_MENOS_32_CARACTERES"
  }
}
```

**Agravante:** O `.gitignore` exclui `appsettings.Development.json` mas **não** exclui `appsettings.json`. O arquivo de produção está rastreado pelo Git.

**Correção recomendada:**
1. Mover `Jwt:Key`, `ConnectionStrings:DefaultConnection` e `EmailSettings:SenderPassword` para **User Secrets** (dev) e **variáveis de ambiente** (produção).
2. Deixar o `appsettings.json` versionado apenas com valores de exemplo/placeholder, sem credenciais reais.
3. Verificar o histórico Git para ver se credenciais reais já foram commitadas (ver plano de correção).

---

### #2 — CRÍTICO: IDOR — PATCH /contratos/{id}/assinar sem validação de dono

**Arquivo:** `ClickManagerApi/Controllers/ContratosController.cs`  
**Linha crítica:**
```csharp
[HttpPatch("{id}/assinar")]
public async Task<IActionResult> Assinar(int id)
{
    var c = await _db.Contratos.FindAsync(id); // ← apenas busca por ID, sem checar dono
    if (c is null) return NotFound();
    c.Status         = "Assinado";
    c.DataAssinatura = DateTime.UtcNow;
    await _db.SaveChangesAsync();
    return Ok(c);
}
```

**Risco:** O usuário autenticado A pode chamar `PATCH /api/contratos/99/assinar` onde `99` é um contrato do usuário B. Como não há verificação de que `contrato.Ensaio.FotografoId == FotografoIdDoToken`, o contrato de B é assinado indevidamente. Isso é uma vulnerabilidade IDOR (Insecure Direct Object Reference) / BOLA (Broken Object Level Authorization).

**O que o atacante precisa:** Estar autenticado como qualquer fotógrafo e tentar IDs sequenciais.

**Correção recomendada:**
```csharp
var fid = FotografoId;
var c = await _db.Contratos
    .Include(c => c.Ensaio)
    .FirstOrDefaultAsync(c => c.Id == id && c.Ensaio.FotografoId == fid);
```

---

### #3 — CRÍTICO: IDOR — POST /pagamentos sem validação de dono

**Arquivo:** `ClickManagerApi/Controllers/PagamentosController.cs`  
**Linha crítica:**
```csharp
[HttpPost]
public async Task<IActionResult> Create([FromBody] Pagamento pagamento)
{
    if (!ModelState.IsValid) return BadRequest(ModelState);
    pagamento.CriadoEm = DateTime.UtcNow;
    _db.Pagamentos.Add(pagamento); // ← EnsaioId vem do body sem verificação
    await _db.SaveChangesAsync();
    return Ok(pagamento);
}
```

**Risco:** O usuário A pode enviar `{ "ensaioId": 50, ... }` onde o ensaio `50` pertence ao usuário B. O sistema cria um pagamento vinculado ao ensaio de B sem nenhuma verificação. Isso polui os dados financeiros de outro tenant.

**Correção recomendada:** Antes de adicionar o pagamento, verificar que o ensaio pertence ao fotógrafo autenticado:
```csharp
var fid    = FotografoId;
var ensaio = await _db.Ensaios
    .FirstOrDefaultAsync(e => e.Id == pagamento.EnsaioId && e.FotografoId == fid);
if (ensaio is null) return NotFound(new { message = "Ensaio não encontrado." });
```

---

### #4 — CRÍTICO: IDOR — PATCH /pagamentos/{id}/confirmar sem validação

**Arquivo:** `ClickManagerApi/Controllers/PagamentosController.cs`  
**Linha crítica:**
```csharp
[HttpPatch("{id}/confirmar")]
public async Task<IActionResult> Confirmar(int id)
{
    var p = await _db.Pagamentos.FindAsync(id); // ← sem verificação de dono
    if (p is null) return NotFound();
    p.Status        = "Pago";
    p.DataPagamento = DateTime.UtcNow;
    await _db.SaveChangesAsync();
    return Ok(p);
}
```

**Risco:** O usuário A pode confirmar como pago um pagamento que pertence ao usuário B, manipulando diretamente os registros financeiros de outro tenant.

**Correção recomendada:**
```csharp
var fid = FotografoId;
var p = await _db.Pagamentos
    .Include(p => p.Ensaio)
    .FirstOrDefaultAsync(p => p.Id == id && p.Ensaio.FotografoId == fid);
```

---

### #5 — ALTO: Sem rate limiting no login (brute force)

**Arquivo:** `ClickManagerApi/Program.cs` (ausência), `ClickManagerApi/Controllers/AuthController.cs`  
**Risco:** Sem nenhuma limitação de tentativas, um atacante pode testar senhas em loop no endpoint `POST /api/auth/login`. O .NET 8 inclui rate limiting nativo — não há justificativa para não usá-lo.

**O que está ausente:** Nenhuma chamada a `builder.Services.AddRateLimiter(...)` nem `app.UseRateLimiter()` no `Program.cs`.

**Impacto adicional:** O `POST /api/contact` também está exposto sem limitação — pode ser usado para spam de emails via a API.

**Correção recomendada:** Adicionar rate limiting nativo do .NET 8 com política específica para `/api/auth/login` (ex: máximo 10 tentativas por IP por minuto com sliding window).

---

### #6 — ALTO: URL arbitrária aceita sem validação no portfólio

**Arquivo:** `ClickManagerApi/Controllers/PortfolioController.cs`  
**Linha crítica:**
```csharp
var imagem = new ImagemPortfolio
{
    Url = req.Url, // ← URL vem do cliente sem nenhuma validação
    ...
};
```

**Risco:**
- **SSRF (Server-Side Request Forgery):** Se houver algum processamento da URL no servidor (thumbnail, preview), ela pode apontar para `http://169.254.169.254/` (metadata AWS/Azure) ou serviços internos.
- **Stored XSS:** URL como `javascript:alert(1)` pode ser renderizada no frontend sem escape adequado.
- **Phishing:** URL pode apontar para recursos externos de terceiros.

**Correção recomendada:** Validar que a URL é `https://` e pertence a um domínio permitido. Mínimo: verificar se começa com `https://` e rejeitar `javascript:`, `data:`, IPs privados.

---

### #7 — ALTO: TrustServerCertificate=True

**Arquivo:** `ClickManagerApi/appsettings.json` e `appsettings.Development.json`  
**Risco:** Desabilita a validação do certificado SSL na conexão com o SQL Server. Em produção, a conexão é vulnerável a ataques Man-in-the-Middle — alguém na rede pode interceptar queries e dados do banco.

**Correção recomendada:** Em produção, remover `TrustServerCertificate=True` e configurar um certificado SSL válido no SQL Server. Em desenvolvimento local, pode permanecer.

---

### #8 — ALTO: SMTP sem TLS

**Arquivo:** `ClickManagerApi/appsettings.json`  
**Configuração atual:** `"UseSsl": false`  
**Risco:** Emails enviados (confirmações de contato, etc.) trafegam em texto plano na rede. Qualquer observador na rota pode ler o conteúdo dos emails.

**Correção recomendada:** Para Gmail na porta 587, usar STARTTLS (não SSL direto). A configuração correta com MailKit é `SecureSocketOptions.StartTls` no código do `EmailService.cs`.

---

### #9 — ALTO: Sem redirecionamento HTTPS nem HSTS

**Arquivo:** `ClickManagerApi/Program.cs`  
**O que está ausente no pipeline:**
```csharp
// app.UseHttpsRedirection(); ← não está presente
// app.UseHsts();             ← não está presente
```

**Risco:**
- Sem `UseHttpsRedirection()`: requisições HTTP não são redirecionadas para HTTPS — a API pode ser acessada em HTTP em produção.
- Sem `UseHsts()`: browsers não são instruídos a só aceitar HTTPS — a primeira visita pode ser em HTTP.

**Correção recomendada:** Adicionar ambos ao pipeline **antes** de `UseCors()`, condicionado ao ambiente (`if (!app.Environment.IsDevelopment())`).

---

### #10 — ALTO: CORS permissivo demais

**Arquivo:** `ClickManagerApi/Program.cs`  
**Configuração atual:**
```csharp
p.WithOrigins(...).AllowAnyHeader().AllowAnyMethod()
```

**Risco:**
- `AllowAnyMethod()` permite que origens listadas façam DELETE, PATCH, OPTIONS e qualquer outro verbo — aumenta a superfície de ataque a partir do frontend.
- `AllowAnyHeader()` permite headers customizados que poderiam ser usados em ataques de bypass.

**Agravante:** A lista inclui `http://192.168.0.10:5500` (IP privado) e `https://SEU_USUARIO.github.io` (placeholder não substituído) — valores que não deveriam estar em produção.

**Correção recomendada:**
```csharp
p.WithOrigins("https://meudominio.com.br")
 .WithMethods("GET", "POST", "PUT", "DELETE", "PATCH")
 .WithHeaders("Authorization", "Content-Type")
```

---

### #11 — MÉDIO: Sem Global Query Filter — isolamento depende de cada dev

**Arquivo:** `ClickManagerApi/Data/ApplicationDbContext.cs`  
**Risco:** Atualmente, a filtragem por tenant (`FotografoId`) é responsabilidade de cada controller/ação. Se um desenvolvedor esquecer de aplicar o filtro em uma nova query, dados de outros tenants vazam. Os achados #2, #3 e #4 são exemplos exatamente disso.

Um Global Query Filter no EF Core garante que **toda** query em uma entidade automaticamente inclui o filtro de tenant, independentemente de quem escreve a query.

**Correção recomendada (futura, não imediata):** Implementar `HasQueryFilter` nas entidades `Cliente`, `Ensaio`, `Contrato`, `Pagamento`, `ImagemGaleria` e `ImagemPortfolio` com base no `FotografoId` obtido do `IHttpContextAccessor`. Isso é uma mudança mais ampla e deve ser feita com cuidado.

---

### #12 — MÉDIO: Sem logging de segurança

**Risco:** Não há registro de tentativas de login falhas, operações de delete/update em dados sensíveis, nem erros de autorização. Em caso de incidente, não há trilha para investigar.

**O que está faltando:**
- Log de `Login` com sucesso e falha (com IP se possível)
- Log de operações destrutivas (`Delete`, `Assinar`, `Confirmar`)
- Log de erros 401/403

**Correção recomendada:** Adicionar chamadas ao `ILogger` existente nos pontos críticos. Não é necessário Serilog por enquanto — o `ILogger` nativo é suficiente para o mínimo viável.

---

### #13 — MÉDIO: Sem validação de força de senha no registro

**Arquivo:** `ClickManagerApi/Controllers/AuthController.cs`  
**Risco:** Um usuário pode se registrar com senha `"1"` ou `"abc"`. BCrypt vai hashear qualquer coisa — a proteção precisa estar na entrada.

**Correção recomendada:** Adicionar Data Annotation no `RegisterRequest`:
```csharp
[MinLength(8)]
[RegularExpression(@"^(?=.*[A-Z])(?=.*\d).{8,}$", ErrorMessage = "Senha precisa ter ao menos 8 caracteres, uma maiúscula e um número.")]
public string Senha { get; set; }
```

---

### #14 — MÉDIO: int.Parse() sem tratamento de exceção em FotografoId

**Arquivo:** Todos os controllers que usam `[Authorize]`  
**Código atual em cada controller:**
```csharp
private int FotografoId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
```

**Risco:** Se a claim `NameIdentifier` estiver ausente ou malformada no token, `int.Parse()` lança `FormatException` não tratada, resultando em HTTP 500 — vaza stack trace em desenvolvimento e causa erro inesperado.

**Correção recomendada:**
```csharp
private int FotografoId
{
    get
    {
        var valor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(valor, out var id)) return 0;
        return id;
    }
}
```

---

### #15 — MÉDIO: AllowedHosts = "*"

**Arquivo:** `ClickManagerApi/appsettings.json`  
**Risco:** Permite requisições com qualquer valor no header `Host`. Em produção, deve listar apenas os domínios reais da aplicação para prevenir host header injection.

**Correção recomendada:** `"AllowedHosts": "api.meudominio.com.br;localhost"`

---

### #16 — BAIXO: Seed data com IDs fixos e hash de demonstração

**Arquivo:** `ClickManagerApi/Data/ApplicationDbContext.cs`  
**Risco:** O seed cria um `Fotografo` com `Id = 1` e `SenhaHash = "$2a$11$demo_hash_substituir_por_bcrypt"`. Em produção, esse hash de demonstração provavelmente não autentica ninguém — mas deixa um registro fantasma com ID 1 que conflita com novos registros se a sequence do banco não for respeitada.

**Correção recomendada:** Remover seed data do `OnModelCreating` antes de ir para produção, ou mover para um script de migration separado com dados reais.

---

### #17 — BAIXO: Validação de email fraca no ContactController

**Arquivo:** `ClickManagerApi/Controllers/ContactController.cs`  
**Código atual:** `!request.Email.Contains('@')`  
**Risco:** Aceita emails como `@`, `x@`, `@y` como válidos. Não é uma vulnerabilidade de segurança direta, mas pode poluir dados e causar erros no envio SMTP.

**Correção recomendada:** Usar `System.ComponentModel.DataAnnotations.EmailAddressAttribute` no modelo `ContactRequest`.

---

### #18 — BAIXO: Sem soft-delete

**Risco:** Registros deletados somem permanentemente. Sem `IsDeleted`, não há como recuperar dados acidentalmente excluídos nem cumprir exigências de auditoria da LGPD (que exige prova de exclusão, não apenas que o dado sumiu).

**Nota LGPD:** A exclusão de conta deve ser documentada (data, solicitação) mesmo após os dados serem removidos.

---

### #19 — BAIXO: Sem trilha de auditoria nos registros

**Risco:** Não há `CriadoPor`, `AtualizadoPor` nas entidades. Não é possível saber quem fez uma alteração. Para um SaaS com dados de clientes pagantes, isso é um risco operacional.

---

## Estado do Isolamento Multi-tenant (Diagnóstico Direto)

| Controller | GET list | GET {id} | POST | PUT | DELETE | Operações especiais |
|---|---|---|---|---|---|---|
| Clientes | ✅ | ✅ | ✅ | ✅ | ✅ | — |
| Ensaios | ✅ | ✅ | ✅ | ✅ | ✅ | Dashboard ✅ |
| Contratos | ✅ | — | ✅ | — | — | **Assinar ❌** |
| Pagamentos | ✅ | — | **❌** | — | — | **Confirmar ❌** |
| Galeria | ✅ | — | ✅ | — | ✅ | — |
| Portfólio | ✅ (público) | — | ✅ | — | ✅ | Reordenar ✅ |
| Auth | — | — | n/a | ✅ (me) | — | Me ✅ |

**Resposta direta:** Usuário A **consegue** assinar contrato de B, criar pagamento vinculado a ensaio de B e marcar pagamento de B como pago — usando apenas o ID correto na rota/body.

---

## Plano de Correção Priorizado

### Fase 1 — Bloqueadores de Produção (fazer antes de qualquer dado real)

| # | Item | Esforço | Risco de regressão |
|---|------|---------|-------------------|
| 1 | Remover credenciais do appsettings.json / configurar User Secrets | Baixo | Nenhum |
| 2 | Corrigir IDOR no ContratosController.Assinar | Muito baixo | Nenhum |
| 3 | Corrigir IDOR no PagamentosController.Create | Muito baixo | Nenhum |
| 4 | Corrigir IDOR no PagamentosController.Confirmar | Muito baixo | Nenhum |
| 5 | Adicionar HTTPS redirect + HSTS | Baixo | Nenhum (condicionado ao ambiente) |
| 6 | Corrigir CORS (remover AllowAnyMethod/AllowAnyHeader, limpar origens) | Baixo | Baixo (testar frontend) |

### Fase 2 — Segurança Operacional (primeiras semanas em produção)

| # | Item | Esforço | Risco de regressão |
|---|------|---------|-------------------|
| 7 | Rate limiting no login e contact form | Baixo | Nenhum |
| 8 | Validação de URL no portfólio | Baixo | Nenhum |
| 9 | Corrigir SMTP TLS | Baixo | Testar envio de email |
| 10 | Logging de segurança (login, delete, erros 401/403) | Baixo | Nenhum |
| 11 | Validação de força de senha | Baixo | Nenhum |
| 12 | int.TryParse em FotografoId | Muito baixo | Nenhum |
| 13 | AllowedHosts específico | Muito baixo | Nenhum |

### Fase 3 — Qualidade e Conformidade (pré-lançamento)

| # | Item | Esforço | Risco de regressão |
|---|------|---------|-------------------|
| 14 | Soft-delete nas entidades | Médio | Alto — queries mudam |
| 15 | Global Query Filters no DbContext | Médio | Médio — testar todos endpoints |
| 16 | Remover seed data | Baixo | Verificar migrations |
| 17 | Validação de email no ContactRequest | Muito baixo | Nenhum |

---

## O que está bem (não precisa alterar)

- JWT configurado com issuer, audience, lifetime e assinatura validados — correto.
- BCrypt com work factor padrão do BCrypt.Net-Next (11) — adequado.
- FotografoId sempre obtido de `ClaimTypes.NameIdentifier` (token), nunca de query/body — correto.
- `POST /api/clientes`, `POST /api/ensaios`, `POST /api/galeria/{ensaioId}` e `POST /api/portfolio/upload` forçam `FotografoId` do token — correto.
- FotografoDto não expõe SenhaHash — correto.
- CORS com lista de origens explícita (não `*`) — direção correta, só precisa ajuste fino.
- Índice único em `Fotografo.Email` — correto.

---

*Relatório gerado para revisão do desenvolvedor. Nenhum código foi alterado.*
