# Autorização de chamados

A autenticação estabelece a identidade do usuário a partir da sessão do ASP.NET Core Identity. A autorização usa essa identidade para decidir se o usuário pode abrir um chamado e quais chamados pode consultar.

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
| `GET /api/tickets` | `200` com `items`, `page`, `pageSize` e `totalCount`. Cada item contém `id`, `title`, `priority`, `status`, `createdAt`, `updatedAt`, `assignee` e `sla`. |
| `GET /api/tickets/{id}` | `200` com os mesmos campos de um item e `description`. |

Os contratos usam JSON com nomes em camelCase, prioridade e estado como números conforme o domínio e datas UTC no formato ISO 8601. A leitura expõe apenas os campos documentados e o SLA calculado. Os identificadores de solicitante e responsável e os dados da conta ficam no servidor. [Domínio de chamados](DOMAIN.md)

O responsável atual aparece como `assignee={label,isCurrentUser}`, ou nulo, na fila e no detalhe, com o mesmo rótulo pseudônimo do atendimento. Nenhum ID interno, e-mail ou nome de conta é acrescentado a essas respostas. O POST de abertura também devolve os campos adicionais do detalhe.

`sla` contém `state` (`active`, `paused`, `resolvedOnTime`, `resolvedLate` ou `unknown`), `isPaused`, `isBreached`, `isAtRisk`, `targetBusinessMinutes`, `consumedBusinessMinutes`, `remainingBusinessMinutes`, `overdueBusinessMinutes`, `estimatedDueAt`, `asOf`, `timeZone` e `unknownReason`. Quantidades são minutos úteis, podendo conter frações. `isBreached` é nulo se o histórico não permite calcular; os demais campos de tempo também ficam nulos nesse caso. [Fórmulas e exemplos](DOMAIN.md#sla-demonstrativo-de-resolução)

### Pesquisa, filtros e indicadores

Fila e `GET /api/tickets/indicators` aceitam os mesmos filtros opcionais, combinados com AND: `search` busca uma parte literal do título, após trim, até 150 unidades UTF-16; `status` e `priority` usam nomes das enumerações ou seus valores de 0 a 3; `assignment` aceita `Any=0`, `Unassigned=1`, `Assigned=2` e `Mine=3`. `Mine` compara o responsável com a identidade autenticada, sem ampliar o escopo de leitura do solicitante. Texto vazio equivale a ausência de pesquisa. Caracteres como `%` são literais, e comparação de caixa/acentos segue a collation existente do SQL Server. Filtros inválidos recebem `400` com ProblemDetails, sem executar a consulta de negócio.

Os indicadores exigem `TicketRead`, retornam `200` com `open`, `unassigned`, `atRisk`, `overdue`, `unknownSla`, `asOf` e `timeZone` e usam a fila autorizada já filtrada, independentemente da página. `open` conta não resolvidos; `unassigned` conta abertos sem responsável; `atRisk` conta abertos em `Open`/`InProgress`, com cálculo conhecido, não vencidos e até 60 minutos úteis restantes, incluindo zero; `overdue` conta abertos com consumo maior que a meta, inclusive em espera; `unknownSla` explicita abertos cujo SLA não pôde ser calculado. Os indicadores não são parcelas a somar: sem responsável, risco ou atraso podem se sobrepor aos abertos e entre si, exceto risco e atraso, mutuamente exclusivos.

O relógio `TimeProvider` fornece uma única referência por requisição. Todos os SLAs da página usam essa referência; os indicadores retornam a própria referência em `asOf`. Leituras HTTP distintas podem observar outros instantes e gravações concorrentes; não há snapshot global entre requisições. Dados inconsistentes durante a reconstrução recebem SLA desconhecido em vez de cumprimento presumido. Uma consulta que ultrapasse 50 mil linhas de reconstrução recebe `503`, ProblemDetails e `no-store`, sem indicadores parciais; filtros mais restritos reduzem a carga. As respostas de consulta preservam `401`, `403`, `404` e os controles de cache existentes.

A listagem usa `page=1` e `pageSize=20` por padrão. `page` deve ser positivo, `pageSize` deve estar entre 1 e 100 e o deslocamento `(page - 1) * pageSize` deve caber em um inteiro de 32 bits. A ordenação usa `CreatedAt DESC, Id DESC`. Uma página além do fim retorna `items` vazio e o total visível. Paginação inválida ou identificador malformado ou vazio recebe `400` com ProblemDetails.

## Filtro por chamado

A Application obtém o contexto de acesso do provedor e recusa contextos ausentes ou inválidos antes de chamar a persistência. No SQL Server, `OwnTickets` restringe a consulta a `RequesterId` igual ao identificador autenticado e `AllTickets` abrange toda a fila demonstrativa. O mesmo filtro é aplicado à contagem, à página e ao detalhe. A consulta individual acrescenta o filtro pelo identificador do chamado e retorna `404` tanto para um chamado inexistente quanto para um chamado fora do escopo.

O EF Core executa o filtro, a contagem e a paginação no banco. As consultas projetam as colunas dos contratos, usam `AsNoTracking` e propagam o cancelamento da requisição. Contagem e página são leituras separadas. Alterações concorrentes podem mudar o total ou deslocar itens entre páginas.

## Abertura de chamados

`POST /api/tickets` exige a política `TicketCreate`, o cookie de sessão do Identity e o par de token e cookie antiforgery. Após o login, obtenha o token em `GET /api/auth/antiforgery` e envie-o em `X-CSRF-TOKEN`. A política usa o identificador válido e o perfil `Requester` da mesma identidade autenticada. Uma conta que acumula `Requester` com `Agent` ou `Admin` pode abrir chamados em nome próprio. Os perfis `Agent` e `Admin` sem `Requester` recebem `403`.

O corpo JSON aceita somente `title` e `description`. O título deve ter de 5 a 150 unidades UTF-16 e a descrição de 10 a 4.000. Ambos são obrigatórios e devem conter texto além de espaços em branco. Propriedades desconhecidas no corpo geram `400`, incluindo `requesterId`, `assigneeId`, `priority` e `status`. A identidade vem da sessão. O chamado inicia com prioridade `Medium`, estado `Open`, responsável nulo e `createdAt` igual a `updatedAt` em UTC. A autoria e o instante da abertura ficam no solicitante e na data de criação gravados no chamado.

Depois de gravar no SQL Server, a API retorna `201 Created` com `Location` apontando para `GET /api/tickets/{id}` e o mesmo conjunto de campos do detalhe. Uma sessão ausente ou recusada recebe `401`. Validação do corpo ou do antiforgery gera `400`. Essas falhas e as proibições usam ProblemDetails. Os limites de requisições atuais se aplicam às rotas de identidade.

A gestão administrativa de perfis permanece pendente. Atribuição, prioridade, transições e histórico de atendimento estão descritos abaixo.

## Comentários

Os GETs de comentários aplicam `TicketRead`, e o POST aplica `TicketComment`. O servidor reutiliza o escopo do chamado pai para as três operações. `Requester` acessa os próprios chamados. `Agent` e `Admin` acessam toda a fila, inclusive quando acumulam `Requester`. Todas as pessoas com acesso ao chamado leem os mesmos comentários.

| Endpoint | Resposta de sucesso |
| --- | --- |
| `GET /api/tickets/{ticketId}/comments` | `200` com `items`, `page`, `pageSize` e `totalCount`. Os padrões são 1 e 20, com limite de 100 itens por página. A ordem é `CreatedAt ASC, Id ASC`. |
| `GET /api/tickets/{ticketId}/comments/{commentId}` | `200` com o comentário vinculado ao chamado informado. |
| `POST /api/tickets/{ticketId}/comments` | `201` com o comentário e `Location` para o GET individual. O corpo aceita somente `body`. O servidor determina o autor e a data UTC. O POST exige cookie do Identity e antiforgery. |

O comentário público contém `id`, `body`, `createdAt` e `author`, com `isCurrentUser` relativo ao usuário da requisição e `type` igual a `requester` quando o autor é o solicitante do chamado. Os demais autores aparecem como `support`. A comparação usa o vínculo com o chamado e preserva o tipo quando os papéis da conta mudam. E-mail, nome de usuário e identificador interno ficam na persistência.

As respostas usam `Cache-Control: no-store`. As falhas usam ProblemDetails. Sessão ausente ou recusada recebe `401`, e uma identidade autenticada sem contexto válido recebe `403`. IDs, paginação, corpo ou antiforgery inválidos recebem `400`. Chamado ausente ou fora do escopo recebe o mesmo `404`, assim como comentário ausente ou vinculado a outro chamado. A inclusão em chamado visível e resolvido recebe `409`. A leitura dos comentários existentes continua disponível. [Persistência relacional](PERSISTENCE.md)

## Operações de atendimento e histórico

`TicketManage` exige autenticação, contexto válido de leitura e `Agent` ou `Admin`. A Application também exige `AllTickets` antes de chamar o store. `Requester` isolado não escreve nem consulta a seleção de responsáveis; combinações com perfis de atendimento mantêm essas permissões. A identidade e o horário vêm da sessão e de `TimeProvider`, nunca do corpo.

| Endpoint | Entrada e sucesso |
| --- | --- |
| `GET /api/tickets/assignees?page=1&pageSize=20` | Lista de contas confirmadas com `Agent` ou `Admin`. Retorna apenas `id` e `label`, ordenação estável por ID, até 100 itens por página. |
| `PUT /api/tickets/{id}/assignee` | Corpo obrigatório com `assigneeId` Guid ou `null` para remoção. `204`; conta inelegível recebe `400`. Autoatribuição é permitida quando elegível. |
| `PUT /api/tickets/{id}/priority` | Corpo obrigatório com `priority` numérica de 0 a 3. `204`. |
| `POST /api/tickets/{id}/transitions` | Corpo obrigatório com `status` numérico de 0 a 3. `204` somente conforme a matriz de domínio. |
| `GET /api/tickets/{id}/history?page=1&pageSize=20` | `TicketRead` e escopo do chamado pai; `200` com `items`, `page`, `pageSize` e `totalCount`, ordenados por `sequence` crescente. |

Os corpos rejeitam campos desconhecidos, inclusive autor e horário. As escritas exigem o mesmo par antiforgery dos demais Controllers. Todas as respostas usam `Cache-Control: no-store`, incluindo rejeições por antiforgery. As falhas seguem ProblemDetails: `400` para IDs, paginação, JSON, antiforgery, enumerações ou responsável inválidos; `401` sem sessão; `403` sem permissão; `404` para chamado ausente e, no histórico, fora do escopo; `409` para transição proibida ou conflito de gravação. Não há repetição automática de escrita. Após conflito, recarregar o chamado antes de decidir nova tentativa.

Alterações de responsável/prioridade sem efeito retornam `204` sem evento ou atualização da data. Repetir o estado continua sendo transição inválida (`409`). Os endpoints existentes de abertura, detalhe e comentários preservam seus contratos.

O histórico expõe `id` do evento, `sequence`, `kind`, `changedAt`, `actor` e valores anterior/novo correspondentes ao tipo. Campos de estado são nulos em eventos de responsável/prioridade. Pessoas aparecem somente com `label` pseudônimo estável e `isCurrentUser`; e-mails, nomes de conta e IDs internos de usuários não aparecem no histórico. Autor antigo desconhecido é `null`. Os IDs de seleção são expostos exclusivamente aos perfis de atendimento para realizar a atribuição. Os rótulos não representam nomes públicos de atendentes nem resolvem a melhoria futura de identificação pública.

Os novos testes HTTP sem banco exercitam pipeline, políticas e antiforgery com principal de teste e store substituído; não validam emissão de sessões nem persistência. A suíte física final aprovou 40 casos, incluindo o cenário de atendimento com cookies reais e SQL Server descartável. O novo percurso real cobre atribuição/reatribuição por perfis de atendimento, prioridade e remoção por Agent, Open → InProgress → Resolved, rejeições e visibilidade do histórico. WaitingForCustomer, todos os cruzamentos de perfis/operações e conflito concorrente via HTTP real não foram percorridos nesse cenário; há evidências complementares nas outras camadas. [Resultados e limites](diario/01-atendimento.md#validação-física-final--05122026)

## Verificação HTTP

| Sessão | Listagem | Detalhe |
| --- | --- | --- |
| Anônima ou com cookie recusado | `401` | `401` |
| Autenticada sem perfil reconhecido | `403` | `403` |
| `Requester` | `200`, com itens e total próprios | `200` para chamado próprio, `404` para chamado de terceiro ou inexistente |
| `Agent`, `Admin` e as combinações aprovadas | `200`, com itens e total da fila | `200` para chamados da fila, atribuídos ou sem responsável |

Os testes usam o host real com cookies emitidos pelo Identity. As requisições anônimas ou sem perfil reconhecido são recusadas sem redirecionamento e sem consulta à tabela de chamados. Os dois cenários de `404` retornam o mesmo contrato ProblemDetails, com identificador de rastreamento próprio de cada requisição. Cabeçalhos, corpo e parâmetros de identidade fornecidos pelo cliente ficam fora da decisão de acesso. Uma sessão apenas com `Agent` recebe `403` na política `ManageRoles`.

Os testes verificam a lista de campos permitidos nos DTOs, o controle de cache e a resposta genérica `500` no ambiente `Production` em caso de exceção na consulta. A revisão usou como referência autenticação, sessão, autorização, CSRF, proteção de dados, logging e tratamento de erros do ASVS 5.0.0. [OWASP ASVS 5.0.0](https://github.com/OWASP/ASVS/tree/v5.0.0/5.0/en)

Os testes de abertura passaram com cookies reais do Identity e SQL Server descartável. Eles validaram `201` e `Location`, a matriz de perfis, os valores iniciais no banco, a visibilidade pela política de leitura e as respostas ProblemDetails para sessão ausente, perfil sem permissão, conteúdo inválido, campos manipulados e falhas de antiforgery. [Resultados da Tarefa 013](../PROGRESS.md#verificações-da-tarefa-013--30112026)
