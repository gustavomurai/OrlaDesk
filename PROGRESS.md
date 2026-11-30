# Progresso do OrlaDesk

## Encerramento do Dia 1 — 27/11/2026

- A Tarefa 001 estabeleceu a base documental e foi revisada e aprovada pelo ChatGPT. O primeiro commit, `e4e67e0`, foi confirmado localmente em `main` e na referência local `origin/main`. O desenvolvedor confirmou o push para `origin/main` e a visibilidade privada do repositório remoto.
- A árvore de trabalho estava limpa antes da Tarefa 002. A tarefa consolidou as diretrizes de produto e qualidade e o planejamento técnico. Ainda não há código de aplicação, funcionalidades implementadas ou testes do projeto.
- Última franquia observada pelo desenvolvedor: 99% no limite de 5 horas e 100% no limite semanal.

## Encerramento do Dia 2 — 28/11/2026

- A etapa 10, **Definições técnicas iniciais**, já estava concluída no início do dia. As etapas 11 e 12 da fundação .NET foram revisadas e aprovadas. O desenvolvedor confirmou a publicação do terceiro commit, `4be50bd`. Antes da Tarefa 004, a inspeção local confirmou esse commit em `main` e em `origin/main`, com árvore de trabalho limpa.
- A etapa 13, **Modelagem do domínio**, foi revisada e aprovada. O desenvolvedor confirmou a publicação do quarto commit, `1305bdc`. Antes da Tarefa 005, a inspeção local confirmou esse commit em `main` e em `origin/main`, com árvore de trabalho limpa.
- A etapa 14, **Entity Framework Core e SQL Server**, foi revisada e aprovada. O desenvolvedor confirmou a publicação do quinto commit, `70359d6`. Antes da Tarefa 006, a inspeção local confirmou o commit em `main` e em `origin/main`, com árvore de trabalho limpa.
- A etapa 15, **Migrations e banco inicial**, foi revisada, aprovada e publicada no commit `bffebe6`. A inspeção local antes da Tarefa 007 confirmou `main` e `origin/main` nesse commit e a árvore de trabalho limpa.
- A etapa 16, **Fundação de identidade e segurança**, foi revisada, aprovada e publicada no commit `74b127c`. A inspeção local antes da Tarefa 008 confirmou `main` e `origin/main` nesse commit e a árvore de trabalho limpa.
- A etapa 17, **Autenticação e sessão**, foi aprovada na revisão independente e oficialmente concluída com a publicação do commit `2f6c210` (`feat: implement secure authentication and session management`). O desenvolvedor confirmou o push ao GitHub. A inspeção local confirmou `main` e `origin/main` nesse commit, a árvore de trabalho limpa antes do encerramento documental e oito commits no histórico publicado.
- O progresso confirmado é de **17/50 (34%)** no roadmap geral e **17/30 (56,7%)** no OrlaDesk, incluindo a preparação inicial. A meta diária de **55%** no roadmap do OrlaDesk foi atingida. Os percentuais representam somente a contagem de etapas concluídas.
- O desenvolvimento segue dedicado ao OrlaDesk até sua conclusão integral, conforme os critérios de funcionalidade e qualidade registrados no plano. O início do CaisFlow depende dessa conclusão. [Plano do OrlaDesk](PLAN.md)
- O domínio de chamados reúne `Ticket`, `TicketComment` e `TicketHistoryEntry`, com testes unitários de comportamento. As regras e as decisões pendentes estão em [Domínio de chamados](docs/DOMAIN.md).

## Ambiente confirmado pelo desenvolvedor

- Windows x64 com PowerShell 5.1 e Git 2.52.0.
- .NET SDK 10.0.404, Node.js 22.22.2 e npm 11.3.0.
- VS Code 1.144.0 com C# Dev Kit instalado.
- SQL Server 2022 Express 16.0.1220.3 na instância `.\SQLEXPRESS`. A conexão com autenticação integrada do Windows foi testada com sucesso.
- Repositório vinculado ao GitHub pessoal, com acesso de leitura ao remoto validado anteriormente.
- Na última verificação do desenvolvedor, `OrlaDesk_Dev` estava operacional, com `AUTO_CLOSE` desativado e duas migrations aplicadas, `InitialCreate` e `AddIdentity`, sem migrations pendentes.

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

## Verificações da Tarefa 007

- A restauração e a compilação passaram nos seis projetos. A compilação teve zero avisos e zero erros. A auditoria direta e transitiva pelo NuGet.org não reportou vulnerabilidades.
- Foram aprovados **47 casos unitários, 36 de configuração e modelo e 12 físicos**, totalizando **95**, com zero falhas ou ignorados. Os testes cobriram políticas de senha, e-mail, bloqueio e perfis, configuração de cookies e antiforgery, integridade referencial e regressões de concorrência e rollback.
- `20261128230232_AddIdentity` foi aplicada em descartáveis novos e em banco com apenas `InitialCreate` e sem chamados. Em uma base com chamado legado, o upgrade abortou sem alterar o esquema ou o registro. O modelo coincide com o snapshot. Os arquivos de `InitialCreate` passaram na comparação com o commit aprovado.
- O fixture confirmou a remoção dos 12 descartáveis pelo nome e pela identidade do banco. Os testes mantiveram a conexão criptografada e usaram a exceção de certificado local autorizada para a sessão. Nessa execução, a migration foi aplicada somente aos descartáveis. O relatório está em `artifacts/stage16-tests/stage16.trx`. `git diff --check` passou.

## Encerramento técnico da etapa 16

- A revisão independente aprovou a etapa. O desenvolvedor confirmou manualmente que o certificado HTTPS do ASP.NET Core é válido e confiável e que `20261128230232_AddIdentity` foi aplicada em `OrlaDesk_Dev`.
- O desenvolvedor confirmou duas migrations aplicadas, nenhuma pendente, as onze tabelas esperadas, os perfis `Admin`, `Agent` e `Requester` registrados e zero usuários cadastrados. O banco estava `ONLINE` com `AUTO_CLOSE` desativado.
- Os 95 testes aprovados são da execução anterior. O encerramento se limita à documentação e às verificações Git.

## Verificações da Tarefa 008

- A restauração e o build passaram, com zero avisos e erros na compilação final. A auditoria direta e transitiva no NuGet.org não reportou vulnerabilidades. A única dependência adicionada é `Microsoft.AspNetCore.Mvc.Testing` 10.0.15, no projeto de testes.
- A execução completa aprovada somou **100 testes**. Foram 47 unitários, 36 de configuração e modelo e 17 físicos. Os cinco casos HTTP estão entre os físicos e passaram também na reexecução focada após alinhar os perfis da resposta de sessão ao principal que autoriza a requisição.
- A primeira execução teve dez falhas, causadas pela falta do registro do filtro antiforgery do MVC no host e pela contenção do SQL Server na criação paralela dos descartáveis. Após os ajustes, a suíte passou sem falhas ou ignorados.
- O catálogo confirmou a ausência dos 17 nomes exatos tentados na primeira execução. O fixture confirmou a remoção dos 17 descartáveis da execução aprovada e dos cinco da reexecução HTTP. Os relatórios estão em `artifacts/stage17-tests`. A conexão SQL manteve criptografia e usou a exceção de certificado local previamente autorizada.
- Os testes HTTP usaram Data Protection efêmera e um transporte falso de e-mail para confirmar contas com os tokens reais do Identity. O SQL Server foi real, com bancos descartáveis. Nenhuma execução teve `OrlaDesk_Dev` como alvo. As migrations existentes permaneceram intactas e `git diff --check` passou.

## Finalização da etapa 17

- O cadastro e a confirmação verificavam senhas de contas pendentes sem aplicar o bloqueio do Identity. Os dois fluxos agora compartilham o contador e respeitam o bloqueio. A confirmação valida o token antes de verificar a senha. Um lock por e-mail normalizado protege o cadastro concorrente e as atualizações do contador.
- A fila mantém respostas genéricas quando está cheia ou o transporte falha. Foram adicionadas até três tentativas de envio e o reenvio continua pelo cadastro com a senha original da conta pendente. A cache de sessões tem limites de quantidade e tamanho, preserva a expiração original e impede a recriação de tickets revogados por renovações concorrentes.
- A primeira execução desta revisão apontou duas falhas. A asserção de expiração foi ajustada à precisão em segundos do ticket. O outro caso não chegou à API porque a criação do descartável expirou. A consulta posterior pelos nomes exatos confirmou que nenhum dos 22 alvos dessa execução permaneceu.
- A compilação final registrou zero avisos e zero erros. A suíte completa aprovou **108 testes**, com zero falhas e zero ignorados. Foram 47 unitários, 39 de configuração e modelo e 22 físicos em SQL Server. Os 22 descartáveis da execução final foram removidos pelo fixture. Os relatórios estão em `artifacts/stage17-review-final`. O encerramento documental usa essas evidências da execução anterior.
- `git diff --check` passou. A validação física usou apenas descartáveis e a exceção de certificado SQL local previamente autorizada. As migrations existentes e o banco `OrlaDesk_Dev` foram preservados.

## Verificações da Tarefa 010 — 29/11/2026

- A API registra `TicketRead` e obtém o contexto de acesso da sessão autenticada conforme a matriz aprovada. A implementação aguarda revisão independente. [Autorização de leitura](docs/AUTHORIZATION.md)
- `dotnet build OrlaDesk.slnx --no-restore` compilou os seis projetos com zero avisos e zero erros. Foram aprovados 21 casos de contexto e política, 47 testes unitários e 39 verificações de integração sem banco físico, com zero falhas e zero ignorados nas três execuções. O VSTest informou o uso de um diretório temporário privado para artefatos.
- A inspeção de `SqlServerTestDatabase.cs` confirmou que o fixture usa nomes exclusivos `OrlaDesk_Test_<guid>` e verifica a propriedade antes da remoção. Os 22 casos físicos foram excluídos da execução para cumprir a restrição de criação e exclusão de bancos da tarefa. Os 108 testes registrados no encerramento da etapa 17 são evidência histórica daquela execução.
- A revisão do diff confirmou o uso exclusivo da identidade da requisição, o isolamento da Application em relação ao ASP.NET Core e a preservação de `ManageRoles`. `git diff --check` passou e `git status --short` mostrou somente arquivos da tarefa.

## Verificações da Tarefa 011 — 30/11/2026

- A revisão independente da Tarefa 010 foi confirmada pelo proprietário. Os endpoints `GET /api/tickets` e `GET /api/tickets/{id}` usam `TicketRead` e aplicam a visibilidade antes da projeção, da contagem e da paginação no SQL Server. A consulta individual retorna `404` para chamado inexistente ou fora do escopo. [Contratos e autorização](docs/AUTHORIZATION.md)
- `dotnet build OrlaDesk.slnx --no-restore` compilou os seis projetos com zero avisos e erros. Passaram **62 testes unitários, 60 verificações sem banco físico e 24 testes físicos**, com zero falhas e zero ignorados nas três execuções.
- O teste físico de consultas capturou o SQL executado e confirmou o filtro parametrizado por `RequesterId` na contagem, na página e no detalhe, além da ordenação por data e ID, de páginas sem repetição com dados estáveis e da projeção de colunas. O teste HTTP usou login e cookies reais do Identity e verificou a leitura por perfil e combinações, isolamento do solicitante, validação de entradas e campos retornados.
- A conexão de manutenção foi verificada em `.\SQLEXPRESS/master` com autenticação integrada e criptografia. A exceção de confiança do certificado foi limitada aos processos de teste e verificação. O fixture confirmou a remoção dos 24 descartáveis. `OrlaDesk_Dev` e os arquivos de migration foram preservados. O relatório local com o SQL capturado está em `artifacts/task011-tests/sqlserver.trx`.
- A revisão do diff conferiu as dependências entre camadas, a origem do contexto, o filtro SQL e a minimização dos dados de resposta. `git diff --check` passou.

## Verificações da Tarefa 012 — 30/11/2026

- Os commits `2f07958` e `0f4e1d8` estavam no histórico local. A matriz HTTP passou com cookies reais do Identity. Os testes confirmaram `401` sem sessão e `403` sem perfil reconhecido, ambos sem consulta à tabela de chamados. Confirmaram também `200` conforme o escopo, o mesmo contrato de `404` para chamados inexistentes e fora do escopo e a separação entre `TicketRead` e `ManageRoles`. [Matriz e privacidade](docs/AUTHORIZATION.md#verificação-http)
- Os testes focados identificaram duas lacunas de cache. Os eventos do cookie agora adicionam `no-store` às respostas `401` e `403`, e o filtro de cache de chamados roda antes da validação automática dos parâmetros que pode gerar `400`. A matriz passou após os ajustes.
- A suíte confirmou revogação após logout, isolamento entre sessões, recusa de cookies inválidos e adulterados, expiração e revalidação por mudança do carimbo de segurança com relógio de teste. As quatro operações de escrita de identidade exigiram token antiforgery válido e cookie associado. Em `Production`, exceções de consulta retornaram `500` genérico e os valores sensíveis fictícios exercitados ficaram ausentes dos logs capturados. [Identidade e sessão](docs/IDENTITY.md)
- `dotnet build OrlaDesk.slnx --no-restore` compilou os seis projetos com zero avisos e zero erros. A execução final aprovou **149 testes**, com 62 unitários, 60 de integração sem banco físico e 27 físicos, zero falhas e zero ignorados. O relatório final está em `artifacts/task012-tests/sqlserver-final.trx`.
- A execução física confirmou `.\SQLEXPRESS/master` antes de usar os bancos `OrlaDesk_Test_<guid>`. A exceção de confiança no certificado foi limitada ao processo. A regressão verificou `AUTO_CLOSE` desativado no descartável. Os relatórios registraram a remoção verificada de todos os bancos criados, incluindo os 27 da execução final. `OrlaDesk_Dev` ficou fora do teste e as migrations foram preservadas.
- `git diff --check` passou. A revisão do diff e de `git status --short` confirmou alterações limitadas ao cache das respostas, aos testes e à documentação, com as dependências e a matriz de permissões preservadas.

## Encerramento do Dia 3 e do Dia 3 Plus — 30/11/2026

- O desenvolvedor confirmou a aprovação independente da Tarefa 012 pelo ChatGPT. A etapa **18 — Autorização e permissões** foi concluída e publicada em `origin/main` no commit `8aa88b6dd2eaf058a020dd22806bc3ce5f32ef86`. A inspeção local confirmou `main` e `origin/main` nesse commit antes da atualização documental.
- O progresso confirmado é de **18/30 etapas (60%)** no OrlaDesk e **18/50 etapas (36%)** no roadmap geral. A última validação, registrada na Tarefa 012, aprovou **149 testes**.

## Verificações da Tarefa 013 — 30/11/2026

- A Tarefa 013, primeira tarefa da etapa 19, implementou a abertura de chamados com `TicketCreate`, antiforgery, validação pelo domínio, horário UTC por `TimeProvider` e persistência pelo EF Core. Os GETs usam `TicketRead` por operação. [Autorização de chamados](docs/AUTHORIZATION.md)
- `dotnet restore OrlaDesk.slnx` e `dotnet build OrlaDesk.slnx --no-restore` passaram. A compilação teve zero avisos e zero erros. A execução sem SQL Server aprovou **128 testes**, com 62 unitários, 66 de integração sem banco físico, zero falhas e 29 casos físicos ignorados. Relatórios em `artifacts/task013-tests/without-sql-final_*.trx`.
- A verificação HTTP local confirmou `401`, ProblemDetails e `Cache-Control: no-store` para GET e POST anônimos. O OpenAPI expôs `title` e `description` como campos obrigatórios, rejeição de propriedades extras e respostas `201`, `400`, `401` e `403`. Evidência em `artifacts/task013-tests/http-smoke.txt`.
- Na primeira tentativa, os dois casos HTTP focados falharam na conexão com `.\SQLEXPRESS/master` enquanto o serviço estava parado. Nenhum banco foi criado. Após a inicialização do serviço, ambos falharam em uma asserção que comparava as strings de conexão literalmente. O EF Core acrescentou `Application Name` à conexão do host. O teste passou a comparar as configurações ignorando só esse metadado e continuou exigindo o nome exato do descartável. O build após a correção passou com zero avisos e zero erros. Relatório da primeira execução com o serviço ativo em `artifacts/task013-tests/sqlserver-focused-resumed.trx`.
- A reexecução HTTP focada aprovou **2 testes**. A suíte física completa aprovou **29 testes**. A regressão completa aprovou **157 testes**, sendo 62 unitários e 95 de integração, incluindo os 29 físicos. As três execuções finais tiveram zero falhas e zero ignorados. Relatórios em `artifacts/task013-tests/sqlserver-focused-final.trx`, `artifacts/task013-tests/sqlserver-physical-final.trx` e `artifacts/task013-tests/regression-final_*.trx`.
- A conexão física usou `.\SQLEXPRESS/master`, autenticação integrada, criptografia e confiança no certificado local limitada aos processos de teste e verificação. O fixture registrou a criação e a remoção dos **62 bancos descartáveis** das execuções com o serviço ativo. A consulta ao catálogo pelos nomes exatos confirmou que nenhum permaneceu. Inventário e resultado em `artifacts/task013-tests/disposable-databases.csv` e `artifacts/task013-tests/disposable-catalog-check.txt`.
- Os testes gravaram apenas nos descartáveis. As consultas somente leitura de `OrlaDesk_Dev` registraram os mesmos metadados, as mesmas migrations aplicadas e as mesmas contagens das onze tabelas antes e depois. Evidências em `artifacts/task013-tests/dev-before.txt` e `artifacts/task013-tests/dev-after.txt`.
- `dotnet ef migrations has-pending-model-changes` confirmou que o modelo coincide com o snapshot. A comparação com `HEAD` confirmou que as migrations existentes foram preservadas. `git diff --check` passou e `git status --short` mostrou somente as alterações da Tarefa 013.
- O desenvolvedor confirmou que a revisão independente do ChatGPT aprovou tecnicamente a Tarefa 013, sem correções bloqueantes. A tarefa foi publicada em `origin/main` no commit `51a6fbf`. A inspeção inicial da Tarefa 014 confirmou esse commit em `HEAD` e na referência local `origin/main`.

## Verificações da Tarefa 014 — 30/11/2026

- Os endpoints de comentários aplicam o escopo do chamado pai, antiforgery no POST, ProblemDetails e `Cache-Control: no-store`. Os testes HTTP com cookies reais do Identity verificaram a matriz de perfis, o isolamento entre solicitantes, a manipulação de campos, o limite UTF-16, a leitura após resolução, o detalhe vinculado ao chamado e o contrato público da autoria. Em `Production`, a captura de logs nos caminhos exercitados de sucesso, validação e falha não registrou os textos nem as credenciais fictícias fornecidas aos testes. [Autorização de chamados](docs/AUTHORIZATION.md)
- Os testes em SQL Server observaram o bloqueio entre sessões nos dois ordenamentos de confirmação de comentário e resolução. Confirmaram também desempate por ID, rollback após o insert e preservação de `UpdatedAt`, `RowVersion` e histórico na inclusão isolada. [Persistência relacional](docs/PERSISTENCE.md)
- A restauração e o build passaram. O build final registrou zero avisos e zero erros. As execuções finais aprovaram **73 testes unitários**, **19 HTTP** e **36 físicos**. A reexecução completa aprovou **175 testes**, sendo 73 unitários e 102 de integração, incluindo os 36 físicos. Essas execuções finais tiveram zero falhas e zero ignorados. Os relatórios estão em `artifacts/task014-tests/unit-final.trx`, `artifacts/task014-tests/http-final.trx`, `artifacts/task014-tests/sqlserver-final.trx` e `artifacts/task014-tests/regression-retry_*.trx`.
- A primeira regressão completa teve uma falha por timeout do SQL Server durante a criação do descartável de um teste de login existente, antes de a requisição chegar à API. A consulta pelo nome exato não encontrou o banco. A suíte foi repetida sem alterações no código nem no fixture. O relatório dessa primeira execução está em `artifacts/task014-tests/regression-final_net10.0_20261130060821.trx`.
- O fixture usou `.\SQLEXPRESS/master` para manutenção, com autenticação integrada, criptografia e confiança no certificado local limitada aos processos de teste e verificação. Os relatórios registraram **133 descartáveis criados e removidos**. A consulta dos 134 nomes, incluindo a tentativa que expirou, retornou zero remanescentes. `OrlaDesk_Dev` ficou fora da execução e não foi consultado. O inventário e a conferência estão em `artifacts/task014-tests/disposable-databases.csv` e `artifacts/task014-tests/disposable-catalog-check.txt`.
- `dotnet ef migrations has-pending-model-changes` confirmou que o modelo coincide com o snapshot. O diff e o status do Git confirmaram o escopo da tarefa e a preservação das migrations existentes. `git diff --check` passou.
- O desenvolvedor confirmou a aprovação técnica da Tarefa 014 na revisão independente do ChatGPT, sem defeitos bloqueantes. A revisão registrou duas melhorias futuras, a identificação pública dos atendentes e a validação explícita dos estados que permitem novos comentários. [Melhorias posteriores](PLAN.md#melhorias-posteriores)

## Limitações e próximo passo

- A **Tarefa 014 — Comentários** aguarda commit e push. A etapa 19 segue em andamento até a conclusão das demais tarefas e a revisão final.
- A paginação de comentários usa offset. Inserções concorrentes podem deslocar resultados entre páginas. O índice atual é suficiente para o escopo inicial. A avaliação de índice composto depende de medições com volume representativo.
- O serviço do SQL Server tem inicialização manual. Docker e WSL ainda não estão configurados.
- As sessões ficam em memória por instância e são encerradas quando o processo reinicia. Os fluxos HTTP foram validados no host de testes e a validação em navegador real permanece pendente. A implantação com múltiplas instâncias requer armazenamento compartilhado de sessões e persistência protegida das chaves de Data Protection.
- Permanecem pendentes a validação com um relay SMTP real, a recuperação de senha, a gestão administrativa de perfis e a autorização das demais operações de escrita de chamados. Antes da implantação, avaliar limites globais de requisições e proteção contra saturação de recursos. O upgrade de bancos com chamados legados requer mapeamento de usuários.
