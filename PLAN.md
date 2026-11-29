# Plano do OrlaDesk

## Objetivo

Desenvolver o OrlaDesk como produto demonstrativo profissional de atendimento e gestão de SLA para pequenas empresas, com dados fictícios. O portfólio deve evidenciar decisões de produto e engenharia em fluxos completos de atendimento e SLA, com foco em vagas brasileiras de estágio, trainee e desenvolvimento inicial em C#/.NET.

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
- A etapa 17, **Autenticação e sessão**, recebeu aprovação técnica final na revisão independente do ChatGPT e aguarda commit e push do desenvolvedor. A última validação registrou compilação com zero avisos e zero erros e 108 testes aprovados, dos quais 47 unitários, 39 de configuração e modelo e 22 físicos. As migrations existentes e o banco `OrlaDesk_Dev` foram preservados. [Identidade e segurança](docs/IDENTITY.md)
- O progresso confirmado permanece em 16/50 (32%) no roadmap geral e 16/30 (53,3%) no OrlaDesk. Após a confirmação do commit e do push, passará a 17/50 (34%) e 17/30 (56,7%). A próxima etapa prevista é a 18, de autorização e permissões por perfil e por chamado.

## Decisões pendentes

- Definir os detalhes do design system e as verificações de desempenho e acessibilidade adequadas aos fluxos. Avaliar a adoção de ferramentas candidatas quando houver uma necessidade concreta.
- Definir a matriz de permissões e visibilidade dos chamados e o fluxo administrativo para gerir perfis após o primeiro administrador.
- Validar a entrega com um relay SMTP real e implementar a recuperação de senha.
- Integrar o frontend aos endpoints de sessão na mesma origem HTTPS e definir a persistência protegida das chaves de Data Protection e a estratégia de sessões para múltiplas instâncias.
- Avaliar os limites globais de requisições e a proteção contra saturação de recursos antes da implantação.
- Definir os demais eventos e os autores que devem aparecer no histórico e o tratamento de conflitos de gravação nos casos de uso.
- Definir prazos por prioridade, calendário e fuso horário do expediente, além das regras de início, pausa, retomada e encerramento do SLA.
- Definir campos de pesquisa, filtros e indicadores do dashboard.
- Configurar uma instância dedicada para a suíte física no GitHub Actions e definir como carregar os dados fictícios da demonstração.

## Melhorias posteriores

- Exportação CSV, notificações internas de vencimento e refinamento visual.
- Docker e Docker Compose para execução conteinerizada.
- Avaliação opcional de IA para classificação de chamados.
