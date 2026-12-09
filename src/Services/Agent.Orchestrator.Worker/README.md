# Agent.Orchestrator.Worker

Worker assíncrono que atua como o núcleo cognitivo do sistema, gerenciando contexto conversacional, invocação controlada de ferramentas e resiliência nas chamadas ao domínio.

## Responsabilidades

1. **Consumo de Turnos (`ChatMessageReceivedConsumer`):** Escuta mensagens publicadas pelo `Gateway.Service` via MassTransit/RabbitMQ.
2. **Memória Deslizante de Sessão (`RedisSessionMemoryStore`):** Persiste o histórico recente da conversa no Redis com expiração automática, mantendo a janela de contexto enxuta.
3. **Orquestração LLM (`AgentOrchestratorService`):** Utiliza `IChatClient` (`Microsoft.Extensions.AI`) conectado ao SDK oficial `Google.GenAI` (`gemini-2.5-flash`) com `.UseFunctionInvocation()`, preservando automaticamente os `thought_signature` entre turnos de *Function Calling*.
4. **Injeção de Chave de Idempotência:** Gera `{sessionId}:turn-{n}` a cada turno do usuário e exige o repasse na chamada de confirmação.
5. **Resiliência HTTP:** `SchedulingDomainClient` configurado com `AddStandardResilienceHandler()` (Retry exponencial, Circuit Breaker e Timeout).

## Tools Expostas ao Modelo

- `ConsultarGarantia`: Consulta dados do cliente, equipamento e vigência de garantia por CPF.
- `CalcularTaxaEAgenda`: Calcula taxa de visita por CEP/equipamento e retorna horários disponíveis.
- `ConfirmarAgendamento`: Grava o agendamento de forma idempotente após confirmação explícita do usuário.

## Configuração (`user-secrets`)

```powershell
dotnet user-secrets set "Llm:GeminiApiKey" "SUA_CHAVE_AQUI"
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=sua_senha"
```
