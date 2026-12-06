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

## SLA demonstrativo de resolução

O SLA usa horas úteis de segunda a sexta, das **09h às 18h em America/Sao_Paulo**, sem desconto de feriados neste recorte. A abertura inicia a contagem, inclusive em `Open`; somente as parcelas dentro do expediente são consumidas. `WaitingForCustomer` pausa, `InProgress` retoma e `Resolved` encerra. Resolver exatamente no limite cumpre a meta.

| Prioridade | Meta útil |
| --- | ---: |
| Critical | 4 horas |
| High | 8 horas |
| Medium | 16 horas |
| Low | 24 horas |

`BusinessCalendar` calcula interseções com as janelas úteis e conta semanas completas sem percorrer todos os dias. Usa as regras reais do fuso, não um deslocamento UTC fixo. `ResolutionSla` reconstrói os intervalos em sequência, retendo somente estado, tempo acumulado, prioridade e os instantes de alcance das quatro metas. Eventos com o mesmo horário são desempatados pela sequência. A matriz de transições é compartilhada com `Ticket.CanTransition`.

O consumo é a soma das interseções úteis dos intervalos em `Open`/`InProgress`. Restante = `max(meta - consumo, 0)`; atraso = `max(consumo - meta, 0)`; descumprimento ocorre somente se `consumo > meta`. Pausa e descumprimento são independentes: um chamado já vencido continua vencido ao entrar em espera, sem acumular mais consumo durante a pausa. Mudança de prioridade antes da resolução preserva o consumo e troca a meta; por isso a classificação pode mudar com a nova meta. Depois da resolução, a meta e o resultado são os da prioridade vigente na resolução, mesmo se a prioridade atual for corrigida posteriormente.

O prazo estimado de um SLA ativo e ainda não vencido adiciona o restante útil ao instante de referência. Quando a meta já foi alcançada, o instante de alcance conhecido é preservado, inclusive em espera. Em pausa antes de alcançar a meta, o prazo é nulo porque o instante de retomada é desconhecido. Em resolvidos antes do limite não se projeta uma data futura de atendimento: o prazo estimado é nulo, mas consumo, saldo não usado e cumprimento permanecem disponíveis.

Um Critical aberto sexta às 17h chega ao limite segunda às 12h. Se pausar sexta às 18h e retomar segunda às 10h, chega ao limite segunda às 13h. Uma resolução nesse instante cumpre a meta. Todos os horários desses exemplos são locais; a API retorna instantes em UTC.

Dados antigos não recebem eventos inventados. Autoria nula em um evento de estado antigo não impede o cálculo. Sequência incompleta, contagem divergente, estados incompatíveis, cadeia de prioridade inconsistente, cronologia inválida ou eventos futuros em relação à referência produzem `state=unknown`, métricas de tempo nulas e motivo explícito. A reconstrução pressupõe que alterações persistidas seguem o histórico e o contador; manipulações diretas que apaguem simultaneamente todas as evidências de uma alteração não podem ser inferidas. Não há backfill ou migration de SLA neste pacote.

## Operações de atendimento — etapa 19

`ChangeAssignee` atribui, reatribui ou remove o responsável; `ChangePriority` altera a prioridade. Ambas recebem autor não vazio e horário explícito, rejeitam dados inválidos e não geram evento nem alteram `UpdatedAt` quando o valor já é o solicitado. A elegibilidade da conta é verificada na infraestrutura, sem incorporar Identity ao domínio.

As alterações efetivas de responsável, prioridade e estado compartilham o contador existente, inclusive em horários iguais. `TicketHistoryKind` usa `StatusChanged=0`, `AssigneeChanged=1` e `PriorityChanged=2`. Os novos endpoints fornecem o autor da sessão. Eventos antigos de estado mantêm autor ausente; a assinatura anterior de `ChangeStatus` continua aceita para compatibilidade. Não se cria evento retroativo nem se inventa autoria.

`Resolved` continua terminal para estado e bloqueia novos comentários. Responsável e prioridade podem ser corrigidos após resolução; essas operações não reabrem o chamado. A abertura continua registrando autoria e horário no próprio chamado, sem acrescentar evento de abertura neste pacote.

As operações pela API exigem `Agent` ou `Admin`, incluindo perfis acumulados. [Contratos e respostas](AUTHORIZATION.md#operações-de-atendimento-e-histórico)
