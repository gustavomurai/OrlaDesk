# Arquitetura do OrlaDesk

O OrlaDesk adota um monólito em camadas com um único processo de aplicação. A separação em projetos explicita as responsabilidades e protege as regras de negócio de mudanças em HTTP, persistência e identidade. O processo único mantém simples a execução local e permite implementar a gravação de chamados e histórico em uma mesma transação quando a persistência for adicionada.

## Camadas e referências diretas

| Projeto | Responsabilidade | Referências |
| --- | --- | --- |
| `OrlaDesk.Api` | Hospedar a aplicação, processar contratos HTTP em Controllers e aplicar autenticação e autorização nas requisições. É o ponto de composição das dependências. | `Application`, `Infrastructure` |
| `OrlaDesk.Application` | Coordenar casos de uso e orquestrar operações que precisam das regras de domínio e de serviços externos. | `Domain` |
| `OrlaDesk.Domain` | Concentrar as regras de negócio, incluindo transições de chamados e cálculo de SLA quando esses fluxos forem implementados. | Nenhuma |
| `OrlaDesk.Infrastructure` | Implementar persistência e integrações técnicas usadas pelos casos de uso. | `Application`, `Domain` |
| `OrlaDesk.UnitTests` | Abrigar testes unitários do domínio e da aplicação. | `Domain`, `Application` |
| `OrlaDesk.IntegrationTests` | Abrigar verificações dos fluxos HTTP e da integração com persistência relacional. | `Api` |

As referências seguem da API para aplicação e infraestrutura, e dessas camadas em direção ao domínio. A infraestrutura referencia a aplicação para implementar os contratos dos casos de uso conforme surgirem. O domínio permanece independente de HTTP, EF Core e ASP.NET Core Identity. Os projetos de teste dependem dos projetos de produção que exercitam.

A aplicação define o contexto de acesso a chamados e o contrato para obtê-lo. A API implementa esse contrato com a identidade da requisição e o usa na política `TicketRead`. Os casos de uso podem consumir o contexto sem depender do ASP.NET Core ou do Identity. [Autorização de leitura](AUTHORIZATION.md)

Nos endpoints de chamados, a API aplica a política, recebe os parâmetros e converte os resultados em respostas HTTP. A Application valida a paginação e o contexto e coordena as consultas por meio de `ITicketReadStore`. A infraestrutura aplica o escopo e projeta os modelos de leitura em consultas EF Core no SQL Server. [Consultas protegidas](AUTHORIZATION.md#consultas-http)

## Estrutura inicial

```text
OrlaDesk.slnx
global.json
src/
  OrlaDesk.Api/
  OrlaDesk.Application/
  OrlaDesk.Domain/
  OrlaDesk.Infrastructure/
tests/
  OrlaDesk.UnitTests/
  OrlaDesk.IntegrationTests/
docs/
  ARCHITECTURE.md
```

Todos os projetos têm como alvo `net10.0` e habilitam tipos de referência anuláveis e importações implícitas. O SDK parte da versão 10.0.404 e aceita patches estáveis da mesma faixa por meio de `latestPatch`. [Política de seleção do SDK](https://learn.microsoft.com/pt-br/dotnet/core/tools/global-json)

A API registra e mapeia Controllers. Em `Development`, o pacote `Microsoft.AspNetCore.OpenApi` gera o documento JSON em `/openapi/v1.json`. [Geração de documentos OpenAPI](https://learn.microsoft.com/pt-br/aspnet/core/fundamentals/openapi/aspnetcore-openapi?view=aspnetcore-10.0)

As bibliotecas de produção estão preparadas para receber código nas próximas etapas. Os projetos de teste usam xUnit e o adaptador do VSTest para descoberta e execução via `dotnet test`. Os testes de comportamento serão adicionados junto aos fluxos que verificam.
