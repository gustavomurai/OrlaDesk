# OrlaDesk

**Em desenvolvimento · Fundação .NET**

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

A solução .NET está organizada como um monólito em camadas, com API, aplicação, domínio e infraestrutura.

## Estado atual

A solução `OrlaDesk.slnx` usa o SDK .NET 10.0.404 ou um patch compatível. Para restaurar e compilar, execute `dotnet restore OrlaDesk.slnx` e `dotnet build OrlaDesk.slnx --no-restore` na raiz do repositório.

Para consultar o documento OpenAPI inicial, execute `dotnet run --project src/OrlaDesk.Api --launch-profile http` e abra `http://localhost:5080/openapi/v1.json`. O documento ainda não contém operações de negócio.

O contexto EF Core usa a chave `ConnectionStrings:OrlaDesk`. Para configurar no ambiente do processo, use `ConnectionStrings__OrlaDesk`. A API pode iniciar sem a chave e o contexto exige um valor quando for solicitado. [Persistência e configuração](docs/PERSISTENCE.md)

A ferramenta de migrations é local. Execute `dotnet tool restore` para restaurá-la. Os testes físicos usam uma conexão exclusiva e bancos descartáveis por caso. [Migration inicial e execução dos testes](docs/PERSISTENCE.md)

- [Plano, escopo e critérios de aceitação](PLAN.md)
- [Progresso e ambiente de desenvolvimento](PROGRESS.md)
- [Diretrizes de desenvolvimento](AGENTS.md)
- [Arquitetura e estrutura da solução](docs/ARCHITECTURE.md)
