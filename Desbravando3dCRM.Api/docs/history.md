# Histórico por empresa

A modal Histórico exibe os eventos de um registro salvo ou de toda a área. O backend já grava o cadastro de usuários, inclusive do administrador inicial, e as edições de nome, e-mail e permissões. As demais áreas podem ser consultadas e retornam uma lista vazia enquanto não houver eventos persistidos. Os dados de exemplo do Angular continuam locais.

## Contrato para a modal

Enviar o JWT em `Authorization: Bearer <accessToken>`. A API obtém a empresa e as permissões do usuário ativo carregado na validação da sessão. O cliente não informa empresa nem autor.

| Consulta | Exemplo |
| --- | --- |
| Uma encomenda | `GET /api/history?area=orders&type=order&id=123&page=1&pageSize=10` |
| Todas as encomendas | `GET /api/history?area=orders` |
| Todos os tipos de insumo | `GET /api/history?area=supplies` |
| Histórico geral do Financeiro | `GET /api/history?area=finance` |
| Um usuário | `GET /api/history?area=users&type=user&id=39e00a8c-f561-4ee4-af21-b2cf61a515df` |

Use `area` em todas as consultas. Para um registro, envie `type` e `id` juntos. O ID é uma string opaca de até 128 caracteres, sensível a maiúsculas e sem espaços nas extremidades. Use o ID persistido retornado pela API, codificado na URL. Os exemplos de IDs da prévia, incluindo `ledger`, não definem chaves no servidor.

| Área | Tipos de referência |
| --- | --- |
| orders | order |
| consignments | consignment |
| products | product |
| supplies | filament, unit-supply |
| pricing | pricing-margin, energy-printer |
| contacts | contact |
| finance | finance |
| users | user |

A modal exige `<área>:view`, exceto Usuários, que exige `users:manage`. A permissão `audit:view` isoladamente não dá acesso ao conteúdo das outras áreas. Não há consulta global entre áreas.

- `page` começa em 1. `pageSize` aceita 10 (padrão), 20 ou 30.
- A API filtra por empresa, área e, quando presentes, tipo e ID antes de contar e paginar. Ordena por data UTC decrescente, depois por ID de evento decrescente.
- `200` traz `events` e `total`. A página pode estar vazia. Uma referência sem eventos na empresa retorna total zero, inclusive se o ID existir em outra empresa.
- `400` indica filtros inválidos. `401` indica sessão inválida ou ausente. `403` indica falta de permissão para a área.

Exemplo de resposta para a edição de um usuário

```json
{
  "events": [{
    "id": "82",
    "reference": { "type": "user", "id": "39e00a8c-f561-4ee4-af21-b2cf61a515df" },
    "occurredAt": "2026-12-22T14:30:00Z",
    "actor": "Ana",
    "summary": "Usuário atualizado · Leonardo · Nome de Leo para Leonardo",
    "changes": [{ "field": "Nome", "before": "Leo", "after": "Leonardo" }]
  }],
  "total": 1
}
```

Em `RecordHistoryDialog`, trocar a leitura de `HistoryPreview.list` por um serviço HTTP ao integrar cada área. A lista já vem filtrada e paginada. Usar `total` para calcular a última página, voltar à página 1 ao abrir ou mudar o tamanho e cancelar respostas de consultas anteriores. Renderizar o resumo como texto. O histórico geral do Financeiro omite `type` e `id`. A consulta específica de Energia e impressora usa a área `pricing` e depende da definição do ID persistido da configuração.

## Gravação e implantação

Aplicar as migrations conforme [Autenticação](authentication.md) antes de iniciar a nova API. A migration 003 pressupõe que todos os usuários anteriores pertencem a uma única empresa. Verificar esse pressuposto antes da implantação. Se já existirem empresas distintas, preparar o mapeamento dos usuários antes de executar a migração. Uma base vazia recebe a empresa no bootstrap. Cada convite herda a empresa do administrador. O cadastro de novas empresas e múltiplos vínculos por usuário ainda não estão disponíveis.

Cada registro de negócio deve guardar `empresa_id`. Validar empresa, ação e referência na operação de origem. Anexar o evento com `HistoryRepository.AppendAsync` antes do commit da mesma transação. Para uma ação que afeta duas telas, gravar os eventos das respectivas referências nessa transação, por exemplo recebimento no Financeiro e na encomenda. Usar o ID do lançamento em Financeiro. O catálogo determina a área a partir do tipo. Registrar apenas campos de negócio permitidos e preservar o nome do autor naquele momento. Não incluir senhas, hashes, tokens ou links. Não existe escrita HTTP direta em logs.

A tabela `crm_logs` usa chave estrangeira composta para exigir autor da mesma empresa e triggers para rejeitar UPDATE e DELETE. O usuário de migração precisa de permissão para criar triggers. O histórico começa nas operações feitas após a migração, sem eventos retroativos.

## Verificação

Na pasta da solução, executar `dotnet test`. Para incluir o teste de integração, definir `CRM_HISTORY_TEST_CONNECTION` com a conexão de um MariaDB descartável com uma base vazia. O teste aplica as migrations e deixa os dados de teste nessa base. Sem a variável, o teste de integração é ignorado.
