# BuildingBlocks

Bibliotecas compartilhadas que padronizam contratos, mensageria e observabilidade entre todos os microsserviços da malha.

## Módulos

- **`BuildingBlocks.Contracts`:**
  - **Eventos:** `ChatMessageReceivedEvent`, `AgentReplyReadyEvent`, `VisitScheduledEvent`.
  - **DTOs:** `WarrantyStatusDto`, `VisitFeeQuoteDto`, `ScheduleVisitRequest`, `ScheduleVisitResponse`.
- **`BuildingBlocks.Messaging`:**
  - Extensão `AddMeshMessaging(...)` encapsulando a configuração do MassTransit + RabbitMQ (`ConfigureEndpoints`, serialização e credenciais).
- **`BuildingBlocks.Observability`:**
  - Extensão `AddMeshObservability(...)` configurando `ActivitySource` compartilhado (`TransactionalAgentMesh`), traces distribuídos e exportação OpenTelemetry (OTLP).
