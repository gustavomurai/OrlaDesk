# OrlaDesk

**Em desenvolvimento · Backend de atendimento, SLA e consultas validado**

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

A API contém abertura, comentários, atribuição, prioridade, transições e histórico, além de SLA em horas úteis, pesquisa por título, filtros e indicadores da fila autorizada. O Dia 1 está no commit local `7d3744d`; o backend do Dia 2 foi validado com **214 testes aprovados**, incluindo 41 físicos em SQL Server descartável, sem falhas ou ignorados. Após revisão independente sem defeito bloqueante informada pelo proprietário, as etapas 20–22 estão concluídas tecnicamente: **22/30 (73,3%)**, com **8/30 (26,7%) restantes**. O detalhamento 20–30 foi reconstruído nesta retomada e aprovado; não é uma lista original recuperada. As 19 anteriores foram preservadas. O Dia 2 está fechado tecnicamente; etapas 23–30 pendentes e Dia 3 não iniciado. Frontend, design system e CI continuam pendentes. [Diário do Dia 2](docs/diario/02-sla-consultas.md) · [Situação e progresso](SITUACAO_ATUAL.md) · [Contratos e indicadores](docs/AUTHORIZATION.md#pesquisa-filtros-e-indicadores)

Os percentuais representam contagem de etapas, não esforço, prazo ou maturidade de produção. O [planejamento aprovado](PLAN.md#planejamento-aprovado-das-etapas-2030--05122026) mantém identidade/administração, jornadas, acessibilidade, desempenho, segurança, implantação e demonstração pendentes. CaisFlow aguarda conclusão integral do OrlaDesk e autorização explícita.

A solução `OrlaDesk.slnx` usa o SDK .NET 10.0.404 ou um patch compatível. Para restaurar e compilar, execute `dotnet restore OrlaDesk.slnx` e `dotnet build OrlaDesk.slnx --no-restore` na raiz do repositório.

Para consultar o OpenAPI e usar a sessão por cookies, execute `dotnet run --project src/OrlaDesk.Api --launch-profile https` e acesse `https://localhost:7053/openapi/v1.json` com o certificado HTTPS de desenvolvimento confiável.

O contexto EF Core usa a chave `ConnectionStrings:OrlaDesk`. Para configurar no ambiente do processo, use `ConnectionStrings__OrlaDesk`. A API pode iniciar sem a chave e o contexto exige um valor quando for solicitado. [Persistência e configuração](docs/PERSISTENCE.md)

A ferramenta de migrations é local. Execute `dotnet tool restore` para restaurá-la. Os testes físicos usam uma conexão exclusiva e bancos descartáveis por caso. [Migration inicial e execução dos testes](docs/PERSISTENCE.md)

O cadastro usa um relay SMTP com STARTTLS configurado via `Identity__Email__Host` e `Identity__Email__From`. Guarde as credenciais do relay na configuração local ou em um armazenamento de segredos. [Configuração da autenticação e provisionamento do primeiro administrador](docs/IDENTITY.md)

- [Plano, escopo e critérios de aceitação](PLAN.md)
- [Progresso e ambiente de desenvolvimento](PROGRESS.md)
- [Diretrizes de desenvolvimento](AGENTS.md)
- [Arquitetura e estrutura da solução](docs/ARCHITECTURE.md)
