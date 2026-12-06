# Persistência relacional do OrlaDesk

O `OrlaDeskDbContext` fica em `OrlaDesk.Infrastructure/Persistence`. Cada entidade tem uma configuração Fluent API própria. O provedor direto `Microsoft.EntityFrameworkCore.SqlServer` está fixado em **10.0.15**, patch estável compatível com `net10.0`. A restauração resolveu os pacotes EF Core transitivos na mesma versão e `Microsoft.Data.SqlClient` em 6.1.7. [Pacote oficial no NuGet](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.SqlServer/10.0.15)

## Modelo relacional

| Tabela em `dbo` | Mapeamento e integridade |
| --- | --- |
| `Tickets` | `Id` como chave primária. Título `nvarchar(150)`, descrição `nvarchar(4000)`, prioridade e estado `int`. Solicitante obrigatório, responsável anulável, datas de criação e atualização, contador `LastHistorySequence` e token `RowVersion`. |
| `TicketComments` | `Id` como chave primária, `TicketId` e `AuthorId` obrigatórios e indexados separadamente, corpo `nvarchar(2000)` e data de criação. |
| `TicketHistoryEntries` | `Id` como chave primária, `TicketId` obrigatório, estados anterior e novo em `int`, data da transição e `Sequence` em `bigint`. O índice único `(TicketId, Sequence)` atende à busca e à ordenação do histórico por chamado. |

As chaves `Guid` usam `uniqueidentifier` e mantêm os valores gerados pelo domínio. As datas usam `datetimeoffset(7)` para preservar o deslocamento zero gravado pelo domínio e a precisão de sete casas fracionárias. Os construtores privados de materialização e os setters privados permitem reidratar os dados existentes sem gerar novos identificadores ou eventos. O EF Core acessa a lista de histórico pelo campo privado `_history`.

Comentários e histórico se relacionam com chamados por FKs obrigatórias em `TicketId`, ambas configuradas com `NoAction`. Excluir um chamado com dependentes é bloqueado pela integridade referencial. A migration `AddIdentity` adiciona FKs `Guid` com `NoAction` para solicitante, responsável e autor. O responsável continua opcional. [Identidade e segurança](IDENTITY.md)

A migration usa dez constraints `CHECK` para os valores inteiros de estado e prioridade, sequência positiva, contador não negativo, data de atualização igual ou posterior à abertura e deslocamento UTC zero nas três tabelas. O domínio valida `Guid.Empty` e decide quais transições são admissíveis. As chaves primárias e estrangeiras existentes asseguram identidade e vínculo relacional.

## Ordem, concorrência e atomicidade

Cada transição aceita incrementa o contador do chamado e recebe a próxima sequência, a partir de 1. O contador persistido permite registrar a próxima transição mesmo com a coleção descarregada. A lista pública é uma cópia somente leitura ordenada por sequência. Consultas diretas ao histórico devem aplicar `OrderBy(entry => entry.Sequence)` após filtrar pelo chamado. Horários iguais preservam a ordem dada pela sequência.

`RowVersion` é uma propriedade sombreada, gerada pelo SQL Server e usada pelo EF Core como token de concorrência otimista. Uma transição incrementa o contador, de modo que o EF rastreie a alteração do chamado mesmo quando várias transições na mesma gravação terminam no estado e no horário originais. [Concorrência otimista no EF Core](https://learn.microsoft.com/pt-br/ef/core/saving/concurrency)

O fluxo de transição carrega o chamado com rastreamento, aplica a operação do domínio e chama `SaveChangesAsync` uma vez no mesmo contexto. A atualização e a inclusão do histórico participam da transação. O teste de duas transições concorrentes observou `DbUpdateException` por colisão no índice único. Na exclusão com token desatualizado, ocorreu `DbUpdateConcurrencyException`. Um novo contexto confirmou o estado persistido após cada falha. Uma falha injetada no momento do commit também comprovou o rollback de estado, contador, histórico e versão do chamado. O caso de uso da etapa 19 trata os conflitos conforme o store descrito abaixo. [Transações no EF Core](https://learn.microsoft.com/pt-br/ef/core/saving/transactions)

Na inclusão de comentário, uma transação curta `RepeatableRead` mantém o bloqueio de leitura do chamado autorizado até o commit. A Infrastructure consulta o chamado, aplica a regra de estado do domínio e grava o comentário no mesmo contexto e transação. Se a resolução confirmar primeiro, a inclusão recebe conflito. Se a inclusão confirmar primeiro, o comentário persiste e a resolução pode prosseguir. A inclusão grava apenas em `TicketComments` e preserva `Tickets.UpdatedAt`, `RowVersion` e `TicketHistoryEntries`. A transação não faz chamadas externas e o POST não é repetido automaticamente. [Isolamento de transações no SQL Server](https://learn.microsoft.com/pt-br/sql/t-sql/statements/set-transaction-isolation-level-transact-sql#repeatable-read)

A leitura faz a junção com o chamado visível e pagina por `CreatedAt ASC, Id ASC`. Contagem e página são leituras separadas, e inserções concorrentes podem deslocar páginas baseadas em offset. Os índices existentes atendem ao escopo inicial. A adoção de um índice composto depende de medição com volume representativo.

## Histórico incremental de atendimento

`20261205041400_AddTicketOperationsHistory` é a única migration incremental deste pacote. Acrescenta `Kind` com padrão zero (evento de estado), autor opcional, valores anterior/novo de responsável e prioridade, constraints e FKs opcionais com `NoAction`. Preserva IDs, sequência, horários e estados existentes; registros anteriores ficam com autor nulo. Os campos de estado continuam obrigatórios no armazenamento e são iguais nos eventos de metadados, sendo nulos no DTO desses eventos. As migrations anteriores permanecem intactas.

`SqlServerTicketOperationsStore` usa transação `RepeatableRead`, valida responsável confirmado com `Agent`/`Admin` e mantém os bloqueios de leitura até o commit. O chamado rastreado aplica o domínio e `SaveChangesAsync` grava atualização e evento juntos. `RowVersion` e o índice único por chamado/sequência detectam escritas concorrentes; concorrência otimista, colisão desse índice e vítima de deadlock retornam conflito, sem retry automático. O descarte da transação reverte falhas. A regra de comentários versus resolução e sua transação existente permanecem preservadas.

A migration foi gerada, revisada e aplicada somente nos descartáveis do fixture. A suíte física final aprovou 40 casos, incluindo banco novo, upgrade a partir de `AddIdentity` com histórico fictício preexistente materializado como `Kind=0` e autor nulo, atomicidade e concorrência. Os 80 descartáveis das duas execuções com criação foram removidos e sua ausência foi conferida no catálogo pelos nomes exatos. Nada foi aplicado em `OrlaDesk_Dev`, que não foi consultado ou alterado. [Resultados, correções e limites](diario/01-atendimento.md#validação-física-final--05122026)

## Conexão e injeção de dependência

### Consultas de SLA e indicadores

O Dia 2 não acrescenta migration: o SLA é uma projeção dos dados e do histórico existentes. O escopo `VisibleTo` é aplicado antes de pesquisa, filtros, contagem, paginação e indicadores. Fila faz uma contagem, uma projeção da página e uma única leitura ordenada dos eventos dos IDs dessa página, também restrita pelo escopo. Detalhe faz duas consultas no máximo; ausência ou falta de visibilidade não carrega eventos. Não há consulta de histórico por item nem `Include` da coleção.

Indicadores usam uma única projeção com left join do histórico, já filtrada para chamados autorizados e abertos. As linhas são consumidas com `AsAsyncEnumerable`, sem `ToList` de histórico. O domínio mantém estado constante por chamado; a fila retém no máximo os calculadores dos 100 itens da página e os indicadores somente um calculador por vez. A projeção transporta apenas os campos usados no cálculo. O limite padrão de 50 mil linhas por reconstrução, com `Take(limite+1)` no SQL, impede carga sem limite; excesso interrompe a leitura e recebe `503`, sem retornar agregações parciais. O custo cresce com os eventos efetivamente lidos até esse limite; não se afirma desempenho ilimitado ou previamente medido em produção.

Contagem, página e eventos são leituras separadas, sem garantia de snapshot global. Divergências detectáveis de sequência, contador ou cronologia produzem SLA desconhecido. Todos os cálculos usam a referência UTC fornecida pela Application. [Streaming no EF Core](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying)

A API registra o contexto com escopo de requisição. A configuração é lida de `ConnectionStrings:OrlaDesk` pelos mecanismos padrão do ASP.NET Core. Para uma execução local, configure `ConnectionStrings__OrlaDesk` no ambiente do processo quando precisar usar o banco. Mantenha valores de conexão fora dos arquivos versionados.

A API pode iniciar com a chave ausente. Ao resolver o contexto, um valor ausente ou em branco produz um erro que identifica a chave exigida. A resolução de um contexto configurado não abre conexão nem inicializa o banco.

## Ferramenta e migration inicial

O manifesto `.config/dotnet-tools.json` fixa a ferramenta local `dotnet-ef` em **10.0.15**. A API referencia `Microsoft.EntityFrameworkCore.Design` **10.0.15** com `PrivateAssets="all"` para servir de startup project da CLI. `InitialCreate`, seu Designer e o snapshot ficam em `src/OrlaDesk.Infrastructure/Persistence/Migrations`. O script de subida cria três tabelas de domínio, dois índices secundários e o registro de controle do EF. O `Down` remove as três tabelas de domínio na ordem das dependências. A API não aplica migrations durante o startup. [CLI do EF Core](https://learn.microsoft.com/pt-br/ef/core/cli/dotnet)

Na raiz do repositório, configure a conexão no processo e execute no PowerShell:

```powershell
dotnet tool restore
dotnet ef --version
$efProjects = @('--project', 'src/OrlaDesk.Infrastructure', '--startup-project', 'src/OrlaDesk.Api', '--context', 'OrlaDeskDbContext')
dotnet ef migrations script 0 @efProjects --output artifacts/InstallCurrentSchema.sql
dotnet ef migrations has-pending-model-changes @efProjects
dotnet ef migrations list @efProjects
```

### Instalação até o esquema atual

`InitialCreate` é apenas o primeiro marco e não prepara o esquema completo. O esquema atual inclui, nesta ordem, `20261128220427_InitialCreate`, `20261128230232_AddIdentity` e `20261205041400_AddTicketOperationsHistory`. O Dia 2 não adiciona outra migration.

Em um PowerShell normal, com a ferramenta local e a configuração do ambiente alvo já preparadas sem versionar valores sensíveis, confira o servidor e o banco efetivos, o certificado e o histórico atual. Para uma instalação nova, confirme a ausência do banco de destino; para atualização, revise o histórico e o procedimento de preservação dos dados. Gere e revise o script antes de aplicar:

```powershell
dotnet ef migrations script 0 @efProjects --output artifacts/InstallCurrentSchema.sql
dotnet ef migrations list @efProjects
# Somente depois de conferir e autorizar o destino:
dotnet ef database update @efProjects
```

Sem nome de migration no `database update`, o EF avança até o esquema mais recente, em vez de parar em `InitialCreate`. O script a partir de zero é para revisão de instalação nova; em banco existente, gere o script a partir da última migration realmente aplicada. Um banco anterior ao Identity com chamados legados requer o mapeamento de usuários descrito em [Identidade](IDENTITY.md); não contorne o bloqueio da migration. Permissões SQL são necessárias, mas PowerShell administrador não substitui essa conferência. Nenhum desses comandos de aplicação foi executado no banco de desenvolvimento nesta entrega. Na validação, somente o fixture aplicou migrations nos descartáveis. O script de instalação atual foi gerado para revisão em `artifacts/day2-tests/InstallCurrentSchema.sql`.

Na primeira tentativa da Tarefa 006, `OrlaDesk_Dev` entrou em `RECOVERY_PENDING` e o SQL Server registrou o erro 32 do Windows ao abrir o LDF. A causa original do bloqueio segue inconclusiva. Na recuperação manual, o desenvolvedor confirmou o banco `ONLINE` com `AUTO_CLOSE` desativado e executou `DBCC CHECKDB` antes da migration, com zero erros de alocação e consistência. Em seguida, confirmou a aplicação de `20261128220427_InitialCreate` com EF Core 10.0.15, zero migrations pendentes e a presença de `Tickets`, `TicketComments`, `TicketHistoryEntries` e `__EFMigrationsHistory`.

## Testes físicos e segurança local

Os testes físicos usam SQL Server 2022 Express local e a variável de processo `ORLADESK_SQLSERVER_TEST_CONNECTION`. O fixture exige `.\SQLEXPRESS`, `master`, autenticação integrada e criptografia. A conexão da aplicação usa `ConnectionStrings__OrlaDesk` e aponta para `OrlaDesk_Dev`. Os testes físicos aparecem como ignorados na execução sem configuração.

```powershell
$env:ConnectionStrings__OrlaDesk = 'Server=.\SQLEXPRESS;Database=OrlaDesk_Dev;Integrated Security=True;Encrypt=True;TrustServerCertificate=False'
$env:ORLADESK_SQLSERVER_TEST_CONNECTION = 'Server=.\SQLEXPRESS;Database=master;Integrated Security=True;Encrypt=True;TrustServerCertificate=False'
dotnet test tests/OrlaDesk.IntegrationTests --no-build --filter 'Category=SqlServerPhysical'
```

Use certificado confiável como configuração padrão. Nesta tarefa, a cadeia do certificado da instância local não era confiável. A execução manteve `Encrypt=True` e usou `TrustServerCertificate=True` apenas nos processos locais, após autorização explícita. Em produção, valide o certificado e a identidade do servidor.

Cada caso gera seu próprio nome no formato `OrlaDesk_Test_<guid>`. O fixture verifica a instância, confirma a ausência do nome e cria o banco. Só desativa `AUTO_CLOSE` depois de confirmar o nome exato e a identidade registrada pelo SQL Server na criação, antes de aplicar as migrations reais. O teste de migration consulta `sys.databases` para verificar a configuração. A limpeza repete a checagem de identidade e acontece ao encerrar o caso ou quando a inicialização falha após confirmação da propriedade. Cada sessão desativa o pooling, e o fixture registra criação e remoção sem recorrer a uma busca por prefixo. Os casos físicos rodam em uma coleção xUnit sequencial para evitar contenção no banco de sistema `model`. Os resultados locais estão em `PROGRESS.md`. A instância dedicada do CI ainda precisa ser configurada.
