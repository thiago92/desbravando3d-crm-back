# Autenticação inicial do CRM

## Estado

- Implementados: usuários e permissões por área, bootstrap do primeiro administrador, login, consulta do usuário atual, logout global e consulta/edição de funcionários pelo administrador. O primeiro administrador foi criado no MariaDB de desenvolvimento; login, `/me`, logout, revogação do token e rejeição de senha incorreta foram verificados por HTTP local em 26/11/2026.
- Implementados no código: convite de funcionários ou de um segundo administrador, reenvio de convite, definição/redefinição de senha por link de uso único e envio SMTP. Ainda dependem de aplicar `002_auth_action_tokens.sql`, configurar a senha SMTP e a URL pública do frontend e verificar os envios reais. Continuam pendentes refresh token e integração do frontend.
- O token de acesso dura 8 horas. Não há renovação automática nesta versão; ao expirar, é preciso entrar novamente. O logout, a alteração de senha e a mudança de permissões incrementam `session_version` e invalidam tokens anteriores. A API consulta o usuário no banco em cada requisição autenticada.

## Preparar o banco e o primeiro administrador

A partir da migration `003_company_history.sql`, cada usuário pertence a uma empresa. Antes de migrar, confira se todos os usuários legados pertencem à mesma empresa. Leia [Histórico por empresa](history.md) para as condições da migração e o contrato da modal. A validação de cada sessão carrega a empresa do banco. A gestão de usuários se restringe a esse vínculo e os convites herdam a empresa do administrador. O e-mail permanece único na base.

1. Aplicar as migrations versionadas com `dotnet run --project .\Desbravando3dCRM.Api\Desbravando3dCRM.Api.csproj -- --migrate`, a partir da pasta da solução. O comando aplica os arquivos de `database/` em ordem, registra nome e hash em `crm_schema_migrations` e pode ser repetido sem reaplicar versões já registradas. Execute esse comando antes do bootstrap do administrador. Em um banco que já recebeu scripts manualmente, não rode o comando sem conferir o esquema: as versões ainda não estarão registradas.
2. Definir as configurações `BootstrapAdmin:Name`, `BootstrapAdmin:Email` e `BootstrapAdmin:Password` no ambiente da execução. A senha inicial deve ter ao menos 12 caracteres. Não colocar esses valores no código nem em arquivos versionados.
3. Na pasta da solução, executar `dotnet run --project .\Desbravando3dCRM.Api\Desbravando3dCRM.Api.csproj -- --bootstrap-admin`. O comando cria o administrador apenas quando a tabela de usuários está vazia; não inicia o servidor HTTP.
4. Definir `Jwt:SigningKey` como segredo estável de pelo menos 32 bytes antes de iniciar a API. O .NET aceita a variável de ambiente `Jwt__SigningKey`. A chave não está no `appsettings.json`.

As migrations `001` e `002` foram aplicadas ao MariaDB de desenvolvimento em 26/11/2026; uma segunda execução de `--migrate` retornou “Banco já está atualizado.” O bootstrap criou o primeiro administrador com nome Thiago e e-mail `thiago.dsouza1992@gmail.com`. A senha inicial foi gerada aleatoriamente e não está neste repositório. O procedimento não cria um administrador com senha conhecida por padrão.

## Contrato HTTP inicial

| Método e rota | Acesso | Resultado |
|---|---|---|
| `POST /api/auth/login` | Público; limite de 5 tentativas/minuto por IP | Corpo `{ "email": "...", "password": "..." }`. Responde `200` com `accessToken`, `expiresAtUtc` e `user`; `401` para credenciais inválidas. |
| `GET /api/auth/me` | Token Bearer | Responde `200` com `id`, `name`, `email`, `isAdmin`, `permissions`. |
| `POST /api/auth/logout` | Token Bearer | Invalida todas as sessões do usuário e responde `204`. |
| `GET /api/users` | `users:manage` | Lista usuários. |
| `PUT /api/users/{id}` | `users:manage` | Atualiza nome, e-mail e permissões de funcionário; revoga tokens antigos dele. Não edita o administrador inicial. |
| `POST /api/users` | `users:manage` | Cria usuário sem senha provisória e envia convite. Corpo: `name`, `email`, `permissions`, `isAdmin` (opcional). Para um administrador, `isAdmin: true`. |
| `POST /api/users/{id}/resend-invite` | `users:manage` | Reenvia convite para usuário ativo que ainda não definiu senha. |
| `POST /api/auth/forgot-password` | Público; limite de 3/minuto por IP | Corpo `{ "email": "..." }`. Responde `200` com mensagem genérica, sem revelar se o e-mail existe. |
| `POST /api/auth/reset-password` | Público; limite de 3/minuto por IP | Corpo `{ "token": "...", "password": "..." }`. Define senha com ao menos 12 caracteres; token inválido, expirado ou já usado responde `400`. |

Enviar o token em `Authorization: Bearer <accessToken>`. As permissões seguem os códigos já usados nas rotas do frontend (`dashboard:view`, `products:view`, etc.). `manage` inclui `view`; `users:manage` pertence somente a administradores. A API é a autoridade de autorização; o frontend usará as permissões retornadas apenas para a interface.

## E-mail da Hostinger

O remetente é `contato@desbravando3dcrm.com.br`. `appsettings.json` configura `smtp.hostinger.com` e porta 465 com SSL desde o início da conexão. É possível trocar para 587 com STARTTLS via `Smtp__Port`.

Definir `Smtp__Password` no ambiente do servidor; **não gravar a senha da caixa no repositório**. Em desenvolvimento, o projeto também suporta User Secrets do .NET (chave `Smtp:Password`). Definir `AuthLinks__FrontendBaseUrl` com a URL pública do frontend em produção. Em Development, o valor inicial é `http://localhost:4200`.

Para testar somente o SMTP, após configurar a senha, executar na pasta da solução:

```powershell
dotnet run --project .\Desbravando3dCRM.Api\Desbravando3dCRM.Api.csproj -- --test-smtp
```

O comando envia uma mensagem para `Smtp:User` e encerra, sem abrir o servidor HTTP ou acessar o banco. Conferir o recebimento na caixa postal. O teste não requer chave JWT.

Convites expiram em 24 horas; links de recuperação, em 1 hora. Ambos guardam somente o hash SHA-256 do token no banco, são de uso único e invalidam links anteriores da mesma finalidade. Os links registram também a versão da sessão; uma alteração de perfil ou senha invalida links antigos. Ao definir a senha, outros links pendentes da conta também são invalidados. Se o SMTP falhar após o cadastro, o usuário continua criado sem senha; o administrador recebe o ID para usar o endpoint de reenvio. Sem senha SMTP ou URL do frontend, as rotas de envio respondem `503` antes de consultar usuários.

Ainda não houve envio real neste ambiente, pois a senha SMTP não foi fornecida. A interface Angular ainda usa prévias; os links abrem a tela existente, mas o frontend precisa ser integrado aos endpoints para que o formulário conclua a operação. O MariaDB atual é de desenvolvimento e provisório; a futura troca para Azure SQL Server exigirá novas migrations e adaptação do SQL e do provider na Infrastructure.
