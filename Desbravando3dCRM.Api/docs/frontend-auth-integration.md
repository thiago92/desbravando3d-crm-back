# Integração do front com a autenticação

## Sequência de trabalho adotada

Assim que uma feature do backend tiver contrato e comportamento verificados, integrar sua tela no Angular antes de iniciar a próxima feature. Para autenticação, a integração inclui login, sessão, permissões, recuperação de senha e gestão de usuários. Não apresentar mocks como operações reais depois da integração.

## Contrato disponível

Ver `authentication.md` para corpos e respostas. A API local usa `http://localhost:5184` no perfil HTTP de desenvolvimento. `appsettings.Development.json` permite a origem Angular `http://localhost:4200`; configurar `AllowedOrigins` por ambiente de produção.

## Alterações no Angular

1. Registrar `provideHttpClient()` em `src/app/app.config.ts` e configurar a URL base da API por ambiente.
2. Criar `AuthApiService` para `POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/logout`, `POST /api/auth/forgot-password` e `POST /api/auth/reset-password`. Tipar respostas, estados de carregamento e erros HTTP sem duplicar regras do backend.
3. Substituir a navegação simulada de `features/auth/login/login.ts` por login real. Alimentar `CurrentUser` com `user` retornado; apresentar erro genérico para `401` e aguardar a requisição antes de navegar.
4. Adicionar interceptor Bearer e guarda de rota que use `data.requiredPermission` já presente em `app.routes.ts`. O backend continua validando cada requisição. Tratar `401` como sessão inválida, limpar o estado e retornar à entrada.
5. Atualizar o link “Sair da prévia” em `layout/main-layout/main-layout.html` para chamar logout e limpar a sessão; remover textos que descrevem autenticação como prévia.
6. Substituir `UsersPreview` por serviço para `GET/POST/PUT /api/users` e `POST /api/users/{id}/resend-invite`. Diferenciar o erro de SMTP após criação (resposta `503` com `userId`) de erro de validação; permitir reenvio.
7. Integrar `forgot-password` e `reset-password` aos endpoints. A recuperação sempre mostra mensagem genérica; a redefinição lê `token` da query, exige senha de ao menos 12 caracteres e trata link expirado/usado.
8. Atualizar testes de formulário, guarda, interceptor e operações de usuário com respostas HTTP simuladas. Testar também token revogado e falta de permissão.

## Decisão necessária ao implementar a sessão

O backend devolve JWT no corpo e ainda não tem refresh token. Definir com o usuário se o Angular mantém o token apenas em memória (novo login após recarregar) ou em `sessionStorage` (persiste na aba até fechá-la, mas fica acessível a scripts da página). Evitar escolher armazenamento durável implicitamente. A troca futura para cookie HttpOnly exigirá alterar o contrato e revisar CSRF/CORS.

## Evidência e pendências

O backend compila e as duas migrations de autenticação foram aplicadas ao MariaDB de desenvolvimento em 26/11/2026. O primeiro administrador foi criado; login, `/me`, logout, revogação do token e senha incorreta foram verificados por HTTP local contra o MariaDB. A chave JWT de desenvolvimento está nos User Secrets locais. O envio SMTP ainda depende de configurar `Smtp:Password` e testar a entrega real. Nesta sessão `CRM.Front` é somente leitura; integrar o Angular quando essa pasta estiver disponível para escrita.
