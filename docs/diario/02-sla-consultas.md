# Dia 2 — SLA, pesquisa, filtros e indicadores

**Data:** 05/12/2026, America/Sao_Paulo.<br>
**Raiz:** `C:\Users\gusta\Projetos\OrlaDesk`.<br>
**Branch e HEAD de referência:** `main`, `7d3744dcb43138f1d147f13e6751f252d09915a0` — `feat: complete ticket operations and history`.<br>
**Estado:** pacote do Dia 2 **fechado tecnicamente**, com implementação e validação do backend.<br>
**Contagem vigente após aprovação da revisão:** **22/30 (73,3%)**, com **8/30 (26,7%) restantes**. A base anterior era 19/30 (63,3%); os registros da execução abaixo preservam esse contexto histórico.

## Contexto preservado e publicação do Dia 1

O proprietário informou que publicou o Dia 1 em `main` no commit `7d3744d`. Esse hash completo foi confirmado no HEAD local. Não houve fetch, pull ou outra sincronização/consulta ao servidor remoto nesta entrega. As evidências de 160 aprovações sem banco e 40 físicas do Dia 1 são históricas, distintas dos resultados executados agora.

Foram consultados AGENTS, PLAN, PROGRESS, SITUACAO_ATUAL, README, o diário do Dia 1 e os documentos de domínio, autorização e persistência. Antes das mudanças havia uma seção histórica local em `PROGRESS.md` e um arquivo não rastreado de nome incomum; ambos foram preservados. Não houve staging, commit ou push, e nenhuma alteração do CaisFlow ou de frontend/design system.

## Propósito de cada parte

- **Domínio:** `BusinessCalendar` conhece o expediente e o fuso; `ResolutionSla` soma os intervalos úteis e reconstrói o resultado a partir do histórico. Assim a regra não depende de HTTP ou EF Core.
- **Application:** recebe o contexto autenticado, valida filtros e fornece uma única referência de `TimeProvider` por consulta. Define os contratos públicos de SLA e indicadores.
- **Infrastructure:** aplica o escopo e os filtros no SQL, projeta somente os campos necessários e percorre eventos em fluxo. A mesma implementação de SLA atende fila, detalhe e indicadores.
- **API:** recebe parâmetros, aplica `TicketRead`, retorna os contratos e converte excesso de carga em `503` com ProblemDetails e `no-store`. Abertura e demais operações continuam usando Identity e antiforgery.

Nenhuma biblioteca, pacote ou ferramenta foi instalada. Foram usados recursos existentes de .NET 10, EF Core/LINQ, xUnit e SQL Server. A documentação oficial confirmou o suporte de IANA no .NET moderno e a distinção entre buffering e streaming: [TimeZoneInfo](https://learn.microsoft.com/en-us/dotnet/api/system.timezoneinfo.findsystemtimezonebyid), [consultas eficientes no EF Core](https://learn.microsoft.com/en-us/ef/core/performance/efficient-querying).

## Regras e decisões de SLA

Política autorizada: resolução em horas úteis, segunda a sexta, **09h–18h em America/Sao_Paulo**, sem descontar feriados neste recorte. Metas: **Critical 4h, High 8h, Medium 16h e Low 24h**.

A abertura inicia o SLA. `Open` e `InProgress` são estados ativos; `WaitingForCustomer` pausa; `InProgress` retoma e `Resolved` encerra. Resolver exatamente no limite cumpre a meta. Pausas não apagam consumo nem atraso já acumulado.

| Valor | Fórmula ou regra |
| --- | --- |
| Consumo | Soma das interseções dos intervalos ativos com o expediente |
| Restante | `max(meta - consumo, 0)` |
| Atraso | `max(consumo - meta, 0)` |
| Descumprimento | `consumo > meta`, com comparação por ticks, não arredondamento de minutos |
| Em risco | Aberto, ativo, conhecido, não vencido e restante ≤ 60 minutos úteis, incluindo zero |
| Prazo ativo futuro | Referência + restante, pulando períodos fora do expediente |
| Prazo já alcançado | Instante de alcance da meta no histórico de intervalos, mesmo se pausou depois |
| Prazo em pausa antes do limite | Nulo: retomada desconhecida |
| Prazo de resolvido antes do limite | Nulo: não se projeta atendimento futuro; consumo, saldo e resultado ficam disponíveis |

Uma mudança de prioridade antes de resolver troca a meta e preserva o consumo; isso pode alterar a classificação em relação à nova meta. Depois de resolver, a meta usada no resultado é a prioridade vigente na resolução. Correções posteriores continuam aparecendo na prioridade atual e no histórico, sem reescrever o resultado do SLA.

Exemplo validado: Critical aberto **sexta, 04/12/2026, às 17h** chega ao limite **segunda, 07/12, às 12h**, se ficar ativo. Ao pausar sexta às 18h e retomar segunda às 10h, chega ao limite segunda às 13h. O teste HTTP resolve nesse instante, confirma cumprimento e corrige a prioridade para Low depois, preservando a meta histórica de 240 minutos. Horários dos exemplos são locais; instantes na API são UTC.

Eventos no mesmo instante são aplicados por `Sequence`. O calculador retém somente estado, prioridade, consumo e quatro instantes de alcance, sem reter os eventos. A matriz de estados é compartilhada com `Ticket.CanTransition`, evitando uma regra paralela de transição.

### Fuso e dados antigos

O Windows PowerShell 5.1 não resolveu o ID IANA pela API antiga do .NET Framework. Isso não foi tratado como resultado do runtime da aplicação. O teste executado no .NET 10 registrou no TRX: **`Resolved time zone: America/Sao_Paulo; December 2026 offset: -03:00:00`**. O código tenta o ID IANA e, se ele não existir na plataforma, o equivalente explícito Windows `E. South America Standard Time`; não usa offset fixo como substituto do fuso.

Eventos antigos com autor nulo são aceitos. Histórico incompleto/inconsistente, contador divergente, sequência interrompida, cronologia inválida, estados/alterações de prioridade incompatíveis ou dados futuros em relação à referência produzem `state=unknown`, motivo explícito e tempos nulos. O teste físico simula histórico fictício incompleto no descartável e confirma `unknownSla`, em vez de inventar eventos ou presumir cumprimento. O algoritmo pressupõe que o histórico e contador são as evidências das alterações: adulteração simultânea de todos os vestígios de uma mudança não é inferível.

Não há migration ou backfill de SLA. A reconstrução usa as três migrations existentes e preserva seus arquivos e snapshot.

## Consultas, privacidade e indicadores

Fila e indicadores aceitam `search` literal no título, até 150 unidades UTF-16 após trim; `status`, `priority` e `assignment=Any|Unassigned|Assigned|Mine` (também valores 0–3). Filtros são combinados por AND. `%` é literal; caixa e acentuação seguem a collation existente. `Mine` usa o ID da sessão. A fila preserva paginação 1/20, máximo 100 e ordenação por criação decrescente com desempate pelo ID no SQL.

O escopo precede contagem, paginação e agregação. Requester lê apenas seus chamados; Agent/Admin e combinações reconhecidas leem a fila autorizada existente. Não há consulta a outra organização. Responsável atual aparece como `{label,isCurrentUser}`, sem ID interno, e-mail ou nome de conta, tanto na fila quanto no detalhe. O POST de abertura também retorna os novos campos do detalhe.

`sla` expõe consumo, restante, meta e atraso em minutos úteis, situação, pausa, descumprimento, risco, prazo quando calculável, referência UTC `asOf`, `timeZone` e motivo de informação insuficiente. Fila, detalhe e indicadores usam o mesmo calculador.

`GET /api/tickets/indicators` retorna contagens da fila autorizada e filtrada, sem depender da página:

- `open`: ainda não resolvidos.
- `unassigned`: abertos sem responsável.
- `atRisk`: abertos com SLA ativo, conhecido, não vencido e até 60 minutos úteis restantes, inclusive limite exato.
- `overdue`: abertos com consumo acima da meta, inclusive se entraram em espera depois disso.
- `unknownSla`: abertos sem evidência suficiente para cálculo.

As contagens se sobrepõem; não devem ser somadas como parcelas de um total. Risco e atraso são mutuamente exclusivos. Um chamado pode ser aberto, sem responsável e vencido simultaneamente. SLA desconhecido não é contado como em risco ou vencido, e tem contagem própria para explicitar a lacuna. Filtrar por Resolved resulta em zero nos indicadores de abertos, embora a listagem filtrada possa conter resolvidos.

Cada requisição captura uma única referência por `TimeProvider`. Requisições distintas não têm snapshot global; contagem, página e eventos são leituras separadas. Inconsistências detectáveis durante uma leitura não são convertidas em SLA conhecido.

### Limites de carga verificados

Fila: uma consulta de contagem, uma de página e uma de eventos para todos os IDs da página. Detalhe: até duas. Indicadores: uma projeção com left join de eventos, consumida em fluxo, mantendo somente o calculador do chamado atual. Não há N+1, `Include` da coleção ou `ToList` de histórico. O teste que captura SQL foi atualizado para exigir a leitura única de histórico por página e continuar verificando parâmetros, escopo, ordenação e projeção.

O limite padrão é **50 mil linhas projetadas por reconstrução**, com `Take(limite+1)` no SQL. Nos indicadores, a projeção inclui uma linha para chamado sem evento; na página são contados os eventos projetados. Ultrapassar o limite interrompe a leitura e retorna `503`, ProblemDetails e `no-store`, sem indicadores parciais. O teste reduz esse limite para dois registros e confirma a falha controlada tanto diretamente no store quanto por HTTP com cookies reais em fila, detalhe e indicadores. O custo ainda cresce com os eventos até esse orçamento; desempenho com volume de produção não foi medido.

## Arquivos centrais para revisão

| Área | Arquivos |
| --- | --- |
| Calendário e SLA | `src/OrlaDesk.Domain/Tickets/BusinessCalendar.cs`, `ResolutionSla.cs`, `Ticket.cs` |
| Contratos e coordenação | `src/OrlaDesk.Application/Tickets/TicketSearch.cs`, `TicketReadModels.cs`, `ITicketReadStore.cs`, `TicketQueries.cs`, `TicketCreation.cs` |
| HTTP e persistência | `src/OrlaDesk.Api/Controllers/TicketsController.cs`, `src/OrlaDesk.Infrastructure/Persistence/SqlServerTicketReadStore.cs` |
| Testes novos | `tests/OrlaDesk.UnitTests/Tickets/ResolutionSlaTests.cs`, `tests/OrlaDesk.IntegrationTests/Identity/AuthenticationHttpTests.Sla.cs` |
| Regressões ajustadas | `AuthenticationHttpTests.Tickets.cs`, `AuthenticationHttpTests.TicketCreation.cs`, `Persistence/TicketReadSqlServerTests.cs` |
| Documentação | PLAN, PROGRESS, SITUACAO_ATUAL, README, DOMAIN, AUTHORIZATION, PERSISTENCE e este diário |

Recortes centrais:

```csharp
var breached = _consumed > goal;
var remaining = _consumed < goal ? goal - _consumed : TimeSpan.Zero;
// No replay de resolução, a prioridade fica congelada para o resultado histórico.
if (entry.NewStatus == TicketStatus.Resolved) _resolvedPriority = _priority;
```

```csharp
var tickets = database.Tickets.AsNoTracking().VisibleTo(access);
if (search.Search is { } text)
    tickets = tickets.Where(ticket => ticket.Title.Contains(text));
// Filtros precedem Count, Skip/Take e projeção; eventos são consumidos em fluxo.
```

```csharp
Assert.Equal("resolvedOnTime", corrected.GetProperty("state").GetString());
Assert.Equal(240, corrected.GetProperty("targetBusinessMinutes").GetDouble());
Assert.True(JsonElement.DeepEquals(item.GetProperty("sla"), detail.GetProperty("sla")));
```

## Ambiente físico e comandos

O serviço SQLEXPRESS estava ativo. A configuração exclusiva ainda estava ausente e foi construída por campos somente no processo, usando manutenção `master` e autenticação integrada, sem reutilizar a conexão da aplicação nem imprimir valores sensíveis. A sondagem padrão detectou cadeia de certificado não confiável. O proprietário autorizou novamente a exceção local `TrustServerCertificate=True`, somente nesta validação, mantendo criptografia. Não se reutilizou a autorização temporária do Dia 1.

Antes de criar bancos, `sqlcmd` confirmou máquina local, instância SQLEXPRESS, edição Express, banco efetivo master, criptografia e permissões necessárias. `artifacts/day2-tests/preflight.txt` contém a evidência sanitizada `AUTHORIZED_LOCAL_EXPRESS_MASTER|TRUE|1|1`. O fixture também repetiu a validação ao abrir manutenção e preservou nome exclusivo, ausência, propriedade, serialização e limpeza protegida. A configuração de Event Log foi limitada ao processo de testes; nenhuma configuração persistente mudou.

Comandos principais efetivamente executados:

```powershell
dotnet build OrlaDesk.slnx --no-restore
dotnet test tests/OrlaDesk.UnitTests --no-restore
dotnet test OrlaDesk.slnx --no-build --filter 'Category!=SqlServerPhysical'
dotnet test tests/OrlaDesk.IntegrationTests --no-build `
  --filter 'Category=SqlServerPhysical&(FullyQualifiedName~SlaJourney|FullyQualifiedName~SqlServerFiltersBeforeCounting)'
dotnet test OrlaDesk.slnx --no-build --logger 'trx;LogFilePrefix=regression-final' `
  --results-directory artifacts/day2-tests
dotnet ef migrations has-pending-model-changes --project src/OrlaDesk.Infrastructure `
  --startup-project src/OrlaDesk.Api --no-build
dotnet ef migrations script 0 --project src/OrlaDesk.Infrastructure `
  --startup-project src/OrlaDesk.Api --no-build --output artifacts/day2-tests/InstallCurrentSchema.sql
git diff --check
```

Os testes físicos usaram somente `ORLADESK_SQLSERVER_TEST_CONNECTION` de manutenção no processo. A geração de script e conferência de modelo usaram configuração fictícia de contexto apenas para construir o modelo, sem abrir conexão. Não houve restore de dependências, instalação ou aplicação manual de migrations.

## Resultados e evidências

| Verificação | Resultado |
| --- | --- |
| Build final | Sucesso, zero avisos e erros |
| Unidade inicial | 93 aprovados, zero falhas/ignorados |
| Execução sem SQL | 93 unitários + 80 integração sem banco aprovados |
| Foco físico inicial | 2 aprovados: jornada e captura SQL |
| Regressão final completa | **214 aprovados: 93 unitários e 121 integração, incluindo 41 físicos; zero falhas/ignorados; saída 0** |
| Modelo versus snapshot | Nenhuma alteração pendente |
| Script até esquema atual | Gerado para revisão, sem aplicação em desenvolvimento |
| Limpeza | Ausência dos 43 nomes exatos confirmada no catálogo |

TRX e artefatos em `../../artifacts/day2-tests/`:

- `unit-first.trx`.
- `without-sql-first_net10.0_20261205221956.trx` e `without-sql-first_net10.0_20261205222021.trx`.
- `physical-focused-first.trx`.
- **`regression-final_net10.0_20261205222254.trx`**: 93 unitários.
- **`regression-final_net10.0_20261205222321.trx`**: 121 integração, incluindo os 41 físicos.
- `regression-final.console.log`, `preflight.txt`, `InstallCurrentSchema.sql`.
- `disposable-databases.csv`, `catalog-all.sql` e `catalog-all.txt`.

Não houve caso reprovado nas execuções desta entrega. O VSTest emitiu aviso de fallback para diretório temporário privado, sem falha. As aprovações de execuções intermediárias não são somadas às da regressão final.

### Jornada HTTP e valores conhecidos

`SlaJourneySearchAndIndicatorsAgreeWithRealCookiesAndSqlAcrossScopes` passou com cookies emitidos pelo Identity, antiforgery, SQL Server real e relógio de negócio controlado. A jornada abriu um chamado, mudou prioridade e responsável, passou por `WaitingForCustomer`, retomou, resolveu no limite e corrigiu prioridade após resolver. Fila e detalhe retornaram SLAs e responsáveis iguais na mesma referência.

No conjunto fictício final, o solicitante proprietário viu 5 chamados no total, dos quais **4 abertos, 3 sem responsável, 1 em risco no limite exato, 1 vencido pausado e 1 com SLA desconhecido**. O chamado resolvido não entrou nos indicadores de abertos. Agent, Admin e Requester+Agent viram **5 abertos, 4 sem responsável, 1 em risco, 2 vencidos e 1 desconhecido**, incluindo um chamado de terceiro. Outro Requester viu apenas seu chamado vencido. Pesquisa por título de terceiro não vazou contagem para o proprietário.

Filtros combinados por espera/Critical/sem responsável retornaram o mesmo único vencido pausado na fila e nos indicadores. `Mine`, pesquisa literal por `%`, filtros inválidos e acesso anônimo aos indicadores também foram verificados. O mecanismo de autorização e os testes anteriores foram preservados. Não se afirma cobertura de todos os cruzamentos possíveis de filtros/perfis; a jornada verifica os perfis e os dados citados, com complemento dos testes existentes de autorização. Não houve navegador real ou SMTP real.

### Limpeza dos descartáveis

O foco físico criou/removeu 2 bancos e a regressão criou/removeu 41: **43 nomes exclusivos** no inventário por teste/execução `disposable-databases.csv`. A consulta somente leitura em master usou os 43 nomes exatos extraídos dos outputs e validados como `OrlaDesk_Test_<guid N>`. Retornou **`CONFIRMED_ABSENT_43_EXACT_NAMES`**, saída **0**, em `catalog-all.txt`. Nenhum permaneceu; não houve exclusão manual ou por prefixo.

`OrlaDesk_Dev` não foi consultado, alterado ou usado pelos testes. Migrations foram aplicadas somente pelo fixture nos descartáveis. Os arquivos de migration e snapshot existentes não foram modificados.

## Instalação, pendências e fechamento — registro anterior ao aceite do mapa

O roteiro de instalação em PERSISTENCE foi corrigido: `InitialCreate` não é o destino final. Depois de conferir/autorizar o destino e revisar o script, `dotnet ef database update @efProjects` sem nome de migration avança até o esquema atual. O usuário pode executar a CLI em **PowerShell normal** se tiver as permissões SQL necessárias; iniciar um serviço parado pode exigir PowerShell administrador. Não há ação local pendente nesta validação e não se orienta aplicar migrations em `OrlaDesk_Dev` como parte desta entrega.

**Dia 2 fechado tecnicamente:** backend de SLA, pesquisa, filtros e indicadores implementado e validado. A numeração nominal das etapas 20–30 não está disponível nos documentos do projeto. Assim, a base formal permanece **19/30 (63,3%)**; o fechamento do pacote não credita números arbitrários nem transforma a meta de 80% em resultado. O vínculo dessas entregas às etapas restantes foi registrado como decisão de planejamento pendente em PLAN.

Permanecem para os pacotes apropriados frontend, design system, jornadas em navegador, dashboard visual, acessibilidade, CI e demonstração, além das pendências já registradas de identidade/implantação. O cálculo exclui feriados por política autorizada. A carga de produção e o orçamento de leitura exigirão medição conforme o volume real. Não houve staging, commit, push, sincronização ou trabalho no CaisFlow.

## Revisão independente e aceite do planejamento — 05/12/2026

O proprietário informou que a revisão independente do pacote não identificou defeito bloqueante e aprovou a proposta 20–30 do material local `artifacts/day2-review/revisao-dia2.md`. O detalhamento foi **reconstruído nesta retomada**, sem representar lista original recuperada. Os nomes, critérios e dependências aprovados estão integralmente em [PLAN.md](../../PLAN.md#planejamento-aprovado-das-etapas-2030--05122026). Mantêm-se as 19 etapas anteriores e o total de 30.

| Etapa | Entrega | Situação e base do aceite |
| ---: | --- | --- |
| 20 | SLA de resolução em horas úteis | Concluída tecnicamente: calendário/fuso, limites, pausa/retomada, resolução, prioridades e histórico insuficiente; código revisado e testes já executados acima. |
| 21 | Pesquisa, filtros e consultas | Concluída tecnicamente: busca/filtros, escopo antes de contagem/paginação, ordem estável, responsável mínimo e SLA consistente; evidências de consultas e HTTP real acima. |
| 22 | Indicadores autorizados do painel | Concluída tecnicamente: contagens com dados conhecidos, asOf/sobreposição e limites sem totais parciais; evidências SQL/HTTP acima. A interface do painel continua pendente. |

A regressão de 214 casos (93 unitários e 121 de integração, incluindo 41 físicos), os dois TRX finais e o inventário/conferência dos 43 descartáveis continuam sendo as evidências da execução do Dia 2, sem somar retentativas. Nenhum build, teste ou conexão SQL foi executado nesta atualização documental. A implementação foi preservada.

**Dia 2 fechado tecnicamente e planejamento aprovado: 22/30 (73,3%), com 8/30 (26,7%) restantes.** Etapas 23–30 pendentes; a meta de 80% não foi atingida. Percentuais indicam contagem de etapas, não esforço, prazo ou maturidade de produção. Permanecem os limites de cobertura já descritos, navegador/SMTP real, recuperação de senha, gestão de perfis e necessidades de implantação, além das entregas visuais e de qualidade do plano. A preparação do commit inclui somente o pacote do Dia 2 e seu fechamento documental; relatos históricos e mudanças locais preexistentes foram preservados. Sem commit, push ou sincronização. **Dia 3 e CaisFlow não iniciados**; CaisFlow aguarda conclusão integral do OrlaDesk e autorização explícita.
