# Identidade e segurança do OrlaDesk

O ASP.NET Core Identity gerencia usuários, perfis e senhas. A entidade `ApplicationUser` usa `Guid` e reside na infraestrutura. O `OrlaDeskDbContext` integra as tabelas do Identity aos chamados, mantendo no domínio apenas as referências `Guid`. O provedor `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15 acompanha as versões da stack .NET e EF Core adotadas. [Modelo do Identity no ASP.NET Core 10](https://learn.microsoft.com/pt-br/aspnet/core/security/authentication/customize-identity-model?view=aspnetcore-10.0)

## Perfis e limites da etapa

A migration insere os perfis `Requester` (solicitante), `Agent` (atendente) e `Admin` (administrador), com identificadores estáveis e sem contas iniciais. O cadastro público persiste o usuário e o perfil `Requester` na mesma transação. Os DTOs rejeitam campos extras. A política `ManageRoles` exige um principal autenticado no perfil `Admin`. O fluxo administrativo de gestão de perfis continua pendente. A política `TicketRead` usa a identidade autenticada da sessão para obter o contexto de leitura de chamados. [Autorização de leitura](AUTHORIZATION.md)

## Contrato HTTP

As rotas ficam sob `/api/auth`. Os corpos são JSON. Respostas de validação e falhas usam `ProblemDetails` quando aplicável. Os Controllers exigem antiforgery em operações que alteram estado.

| Método e rota | Entrada | Resposta |
| --- | --- | --- |
| `GET /antiforgery` | — | `200` com `requestToken`. |
| `POST /register` | `email`, `password` | `202` sem corpo para cadastro válido novo ou e-mail já registrado, inclusive em caso de fila cheia. `400` para entrada inválida e `503` se o relay estiver sem configuração ou a fila estiver encerrada, para qualquer conta. |
| `POST /confirm-email` | `userId`, `token`, `password` | `204` para confirmação válida. `400` genérico para tentativas inválidas. |
| `POST /login` | `email`, `password` | `204` e cookie para sucesso. `401` genérico para credencial inválida, conta desconhecida, não confirmada ou bloqueada. `409` quando há outra sessão ativa no navegador. `503` quando as credenciais são válidas e o ticket excede os limites do armazenamento. |
| `POST /logout` | Sessão autenticada | `204`, com revogação do ticket da sessão. `401` para chamada anônima. |
| `GET /session` | Sessão autenticada | `200` com `id`, `email` e `roles`. `401` para chamada anônima. |

`GET /antiforgery` e os POSTs de cadastro, confirmação e login têm limites por IP em janelas de um minuto de 60, 10, 10 e 20 requisições, respectivamente. O excesso recebe `429`. O limite usa o endereço remoto da conexão. Na implantação atrás de proxy, configurar os proxies confiáveis antes de usar o endereço encaminhado. O rate limiter é local ao processo. As respostas de cadastro e login evitam revelar se o e-mail existe. A fila retira a entrega SMTP do tempo da requisição e a verificação de senha tem custo aproximado nos caminhos de recusa do login. A proteção por resposta e limite de requisições não implica latência idêntica entre todos os caminhos.

## Senha, e-mail e bloqueio

- Senhas exigem 15 caracteres. A configuração privilegia comprimento e permite frases-senha sem regras de composição. O hash usa o mecanismo padrão do Identity.
- O Identity exige e-mail único e confirmado para entrada. O índice único sobre o e-mail normalizado também protege gravações concorrentes. O token de confirmação é gerado e validado pelo Identity. A confirmação requer também a senha escolhida no cadastro, para que abrir a mensagem por engano não confirme uma conta iniciada por terceiro.
- Contas novas aceitam bloqueio temporário de 15 minutos após cinco falhas. O login conta erros por meio de `lockoutOnFailure: true`. Em contas pendentes, a verificação de senha para reenvio e confirmação respeita o mesmo contador do Identity. A confirmação só verifica a senha após validar o token. Um lock transacional por e-mail normalizado serializa os dois caminhos e os cadastros concorrentes. O recurso do lock usa um digest do e-mail. [Opções do Identity](https://learn.microsoft.com/pt-br/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0)

Para entregar o código, configure um relay SMTP com STARTTLS em `Identity__Email__Host`, `Identity__Email__From` e, se necessário, `Identity__Email__Port` (padrão 587) e o par `Identity__Email__Username` e `Identity__Email__Password`. Use configuração de processo ou armazenamento de segredos. O corpo do e-mail contém o identificador e o token para o formulário de confirmação.

A fila admite 64 mensagens pendentes e uma em processamento. O worker tenta enviar cada mensagem até três vezes, com timeout de 15 segundos por tentativa e intervalos de um e dois segundos. Fila cheia e falha após as retentativas mantêm o contrato genérico de cadastro. Para recuperar um envio perdido, repita o cadastro com a mesma senha de uma conta pendente e desbloqueada após o restabelecimento do serviço. O `202` informa o recebimento da solicitação. A fila fica em memória e pode perder mensagens em reinícios, lotação ou falhas permanentes. Uma retentativa pode gerar uma entrega duplicada se o relay aceitar o envio e falhar ao responder. Os avisos operacionais omitem e-mail, token e senha. Os testes usam transporte falso. A entrega por um relay real e a recuperação de senha seguem pendentes.

## Primeiro administrador

Um operador autorizado deve selecionar uma conta `Requester` existente que concluiu a confirmação de e-mail. Com a conexão do ambiente alvo já configurada no processo, execute:

```powershell
dotnet run --project src/OrlaDesk.Api -- --provision-first-admin solicitante@example.invalid
```

O comando usa o Identity para acrescentar `Admin` e atualizar o carimbo de segurança, sob uma única transação e um lock exclusivo no SQL Server. Ele recusa o provisionamento quando já existe um administrador ou a conta está ausente, não confirmada ou fora do perfil `Requester`. O operador fornece somente o e-mail da conta escolhida. A promoção requer um novo login para obter os novos privilégios.

## Sessão React e proteção CSRF

O React e a API serão servidos sob a mesma origem HTTPS, com chamadas por caminho relativo. Em desenvolvimento, o proxy do servidor React deve preservar essa origem aparente e usar HTTPS. O navegador envia o cookie de sessão nas chamadas da aplicação. O frontend mantém em memória somente o token de requisição antiforgery.

O cookie `__Host-OrlaDesk.Session` é `HttpOnly`, `Secure` e `SameSite=Lax`, com caminho `/`, expiração de oito horas e renovação deslizante desativada. A API usa 401 e 403 para desafios e proibições. O cookie `__Host-OrlaDesk.Antiforgery` é `HttpOnly`, `Secure` e `SameSite=Strict`. A validação antiforgery de métodos que alteram estado já está registrada globalmente para Controllers.

Busque o token em `GET /api/auth/antiforgery` antes da primeira operação de escrita e envie-o no cabeçalho `X-CSRF-TOKEN`. Login e logout descartam o cookie antiforgery. O cliente deve buscar um novo token após cada sucesso nesses endpoints.

Os testes HTTP verificam que cadastro, confirmação, login e logout exigem o par de token válido e cookie correspondente. Uma requisição com `Origin` externa e token sem o cookie associado recebeu `400` sem autorização CORS. O host de testes verifica a resposta do servidor e os atributos dos cookies. O comportamento de um navegador entre origens fica para a integração com o frontend. As consultas de chamados usam a sessão autenticada e dispensam o token antiforgery.

O cookie referencia um ticket em uma cache dedicada do processo, com limite de 2.048 sessões e 16 KiB por ticket serializado. Em capacidade máxima, novas sessões recebem `503` e as ativas são preservadas. A renovação respeita a expiração original. Renovação e remoção são serializadas, de modo que um ticket removido por logout não volte à cache. Uma requisição que já carregou o ticket antes do logout pode terminar. As outras sessões permanecem independentes. [Limites de cache em memória](https://learn.microsoft.com/pt-br/aspnet/core/performance/caching/memory?view=aspnetcore-10.0)

Reiniciar o processo encerra os tickets. Uma implantação com múltiplas instâncias exigirá um armazenamento de tickets compartilhado e chaves de Data Protection persistidas e protegidas. Esta etapa usa a proteção e o intervalo padrão de revalidação do carimbo do Identity. Configure o armazenamento de chaves conforme o ambiente antes da implantação. [Antiforgery no ASP.NET Core](https://learn.microsoft.com/pt-br/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)

Os testes HTTP confirmam a recusa de cookies inválidos, adulterados, expirados ou revogados e a continuidade de outra sessão após logout. Após o provisionamento do primeiro administrador, a sessão antiga mantém os perfis originais até a revalidação do carimbo. A próxima requisição que alcança essa revalidação rejeita a sessão antiga, e um novo login recebe o perfil atualizado. Os testes avançam o relógio do Identity e do cookie no host de teste, com os intervalos configurados.

Os desafios e as proibições do cookie retornam `Cache-Control: no-store` com `401` e `403`. Nos fluxos exercitados em `Production`, a captura dos logs da aplicação confirmou a ausência dos valores fictícios de senha, token de confirmação, tokens antiforgery e cookies. Configurações de logging de proxies e de implantação ficam fora dessa execução.

## Migration e dados existentes

`AddIdentity` estabelece as FKs do solicitante e do autor como obrigatórias e mantém o responsável opcional. Todas referenciam usuários do Identity com exclusão `NoAction`. Excluir um usuário referenciado fica bloqueado, preservando chamados, comentários e histórico. As tabelas do Identity ficam no esquema `dbo`. As chaves textuais compostas de logins e tokens têm componentes de até 128 caracteres para caber nos limites dos índices do SQL Server.

O upgrade funciona para um banco novo e para um banco com `InitialCreate` aplicada e sem chamados. Se houver chamados da versão anterior, a migration interrompe a atualização antes de alterar o esquema. Para esses bancos é necessário planejar um mapeamento dos identificadores existentes para contas reais e revisar um procedimento específico de atualização.

## Validação em desenvolvimento

Na etapa 16, publicada no commit `74b127c`, o desenvolvedor confirmou manualmente o certificado HTTPS do ASP.NET Core e a aplicação de `20261128230232_AddIdentity` em `OrlaDesk_Dev`. A conferência registrou duas migrations aplicadas, nenhuma pendente, onze tabelas, os três perfis iniciais e zero usuários. O banco estava `ONLINE` com `AUTO_CLOSE` desativado. [Registro das verificações](../PROGRESS.md)
