# Diretrizes de desenvolvimento do OrlaDesk

## Escopo e comunicação

- Consulte `PLAN.md` e `PROGRESS.md` antes de iniciar uma tarefa. Trabalhe dentro do escopo aprovado e registre decisões em aberto no plano quando afetarem a implementação.
- Escreva documentação em português brasileiro e use inglês para identificadores de código.
- Use exclusivamente dados fictícios em demonstrações, testes e exemplos. Mantenha as melhorias posteriores fora do MVP até que sejam priorizadas.
- Preserve alterações existentes do desenvolvedor. Mantenha este arquivo estável, sincronize o plano quando houver mudanças de escopo ou decisões e atualize o progresso ao final de cada tarefa.

## Arquitetura e qualidade

- Mantenha um monólito em camadas. A API cuida dos contratos HTTP e da autenticação e autorização das requisições. A aplicação coordena os casos de uso. O domínio concentra as regras de negócio. A infraestrutura implementa persistência e integrações técnicas.
- Mantenha o domínio independente de HTTP, EF Core e ASP.NET Core Identity. Centralize regras de transição e SLA para que sejam aplicadas de forma consistente.
- Prefira código legível e soluções diretas. Use EF Core e LINQ para persistência e consultas. Adicione abstrações ou dependências quando houver uma necessidade concreta.
- Valide entradas no servidor. Trate erros de forma consistente e preserve a integridade dos dados nas operações que alteram chamados e histórico.
- Mantenha a interface responsiva e acessível. Inclua navegação por teclado, foco visível e rótulos claros nos fluxos do MVP.

## Segurança

- Use ASP.NET Core Identity para gerenciar identidades. Aplique autorização no servidor em cada operação protegida, considerando o perfil e o acesso ao chamado quando pertinente.
- Mantenha segredos e configurações locais sensíveis fora do Git. Use exemplos versionáveis com valores fictícios e registre no README as formas de configuração adotadas.
- Evite registrar senhas, tokens e dados sensíveis em logs, erros e documentação.

## Testes e economia de contexto

- Use xUnit para testar regras de domínio como transições, expediente e pausa e retomada de SLA. Controle o horário nos testes para torná-los determinísticos.
- Use banco relacional nos testes de integração. Cubra os fluxos críticos da API, a autorização e as operações de persistência afetadas pela tarefa.
- Execute as verificações pertinentes e registre o que foi executado, o resultado e eventuais limitações. Diferencie verificações executadas de validações pendentes.
- Leia primeiro os arquivos diretamente relacionados à tarefa, mantenha as alterações focadas e evite repetir contexto entre estes documentos.
