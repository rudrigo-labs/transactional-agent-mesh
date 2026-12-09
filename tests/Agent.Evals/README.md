# Agent.Evals

Suíte automatizada de avaliação comportamental (*Agent Evals*) construída com **xUnit** e dublês determinísticos sobre `IChatClient`.

## Objetivo

Garantir em pipeline de CI/CD — em menos de 2 segundos e sem custo de tokens — que alterações no `SystemPrompt`, nas ferramentas ou no pipeline do `Microsoft.Extensions.AI` não quebrem invariantes de negócio:

1. **`Deve_ConsultarGarantia_ECalcularTaxa_AntesDeConfirmar_QuandoForaDaGarantia`:** Prova que o agente consulta garantia e taxa antes de solicitar confirmação, sem invocar `ConfirmarAgendamento` prematuramente.
2. **`Deve_Propagar_IdempotencyKey_NoHeader_AoConfirmarAgendamento`:** Garante que a chave determinística do turno (`{sessionId}:turn-{n}`) chega intacta ao header HTTP `X-Idempotency-Key`.
3. **`Deve_DegradarGraciosamente_QuandoDominioRetornaErro500`:** Valida que falhas HTTP 500 no serviço de domínio são convertidas no contrato estruturado `SERVICO_INDISPONIVEL` sem derrubar o worker.

## Execução

```powershell
dotnet test
```
