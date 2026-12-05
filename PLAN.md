# Plano do OrlaDesk

## Objetivo

Desenvolver o OrlaDesk como produto demonstrativo profissional de atendimento e gestão de SLA para pequenas empresas, com dados fictícios. O portfólio deve evidenciar decisões de produto e engenharia em fluxos completos de atendimento e SLA, com foco em vagas brasileiras de estágio, trainee e desenvolvimento inicial em C#/.NET.

O desenvolvimento permanece dedicado exclusivamente ao OrlaDesk até sua conclusão integral. A entrega inclui funcionalidade, identidade visual própria, design system, qualidade de UX/UI, acessibilidade com WCAG 2.2 AA como referência, desempenho, segurança, confiabilidade, organização do código, testes e documentação. O CaisFlow só será iniciado após a conclusão integral do OrlaDesk.

## Stack e arquitetura

- Backend em C# e .NET 10 LTS, com ASP.NET Core Web API, ASP.NET Core Identity, Entity Framework Core e LINQ.
- Persistência em SQL Server 2022 Express.
- Frontend em React, TypeScript, Vite e Tailwind CSS.
- Testes com xUnit e testes de integração com banco relacional.
- Documentação da API com OpenAPI/Swagger e integração contínua com GitHub Actions.
- Monólito em camadas com API, aplicação, domínio e infraestrutura. Docker e Docker Compose ficam para uma etapa posterior.

## MVP e critérios de aceitação

| Área | Critério de aceitação |
| --- | --- |
| Identidade e acesso | Cadastro de usuários e autenticação com ASP.NET Core Identity. O servidor aplica permissões para solicitante, atendente e administrador. Os testes verificam os acessos permitidos e negados. |
| Chamados | Os perfis autorizados conseguem abrir, listar e atribuir chamados. Cada chamado tem prioridade, aceita comentários e possui histórico de alterações. |
| Fluxo de atendimento | O sistema oferece os estados **aberto**, **em atendimento**, **aguardando cliente** e **resolvido**. O servidor aceita somente transições previstas pelas regras definidas para o MVP. |
| SLA | O cálculo aplica as regras de cada prioridade e o calendário de expediente. Os testes cobrem fim de expediente, finais de semana e pausa e retomada da contagem. |
| Consulta e indicadores | A listagem oferece pesquisa, filtros e paginação. O dashboard apresenta indicadores calculados a partir dos dados fictícios da demonstração. |
| Interface | Os fluxos do MVP seguem o design system e funcionam em telas pequenas e grandes. A revisão de acessibilidade usa WCAG 2.2 AA como referência e inclui navegação por teclado, foco visível, rótulos e contraste. |
| Qualidade e entrega | Os testes unitários e de integração com banco relacional cobrem os fluxos críticos. O GitHub Actions executa as verificações definidas para o projeto. A documentação OpenAPI/Swagger descreve a API e o README permite reproduzir a demonstração com dados fictícios. |

## Planejamento de design e avaliação de ferramentas

- Antes da implementação visual, planejar os fluxos principais, a identidade visual e um design system próprio com tipografia, cores, espaçamento, iconografia, componentes, estados de interação e comportamento responsivo.
- Documentar essas definições conforme forem validadas. Revisar os fluxos críticos quanto à usabilidade, consistência visual e acessibilidade e registrar as evidências das verificações.
- Avaliar, apenas conforme a necessidade e segundo os critérios do `AGENTS.md`, os candidatos shadcn/ui, Radix UI, Lucide, TanStack Query, TanStack Table, React Hook Form, Zod, Recharts, Playwright, axe-core e Lighthouse. A adoção e a instalação dependem de avaliação posterior.

## Fases de implementação

1. **Tarefa 001 — Base documental.** Estabelecer diretrizes, plano, registro de progresso, apresentação e regras de exclusão do Git.
2. **Fundação técnica.** Estruturar a solução .NET em camadas e preparar a configuração local do banco, os projetos de teste e a base do frontend. Incluir `.editorconfig` e `.gitattributes` para padronizar estilo, codificação e tratamento de finais de linha.
3. **Identidade e fluxo de chamados.** Implementar autenticação, permissões, cadastro, chamados, comentários, atribuição, transições e histórico.
4. **SLA e consultas.** Implementar a contagem em horário útil, pausa e retomada, pesquisa, filtros, paginação e indicadores.
5. **Interface e entrega do MVP.** Integrar os fluxos no frontend, verificar responsividade e acessibilidade, consolidar os testes e o GitHub Actions e documentar a API e a demonstração.

## Decisões da fundação .NET

- As etapas 11 e 12 da Tarefa 003 foram revisadas, aprovadas e publicadas no commit `4be50bd`. A solução `OrlaDesk.slnx` reúne quatro projetos de produção e dois projetos de teste, todos em `net10.0`. As responsabilidades e as referências estão em [Arquitetura](docs/ARCHITECTURE.md).
- O `global.json` define o SDK 10.0.404 com `latestPatch` para aceitar patches estáveis compatíveis da faixa 10.0.4xx. A API usa Controllers e publica o documento OpenAPI somente em desenvolvimento. A interface interativa fica para uma etapa posterior.
- A convenção inicial usa UTF-8 e LF, com CRLF para scripts `.bat` e `.cmd` na árvore de trabalho. A indentação é de quatro espaços para C# e PowerShell e de dois espaços nos demais arquivos de texto.

## Decisões do domínio de chamados

- A etapa 13 da Tarefa 004 foi revisada, aprovada e publicada no commit `1305bdc`. O chamado centraliza o fluxo de estados, com `Resolved` como estado terminal, e registra transições aceitas em seu histórico. Os limites, as prioridades e a matriz de transições estão em [Domínio de chamados](docs/DOMAIN.md).
- As entidades e as referências a usuários usam `Guid`. Datas são fornecidas explicitamente em `DateTimeOffset` e armazenadas em UTC.

## Decisões da persistência relacional

- A etapa 14 da Tarefa 005 foi revisada, aprovada e publicada no commit `70359d6`. O EF Core 10.0.15 mapeia o domínio para SQL Server na infraestrutura.
- A etapa 15 foi revisada, aprovada e publicada no commit `bffebe6`. O desenvolvedor confirmou a aplicação de `InitialCreate` em `OrlaDesk_Dev` e a ausência de migrations pendentes ao concluir a etapa. [Persistência relacional](docs/PERSISTENCE.md)
- A etapa 16 foi aprovada e publicada no commit `74b127c`. O desenvolvedor confirmou a aplicação de `AddIdentity` em `OrlaDesk_Dev` e a ausência de migrations pendentes.
- A etapa 17, **Autenticação e sessão**, foi aprovada na revisão independente e publicada no commit `2f6c210`. Na última verificação, `OrlaDesk_Dev` estava operacional com duas migrations aplicadas. [Identidade e segurança](docs/IDENTITY.md)

## Encerramento do Dia 2 — 28/11/2026

- Foram publicados oito commits até a etapa 17. O progresso confirmado chegou a **17/50 (34%)** no roadmap geral e **17/30 (56,7%)** no OrlaDesk, atingindo a meta diária de **55%** no roadmap do produto. Os percentuais representam exclusivamente a contagem de etapas concluídas.
- A última execução validada registrou **108 testes aprovados**, zero reprovados e zero ignorados, com zero avisos e zero erros de compilação. [Registro de progresso](PROGRESS.md)
- A próxima etapa prevista é **18 — Autorização e permissões**.

## Decisões de autorização de chamados

- A matriz de leitura aprovada restringe `Requester` aos próprios chamados e permite que `Agent` e `Admin` consultem toda a fila da organização demonstrativa. Perfis reconhecidos acumulam permissões. [Autorização de leitura](docs/AUTHORIZATION.md)
- A etapa **18 — Autorização e permissões** está tecnicamente concluída. As Tarefas 010 e 011 foram aprovadas e a Tarefa 012 recebeu aprovação na revisão independente pelo ChatGPT. Os endpoints aplicam `TicketRead` e o escopo nas consultas ao SQL Server. A Tarefa 012 validou autorização HTTP, sessões, antiforgery e privacidade. [Resultados da validação](PROGRESS.md#verificações-da-tarefa-012--30112026)

## Encerramento do Dia 3 e do Dia 3 Plus — 30/11/2026

- A etapa **18 — Autorização e permissões** foi publicada em `origin/main` no commit `8aa88b6dd2eaf058a020dd22806bc3ce5f32ef86`.
- O progresso chegou a **18/30 etapas (60%)** no OrlaDesk e **18/50 etapas (36%)** no roadmap geral. A última validação registrou **149 testes aprovados**. [Registro de progresso](PROGRESS.md#encerramento-do-dia-3-e-do-dia-3-plus--30112026)

## Decisões da abertura de chamados

- A Tarefa 013, primeira tarefa da **etapa 19**, implementa a abertura de chamados. `TicketCreate` exige o perfil `Requester` e usa o identificador da mesma identidade autenticada. O solicitante que acumula outros perfis pode criar chamados em nome próprio. A autorização de leitura segue a matriz da etapa 18. [Autorização de chamados](docs/AUTHORIZATION.md)
- O servidor cria chamados com prioridade `Medium`, estado `Open`, responsável nulo e datas em UTC. O solicitante e a data de criação registram a autoria e o instante da abertura. A definição dos eventos adicionais de histórico fica para uma etapa posterior.
- A Tarefa 013 recebeu aprovação técnica na revisão independente do ChatGPT, sem correções bloqueantes, e foi publicada em `origin/main` no commit `51a6fbf`. [Registro das verificações](PROGRESS.md#verificações-da-tarefa-013--30112026)

## Decisões dos comentários de chamados

- A **Tarefa 014 — Comentários** implementa a inclusão e leitura de comentários compartilhados e imutáveis. O escopo é o do chamado pai. O contrato expõe o vínculo do autor com a conta autenticada e com o solicitante do chamado por `author.isCurrentUser` e `author.type`. [Autorização de chamados](docs/AUTHORIZATION.md)
- A inclusão usa `RepeatableRead` para proteger a verificação de estado até confirmar a inserção. A listagem usa o índice existente em `TicketId` e pagina em ordem cronológica com desempate pelo ID. [Persistência relacional](docs/PERSISTENCE.md)
- A Tarefa 014 recebeu aprovação técnica na revisão independente do ChatGPT, sem defeitos bloqueantes. A retomada confirmou o commit local `4a11e8f62bfff9c9da00284740ef182bf093be28` e a referência local `origin/main` nesse commit, sem confirmação atual do servidor remoto por falha de rede. O pacote posterior de atendimento e a validação física encerraram tecnicamente a etapa 19, ainda sem commit ou publicação desse pacote. [Fechamento do Dia 1](PROGRESS.md#fechamento-físico-do-dia-1--05122026)

## Decisões pendentes

- Definir os detalhes do design system e as verificações de desempenho e acessibilidade adequadas aos fluxos. Avaliar a adoção de ferramentas candidatas quando houver uma necessidade concreta.
- Definir e implementar o fluxo administrativo para gerir perfis após o primeiro administrador. As permissões de atribuição, prioridade e transição foram definidas no pacote da etapa 19 descrito abaixo.
- Validar a entrega com um relay SMTP real e implementar a recuperação de senha.
- Integrar o frontend aos endpoints de sessão na mesma origem HTTPS e validar os fluxos em navegador real. As sessões ficam em memória por instância. A implantação com múltiplas instâncias requer armazenamento compartilhado de sessões e persistência protegida das chaves de Data Protection.
- Avaliar os limites globais de requisições e a proteção contra saturação de recursos antes da implantação.
- Definir prazos por prioridade, calendário e fuso horário do expediente, além das regras de início, pausa, retomada e encerramento do SLA.
- Definir campos de pesquisa, filtros e indicadores do dashboard.
- Configurar uma instância dedicada para a suíte física no GitHub Actions e definir como carregar os dados fictícios da demonstração.

## Pacote de atendimento da etapa 19 — retomada

- `Agent` e `Admin`, incluindo perfis acumulados, podem atribuir, reatribuir, remover responsável e mudar prioridade/estado. Responsáveis elegíveis são contas confirmadas com `Agent` ou `Admin`. Seleção paginada expõe somente ID e rótulo pseudônimo.
- Mudanças efetivas de responsável, prioridade e estado registram autor da sessão e horário UTC na sequência existente. Alterações de metadados sem efeito não criam eventos. `Resolved` continua terminal; correções de responsável/prioridade não reabrem o chamado.
- O histórico usa a visibilidade do chamado pai. Eventos antigos preservam autor nulo. A única migration incremental é `20261205041400_AddTicketOperationsHistory`; nada foi aplicado em `OrlaDesk_Dev`.
- Escrita e evento confirmam juntos; `RowVersion`, sequência única e transação protegem concorrência. Conflitos recebem `409`, sem retry automático. [Contratos](docs/AUTHORIZATION.md#operações-de-atendimento-e-histórico)
- A categoria dos quatro testes físicos de comentários foi corrigida e os quatro foram executados e aprovados. A suíte física final aprovou 40 casos, incluindo upgrade, atomicidade e concorrência, e a limpeza dos 80 descartáveis das duas execuções reais foi conferida pelos nomes exatos. A etapa 19 está concluída tecnicamente. A abertura continua identificada no próprio chamado, sem evento retroativo. [Evidências e limites](docs/diario/01-atendimento.md#validação-física-final--05122026)

## Meta acumulada de quatro dias

| Dia | Entrega planejada | Meta acumulada por contagem de etapas |
| --- | --- | --- |
| 1 | Atendimento e histórico com validação | 70% (21/30) |
| 2 | SLA, pesquisa, filtros e indicadores | 80% (24/30) |
| 3 | Design system, frontend e integração das jornadas e do painel | 90% (27/30) |
| 4 | Regressão, qualidade, CI, documentação e demonstração | 100% (30/30) |

São metas solicitadas, não conclusões verificadas ou garantias de prazo. A base era 18/30 (60%); o fechamento técnico da etapa 19 elevou o resultado verificado do Dia 1 para 19/30 (63,3%). O recorte não fornece critérios ou evidências para declarar concluídas outras duas etapas além da 19; não se inventam nomes ou conclusão das etapas 20 e 21 para atingir 70%. As decisões e entregas posteriores continuam dentro do MVP aprovado, e o Dia 2 não foi iniciado.

## Melhorias posteriores

- Definir uma identificação pública dos atendentes nos comentários que preserve a privacidade das contas.
- Validar explicitamente `Open`, `InProgress` e `WaitingForCustomer` como estados permitidos para novos comentários.
- Exportação CSV, notificações internas de vencimento e refinamento visual.
- Docker e Docker Compose para execução conteinerizada.
- Avaliação opcional de IA para classificação de chamados.
