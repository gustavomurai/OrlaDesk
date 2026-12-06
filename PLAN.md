# Plano do OrlaDesk

**Situação vigente em 05/12/2026: 22/30 etapas concluídas tecnicamente (73,3%), com 8/30 (26,7%) restantes.** Etapas 1–19 preservadas; 20–22 concluídas com base na revisão e nas evidências do Dia 2; 23–30 pendentes. Os percentuais medem contagem de etapas, não esforço, prazo ou maturidade de produção.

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
- A Tarefa 014 recebeu aprovação técnica na revisão independente do ChatGPT, sem defeitos bloqueantes. A retomada confirmou o commit local `4a11e8f62bfff9c9da00284740ef182bf093be28`. O pacote posterior de atendimento e a validação física encerraram a etapa 19; o proprietário informou a publicação do Dia 1 em `main`, commit `7d3744dcb43138f1d147f13e6751f252d09915a0`, confirmado como HEAD local no início do Dia 2. O servidor remoto não foi consultado nesta entrega. [Fechamento do Dia 1](PROGRESS.md#fechamento-físico-do-dia-1--05122026)

## Decisões pendentes

- Definir os detalhes do design system e as verificações de desempenho e acessibilidade adequadas aos fluxos. Avaliar a adoção de ferramentas candidatas quando houver uma necessidade concreta.
- Definir e implementar o fluxo administrativo para gerir perfis após o primeiro administrador. As permissões de atribuição, prioridade e transição foram definidas no pacote da etapa 19 descrito abaixo.
- Validar a entrega com um relay SMTP real e implementar a recuperação de senha.
- Integrar o frontend aos endpoints de sessão na mesma origem HTTPS e validar os fluxos em navegador real. As sessões ficam em memória por instância. A implantação com múltiplas instâncias requer armazenamento compartilhado de sessões e persistência protegida das chaves de Data Protection.
- Avaliar os limites globais de requisições e a proteção contra saturação de recursos antes da implantação.
- Configurar uma instância dedicada para a suíte física no GitHub Actions e definir como carregar os dados fictícios da demonstração.

## Pacote de atendimento da etapa 19 — retomada

- `Agent` e `Admin`, incluindo perfis acumulados, podem atribuir, reatribuir, remover responsável e mudar prioridade/estado. Responsáveis elegíveis são contas confirmadas com `Agent` ou `Admin`. Seleção paginada expõe somente ID e rótulo pseudônimo.
- Mudanças efetivas de responsável, prioridade e estado registram autor da sessão e horário UTC na sequência existente. Alterações de metadados sem efeito não criam eventos. `Resolved` continua terminal; correções de responsável/prioridade não reabrem o chamado.
- O histórico usa a visibilidade do chamado pai. Eventos antigos preservam autor nulo. A única migration incremental é `20261205041400_AddTicketOperationsHistory`; nada foi aplicado em `OrlaDesk_Dev`.
- Escrita e evento confirmam juntos; `RowVersion`, sequência única e transação protegem concorrência. Conflitos recebem `409`, sem retry automático. [Contratos](docs/AUTHORIZATION.md#operações-de-atendimento-e-histórico)
- A categoria dos quatro testes físicos de comentários foi corrigida e os quatro foram executados e aprovados. A suíte física final aprovou 40 casos, incluindo upgrade, atomicidade e concorrência, e a limpeza dos 80 descartáveis das duas execuções reais foi conferida pelos nomes exatos. A etapa 19 está concluída tecnicamente. A abertura continua identificada no próprio chamado, sem evento retroativo. [Evidências e limites](docs/diario/01-atendimento.md#validação-física-final--05122026)

## Entrega técnica do Dia 2 — 05/12/2026

Registro anterior ao aceite do mapa: a contagem de 19/30 abaixo descreve aquele momento e é sucedida pelo fechamento aprovado nesta retomada.

- O proprietário informou a publicação do Dia 1 em `main`, commit `7d3744dcb43138f1d147f13e6751f252d09915a0`, confirmado como HEAD local. Não houve consulta/sincronização remota nesta entrega. A base comprovada é 19/30 (63,3%).
- Implementado SLA de resolução em horas úteis, segunda a sexta 09h–18h, America/Sao_Paulo, sem desconto de feriados; Critical 4h, High 8h, Medium 16h, Low 24h. Abre contagem na abertura, pausa em espera, retoma em atendimento e congela na resolução; limite exato cumpre. Prioridade antes de resolver altera meta sem zerar consumo; correção posterior não reescreve o resultado histórico.
- Pesquisa literal por título e filtros combinados por estado, prioridade e atribuição; responsável mínimo e SLA na fila/detalhe; indicadores filtrados e autorizados de abertos, sem responsável, em risco, vencidos e SLA desconhecido. Escopo precede contagem, agregação e paginação. Atraso e pausa são independentes.
- Leitura de eventos em fluxo, projeções mínimas e limite explícito de 50 mil linhas por reconstrução, sem N+1 ou coleção ilimitada de histórico. Excesso recebe `503`, sem totais parciais. Não foram adicionados pacotes ou migrations.
- Build sem avisos/erros; regressão completa com **214 aprovações**, zero falhas/ignorados. Fuso validado no runtime e jornada HTTP com cookies/SQL reais por espera, retomada, resolução e correção posterior de prioridade. Os 43 descartáveis foram removidos, com conferência dos nomes exatos. [Diário e evidências](docs/diario/02-sla-consultas.md)
- **Dia 2 fechado tecnicamente.** O contador formal permanece em **19/30 (63,3%)** até existir mapeamento aprovado das entregas nas etapas restantes; não se atribuem números por volume de código nem se declara 80%. Frontend e design system seguem para o pacote visual.

## Meta acumulada de quatro dias

| Dia | Entrega planejada | Meta acumulada por contagem de etapas |
| --- | --- | --- |
| 1 | Atendimento e histórico com validação | 70% (21/30) |
| 2 | SLA, pesquisa, filtros e indicadores | 80% (24/30) |
| 3 | Design system, frontend e integração das jornadas e do painel | 90% (27/30) |
| 4 | Regressão, qualidade, CI, documentação e demonstração | 100% (30/30) |

Registro histórico das metas e do fechamento do Dia 1, anterior ao Dia 2: são metas solicitadas, não conclusões verificadas ou garantias de prazo. A base era 18/30 (60%); o fechamento técnico da etapa 19 elevou o resultado verificado do Dia 1 para 19/30 (63,3%). O recorte não fornece critérios ou evidências para declarar concluídas outras duas etapas além da 19; não se inventam nomes ou conclusão das etapas 20 e 21 para atingir 70%. As decisões e entregas posteriores continuam dentro do MVP aprovado, e o Dia 2 não foi iniciado.

## Planejamento aprovado das etapas 20–30 — 05/12/2026

O proprietário aprovou os nomes, dependências e critérios da proposta da seção 4.2 de `artifacts/day2-review/revisao-dia2.md`. Este detalhamento foi **reconstruído nesta retomada**; não representa uma lista original recuperada. A busca nos documentos locais, no histórico Git e nos PDFs do projeto não encontrou aquela lista nominal. As 19 etapas anteriores e o total de 30 foram preservados, sem renumeração. O arquivo de revisão permanece artefato local fora do commit; a tabela abaixo é o registro versionável do planejamento aprovado.

A revisão independente, conforme informado pelo proprietário, não identificou defeito bloqueante. As etapas **20, 21 e 22 estão concluídas tecnicamente** com base no código revisado e na regressão já executada do Dia 2: 214 aprovações (93 unitárias e 121 de integração, incluindo 41 físicas), zero falhas e ignorados, com 43 descartáveis removidos e ausência conferida pelos nomes exatos. As etapas **23–30 permanecem pendentes**. Qualidade é contínua; dependências permitem paralelismo onde indicado, sem iniciar novas entregas nesta tarefa.

| Nº | Entrega | Base existente | Critério de aceite aprovado | Dependências/estado |
| ---: | --- | --- | --- | --- |
| 20 | SLA de resolução em horas úteis | Critério SLA e política autorizada do Dia 2 | Calendário/fuso e limites, pausa/retomada, resolução, prioridade congelada, legacy/unknown e testes de unidade/SQL com evidências. | 19; concluída tecnicamente |
| 21 | Pesquisa, filtros e consultas | Critério Consulta e indicadores de PLAN; AUTHORIZATION | Busca literal, filtros AND, escopo antes da contagem/página, ordem estável, responsável mínimo e SLA concordante na fila/detalhe. | 19–20; concluída tecnicamente |
| 22 | Indicadores autorizados do painel | Mesmo critério e definições do Dia 2 | Abertos/sem responsável/risco/atraso/unknown corretos com dados conhecidos; asOf e sobreposição claros; limites sem N+1/totais parciais. | 20–21; concluída tecnicamente |
| 23 | Fluxos e design system | Planejamento visual e critério Interface de PLAN | Revisar jornadas por perfil, identidade, tipografia, cores, espaços, estados, componentes, responsividade e critérios de acessibilidade antes da interface. | Contratos atuais; avaliar ferramentas somente por necessidade concreta; pendente |
| 24 | Fundação React e sessão HTTPS | Stack e decisões de sessão/identidade | React/TypeScript/Vite/Tailwind, navegação/layout base, sessão e antiforgery, origem/proxy HTTPS e estados básicos verificados em navegador. | 23 e Identity existente; pendente |
| 25 | Pendências de identidade e administração | Decisões pendentes de PLAN/IDENTITY | Definir/implementar recuperação de senha e gestão de perfis após primeiro administrador, validar relay real e fluxos permitidos/negados sem expor credenciais. | Contratos a revisar; pode avançar em paralelo ao visual; 24 para jornadas completas; pendente |
| 26 | Jornadas de chamados e atendimento | Critérios Chamados, fluxo e Interface | Abrir/listar/detalhar/comentar, atribuir/alterar/remover responsável, prioridade, estados, histórico/SLA e conflitos com sessão real e visibilidade por perfil. | 19–21, 23–24; 25 para fluxos adicionais de identidade; pendente |
| 27 | Painel, filtros e indicadores visuais | Critério Consulta e indicadores e interface prevista | Filtros/paginação integrados, indicadores não aditivos, referência temporal clara, pausa/atraso/unknown distintos e dados conhecidos; sem expandir escopo por referências. | 22, 24 e jornadas base de 26; pendente |
| 28 | Usabilidade, responsividade e acessibilidade | Critério Interface; WCAG 2.2 AA como referência | Verificar teclado, foco, rótulos, contraste, mensagens e telas pequenas/grandes nas jornadas críticas; corrigir e registrar critérios aplicáveis antes de declarar conformidade. | 23–27, com avaliação contínua durante construção; pendente |
| 29 | Desempenho, segurança, confiabilidade e implantação | AGENTS e decisões sobre limites, sessões, proxies e chaves | Medir consultas/jornadas/limites com volume representativo; revisar autorização/CSRF/privacidade, falhas/concorrência/saturação; definir implantação e tratar sessões/chaves conforme a arquitetura escolhida. | 20–28; múltiplas instâncias somente se adotadas, sem presumir suporte já pronto; pendente |
| 30 | CI, regressão final, documentação e demonstração | Critério Qualidade e entrega | GitHub Actions com ambiente relacional dedicado; checks/regressão e evidências; OpenAPI/README reproduzíveis no esquema atual; seed e roteiro fictícios; aceite final. | 20–29 para fechamento; preparar CI antes quando útil; publicação somente autorizada; pendente |

**Dia 2 fechado tecnicamente e com mapeamento aprovado: 22/30 (73,3%); restantes 8/30 (26,7%).** A meta acumulada de 80% (24/30) não foi atingida. Evidências, TRX, limites e pendências estão no [diário do Dia 2](docs/diario/02-sla-consultas.md). As pendências de identidade, SMTP real, navegador, acessibilidade, desempenho, segurança, implantação, CI e demonstração continuam nos critérios acima. Não houve alteração de implementação ou nova execução de testes nesta atualização documental. O Dia 3 não foi iniciado. CaisFlow aguarda conclusão integral do OrlaDesk e autorização explícita.

## Melhorias posteriores

- Definir uma identificação pública dos atendentes nos comentários que preserve a privacidade das contas.
- Validar explicitamente `Open`, `InProgress` e `WaitingForCustomer` como estados permitidos para novos comentários.
- Exportação CSV, notificações internas de vencimento e refinamento visual.
- Docker e Docker Compose para execução conteinerizada.
- Avaliação opcional de IA para classificação de chamados.
