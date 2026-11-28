# Progresso do OrlaDesk

## Encerramento do Dia 1 — 27/11/2026

- A Tarefa 001 estabeleceu a base documental e foi revisada e aprovada pelo ChatGPT. O primeiro commit, `e4e67e0`, foi confirmado localmente em `main` e na referência local `origin/main`. O desenvolvedor confirmou o push para `origin/main` e a visibilidade privada do repositório remoto.
- A árvore de trabalho estava limpa antes da Tarefa 002. A tarefa consolidou as diretrizes de produto e qualidade e o planejamento técnico. Ainda não há código de aplicação, funcionalidades implementadas ou testes do projeto.
- Última franquia observada pelo desenvolvedor: 99% no limite de 5 horas e 100% no limite semanal.

## Dia 2 — 28/11/2026

- A etapa 10, **Definições técnicas iniciais**, já estava concluída no início do dia. As etapas 11 e 12 da fundação .NET foram revisadas e aprovadas. O desenvolvedor confirmou a publicação do terceiro commit, `4be50bd`. Antes da Tarefa 004, a inspeção local confirmou esse commit em `main` e em `origin/main`, com árvore de trabalho limpa.
- A etapa 13, **Modelagem do domínio**, foi revisada e aprovada. O desenvolvedor confirmou a publicação do quarto commit, `1305bdc`. Antes da Tarefa 005, a inspeção local confirmou esse commit em `main` e em `origin/main`, com árvore de trabalho limpa.
- A etapa 14, **Entity Framework Core e SQL Server**, foi revisada e aprovada. O desenvolvedor confirmou a publicação do quinto commit, `70359d6`. Antes da Tarefa 006, a inspeção local confirmou o commit em `main` e em `origin/main`, com árvore de trabalho limpa.
- O roadmap geral tem **14 de 50 etapas concluídas (28%)**. A etapa 15, **Migrations e banco inicial**, passou pela revisão independente e aguarda aprovação final e commit.
- O domínio de chamados reúne `Ticket`, `TicketComment` e `TicketHistoryEntry`, com testes unitários de comportamento. As regras e as decisões pendentes estão em [Domínio de chamados](docs/DOMAIN.md).

## Ambiente confirmado pelo desenvolvedor

- Windows x64 com PowerShell 5.1 e Git 2.52.0.
- .NET SDK 10.0.404, Node.js 22.22.2 e npm 11.3.0.
- VS Code 1.144.0 com C# Dev Kit instalado.
- SQL Server 2022 Express 16.0.1220.3 na instância `.\SQLEXPRESS`. A conexão com autenticação integrada do Windows foi testada com sucesso.
- Repositório vinculado ao GitHub pessoal, com acesso de leitura ao remoto validado anteriormente.

## Verificações da Tarefa 001

- A raiz continha somente o diretório `.git` antes das alterações. A inspeção local confirmou a branch `main`, zero commits e o remoto `origin` cadastrado.
- A revisão final conferiu o conteúdo dos cinco arquivos, as regras do `.gitignore` e o estado do Git. As verificações do SQL Server e do remoto são registros do ambiente informado pelo desenvolvedor.

## Verificações da Tarefa 002

- A revisão do diff confirmou que as alterações se limitaram a `AGENTS.md`, `PLAN.md` e `PROGRESS.md` e preservaram a stack, a arquitetura e o escopo funcional do MVP.

## Verificações da Tarefa 003

- `dotnet --version` retornou `10.0.404`. `dotnet sln OrlaDesk.slnx list` listou os seis projetos. A inspeção das referências diretas confirmou a direção das dependências e a ausência de ciclos.
- `dotnet restore OrlaDesk.slnx` foi concluído usando o NuGet.org após a tentativa inicial falhar com `NU1301` por restrição de rede do ambiente.
- `dotnet build OrlaDesk.slnx --no-restore` compilou os seis projetos com zero avisos e zero erros.
- `dotnet test OrlaDesk.slnx --no-build` terminou com código zero e examinou os dois assemblies de teste. Foram executados **zero testes**, pois ainda não há casos de comportamento. O aviso sobre o diretório de artefatos do VSTest foi resolvido em uma segunda execução com um diretório temporário definido apenas para o processo.
- Em uma verificação HTTP local, `/openapi/v1.json` retornou 200 com OpenAPI 3.1.1 e zero operações em `Development` e 404 em `Production`. A sondagem usou HTTP e emitiu um aviso de porta HTTPS indefinida. O provedor de eventos do Windows foi desativado apenas para os processos da sondagem, pois o ambiente restringia o acesso ao log.
- `git diff --check` terminou sem problemas de espaços em branco e `git status --short` mostrou somente as alterações previstas da tarefa.

## Verificações da Tarefa 004

- `dotnet build OrlaDesk.slnx --no-restore` compilou os seis projetos com zero avisos e zero erros.
- `dotnet test OrlaDesk.slnx --no-build` executou **46 casos unitários, com 46 aprovados, 0 reprovados e 0 ignorados**. O projeto de integração ainda não contém casos de teste.
- A revisão conferiu os limites de texto, a matriz completa de estados, a imutabilidade das entradas de histórico, o acesso somente leitura à coleção e a preservação do chamado após falhas. O projeto de domínio continua usando apenas a biblioteca padrão do .NET.
- `git diff --check` passou e `git status --short` mostrou apenas as alterações da tarefa.

## Verificações da Tarefa 005

- `dotnet restore OrlaDesk.slnx` concluiu pelo NuGet.org após a liberação de rede para a restauração. A tentativa inicial retornou `NU1301` no ambiente restrito. Os pacotes EF Core resolvidos usam 10.0.15.
- `dotnet build OrlaDesk.slnx --no-restore` compilou os seis projetos com zero avisos e zero erros.
- `dotnet test OrlaDesk.slnx --no-build` aprovou **47 testes de domínio e 27 verificações de configuração relacional**, com zero reprovações e zero ignorados. O provedor SQL Server construiu o modelo, gerou SQL e DDL sem executá-los e materializou valores fictícios, preservando os IDs e a ordem do histórico. Nenhum teste físico foi executado.
- `dotnet list OrlaDesk.slnx package --vulnerable --include-transitive` concluiu sem vulnerabilidades reportadas nos seis projetos pelas fontes consultadas, incluindo o NuGet.org.
- `git diff --check` passou e `git status --short` mostrou apenas as alterações da tarefa.

## Verificações da Tarefa 006

- `dotnet tool restore` e `dotnet ef --version` confirmaram a ferramenta local em 10.0.15. `dotnet restore OrlaDesk.slnx` concluiu e a auditoria direta e transitiva não reportou vulnerabilidades nos seis projetos pelas fontes consultadas.
- A migration `20261128220427_InitialCreate`, seu Designer, snapshot e o script `artifacts/InitialCreate.sql` foram revisados. `dotnet ef migrations has-pending-model-changes` confirmou que o modelo coincide com o snapshot.
- `dotnet build OrlaDesk.slnx --no-restore` compilou os seis projetos com zero avisos e zero erros. `dotnet test OrlaDesk.slnx --no-build` aprovou **47 testes de domínio e 27 de modelo e configuração**, sem falhas. Os **8 testes físicos** foram ignorados nessa execução sem configuração explícita.
- A suíte física foi aprovada em duas execuções de **8 testes**, sem falhas ou ignorados, em SQL Server Express 16.0.1220.3. Confirmou a aplicação da migration em banco novo, zero migrations pendentes nos bancos testados, integridade, ordenação, continuidade da sequência, `rowversion` e rollback. O estado após cada falha foi verificado em um novo contexto.
- A transição concorrente gerou `DbUpdateException` por violação do índice único. Uma exclusão com token desatualizado gerou `DbUpdateConcurrencyException`. A colisão de sequência e uma falha injetada no commit comprovaram rollback da gravação do estado e do histórico.
- A conexão local usou criptografia com exceção de confiança do certificado aprovada para a sessão. O fixture criou e removeu 16 bancos descartáveis nas duas execuções. Uma consulta ao catálogo pelos 16 nomes exatos confirmou que nenhum permaneceu. O inventário está em `artifacts/task006-tests/bancos-de-teste.csv`.
- `OrlaDesk_Dev` foi criado após verificação de ausência e autorização explícita. A tentativa inicial de aplicar `InitialCreate` expirou com o banco em `RECOVERY_PENDING`. O diagnóstico registrou erro do Windows 32 ao abrir o arquivo de log.
- `git diff --check` passou e `git status --short` mostrou apenas as alterações da tarefa.

## Finalização da etapa 15

- A revisão independente aprovou a estrutura da migration inicial, os mapeamentos relacionais, as constraints, a concorrência otimista e os testes de atomicidade.
- O desenvolvedor recuperou manualmente `OrlaDesk_Dev` e confirmou o banco `ONLINE` com `AUTO_CLOSE` desativado. Antes da migration, executou `DBCC CHECKDB`, que retornou zero erros de alocação e consistência. Confirmou a aplicação de `20261128220427_InitialCreate` com EF Core 10.0.15, zero migrations pendentes e a presença de `Tickets`, `TicketComments`, `TicketHistoryEntries` e `__EFMigrationsHistory`. A causa original do bloqueio do LDF segue inconclusiva.
- Nesta finalização, a compilação passou com zero avisos e zero erros. Os **8 testes físicos** passaram com zero falhas e zero ignorados. O teste da migration confirmou `AUTO_CLOSE` desativado em `sys.databases`, e o fixture confirmou a remoção dos oito bancos descartáveis da execução. O relatório está em `artifacts/task006-tests/sqlserver-autoclose.trx`. A execução se limitou aos descartáveis e `git diff --check` passou.

## Limitações e próximo passo

- O serviço do SQL Server tem inicialização manual. Docker e WSL ainda não estão configurados.
- Aguardar a aprovação final da etapa 15 e registrar o commit. O tratamento de conflitos nos casos de uso e as FKs de identidade permanecem pendentes.
