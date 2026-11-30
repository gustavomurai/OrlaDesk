# Autorização de leitura de chamados

A autenticação estabelece a identidade do usuário a partir da sessão do ASP.NET Core Identity. A autorização usa essa identidade para decidir se o usuário pode iniciar uma operação de leitura e qual conjunto de chamados pode consultar.

## Matriz aprovada

| Perfil | Chamados próprios | Chamados de terceiros, inclusive atribuídos a outro atendente ou sem responsável | Fila completa |
| --- | --- | --- | --- |
| `Requester` | Sim | Não | Não |
| `Agent` | Sim | Sim | Sim |
| `Admin` | Sim | Sim | Sim |

Um chamado próprio é aquele cujo solicitante corresponde ao usuário autenticado. A fila completa abrange todos os chamados da organização demonstrativa. O MVP opera com uma única organização.

As permissões dos perfis reconhecidos se somam. `Requester` + `Agent` tem o acesso de leitura de `Agent`. `Requester` + `Admin` e `Agent` + `Admin` têm o acesso de leitura de `Admin`. Um perfil desconhecido concede zero permissões. Uma identidade sem perfil reconhecido fica sem contexto de acesso.

## Contexto de acesso e política

A camada Application define o contrato `ITicketAccessContextProvider` e o modelo imutável `TicketAccessContext`, com `UserId` (`Guid`) e `ReadScope` (`OwnTickets` ou `AllTickets`). O contrato usa apenas tipos da aplicação e do .NET.

A API implementa o contrato por requisição. O provedor usa a identidade principal autenticada de `HttpContext.User` e lê o identificador e os perfis dessa mesma identidade pelos tipos de claim configurados em `IdentityOptions.ClaimsIdentity`. A configuração atual do Identity usa `ClaimTypes.NameIdentifier` e `ClaimTypes.Role`. Identificadores ausentes, duplicados, malformados ou iguais a `Guid.Empty` resultam em contexto ausente. Parâmetros, cabeçalhos e corpo da requisição ficam fora dessa decisão.

`TicketRead` exige autenticação e um contexto válido para o principal da requisição. O handler reutiliza o provedor, que devolve `AllTickets` para `Agent` ou `Admin` e `OwnTickets` para `Requester` sem esses perfis. A política `ManageRoles` continua exigindo autenticação e o perfil `Admin`.

## Consultas HTTP

Os dois endpoints exigem a sessão autenticada e a política `TicketRead`. As respostas de consulta incluem `Cache-Control: no-store`.

| Endpoint | Resposta de sucesso |
| --- | --- |
| `GET /api/tickets` | `200` com `items`, `page`, `pageSize` e `totalCount`. Cada item contém `id`, `title`, `priority`, `status`, `createdAt` e `updatedAt`. |
| `GET /api/tickets/{id}` | `200` com os mesmos campos de um item e `description`. |

Os contratos usam JSON com nomes em camelCase, prioridade e estado como números conforme o domínio e datas UTC no formato ISO 8601. A leitura expõe apenas os campos da tabela. Os identificadores de solicitante e responsável e os dados da conta ficam no servidor. [Domínio de chamados](DOMAIN.md)

A listagem usa `page=1` e `pageSize=20` por padrão. `page` deve ser positivo, `pageSize` deve estar entre 1 e 100 e o deslocamento `(page - 1) * pageSize` deve caber em um inteiro de 32 bits. A ordenação usa `CreatedAt DESC, Id DESC`. Uma página além do fim retorna `items` vazio e o total visível. Paginação inválida ou identificador malformado ou vazio recebe `400` com ProblemDetails.

## Filtro por chamado

A Application obtém o contexto de acesso do provedor e recusa contextos ausentes ou inválidos antes de chamar a persistência. No SQL Server, `OwnTickets` restringe a consulta a `RequesterId` igual ao identificador autenticado e `AllTickets` abrange toda a fila demonstrativa. O mesmo filtro é aplicado à contagem, à página e ao detalhe. A consulta individual acrescenta o filtro pelo identificador do chamado e retorna `404` tanto para um chamado inexistente quanto para um chamado fora do escopo.

O EF Core executa o filtro, a contagem e a paginação no banco. As consultas projetam as colunas dos contratos, usam `AsNoTracking` e propagam o cancelamento da requisição. Contagem e página são leituras separadas. Alterações concorrentes podem mudar o total ou deslocar itens entre páginas.

## Limites e próximos passos

`TicketRead` concede somente permissões de leitura. A gestão de perfis e as permissões de escrita seguem pendentes.

## Verificação HTTP

| Sessão | Listagem | Detalhe |
| --- | --- | --- |
| Anônima ou com cookie recusado | `401` | `401` |
| Autenticada sem perfil reconhecido | `403` | `403` |
| `Requester` | `200`, com itens e total próprios | `200` para chamado próprio, `404` para chamado de terceiro ou inexistente |
| `Agent`, `Admin` e as combinações aprovadas | `200`, com itens e total da fila | `200` para chamados da fila, atribuídos ou sem responsável |

Os testes usam o host real com cookies emitidos pelo Identity. As requisições anônimas ou sem perfil reconhecido são recusadas sem redirecionamento e sem consulta à tabela de chamados. Os dois cenários de `404` retornam o mesmo contrato ProblemDetails, com identificador de rastreamento próprio de cada requisição. Cabeçalhos, corpo e parâmetros de identidade fornecidos pelo cliente ficam fora da decisão de acesso. Uma sessão apenas com `Agent` recebe `403` na política `ManageRoles`.

Os testes verificam a lista de campos permitidos nos DTOs, o controle de cache e a resposta genérica `500` no ambiente `Production` em caso de exceção na consulta. A revisão usou como referência autenticação, sessão, autorização, CSRF, proteção de dados, logging e tratamento de erros do ASVS 5.0.0. [OWASP ASVS 5.0.0](https://github.com/OWASP/ASVS/tree/v5.0.0/5.0/en)
