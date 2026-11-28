# Persistência relacional do OrlaDesk

O `OrlaDeskDbContext` fica em `OrlaDesk.Infrastructure/Persistence`. Cada entidade tem uma configuração Fluent API própria. O provedor direto `Microsoft.EntityFrameworkCore.SqlServer` está fixado em **10.0.15**, patch estável compatível com `net10.0`. A restauração resolveu os pacotes EF Core transitivos na mesma versão e `Microsoft.Data.SqlClient` em 6.1.7. [Pacote oficial no NuGet](https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.SqlServer/10.0.15)

## Modelo relacional

| Tabela em `dbo` | Mapeamento e integridade |
| --- | --- |
| `Tickets` | `Id` como chave primária. Título `nvarchar(150)`, descrição `nvarchar(4000)`, prioridade e estado `int`. Solicitante obrigatório, responsável anulável, datas de criação e atualização, contador `LastHistorySequence` e token `RowVersion`. |
| `TicketComments` | `Id` como chave primária, `TicketId` obrigatório e indexado, `AuthorId` obrigatório, corpo `nvarchar(2000)` e data de criação. |
| `TicketHistoryEntries` | `Id` como chave primária, `TicketId` obrigatório, estados anterior e novo em `int`, data da transição e `Sequence` em `bigint`. O índice único `(TicketId, Sequence)` atende à busca e à ordenação do histórico por chamado. |

As chaves `Guid` usam `uniqueidentifier` e mantêm os valores gerados pelo domínio. As datas usam `datetimeoffset(7)` para preservar o deslocamento zero gravado pelo domínio e a precisão de sete casas fracionárias. Os construtores privados de materialização e os setters privados permitem reidratar os dados existentes sem gerar novos identificadores ou eventos. O EF Core acessa a lista de histórico pelo campo privado `_history`.

Comentários e histórico se relacionam com chamados por FKs obrigatórias em `TicketId`, ambas configuradas com `NoAction`. Excluir um chamado com dependentes é bloqueado pela integridade referencial. Os identificadores de solicitante, responsável e autor permanecem como `Guid`. Suas FKs serão estabelecidas na integração com ASP.NET Core Identity, na etapa 16.

## Ordem, concorrência e atomicidade

Cada transição aceita incrementa o contador do chamado e recebe a próxima sequência, a partir de 1. O contador persistido permite registrar a próxima transição mesmo com a coleção descarregada. A lista pública é uma cópia somente leitura ordenada por sequência. Consultas diretas ao histórico devem aplicar `OrderBy(entry => entry.Sequence)` após filtrar pelo chamado. Horários iguais preservam a ordem dada pela sequência.

`RowVersion` é uma propriedade sombreada, gerada pelo SQL Server e usada pelo EF Core como token de concorrência otimista. Uma transição incrementa o contador, de modo que o EF rastreie a alteração do chamado mesmo quando várias transições na mesma gravação terminam no estado e no horário originais. [Concorrência otimista no EF Core](https://learn.microsoft.com/pt-br/ef/core/saving/concurrency)

O fluxo de escrita deverá carregar o chamado com rastreamento, aplicar a operação do domínio e chamar `SaveChangesAsync` uma vez no mesmo contexto. A atualização do chamado e a inclusão do histórico participam da transação padrão do EF Core. O tratamento de conflitos pelo caso de uso fica pendente. A validação física deverá verificar se as gravações concorrentes geram conflito de `rowversion` ou colisão no índice único e confirmar o rollback integral em ambos os cenários aplicáveis. [Transações no EF Core](https://learn.microsoft.com/pt-br/ef/core/saving/transactions)

## Conexão e injeção de dependência

A API registra o contexto com escopo de requisição. A configuração é lida de `ConnectionStrings:OrlaDesk` pelos mecanismos padrão do ASP.NET Core. Para uma execução local, configure `ConnectionStrings__OrlaDesk` no ambiente do processo quando precisar usar o banco. Mantenha valores de conexão fora dos arquivos versionados.

A API pode iniciar com a chave ausente. Ao resolver o contexto, um valor ausente ou em branco produz um erro que identifica a chave exigida. A resolução de um contexto configurado não abre conexão nem inicializa o banco.

## Validação e próximos testes

Os testes desta etapa usam o provedor SQL Server para construir o modelo, validar o SQL de ordenação, exercitar a materialização com valores fictícios e conferir o rastreamento e o registro do contexto. A validação física de DDL, constraints, concorrência e transações fica pendente para SQL Server real.

Para os futuros testes físicos, usar uma instância dedicada ou autorizada de SQL Server em desenvolvimento e no CI, com uma configuração exclusiva dos testes. O fixture deverá criar um banco descartável de nome gerado por execução, aplicar o esquema aprovado e usar somente dados fictícios. O isolamento deve conferir o servidor e o nome do banco antes de preparar ou limpar recursos. A limpeza deve atingir somente o banco criado pelo próprio fixture. Usar dois contextos independentes para reproduzir concorrência e verificar a persistência atômica, inclusive após falha. O provedor dos testes físicos será o SQL Server.
