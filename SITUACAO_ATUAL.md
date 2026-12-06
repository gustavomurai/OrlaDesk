# Situação atual do OrlaDesk

**Situação vigente em 05/12/2026: 22/30 etapas concluídas tecnicamente (73,3%), com 8/30 (26,7%) restantes.** Etapas 1–19 preservadas; 20–22 concluídas com base na revisão e nas evidências do Dia 2; 23–30 pendentes. Os percentuais medem contagem de etapas, não esforço, prazo ou maturidade de produção. Veja o [planejamento aprovado](PLAN.md#planejamento-aprovado-das-etapas-2030--05122026) e o fechamento abaixo. As seções anteriores preservam os retratos históricos.

Registro da retomada em **05/12/2026**, baseado na inspeção estática anterior e na consulta de [AGENTS.md](AGENTS.md), [PLAN.md](PLAN.md), [PROGRESS.md](PROGRESS.md) e [README.md](README.md). A auditoria não foi repetida para produzir este documento. Os estados abaixo distinguem código observado, validação histórica e trabalho pendente.

## Projeto e stack aprovada

O OrlaDesk é um produto demonstrativo profissional de atendimento e gestão de SLA para pequenas empresas. O projeto de portfólio deve demonstrar fluxos completos de atendimento e decisões de engenharia, com qualidade de UX/UI, segurança, confiabilidade, desempenho e acessibilidade. Demonstrações, testes e exemplos usam exclusivamente dados fictícios.

A arquitetura é um monólito em camadas: **Api**, **Application**, **Domain** e **Infrastructure**. O domínio permanece independente de HTTP, EF Core e ASP.NET Core Identity. A solução contém quatro projetos de produção e dois de testes, todos em `net10.0`.

| Área | Stack aprovada |
| --- | --- |
| Backend | C#/.NET 10 LTS, ASP.NET Core Web API com Controllers e ASP.NET Core Identity |
| Persistência | Entity Framework Core, LINQ e SQL Server 2022 Express |
| Frontend previsto | React, TypeScript, Vite e Tailwind CSS |
| Testes | xUnit e integração com banco relacional, incluindo SQL Server real |
| Contratos e entrega | OpenAPI/Swagger e GitHub Actions |
| Qualidade visual | Design system próprio e WCAG 2.2 AA como referência; conformidade depende de verificação |

O `global.json` declara SDK **10.0.404**, com `latestPatch`; os pacotes diretos de EF Core, Identity EF e OpenAPI e a ferramenta local `dotnet-ef` usam **10.0.15**. A inspeção confirmou SDK 10.0.404, dotnet-ef 10.0.15, Node.js 22.22.2 e npm 11.3.0 instalados. Isso não comprova uma compilação ou execução atual da aplicação.

## Situação atual do repositório — retrato histórico da inspeção inicial

| Item | Situação observada na inspeção |
| --- | --- |
| Pasta original | `C:\Users\gusta\Projetos\OrlaDesk` |
| Branch | `main` |
| HEAD local | `4a11e8f62bfff9c9da00284740ef182bf093be28` |
| Assunto de HEAD | `feat: add ticket comments` |
| Upstream e referência local | `origin/main`, apontando localmente para o mesmo commit de HEAD |
| Servidor remoto | Estado atual não confirmado: as tentativas de consulta de referências falharam por conexão de rede |
| Marco de produto | Etapa 19 em andamento, com abertura de chamados e comentários implementados |
| Alteração local preexistente | `PROGRESS.md`, não staged, com seis inserções sobre o arquivo histórico; preservada |

A referência local `origin/main` não substitui uma consulta atual ao servidor. A existência local do commit de comentários foi confirmada; sua presença atual no servidor não foi comprovada nesta retomada.

## Progresso por etapas — retrato histórico da inspeção inicial

| Situação | Etapas | Total de referência | Percentual |
| --- | ---: | ---: | ---: |
| Concluídas | 18 | 30 | 60% |
| Ainda não concluídas | 12 | 30 | 40% |
| Escopo total do OrlaDesk | 30 | 30 | 100% |

A **etapa 19 integra as 12 etapas ainda não concluídas** e já possui trabalho implementado: abertura e comentários. Ela permanece em andamento até concluir as demais tarefas e a revisão final.

Os percentuais representam exclusivamente **contagem de etapas**. Não medem esforço realizado, tempo restante, volume de código, percentual por funcionalidade ou maturidade de produção. As entregas restantes têm tamanhos e dependências diferentes. Este documento não reconstrói uma lista de 30 etapas que as fontes consultadas não apresentam integralmente.

## Funcionalidades e evidências de implementação

“Implementada no código inspecionado” descreve o fluxo delimitado na tabela. Não significa funcionamento revalidado nesta retomada nem conclusão de todas as necessidades da área. As três classificações aparecem agrupadas abaixo.

| Classificação | Funcionalidade | Implementação observada e limite atual |
| --- | --- | --- |
| Implementada no código inspecionado | Identidade e sessão: fluxos básicos | Cadastro, confirmação de e-mail, login, logout, consulta de sessão, antiforgery e cookies do Identity. Sessões em memória por instância. Persistem pendências de identidade e implantação descritas adiante. |
| Implementada no código inspecionado | Autorização dos fluxos existentes | Políticas e contexto pela identidade autenticada; solicitante vê seus chamados, atendente e administrador veem a fila. Abertura exige `Requester`; comentários seguem o escopo do chamado pai. As futuras operações de escrita ainda precisam de permissões definidas. |
| Implementada no código inspecionado | Abertura de chamados | API, aplicação e persistência; identidade e horário definidos pelo servidor. Estado inicial `Open`, prioridade `Medium` e responsável nulo. |
| Implementada no código inspecionado | Comentários | Inclusão e leitura de comentários compartilhados e imutáveis, paginação, autoria pública restrita e transação `RepeatableRead`. Inclusão bloqueada após resolução; leitura preservada. |
| Parcialmente implementada | Atribuição | Responsável opcional modelado e persistido; operação de atribuição, autorização e jornada ainda pendentes. |
| Parcialmente implementada | Prioridades | Enumeração e persistência existentes; abertura fixa em `Medium`. O fluxo de gestão das prioridades ainda precisa ser definido e completado no escopo aprovado. |
| Parcialmente implementada | Transições | Matriz de estados e regras no domínio, com testes existentes; faltam caso de uso e endpoint para conduzir o atendimento. |
| Parcialmente implementada | Histórico | Registra transições do domínio com sequência por chamado. Autores, eventos adicionais, exposição e jornada de consulta ainda precisam de definição e implementação. |
| Parcialmente implementada | Consultas | Listagem, detalhe, visibilidade e paginação de chamados e comentários existentes. Pesquisa e filtros de negócio ainda ausentes. |
| Parcialmente implementada | Documentação | Diretrizes, plano, progresso, README e documentos técnicos existem. OpenAPI configurado em desenvolvimento; interface interativa e consolidação final da documentação e da demonstração permanecem pendentes. Há registros desatualizados sobre a Tarefa 014. |
| Pendente | SLA | Sem cálculo implementado. Prazos por prioridade, expediente, fuso, início, pausa, retomada e encerramento ainda precisam ser definidos. |
| Pendente | Pesquisa e filtros de negócio | Campos e critérios ainda precisam ser definidos e implementados nas consultas. |
| Pendente | Dashboard | Indicadores ainda precisam de definição, cálculo e interface. |
| Pendente | Frontend | Sem aplicação React identificada na inspeção; integração e jornadas ainda pendentes. |
| Pendente | Design system | Planejamento exigido antes da implementação visual; identidade, componentes, estados e comportamento responsivo ainda precisam de definição e validação. |
| Pendente | Acessibilidade | WCAG 2.2 AA é referência aprovada; verificações dos fluxos e evidências ainda pendentes. Não há declaração de conformidade. |
| Pendente | CI | Sem workflows identificados. Falta configurar GitHub Actions e uma instância dedicada para a suíte física. |

Referências de código já examinadas: [Controllers](src/OrlaDesk.Api/Controllers), [segurança da API](src/OrlaDesk.Api/Security), [casos de uso](src/OrlaDesk.Application/Tickets), [domínio](src/OrlaDesk.Domain/Tickets), [persistência](src/OrlaDesk.Infrastructure/Persistence) e [testes](tests). As decisões estão detalhadas em [arquitetura](docs/ARCHITECTURE.md), [domínio](docs/DOMAIN.md), [persistência](docs/PERSISTENCE.md), [identidade](docs/IDENTITY.md) e [autorização](docs/AUTHORIZATION.md).

## Verificações e limitações da retomada

- A última regressão histórica documentada aprovou **175 testes**: **73 unitários** e **102 de integração**, incluindo **36 físicos**. Os 36 físicos integram os 102 de integração; não são uma parcela adicional. Esses números pertencem às execuções históricas registradas em `PROGRESS.md`.
- Nenhum build, teste, descoberta de testes pelo runner, restore ou migration foi executado nesta retomada. A aplicação não foi iniciada e nenhuma conexão SQL foi aberta. A criação deste documento também não executou essas operações.
- Quatro métodos físicos de comentários usam `[SqlServerFact]`, mas não possuem o trait necessário. O atributo personalizado apenas controla o skip; a coleção controla a serialização. Por isso, o filtro documentado `Category=SqlServerPhysical` os exclui. Não houve correção nesta tarefa.
- Os métodos afetados estão em [TicketCommentSqlServerTests.cs](tests/OrlaDesk.IntegrationTests/Persistence/TicketCommentSqlServerTests.cs): `CommentReadPaginatesTiesAndInsertionPreservesTheTicketAndHistory`, `CommittedResolutionWinsWhenItBlocksTheCommentRead`, `ConfirmedCommentPersistsWhileResolutionWaitsOnTheParentRead` e `FailedCommitRollsBackTheCommentAfterItsInsert`. São quatro métodos Fact, correspondentes a quatro casos sem parametrização. Os testes HTTP de comentários pertencem a outra classe parcial, que possui a categoria.
- Um filtro negativo `Category!=SqlServerPhysical` também não exclui esses quatro métodos. Sem configuração, o atributo os ignora; com configuração, poderiam acessar o banco. A seleção foi analisada estaticamente, sem runner.
- O serviço SQL Server Express estava **parado**, com inicialização manual, na inspeção. O destino efetivo do banco permanece **não validado**. A menção documental a `OrlaDesk_Dev` e à instância local não comprova seu estado atual.
- O fixture possui verificações de destino, nomes exclusivos, propriedade e limpeza de descartáveis. Antes de testes físicos, ainda será necessário conferir configurações efetivas sem expor valores sensíveis, disponibilidade, identidade do servidor, certificado, permissões, seleção completa da suíte e limpeza pelos nomes exatos.
- `PLAN.md` e `PROGRESS.md` ainda contêm a indicação de publicação pendente da Tarefa 014, embora o commit exista localmente. A seção histórica acrescentada a `PROGRESS.md` registra esse avanço local. A divergência foi documentada aqui, sem modificar as fontes e sem afirmar confirmação atual do remoto.
- A consulta à CLI do VS Code na inspeção anterior criou, como efeito colateral, o arquivo ignorado `debug.log`, de 258 bytes. Ele foi preservado e não foi manipulado nesta tarefa.
- A paginação por offset pode deslocar resultados entre páginas sob inserções concorrentes. A avaliação de índice composto para comentários depende de medições com volume representativo.

## Trabalho restante até a conclusão integral

As entregas abaixo organizam o trabalho aprovado e suas dependências, sem estimativa de prazo e sem equivaler a uma nova numeração das etapas do roadmap. A ordem pode ser refinada no plano quando as decisões pendentes forem aprovadas.

| Entrega | Trabalho restante | Dependências e evidência de conclusão esperada |
| --- | --- | --- |
| Operações de atendimento e histórico | Definir permissões das demais escritas; completar atribuição e fluxo de prioridades; expor transições pela aplicação/API; definir autores e eventos adicionais de histórico; tratar conflitos de gravação. | Depende das decisões de autorização e histórico. Concluir os fluxos de atendimento no servidor, preservar atomicidade e integridade e validar acessos permitidos/negados e concorrência. A etapa 19 continua aberta até concluir suas tarefas e revisão. |
| SLA e consultas/indicadores | Definir prazos por prioridade, calendário, expediente e fuso; implementar início, pausa, retomada e encerramento; definir e implementar pesquisa, filtros e indicadores do dashboard. | SLA depende das regras do atendimento e das decisões de calendário. Consultas e indicadores dependem de contratos e critérios aprovados. Verificar regras com relógio controlado, limites de expediente, finais de semana e pausa/retomada; validar consultas com dados fictícios representativos. |
| Fundação visual e autenticação integrada | Planejar fluxos, identidade visual e design system; avaliar bibliotecas somente quando necessárias; preparar React/TypeScript/Vite/Tailwind; integrar sessão e antiforgery na mesma origem HTTPS. | Planejamento visual precede a interface. Integração depende dos contratos existentes de identidade e das decisões de implantação. Validar cookies, renovação do token antiforgery e comportamentos de sessão em navegador real. |
| Jornadas completas no frontend | Implementar cadastro, confirmação, entrada e saída; abertura, listagem, detalhe e comentários; atendimento autorizado, histórico, SLA, pesquisa/filtros e dashboard; tratar carregamento, vazio, erro, conflito e acesso negado. | Depende do design system e dos contratos de cada fluxo. Entregar jornadas com dados fictícios, responsividade, consistência visual e comportamento verificável por perfil. Os indicadores dependem de definição prévia, sem importar funcionalidades de referências externas. |
| Validação final, segurança, acessibilidade, CI e demonstração | Tratar a lacuna de classificação dos testes; validar o ambiente de testes; executar verificações pertinentes e regressão; revisar segurança, desempenho, confiabilidade, teclado, foco, rótulos e contraste; configurar CI e suíte física dedicada; preparar dados e roteiro de demonstração; consolidar README, OpenAPI e documentos técnicos. | Depende das entregas funcionais e visuais, com revisões progressivas durante o desenvolvimento. A conclusão exige evidências dos critérios aplicáveis, reprodução da demonstração e registro claro das limitações. Atualizações documentais e validações futuras não foram executadas nesta tarefa. |

### Pendências de identidade e implantação preservadas

A existência dos fluxos básicos não encerra as pendências registradas nas fontes:

- Validar envio com um relay SMTP real e implementar recuperação de senha. Os testes históricos usam transporte falso; a fila de e-mail é volátil e exige considerar falhas e reenvio.
- Definir e implementar a gestão administrativa de perfis após o primeiro administrador, além das permissões das operações de atendimento ainda não expostas.
- Validar autenticação e sessão em navegador real com frontend e API na mesma origem HTTPS. Os testes HTTP históricos usaram o host de testes.
- Resolver as necessidades de implantação: sessões ficam em memória por instância e se encerram ao reiniciar o processo. Uma implantação com múltiplas instâncias exige armazenamento compartilhado de sessões e persistência protegida das chaves de Data Protection; essa capacidade não está concluída.
- Avaliar limites globais de requisições, proteção contra saturação de recursos e configuração de proxies confiáveis quando aplicável ao ambiente de implantação.
- Conferir certificados e configuração efetiva do ambiente sem versionar segredos. Para upgrade de bancos com chamados legados, planejar o mapeamento dos identificadores para usuários antes de aplicar alterações.
- Definir o carregamento de dados fictícios da demonstração e manter os testes físicos isolados do banco da aplicação.

### Limites do escopo

As melhorias posteriores de `PLAN.md` continuam sujeitas a priorização: identificação pública dos atendentes, validação explícita dos estados que aceitam comentários, exportação CSV, notificações internas de vencimento, refinamento visual posterior, Docker/Docker Compose e eventual IA para classificação. Elas não foram incorporadas silenciosamente aos requisitos de conclusão do MVP. O planejamento e a qualidade visual já aprovados permanecem parte da entrega integral.

Bibliotecas candidatas, propostas de pesquisa e elementos de dashboards de referência não constituem funcionalidades aprovadas. Este documento não aprova novas ferramentas, ampliações de produto ou prazos. O CaisFlow permanece para depois da conclusão integral do OrlaDesk.

## Atualização — pacote do Dia 1 em 05/12/2026

O código agora contém atribuição/reatribuição/remoção de responsável, mudança de prioridade, transições pela API e histórico paginado no escopo do chamado. A seleção de responsáveis é restrita a atendimento. Eventos novos registram autoria da sessão e horário UTC; os antigos preservam autoria desconhecida. Mudanças sem efeito de responsável/prioridade não geram histórico. Abertura e comentários mantêm os contratos anteriores. A migration incremental foi gerada, sem aplicação em banco.

O build passou com zero avisos/erros. A validação final sem SQL Server aprovou **160 casos: 80 unitários e 80 de integração, incluindo 11 HTTP novos**, sem falhas ou ignorados. Os HTTP novos usam principal de teste e store substituído; persistência e cookies reais dependem da execução física. A categoria dos quatro testes físicos de comentários foi corrigida e confirmada pela descoberta do runner nos filtros positivo e negativo.

Os **40 casos físicos descobertos não foram executados**. SQL Server Express está parado, a configuração exclusiva de teste está ausente e o destino efetivo não foi validado. Não houve conexão SQL, criação/remoção de bancos ou aplicação de migrations. A regressão de **175 aprovações** continua sendo evidência histórica, distinta das 160 aprovações atuais sem banco. O `debug.log` ignorado da inspeção foi preservado.

As classificações anteriores de atribuição, prioridade, transições e histórico ficam atualizadas para **implementação do recorte concluída, validação física pendente**. O registro da Tarefa 014 foi alinhado em PLAN/PROGRESS ao commit local, sem confirmação atual do remoto. O acréscimo histórico preexistente em PROGRESS foi preservado.

O progresso verificado permanece **18/30 (60%)**, com **12/30 (40%) ainda não concluídas** e a etapa 19 em andamento. Não há evidência para declarar 70% (21/30). As metas acumuladas solicitadas são 70%, 80%, 90% e 100% para os quatro dias; são objetivos, não resultados verificados. Os percentuais continuam medindo contagem de etapas.

Antes de encerrar a etapa 19, é necessário validar o ambiente e executar os testes relacionais/HTTP físicos, incluindo upgrade, concorrência, atomicidade e comentário versus resolução, com limpeza conferida pelos nomes exatos. O Dia 2 prevê SLA, pesquisa, filtros e indicadores. As pendências de identidade, frontend, design system, acessibilidade, CI, implantação e demonstração registradas acima continuam abertas. [Evidências completas](PROGRESS.md#dia-1-da-retomada--05122026)

## Revisão para fechamento do Dia 1 — 05/12/2026

O diff e os arquivos novos foram revisados sem alterações de código, migration, snapshot ou testes nesta sessão. As migrations anteriores permanecem intactas. A desativação do Event Log está restrita ao host de testes HTTP. A leitura dos TRX confirmou as **160 aprovações anteriores sem banco**, com zero falhas e ignorados; build e testes não foram repetidos porque o código não mudou.

O SQL Server Express continua parado e a configuração exclusiva dos testes está ausente. A tentativa de iniciar o serviço foi bloqueada e não alterou seu estado. Foi solicitado ao proprietário iniciar `MSSQL$SQLEXPRESS` em um PowerShell como administrador. Depois disso ainda será necessário validar a instância e a manutenção efetivas, certificado e permissões, usando configuração exclusiva no processo de teste, sem reutilizar a conexão da aplicação.

**Dia 1 aberto.** Os **40 casos físicos permanecem não executados**, incluindo os quatro comentários. Não houve conexão SQL nem criação/remoção de descartáveis; não há nomes a inventariar nesta revisão. O mecanismo de limpeza do fixture foi inspecionado, mas sua execução efetiva continua pendente. Nenhuma migration foi aplicada em `OrlaDesk_Dev` e o banco não foi acessado.

O progresso continua em **18/30 etapas (60%)**, com a etapa 19 em andamento. **19/30 (63,3%)** depende do fechamento comprovado dessa etapa; não foram encerradas etapas adicionais. O [diário de atendimento](docs/diario/01-atendimento.md) reúne o relatório, os trechos relevantes e os critérios pendentes. Esta sessão permaneceu no Dia 1, sem commit, push ou sincronização.

## Fechamento físico do Dia 1 — 05/12/2026

O serviço foi iniciado pelo proprietário. Antes da criação de descartáveis, a sondagem confirmou máquina local, instância Express `SQLEXPRESS`, manutenção efetiva em `master`, criptografia e permissões necessárias. A configuração exclusiva dos testes foi montada somente nos processos de execução, sem reutilizar a conexão da aplicação. A exceção de confiança do certificado local foi autorizada explicitamente pelo proprietário, limitada a esses processos, com criptografia mantida.

Após corrigir dados fictícios incompletos de três testes e separar o relógio de autenticação do relógio fixo de negócio em dois hosts HTTP, o build passou com **zero avisos e erros** e a suíte física aprovou **40/40 casos, zero falhas e zero ignorados**. Nenhum código de produção ou migration mudou nesta validação. TRX final: `artifacts/day1-physical-validation/physical-corrected.trx`. As tentativas anteriores, inclusive uma rejeição da configuração pelo fixture e a execução com 35 aprovações/5 falhas, foram preservadas e explicadas no diário.

Os quatro casos físicos de comentários foram executados e aprovados. Também passaram upgrade a partir de `AddIdentity` com histórico fictício, preservação do evento antigo como **Kind=0** e autor nulo, sequência mista, elegibilidade, no-op, concorrência e atomicidade/rollback. O atendimento foi exercitado por HTTP com cookies reais do Identity e persistência real: seleção, atribuição/reatribuição, remoção, prioridade, transições, histórico e respostas de negação/conflito pertinentes. O [diário](docs/diario/01-atendimento.md#validação-física-final--05122026) detalha quais perfis/operações tiveram percurso real e as combinações que permanecem cobertas nas outras camadas; não se afirma cobertura HTTP real de todos os cruzamentos.

As duas execuções com acesso físico criaram e removeram **80 descartáveis exclusivos**. O inventário completo está em `artifacts/day1-physical-validation/disposable-databases.csv`; a conferência somente leitura dos 80 nomes exatos em `master` retornou `CONFIRMED_ABSENT_80_EXACT_NAMES`, com saída zero, em `catalog-all.txt` no mesmo diretório. Nenhum descartável permaneceu e `OrlaDesk_Dev` não foi acessado ou alterado.

| Situação atual | Etapas | Total | Percentual |
| --- | ---: | ---: | ---: |
| Concluídas, incluindo a etapa 19 | 19 | 30 | 63,3% |
| Ainda não concluídas | 11 | 30 | 36,7% |
| Total do OrlaDesk | 30 | 30 | 100% |

**Dia 1 fechado tecnicamente.** A base era 18/30 (60%); somente a etapa 19 foi acrescentada. A meta de 70% não foi atingida e os percentuais continuam medindo contagem de etapas. As 160 aprovações sem banco são da execução anterior e as 40 físicas são da execução atual, não uma nova regressão única de 200 testes. As 175 aprovações históricas permanecem separadas.

O Dia 2 não foi iniciado. SLA, pesquisa/filtros de negócio, indicadores, interface, design system, acessibilidade, CI, documentação final e demonstração seguem pendentes, assim como as necessidades de identidade e implantação já registradas. O fechamento técnico não representa commit, publicação remota ou maturidade de produção. Histórico e mudanças locais preservados; sem commit, push ou sincronização.

## Dia 2 — SLA, pesquisa, filtros e indicadores — 05/12/2026

Registro anterior ao aceite do mapa; a contagem de 19/30 é histórica e foi atualizada no fechamento abaixo.

O proprietário informou a publicação do Dia 1 em `main`, commit `7d3744dcb43138f1d147f13e6751f252d09915a0`, confirmado como HEAD local nesta entrega. O registro anterior de ausência de publicação descreve o momento do fechamento técnico do Dia 1. Não houve consulta/sincronização remota nesta sessão.

**Dia 2 fechado tecnicamente.** Agora estão implementados e validados no backend: SLA de resolução em horas úteis, pesquisa por título, filtros por estado/prioridade/atribuição, responsável mínimo na fila/detalhe e indicadores da fila autorizada. O SLA usa America/Sao_Paulo, segunda a sexta 09h–18h, sem desconto de feriados; Critical 4h, High 8h, Medium 16h, Low 24h. Pausa não apaga atraso, limite exato cumpre, prioridade anterior altera meta sem zerar consumo e correção posterior não reescreve o resultado da resolução.

Histórico insuficiente recebe SLA desconhecido, com motivo e contagem própria nos indicadores. Fila, detalhe e indicadores usam o mesmo calculador e uma referência UTC por requisição. Responsável é representado por rótulo e vínculo com o usuário atual, sem dados pessoais de conta. As consultas aplicam o escopo antes de contar/paginar/agregar e usam projeção em fluxo com limite explícito, sem N+1 ou coleção ilimitada de eventos. Excesso recebe `503`, sem indicadores parciais.

| Evidência atual | Resultado |
| --- | --- |
| Build | Zero avisos e erros |
| Regressão completa | **214 aprovados: 93 unitários e 121 integração, incluindo 41 físicos; zero falhas e ignorados** |
| Fuso no runtime .NET 10 | `America/Sao_Paulo`, offset de dezembro de 2026 `-03:00` |
| Jornada HTTP real | Espera, retomada, resolução no limite, correção de prioridade e concordância entre consultas/indicadores |
| Limpeza SQL | **43 descartáveis removidos**, ausência conferida pelos nomes exatos |
| Esquema | Sem migration nova ou alterações pendentes no modelo; roteiro de instalação corrigido até o esquema atual |

TRX finais: `artifacts/day2-tests/regression-final_net10.0_20261205222254.trx` e `artifacts/day2-tests/regression-final_net10.0_20261205222321.trx`. O inventário está em `disposable-databases.csv` e a confirmação `CONFIRMED_ABSENT_43_EXACT_NAMES` em `catalog-all.txt`, no mesmo diretório. O proprietário autorizou novamente a exceção de certificado apenas nos processos desta validação. `OrlaDesk_Dev` não foi consultado ou alterado; migrations foram aplicadas somente nos descartáveis do fixture.

A base formal continua em **19/30 (63,3%)**, porque os documentos não apresentam a correspondência nominal das entregas com as etapas 20–30. Não se inventa uma lista ou se declara 80% pela quantidade de código. As entregas técnicas deste pacote estão concluídas; o mapeamento do contador foi registrado como decisão pendente no plano.

As classificações anteriores de SLA, pesquisa/filtros e indicadores ficam substituídas por esta implementação validada de backend. Permanecem pendentes frontend, painel visual, design system, acessibilidade de interface, CI e demonstração, além das necessidades de identidade/implantação já documentadas. Não houve staging, commit, push, sincronização ou trabalho no CaisFlow. [Diário com regras, comandos, exemplos e limites](docs/diario/02-sla-consultas.md)

## Situação vigente após aprovação da revisão do Dia 2 — 05/12/2026

O proprietário informou revisão independente sem defeito bloqueante e aprovou o mapa das etapas 20–30. Ele foi **reconstruído nesta retomada**, não recuperado como lista original. Nomes, dependências e critérios estão em [PLAN.md](PLAN.md#planejamento-aprovado-das-etapas-2030--05122026); as 19 etapas anteriores foram preservadas.

| Situação vigente | Etapas | Total | Percentual |
| --- | ---: | ---: | ---: |
| Concluídas tecnicamente, etapas 1–22 | 22 | 30 | 73,3% |
| Pendentes, etapas 23–30 | 8 | 30 | 26,7% |
| Total do OrlaDesk | 30 | 30 | 100% |

As etapas 20 (SLA de resolução em horas úteis), 21 (Pesquisa, filtros e consultas) e 22 (Indicadores autorizados do painel) atendem aos critérios técnicos aprovados, com base no código revisado e nas evidências existentes: 214 aprovações, sendo 93 unitárias e 121 de integração, incluindo 41 físicas; zero falhas/ignorados; 43 descartáveis removidos e ausência conferida pelos nomes exatos. Os TRX finais e limites permanecem no registro do Dia 2 e no [diário](docs/diario/02-sla-consultas.md). Nenhum build ou teste foi repetido nesta atualização documental.

**Dia 2 fechado tecnicamente; Dia 3 não iniciado.** A meta de 80% não foi atingida. Percentuais medem somente contagem de etapas, sem equivaler a esforço, prazo ou maturidade de produção. Continuam pendentes as oito etapas do plano: design system, fundação frontend/sessão, identidade/administração, jornadas, painel visual, acessibilidade, desempenho/segurança/confiabilidade/implantação e CI/regressão/documentação/demonstração. SMTP real, recuperação de senha, gestão de perfis e decisões sobre sessões/chaves não foram declarados concluídos. CaisFlow aguarda conclusão integral do OrlaDesk e autorização explícita. Sem commit, push ou sincronização nesta preparação.
