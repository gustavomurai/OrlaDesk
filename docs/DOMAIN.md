# Domínio de chamados do OrlaDesk

O domínio de chamados está em `OrlaDesk.Domain.Tickets` e usa apenas tipos da biblioteca padrão do .NET. A aplicação poderá coordenar permissões, consultas e persistência em torno das regras deste núcleo.

## Entidades e invariantes

| Entidade | Dados e regras |
| --- | --- |
| `Ticket` | Título, descrição, prioridade, identificador do solicitante e identificador opcional do responsável. Nasce em `Open`, com histórico vazio e a data de atualização igual à de criação. O estado só muda por `ChangeStatus`. |
| `TicketComment` | Identificador do chamado, identificador do autor, conteúdo e data de criação. É imutável e valida seus dados na criação. O caso de uso obtém o autor da identidade autenticada e a data UTC do relógio do servidor. |
| `TicketHistoryEntry` | Evento imutável de estado, responsável ou prioridade, com sequência por chamado, horário UTC, valores anterior/novo e autor opcional para compatibilidade com registros antigos. A coleção pública é somente leitura e ordenada pela sequência. |

Cada entidade gera seu próprio `Guid`. Os identificadores de usuários também são `Guid` e são fornecidos por quem chama o domínio. `Guid.Empty` é inválido inclusive para o responsável quando informado. A ausência de responsável é representada por `null`. As FKs verificam a existência dos usuários na persistência. A aplicação deverá obter as chaves da identidade autenticada ou de uma seleção autorizada, conforme o caso de uso. [Identidade e segurança](IDENTITY.md)

Título, descrição e comentário são obrigatórios. Valores nulos, vazios ou formados apenas por espaços em branco são rejeitados. O texto é preservado como fornecido e os limites inclusive são 5 a 150 para o título, 10 a 4000 para a descrição e 1 a 2000 para o comentário. A contagem usa unidades UTF-16, conforme `string.Length` do .NET.

As prioridades são `Low`, `Medium`, `High` e `Critical`. Valores fora das enumerações são rejeitados. O domínio usa exceções de argumento para dados inválidos e `InvalidOperationException` para transições proibidas.

Os estados e as prioridades têm valores numéricos explícitos de 0 a 3 na ordem definida no domínio. Esses valores são parte do contrato de persistência.

## Transições

| Estado atual | Próximos estados permitidos |
| --- | --- |
| `Open` | `InProgress` |
| `InProgress` | `WaitingForCustomer`, `Resolved` |
| `WaitingForCustomer` | `InProgress` |
| `Resolved` | Nenhum. Estado terminal no MVP. |

Repetir o estado atual é inválido em todo o fluxo. Uma transição aceita altera o estado e a data de atualização e acrescenta uma entrada ao histórico. Falhas de validação preservam estado, datas e histórico.

As operações recebem um `DateTimeOffset` explícito e armazenam as datas em UTC. Uma transição pode compartilhar o instante da última atualização, mas deve ser posterior ou igual a ela. O chamado atribui a próxima sequência apenas às transições aceitas, preservando a ordem mesmo com horários iguais. O contador de sequência e as entradas têm mapeamento relacional. [Persistência relacional](PERSISTENCE.md)

## Comentários

`Ticket.CanAcceptComments` permite inclusão em `Open`, `InProgress` e `WaitingForCustomer`. Chamados `Resolved` preservam os comentários existentes para leitura. Cada inclusão tem seu próprio instante e preserva `Ticket.UpdatedAt` e o histórico de transições. Todos os comentários são visíveis a quem tem acesso ao chamado. Comentários são imutáveis e o MVP disponibiliza apenas comentários compartilhados. [Autorização de chamados](AUTHORIZATION.md)

## Decisões pendentes

- Definir prazos, calendário e regras de cálculo de SLA para as quatro prioridades.

## Operações de atendimento — etapa 19

`ChangeAssignee` atribui, reatribui ou remove o responsável; `ChangePriority` altera a prioridade. Ambas recebem autor não vazio e horário explícito, rejeitam dados inválidos e não geram evento nem alteram `UpdatedAt` quando o valor já é o solicitado. A elegibilidade da conta é verificada na infraestrutura, sem incorporar Identity ao domínio.

As alterações efetivas de responsável, prioridade e estado compartilham o contador existente, inclusive em horários iguais. `TicketHistoryKind` usa `StatusChanged=0`, `AssigneeChanged=1` e `PriorityChanged=2`. Os novos endpoints fornecem o autor da sessão. Eventos antigos de estado mantêm autor ausente; a assinatura anterior de `ChangeStatus` continua aceita para compatibilidade. Não se cria evento retroativo nem se inventa autoria.

`Resolved` continua terminal para estado e bloqueia novos comentários. Responsável e prioridade podem ser corrigidos após resolução; essas operações não reabrem o chamado. A abertura continua registrando autoria e horário no próprio chamado, sem acrescentar evento de abertura neste pacote.

As operações pela API exigem `Agent` ou `Admin`, incluindo perfis acumulados. [Contratos e respostas](AUTHORIZATION.md#operações-de-atendimento-e-histórico)
