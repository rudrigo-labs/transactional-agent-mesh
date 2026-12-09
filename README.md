# Transactional Agent Mesh (.NET 10)

Arquitetura distribuída orientada a eventos para **agentes de IA transacionais** em **.NET 10**, projetada para operar sobre regras de negócio críticas, controle de concorrência distribuído, idempotência ponta a ponta e degradação graciosa — indo além de simples *wrappers* síncronos de LLM.

## Problema Resolvido

Agentes de IA em produção falham quando tratados apenas como chamadas HTTP diretas a um modelo:
- **Cliques duplos / rajadas de mensagens** corrompem o histórico da conversa ou disparam ações duplicadas.
- **Retries do LLM em Function Calling** podem criar registros duplicados no banco transacional.
- **Acoplamento forte ao provedor de LLM** engessa a evolução do sistema.
- **Efeitos colaterais síncronos** (envio de e-mail, notificações) aumentam a latência percebida pelo usuário.

## Topologia dos Microsserviços

| Projeto | Responsabilidade | Tecnologias |
|---|---|---|
| **`Gateway.Service`** | BFF/Edge HTTP, lock distribuído por sessão (`SET NX`), publicação de turnos e entrega em tempo real via WebSockets | ASP.NET Core .NET 10, SignalR, Redis, MassTransit |
| **`Agent.Orchestrator.Worker`** | Orquestração cognitiva, memória deslizante de conversa, invocação controlada de *Tools* e resiliência HTTP | `Microsoft.Extensions.AI`, `Google.GenAI`, Polly (`AddStandardResilienceHandler`), Redis |
| **`Scheduling.Domain.Service`** | Regras de negócio (garantia, cálculo de taxa), persistência transacional com chave de idempotência e emissão de eventos de domínio | Minimal APIs, EF Core, SQLite, MassTransit |
| **`Notification.Worker`** | Consumo assíncrono de eventos de agendamento e disparo de comprovantes HTML | .NET Worker Service, MassTransit, SMTP (Mailpit) |
| **`BuildingBlocks.*`** | Contratos imutáveis, configuração centralizada do barramento RabbitMQ e telemetria distribuída | MassTransit, OpenTelemetry |
| **`tests/Agent.Evals`** | Suíte determinística de testes comportamentais do agente (ordem de *Tools*, idempotência, falha HTTP 500) | xUnit, `IChatClient` Test Doubles |

## Fluxo Ponta a Ponta

```mermaid
sequenceDiagram
    actor U as Usuário (Browser)
    participant GW as Gateway.Service
    participant RD as Redis (Lock & Memória)
    participant MQ as RabbitMQ (MassTransit)
    participant OR as Agent.Orchestrator.Worker
    participant AI as Google Gemini (IChatClient)
    participant DM as Scheduling.Domain.Service
    participant NT as Notification.Worker

    U->>GW: POST /api/chat/{sessionId}
    GW->>RD: SET mesh:lock:session:{id} NX (TTL 30s)
    GW->>MQ: Publish ChatMessageReceivedEvent
    GW-->>U: 202 Accepted

    MQ->>OR: Consume ChatMessageReceivedEvent
    OR->>RD: Carrega histórico da sessão
    OR->>AI: GetResponseAsync (com Tools registradas)
    AI-->>OR: FunctionCall (ConsultarGarantia / CalcularTaxaEAgenda)
    OR->>DM: GET /api/internal/... (Polly Retry + Circuit Breaker)
    DM-->>OR: Dados reais do domínio
    OR->>AI: Devolve resultado da Tool (com thought_signature)
    AI-->>OR: Resposta final ao cliente

    opt Confirmação explícita do cliente
        AI-->>OR: FunctionCall (ConfirmarAgendamento + IdempotencyKey)
        OR->>DM: POST /api/internal/visits/schedule (Header X-Idempotency-Key)
        DM->>MQ: Publish VisitScheduledEvent
        MQ->>NT: Consume VisitScheduledEvent -> Envia e-mail HTML
    end

    OR->>RD: Salva histórico atualizado (janela deslizante)
    OR->>MQ: Publish AgentReplyReadyEvent
    MQ->>GW: Consume AgentReplyReadyEvent
    GW->>RD: DEL mesh:lock:session:{id}
    GW-->>U: SignalR ReceiveAgentReply (Texto + ToolsUsed + Latência)
```

## Como Executar Localmente

### Pré-requisitos
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- Docker (Redis, RabbitMQ e Mailpit)
- Chave de API gratuita do [Google AI Studio](https://aistudio.google.com)

### 1. Subir a infraestrutura compartilhada
```powershell
docker run -d --name redis-shared -p 6379:6379 redis:7-alpine --requirepass sua_senha
docker run -d --name rabbit-shared -p 5672:5672 -p 15672:15672 rabbitmq:3-management-alpine
docker run -d --name mailpit -p 1025:1025 -p 8025:8025 axllent/mailpit
```

### 2. Configurar segredos locais (`user-secrets`)
```powershell
dotnet user-secrets set "Llm:GeminiApiKey" "SUA_CHAVE_AQUI" --project src/Services/Agent.Orchestrator.Worker/Agent.Orchestrator.Worker.csproj
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=sua_senha" --project src/Services/Agent.Orchestrator.Worker/Agent.Orchestrator.Worker.csproj

dotnet user-secrets init --project src/Services/Gateway.Service/Gateway.Service.csproj
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=sua_senha" --project src/Services/Gateway.Service/Gateway.Service.csproj
```

### 3. Iniciar os 4 microsserviços
```powershell
dotnet run --project src/Services/Scheduling.Domain.Service
dotnet run --project src/Services/Notification.Worker
dotnet run --project src/Services/Agent.Orchestrator.Worker
dotnet run --project src/Services/Gateway.Service
```

### 4. Testar e Validar
- **Chat Web + Telemetria de Tools:** `http://localhost:5020` (siga o roteiro completo em [`TEST_PLAN.md`](./TEST_PLAN.md))
- **Caixa de Entrada (Mailpit):** `http://localhost:8025`
- **Painel RabbitMQ:** `http://localhost:15672` (`guest` / `guest`)
- **Testes Automatizados (Evals):** `dotnet test`
