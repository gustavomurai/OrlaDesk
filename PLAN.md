# Plano do OrlaDesk

## Objetivo

Desenvolver uma aplicação full stack de atendimento e gestão de SLA para pequenas empresas, com dados fictícios. O projeto é uma demonstração de portfólio voltada a vagas brasileiras de estágio, trainee e desenvolvimento inicial em C#/.NET.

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
| Interface | Os fluxos do MVP podem ser usados em telas pequenas e grandes, com navegação por teclado, foco visível e campos rotulados. |
| Qualidade e entrega | Os testes unitários e de integração com banco relacional cobrem os fluxos críticos. O GitHub Actions executa as verificações definidas para o projeto. A documentação OpenAPI/Swagger descreve a API e o README permite reproduzir a demonstração com dados fictícios. |

## Fases de implementação

1. **Tarefa 001 — Base documental.** Estabelecer diretrizes, plano, registro de progresso, apresentação e regras de exclusão do Git.
2. **Fundação técnica.** Estruturar a solução .NET em camadas e preparar a configuração local do banco, os projetos de teste e a base do frontend.
3. **Identidade e fluxo de chamados.** Implementar autenticação, permissões, cadastro, chamados, comentários, atribuição, transições e histórico.
4. **SLA e consultas.** Implementar a contagem em horário útil, pausa e retomada, pesquisa, filtros, paginação e indicadores.
5. **Interface e entrega do MVP.** Integrar os fluxos no frontend, verificar responsividade e acessibilidade, consolidar os testes e o GitHub Actions e documentar a API e a demonstração.

## Decisões pendentes

- Definir a matriz de permissões e visibilidade dos chamados e o fluxo de cadastro e provisionamento de perfis.
- Escolher como o frontend manterá a sessão autenticada e como será servido em relação à API.
- Definir as transições permitidas e os eventos que devem aparecer no histórico.
- Definir níveis de prioridade, prazos, calendário e fuso horário do expediente, além das regras de início, pausa, retomada e encerramento do SLA.
- Definir campos de pesquisa, filtros e indicadores do dashboard.
- Definir como preparar e isolar o banco relacional dos testes locais e do GitHub Actions e como carregar os dados fictícios da demonstração.

## Melhorias posteriores

- Exportação CSV, notificações internas de vencimento e refinamento visual.
- Docker e Docker Compose para execução conteinerizada.
- Avaliação opcional de IA para classificação de chamados.
