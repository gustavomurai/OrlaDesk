# OrlaDesk

**Em desenvolvimento · Base documental inicial**

OrlaDesk é um projeto de portfólio em C#/.NET para demonstrar uma aplicação full stack de atendimento e gestão de SLA voltada a pequenas empresas. A demonstração usará exclusivamente dados fictícios.

## O que está previsto

- Perfis de solicitante, atendente e administrador, com autenticação e autorização no servidor.
- Cadastro de usuários e fluxo de abertura, acompanhamento e atribuição de chamados, com prioridades, comentários e histórico de alterações.
- SLA por prioridade, com contagem em horário de expediente e suporte a pausa e retomada.
- Pesquisa, filtros, paginação e dashboard de indicadores em uma interface responsiva e acessível.

## Tecnologias

- **Backend:** C# e .NET 10 LTS, ASP.NET Core Web API, ASP.NET Core Identity, Entity Framework Core e LINQ.
- **Banco de dados:** SQL Server 2022 Express.
- **Frontend:** React, TypeScript, Vite e Tailwind CSS.
- **Qualidade e documentação:** xUnit, testes de integração com banco relacional, OpenAPI/Swagger e GitHub Actions.

A arquitetura prevista é um monólito em camadas, com API, aplicação, domínio e infraestrutura.

## Estado atual

O repositório contém a documentação inicial. As instruções para executar a aplicação e reproduzir a demonstração serão incluídas à medida que esses fluxos forem implementados.

- [Plano, escopo e critérios de aceitação](PLAN.md)
- [Progresso e ambiente de desenvolvimento](PROGRESS.md)
- [Diretrizes de desenvolvimento](AGENTS.md)
