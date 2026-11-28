# Identidade e segurança do OrlaDesk

O ASP.NET Core Identity gerencia usuários, perfis e senhas. A entidade `ApplicationUser` usa `Guid` e reside na infraestrutura. O `OrlaDeskDbContext` integra as tabelas do Identity aos chamados, mantendo no domínio apenas as referências `Guid`. O provedor `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 10.0.15 acompanha as versões da stack .NET e EF Core adotadas. [Modelo do Identity no ASP.NET Core 10](https://learn.microsoft.com/pt-br/aspnet/core/security/authentication/customize-identity-model?view=aspnetcore-10.0)

## Perfis e limites da etapa

A migration insere os perfis `Requester` (solicitante), `Agent` (atendente) e `Admin` (administrador), com identificadores estáveis e sem contas iniciais. A política `ManageRoles` exige um principal autenticado no perfil `Admin`. Os perfis são obtidos pelo Identity no servidor. O futuro cadastro público deverá atribuir somente `Requester` no servidor, sem campo de perfil na entrada. A promoção para `Agent` ou `Admin` exigirá um fluxo administrativo com essa política. O provisionamento do primeiro administrador e a matriz de acesso a cada chamado serão definidos nas etapas de autenticação e autorização.

Esta etapa configura os serviços, os esquemas de cookie e a política administrativa. Pendem os endpoints de cadastro, confirmação, login, logout, recuperação e gestão de perfis. A origem e a autorização do usuário deverão ser validadas em cada operação protegida.

## Senha, e-mail e bloqueio

- Senhas exigem 15 caracteres. A configuração privilegia comprimento e permite frases-senha sem regras de composição. O hash usa o mecanismo padrão do Identity.
- O Identity exige e-mail único e confirmado para entrada. O índice único sobre o e-mail normalizado também protege gravações concorrentes. A confirmação será implementada no fluxo de cadastro, com entrega do código de verificação.
- Contas novas aceitam bloqueio temporário de 15 minutos após cinco falhas. O futuro endpoint de login deverá contar erros com `lockoutOnFailure: true` e tratar as respostas de modo a evitar enumeração de contas. A política de limite por origem e a entrega de e-mail ainda precisam ser definidas. [Opções do Identity](https://learn.microsoft.com/pt-br/aspnet/core/security/authentication/identity-configuration?view=aspnetcore-10.0)

## Sessão React e proteção CSRF

O React e a API serão servidos sob a mesma origem HTTPS, com chamadas por caminho relativo. Em desenvolvimento, o proxy do servidor React deve preservar essa origem aparente e usar HTTPS. O navegador envia o cookie de sessão nas chamadas da aplicação. O frontend mantém em memória somente o token de requisição antiforgery.

O cookie `__Host-OrlaDesk.Session` é `HttpOnly`, `Secure` e `SameSite=Lax`, com caminho `/`, expiração de oito horas e renovação deslizante desativada. A API usa 401 e 403 para desafios e proibições. O cookie `__Host-OrlaDesk.Antiforgery` é `HttpOnly`, `Secure` e `SameSite=Strict`. A validação antiforgery de métodos que alteram estado já está registrada globalmente para Controllers.

Antes dos endpoints de sessão, implementar a entrega de token antiforgery pelo servidor e o envio em `X-CSRF-TOKEN` nas operações que alteram estado, incluindo login e logout. Renovar o token após a identidade da sessão mudar. Os fluxos autenticados deverão ter testes HTTP de cookie, resposta, autorização e rejeição CSRF. Para implantação, definir o armazenamento protegido das chaves de Data Protection. [Antiforgery no ASP.NET Core](https://learn.microsoft.com/pt-br/aspnet/core/security/anti-request-forgery?view=aspnetcore-10.0)

## Migration e dados existentes

`AddIdentity` estabelece as FKs do solicitante e do autor como obrigatórias e mantém o responsável opcional. Todas referenciam usuários do Identity com exclusão `NoAction`. Excluir um usuário referenciado fica bloqueado, preservando chamados, comentários e histórico. As tabelas do Identity ficam no esquema `dbo`. As chaves textuais compostas de logins e tokens têm componentes de até 128 caracteres para caber nos limites dos índices do SQL Server.

O upgrade funciona para um banco novo e para um banco com `InitialCreate` aplicada e sem chamados. Se houver chamados da versão anterior, a migration interrompe a atualização antes de alterar o esquema. Para esses bancos é necessário planejar um mapeamento dos identificadores existentes para contas reais e revisar um procedimento específico de atualização.

## Validação em desenvolvimento

Após a aprovação na revisão independente, o desenvolvedor confirmou manualmente que o certificado HTTPS do ASP.NET Core é válido e confiável e que a migration `20261128230232_AddIdentity` foi aplicada em `OrlaDesk_Dev`. A conferência registrou duas migrations aplicadas, nenhuma pendente, onze tabelas, os três perfis iniciais e zero usuários. O banco estava `ONLINE` com `AUTO_CLOSE` desativado. A etapa 16 aguarda commit e push. [Registro das verificações](../PROGRESS.md)
