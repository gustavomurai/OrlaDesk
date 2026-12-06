# Dia 1 — atendimento e histórico

**Data:** 05/12/2026, referência America/Sao_Paulo.<br>
**Repositório:** `C:\Users\gusta\Projetos\OrlaDesk`.<br>
**Branch:** `main`.<br>
**HEAD de referência:** `4a11e8f62bfff9c9da00284740ef182bf093be28` — `feat: add ticket comments`.<br>
**Situação final:** **FECHADO**, após aprovação da suíte física e conferência da limpeza pelos nomes exatos.<br>
**Progresso verificado:** **19/30 etapas (63,3%)**, com a etapa 19 concluída tecnicamente. Nenhuma outra etapa foi encerrada.

As seções da revisão inicial abaixo preservam os bloqueios e as evidências anteriores. A [validação física final](#validação-física-final--05122026) registra a liberação do ambiente, as correções de testes, os resultados e os limites da cobertura que fundamentam o fechamento.

## Escopo implementado no pacote

- Atribuição, reatribuição, remoção de responsável, alteração de prioridade e transições de estado pela API.
- Seleção paginada de responsáveis elegíveis, limitada a ID e rótulo pseudônimo, sem nome de conta ou e-mail.
- Consulta paginada do histórico no escopo de leitura do chamado pai, com sequência crescente, horário UTC e autoria da sessão para mudanças novas.
- Atualização do chamado e evento na mesma transação; controle por `RowVersion` e sequência única; respostas de conflito sem repetição automática.
- Uma migration incremental, preservando eventos antigos e autoria desconhecida.
- Correção do trait dos quatro testes físicos de comentários.

O pacote foi implementado na sessão anterior. Nesta revisão não houve alteração de código de produção, testes, migration ou snapshot: não foi encontrado defeito comprovado que justificasse uma correção estática. Isso não substitui a validação relacional pendente.

## Decisões e contratos revisados

`Agent` e `Admin`, inclusive combinados com `Requester`, executam o atendimento. A API aplica `TicketManage`; a Application exige contexto válido com `AllTickets` e usuário não vazio antes de chamar a persistência. `Requester` isolado não escreve nem acessa a seleção de responsáveis. O histórico aplica `TicketRead` e `VisibleTo`, com o mesmo `404` para chamado ausente ou fora do escopo.

O servidor determina autor e horário. Os corpos rejeitam campos desconhecidos. As escritas mantêm antiforgery; as respostas mantêm `no-store`, incluindo rejeições de antiforgery. O responsável precisa ter conta confirmada com `Agent` ou `Admin`. A elegibilidade é consultada no servidor dentro da transação.

Responsável e prioridade já vigentes retornam sucesso sem novo evento. A repetição de estado continua inválida. A matriz de transições e `Resolved` terminal foram preservados; correções de responsável/prioridade não reabrem chamados. Abertura e comentários mantêm seus contratos. Não se inventam eventos retroativos ou autoria de eventos antigos.

O evento de abertura continua representado pela autoria e data no próprio chamado. Rótulos pseudônimos de atendimento não implementam a melhoria futura de nomes públicos dos atendentes. Não foi identificada nova decisão de produto que bloqueie a revisão deste recorte; SLA, dashboard, frontend e design system ficam fora desta sessão.

## Arquivos relevantes e revisão do diff

O status e o diff contra HEAD foram consultados, incluindo leitura dos arquivos novos não rastreados. As mudanças locais foram preservadas, inclusive o acréscimo histórico em `PROGRESS.md`, `SITUACAO_ATUAL.md` e o `debug.log` ignorado da inspeção anterior. Não houve commit, push ou sincronização remota.

| Área | Arquivos relevantes |
| --- | --- |
| HTTP e políticas | `src/OrlaDesk.Api/Controllers/TicketOperationsController.cs`, `Security/OrlaDeskIdentityExtensions.cs`, `Program.cs` |
| Aplicação | `src/OrlaDesk.Application/Tickets/TicketOperations.cs` |
| Domínio | `src/OrlaDesk.Domain/Tickets/Ticket.cs`, `TicketHistoryEntry.cs`, `TicketHistoryKind.cs` |
| Persistência | `src/OrlaDesk.Infrastructure/Persistence/SqlServerTicketOperationsStore.cs`, `PersistenceServiceCollectionExtensions.cs`, `Configurations/TicketHistoryEntryConfiguration.cs` |
| Esquema | `Migrations/20261205041400_AddTicketOperationsHistory.cs`, seu Designer e `OrlaDeskDbContextModelSnapshot.cs`, na Infrastructure |
| Testes novos | `TicketOperationsTests.cs`, `TicketOperationsHttpTests.cs`, `AuthenticationHttpTests.TicketOperations.cs`, `TicketOperationsSqlServerTests.cs` |
| Testes ajustados | `TicketCommentSqlServerTests.cs`, `RelationalModelTests.cs`, `SqlServerPhysicalTests.cs`, `IdentitySqlServerTests.cs` |

A alteração `Logging:EventLog:LogLevel:Default = None` foi localizada somente em `TicketOperationsHttpTests.Host.ConfigureWebHost`, no projeto de testes. Não houve desativação do Event Log na aplicação de produção. O principal de teste e a substituição do store também estão restritos a esse host.

As quatro migrations/Designers anteriores (`InitialCreate` e `AddIdentity`) foram comparadas com HEAD e não possuem alterações. A migration incremental e seu Designer correspondem às novas propriedades, constraints e relacionamentos do snapshot inspecionado. A verificação executada na sessão anterior de modelo versus snapshot não apontou alterações pendentes.

## Trechos para revisão independente

### Migration: autoria antiga e tipo de evento

Recortes da adição em `20261205041400_AddTicketOperationsHistory.cs`:

```csharp
migrationBuilder.AddColumn<Guid>(
    name: "ActorId", schema: "dbo", table: "TicketHistoryEntries",
    type: "uniqueidentifier", nullable: true);
migrationBuilder.AddColumn<int>(
    name: "Kind", schema: "dbo", table: "TicketHistoryEntries",
    type: "int", nullable: false, defaultValue: 0);
```

O `Up` acrescenta seis colunas, índices, constraints e FKs opcionais sem cascata. Não remove/recria a tabela nem altera IDs, sequência, estados e horários antigos. O padrão zero representa `StatusChanged`; `ActorId` fica nulo em eventos anteriores. O SQL incremental está em `../../artifacts/day1-tests/AddTicketOperationsHistory.sql`. O teste `IncrementalMigrationPreservesLegacyHistoryAndContinuesMixedSequence` prepara o esquema `AddIdentity`, insere histórico fictício pelo esquema antigo e verifica ID, sequência e autor nulo após a atualização. **Esse teste ainda não foi executado.**

### Transação: chamado e evento

Recortes de `SqlServerTicketOperationsStore.UpdateAsync`, com a mutação de domínio entre o início e a gravação:

```csharp
await using var transaction = await database.Database.BeginTransactionAsync(
    IsolationLevel.RepeatableRead, cancellationToken);
// Carrega o chamado, valida elegibilidade e aplica a mudança pelo domínio.
await database.SaveChangesAsync(cancellationToken);
await transaction.CommitAsync(cancellationToken);
```

O domínio acrescenta o evento e incrementa a sequência na alteração efetiva. O mesmo contexto rastreia chamado e histórico. `await using` descarta a transação em saídas antecipadas e exceções. Concorrência otimista, colisão do índice de sequência e vítima de deadlock retornam conflito. Os testes preparados conferem o estado em contexto novo depois da falha; não há evidência física atual de rollback ou isolamento.

### Testes: classificação e estado persistido

Adição revisada em `TicketCommentSqlServerTests.cs`:

```diff
+[Trait("Category", "SqlServerPhysical")]
 [Collection(SqlServerPhysicalCollection.Name)]
```

Recorte de `TicketOperationsSqlServerTests.FailedCommitRollsBackTicketHistoryAndVersion`, ainda pendente de execução física:

```csharp
Assert.Equal(TicketPriority.Medium, stored.Priority);
Assert.Equal(At, stored.UpdatedAt);
Assert.Equal(original, check.Entry(stored).Property<byte[]>("RowVersion").CurrentValue);
Assert.Empty(await check.TicketHistoryEntries.ToListAsync());
```

## Comandos, evidências e resultados

### Execução anterior do pacote, conferida nesta revisão

| Verificação | Resultado | Evidência |
| --- | --- | --- |
| `dotnet build OrlaDesk.slnx --no-restore` | Sucesso; zero avisos e erros, conforme registro anterior | `PROGRESS.md`, seção Dia 1 da retomada |
| `dotnet test OrlaDesk.slnx --no-build --filter 'Category!=SqlServerPhysical'` | **160 aprovados**, zero falhas e ignorados: 80 unitários e 80 de integração sem banco | Os dois TRX finais abaixo, cujos contadores XML foram lidos nesta revisão |
| Descoberta com `--list-tests --filter 'Category=SqlServerPhysical'` | 40 casos descobertos; não equivale a execução | `../../artifacts/day1-tests/discovery-physical.txt` |
| Descoberta com `--list-tests --filter 'Category!=SqlServerPhysical'` | Quatro casos de comentários ausentes; categoria corrigida | `../../artifacts/day1-tests/discovery-without-sql.txt` |
| `dotnet ef migrations has-pending-model-changes --project src/OrlaDesk.Infrastructure --startup-project src/OrlaDesk.Api --no-build` | Sem alteração pendente, conforme execução anterior | `PROGRESS.md` |
| Script incremental de `AddIdentity` para `AddTicketOperationsHistory`, com `dotnet ef migrations script` | Gerado sem aplicação | `../../artifacts/day1-tests/AddTicketOperationsHistory.sql` |

TRX finais conferidos:

- `../../artifacts/day1-tests/verified-without-sql_net10.0_20261205012040.trx`: 80 executados/aprovados; zero falhas e não executados.
- `../../artifacts/day1-tests/verified-without-sql_net10.0_20261205012103.trx`: 80 executados/aprovados; zero falhas e não executados.

Os 11 casos HTTP novos dentro dessas 160 aprovações usaram pipeline, políticas e antiforgery reais, porém principal de teste e store substituído. Eles não comprovaram cookies de login reais ou persistência. A primeira execução anterior teve dez falhas de Event Log; a correção ficou no host de testes e a execução final passou. Não houve repetição da suíte nesta revisão, porque nenhum código foi alterado e a evidência sem banco já existe.

A regressão de **175 aprovações** pertence ao histórico anterior ao pacote e não foi reexecutada nesta sessão.

### Consultas executadas nesta revisão

- Leituras de AGENTS, PLAN, PROGRESS, SITUACAO_ATUAL e documentos de domínio, autorização e persistência; leitura dos Controllers, aplicação, stores, domínio, mapeamentos, migration, Designer, snapshot, fixture e testes afetados, incluindo arquivos novos.
- `git --no-optional-locks log -1 --format='%H %s'`, `status --short`, diffs com `--no-ext-diff --no-textconv`, `--stat` e buscas `rg`.
- `Get-Service -Name 'MSSQL$SQLEXPRESS'`: **Stopped**, inicialização **Manual**.
- Consulta somente da presença da variável exclusiva: **ausente**. Nenhuma credencial ou conexão da aplicação foi consultada ou reutilizada.
- `Start-Service -Name 'MSSQL$SQLEXPRESS'`: **bloqueado**, `ServiceCommandException`; o serviço permaneceu parado. Nenhuma configuração do serviço foi alterada.
- Leitura dos contadores XML dos dois TRX finais: 160 aprovações confirmadas como evidência anterior.
- Diff das migrations/Designers anteriores com `--exit-code`: **0**, sem alterações.
- `git --no-optional-locks diff --no-ext-diff --no-textconv --check`: sem erros na conferência final.

## SQL Server: bloqueio e condições para executar

O fixture exige configuração exclusiva `ORLADESK_SQLSERVER_TEST_CONNECTION`, separada de `ConnectionStrings__OrlaDesk`. A manutenção deve usar a instância local Express autorizada e `master`, com autenticação integrada e criptografia. Não se reutiliza a conexão da aplicação.

Foram revisadas as proteções: validação da máquina/instância/edição e `master` após abrir a manutenção; nomes `OrlaDesk_Test_<guid>` exclusivos e validados; conferência de ausência antes da criação; propriedade registrada por `service_broker_guid`; verificação de nome/propriedade antes da configuração e remoção; pooling desativado; coleção serializada; limpeza após falha quando a propriedade já foi comprovada; verificação de ausência após remoção. Sem propriedade confirmada, o fixture não remove o banco. Falhas abruptas ou de limpeza exigem conferência posterior pelos nomes exatos.

O host físico recebe a conexão do descartável e compara nome e configurações antes de gravar, desconsiderando apenas `Application Name`. Nesta revisão não foi possível confirmar a instância **efetiva**, a conexão de manutenção, o certificado ou as permissões SQL, porque o serviço está parado. A documentação e o fixture não substituem essa confirmação.

**Ação solicitada ao proprietário:** iniciar a instância em um PowerShell como administrador e avisar quando estiver ativa:

```powershell
Start-Service -Name 'MSSQL$SQLEXPRESS'
```

Não é necessário enviar senhas ou strings de conexão. Com o serviço ativo, a execução deverá configurar a manutenção exclusivamente no processo de teste, validar o destino real e o certificado sem expor valores sensíveis e só então criar descartáveis. Não se deve desligar a criptografia nem aplicar qualquer migration em `OrlaDesk_Dev`.

### Situação explícita dos testes físicos

**Zero testes físicos foram executados nesta revisão.** Os 40 casos descobertos permanecem pendentes, não são contabilizados como aprovados nem como ignorados por uma execução que não ocorreu.

Os quatro casos de comentários **não foram executados**:

- `CommentReadPaginatesTiesAndInsertionPreservesTheTicketAndHistory`.
- `CommittedResolutionWinsWhenItBlocksTheCommentRead`.
- `ConfirmedCommentPersistsWhileResolutionWaitsOnTheParentRead`.
- `FailedCommitRollsBackTheCommentAfterItsInsert`.

Os dois casos de concorrência de comentários preparados verificam os dois ordenamentos entre comentário e resolução. O caso de rollback verifica ausência do comentário e preservação do chamado/histórico após falha. Os três casos novos de operações verificam upgrade com histórico preexistente, elegibilidade/no-op e conflito por contexto desatualizado, além de rollback de chamado, histórico e versão. Esses mecanismos foram revisados estaticamente, sem confirmação por SQL nesta sessão.

O novo cenário HTTP físico `RealSessionsEnforceOperationsEligibilityHistoryAndResolvedCommentCompatibility` está preparado para login/cookies reais do Identity, antiforgery, perfis, seleção/atribuição, prioridade, remoção, transições, rejeição de comentário após resolução e visibilidade do histórico, com persistência real. Os cenários anteriores de autenticação, segurança, leitura, abertura e comentários também usam cookies e SQL reais. **Nenhum desses cenários físicos foi executado nesta revisão.**

**Bancos descartáveis criados nesta revisão: nenhum.** Não há nomes a inventariar nem limpeza a afirmar como validada. Nenhuma consulta ao catálogo foi realizada e nenhum banco foi criado, alterado ou removido. Depois da execução física, será necessário extrair os nomes exatos tentados/criados dos relatórios e confirmar no catálogo que nenhum permaneceu.

## Critério de fechamento registrado antes da execução física

O Dia 1 continua **aberto**. Para fechar a etapa 19, falta validar o ambiente, executar a suíte física completa com zero falhas/ignorados, comprovar upgrade com histórico fictício, concorrência/atomicidade e cookies/persistência reais e conferir a limpeza de todos os descartáveis pelos nomes exatos. Eventuais defeitos encontrados nessa execução deverão ser corrigidos e revalidados.

Esse era o bloqueio da revisão inicial, cuja base era **18/30 (60%)**. A validação abaixo permitiu encerrar apenas a etapa 19 e avançar para **19/30 (63,3%)**; não há evidência para outras etapas ou para a meta de 70%. Não foi iniciado trabalho do Dia 2.

## Validação física final — 05/12/2026

### Liberação e confirmação do ambiente

O proprietário iniciou `MSSQL$SQLEXPRESS`. `Get-Service` confirmou **Running**. A configuração exclusiva ainda estava ausente e foi preparada somente nos processos de teste, sem ler, reutilizar ou alterar a conexão da aplicação.

A sondagem inicial com criptografia e validação padrão de certificado falhou por cadeia de confiança local. O proprietário autorizou explicitamente `TrustServerCertificate=True` apenas para os processos locais desta validação, mantendo criptografia e autenticação integrada. Nenhum certificado ou configuração persistente foi alterado. As consultas SQL e testes precisaram de execução fora das restrições de acesso local do sandbox.

Antes de criar bancos, uma consulta somente leitura em `master` confirmou máquina local, instância `SQLEXPRESS`, edição Express (`EngineEdition=4`), banco efetivo `master`, sessão criptografada e permissões de criação de descartáveis e observação de bloqueios. A evidência `../../artifacts/day1-physical-validation/preflight.txt` contém `AUTHORIZED_LOCAL_EXPRESS_MASTER|TRUE|1|1`. A checagem efetiva da identidade é repetida pelo fixture ao abrir a manutenção.

Preparação por campos, sem imprimir a conexão completa e sem credenciais:

```powershell
$testConfig = [System.Data.SqlClient.SqlConnectionStringBuilder]::new()
$testConfig['Data Source'] = '.\SQLEXPRESS'
$testConfig['Initial Catalog'] = 'master'
$testConfig['Integrated Security'] = $true
$testConfig['Encrypt'] = $true
$testConfig['TrustServerCertificate'] = $true # Exceção local autorizada nesta validação.
$testConfig['Pooling'] = $false
$env:ORLADESK_SQLSERVER_TEST_CONNECTION = $testConfig.ConnectionString
```

As chaves de destino, catálogo, autenticação integrada e criptografia foram verificadas antes da execução corrigida. Não se deve imprimir a variável nem persistir esse valor no repositório. A variável `Logging__EventLog__LogLevel__Default=None` foi limitada aos processos de testes, evitando a restrição de acesso ao Event Log; não alterou o logging configurado da aplicação de produção. Os processos encerraram sem persistir essas variáveis.

O fixture permaneceu intacto: manutenção em master, nomes exclusivos, ausência antes da criação, propriedade por `service_broker_guid`, pooling desativado, coleção serializada e remoção protegida. Os testes HTTP receberam a conexão do descartável e conferiram sua equivalência antes das gravações. Nenhum teste ou comando teve `OrlaDesk_Dev` como alvo, e esse banco não foi consultado ou alterado.

### Falhas observadas e correções focadas

1. A primeira montagem por propriedades no PowerShell não reconheceu algumas chaves. O fixture rejeitou os 40 casos na validação da configuração, antes de criar bancos. A montagem foi corrigida para usar os nomes canônicos pelo indexador e ganhou conferência explícita dos campos. Não houve alteração do fixture para aceitar uma conexão inválida.
2. Com configuração válida, a suíte executou e aprovou 35 dos 40 casos. Três testes novos não forneciam `Email` e `NormalizedEmail`, obrigatórios no modelo existente. Foram corrigidos somente os dados fictícios de `TicketOperationsSqlServerTests`.
3. Dois cenários HTTP anteriores usavam `TimeProvider` de negócio fixo em novembro também para emitir cookies, enquanto a cache de sessões compara a expiração com o horário real. Na data atual os cookies eram rejeitados com `503`. O helper `ConfigureTicketClock` agora mantém o relógio de negócio determinístico e usa `TimeProvider.System` somente nas opções de cookie e validação do carimbo desses hosts. A produção e o teste específico de avanço do relógio de sessão não foram modificados.

Também foi reforçado o teste de upgrade para exigir explicitamente `Kind=StatusChanged`, valor numérico **0**, horário, estados anterior/novo e autor nulo no evento antigo. Isso verifica o mapeamento após a migration, além de preservar ID e sequência.

Arquivos de teste corrigidos nesta validação:

- `tests/OrlaDesk.IntegrationTests/Persistence/TicketOperationsSqlServerTests.cs`.
- `tests/OrlaDesk.IntegrationTests/Identity/AuthenticationHttpTests.TicketCreation.cs`.
- `tests/OrlaDesk.IntegrationTests/Identity/AuthenticationHttpTests.TicketComments.cs`.

Não houve alteração de código de produção, migration, Designer ou snapshot nesta execução.

### Comandos e resultados efetivamente executados

Sondagem SQL: `sqlcmd`, com autenticação integrada, banco `master`, criptografia, falha em erro e a exceção de certificado autorizada. A consulta verifica a identidade e as permissões sem acessar dados da aplicação. O comando completo de conexão não é reproduzido para evitar expor strings.

Após cada ajuste de teste, `dotnet build OrlaDesk.slnx --no-restore` passou. O último build terminou com **zero avisos e zero erros**. Não houve restore, instalação ou aplicação manual de migrations.

Filtro usado nas três tentativas, com configuração exclusiva no processo:

```powershell
dotnet test tests/OrlaDesk.IntegrationTests --no-build `
  --filter 'Category=SqlServerPhysical' `
  --logger 'trx;LogFileName=physical-corrected.trx' `
  --results-directory artifacts/day1-physical-validation
```

O nome do TRX variou por tentativa:

| TRX em `artifacts/day1-physical-validation/` | Aprovados | Falhos | Ignorados | Descartáveis criados |
| --- | ---: | ---: | ---: | ---: |
| `physical-first.trx` — configuração rejeitada pelo fixture | 0 | 40 | 0 | 0 |
| `physical-configured.trx` — dados/relógios de testes ainda incorretos | 35 | 5 | 0 | 40 |
| **`physical-corrected.trx` — execução final, saída 0** | **40** | **0** | **0** | **40** |

A captura inicial de stderr com `ErrorActionPreference=Stop` interrompeu o comando de acompanhamento, mas o runner concluiu e gravou `physical-configured.trx`, cujos contadores e outputs foram conferidos. Na execução final, stderr foi capturado sem interromper o runner, e seu código de saída foi registrado como zero. Os logs de console correspondentes estão no mesmo diretório.

Não se somam aprovações de retentativas. A evidência final do conjunto é **160 casos sem banco aprovados anteriormente + 40 físicos aprovados agora**, em execuções separadas, e não uma nova execução única de 200 casos. As correções atuais atingiram somente testes físicos, e todos foram reexecutados. A regressão histórica de 175 aprovações permanece um registro distinto.

### Quatro comentários: execução confirmada

Todos aparecem com `outcome=Passed` no TRX final, sem skip:

| Método | Resultado |
| --- | --- |
| `CommentReadPaginatesTiesAndInsertionPreservesTheTicketAndHistory` | Aprovado |
| `CommittedResolutionWinsWhenItBlocksTheCommentRead` | Aprovado |
| `ConfirmedCommentPersistsWhileResolutionWaitsOnTheParentRead` | Aprovado |
| `FailedCommitRollsBackTheCommentAfterItsInsert` | Aprovado |

Os dois ordenamentos concorrentes foram observados por sessões SQL e bloqueios reais: resolução confirmada primeiro impede o comentário; comentário confirmado primeiro persiste enquanto a resolução espera. Foram verificadas paginação/desempate e preservação de `UpdatedAt`, `RowVersion` e histórico na inclusão isolada, além do rollback do comentário após insert com falha de commit.

### Migration, atomicidade e concorrência de atendimento

`IncrementalMigrationPreservesLegacyHistoryAndContinuesMixedSequence` passou: criou descartável no esquema `AddIdentity`, inseriu um evento fictício pelo esquema anterior, aplicou a migration incremental e preservou ID, sequência, horário, estados e autoria nula. O evento antigo foi materializado e retornado como **Kind=0**. Atribuição e prioridade posteriores continuaram a sequência em 2 e 3, com autor conhecido. O teste de banco novo também aplicou todas as migrations e confirmou modelo/snapshot e ausência de migrations pendentes.

`EligibilityAndNoOpsDoNotLeaveHistoryAndStaleWritesRollBack` passou: responsável inelegível foi recusado, no-op não criou evento, a seleção retornou somente a conta elegível e uma gravação por contexto desatualizado recebeu conflito. Um contexto novo confirmou a prioridade vencedora, ausência da atribuição rejeitada e ausência de evento órfão.

`FailedCommitRollsBackTicketHistoryAndVersion` passou: uma falha injetada no commit preservou prioridade, `UpdatedAt` e `RowVersion`, sem histórico persistido. Os testes físicos anteriores de transições concorrentes, exclusão desatualizada e rollback também passaram na suíte completa.

### HTTP com cookies e persistência reais: cobertura e limites

O cenário `RealSessionsEnforceOperationsEligibilityHistoryAndResolvedCommentCompatibility` passou com host da API, cookies reais emitidos pelo Identity, antiforgery e SQL Server descartável:

| Operação/condição | Evidência HTTP real do novo cenário |
| --- | --- |
| Seleção e autoatribuição/reatribuição | Sucesso para Agent, Admin, Requester+Agent e Requester+Admin; Requester isolado recebe `403` |
| Responsável inelegível | Atribuição de conta somente Requester recebe `400` |
| Prioridade | Agent altera para Critical, com sucesso persistido no histórico |
| Remoção do responsável | Agent envia responsável nulo, com sucesso |
| Transição inválida | Open diretamente para Resolved recebe `409` |
| Transições válidas | Agent executa Open → InProgress → Resolved |
| Terminal e comentários | Reabertura e novo comentário após resolução recebem `409` |
| Histórico | Solicitante proprietário lê os oito eventos em sequência; solicitante de terceiro recebe `404` |

Na mesma suíte passaram os cenários HTTP existentes de cadastro/confirmação, login/logout/sessão, antiforgery, leitura, abertura e comentários com cookies e persistência reais. E-mail usa transporte falso e Data Protection efêmera; isso não valida SMTP real ou comportamento em navegador.

Limites explícitos: o novo cenário real não percorre WaitingForCustomer pela API, não executa prioridade/transições para cada combinação de perfis, nem injeta um conflito concorrente de gravação por HTTP. A matriz de estados e as combinações são verificadas nos testes de domínio/políticas/HTTP sem banco; conflitos e atomicidade são exercitados diretamente no SQL e o mapeamento HTTP de conflito é verificado com store substituído. Não se afirma que essas combinações tiveram percurso HTTP real. Essas lacunas de combinação não deixam sem evidência os critérios críticos do pacote, que são cobertos em conjunto nas camadas.

### Inventário e limpeza pelos nomes exatos

Os outputs dos três TRX foram processados por caso. A tentativa de configuração inválida não contém criação. As duas execuções reais registraram **80 nomes exclusivos**, cada um com criação e remoção confirmadas pelo fixture.

- Inventário completo, com nome exato, teste, resultado e execução: `../../artifacts/day1-physical-validation/disposable-databases.csv`.
- Casos e outcomes da suíte final: `../../artifacts/day1-physical-validation/physical-final-cases.csv`.
- Primeira conferência dos 40 nomes da execução com falhas: `catalog-configured.sql` e `catalog-configured.txt`, no mesmo diretório.
- Conferência final de todos os 80 nomes: `catalog-all.sql` e `catalog-all.txt`.

A consulta final foi executada somente em `master`, com `WHERE name IN (...)` contendo os 80 nomes extraídos e validados no formato exato do fixture. Retornou **`CONFIRMED_ABSENT_80_EXACT_NAMES`**, com código de saída **0**. Não houve exclusão por prefixo nem remoção manual de bancos. Nenhum dos nomes inventariados permaneceu no catálogo.

### Fechamento

**Dia 1 fechado e etapa 19 concluída tecnicamente.** O progresso passa de **18/30 (60%) para 19/30 (63,3%)**, restando **11/30 (36,7%)**. Não foram concluídas outras etapas e a meta acumulada de 70% não foi atingida. O código permanece sem commit ou publicação; o remoto não foi sincronizado.

O fechamento cobre o pacote de atendimento e sua validação, sem declarar concluídas as pendências gerais de identidade, SMTP real, navegador, implantação, SLA ou interface. O Dia 2 não foi iniciado. As mudanças locais e o histórico anterior foram preservados; `git diff --check` passou ao final.

## Publicação registrada na abertura do Dia 2

Em 05/12/2026, o proprietário informou a publicação deste pacote em `main`, commit `7d3744dcb43138f1d147f13e6751f252d09915a0` — `feat: complete ticket operations and history`. O hash foi confirmado como HEAD local. O registro anterior de ausência de commit/publicação descreve o momento do fechamento técnico; esta nota registra o marco posterior. Não houve consulta ou sincronização remota pelo agente no Dia 2.
