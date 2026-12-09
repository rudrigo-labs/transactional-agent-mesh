# Gateway.Service

Serviço de borda (BFF / Edge) responsável por receber requisições HTTP dos clientes, proteger sessões contra concorrência e entregar respostas em tempo real via WebSockets.

## Responsabilidades

1. **Recepção de Mensagens (`POST /api/chat/{sessionId}`):** Valida o payload e publica `ChatMessageReceivedEvent` no RabbitMQ retornando `202 Accepted`.
2. **Controle de Concorrência Distribuído:** Utiliza `SET mesh:lock:session:{sessionId} NX` no Redis (TTL de 30s) para impedir processamento paralelo de múltiplos turnos na mesma sessão (`409 Conflict` caso já exista turno em andamento).
3. **Entrega em Tempo Real (`ChatHub`):** Consome `AgentReplyReadyEvent`, libera o lock da sessão no Redis e envia a resposta + métricas (`ToolsUsed`, `ElapsedMilliseconds`) ao grupo SignalR da sessão.
4. **Interface Web (`wwwroot/index.html`):** Cliente de demonstração com painel de cenários de teste e telemetria ao vivo das ferramentas acionadas.

## Endpoints & Hubs

| Tipo | Rota | Descrição |
|---|---|---|
| `POST` | `/api/chat/{sessionId}` | Enfileira uma nova mensagem do usuário |
| `SignalR Hub` | `/hubs/chat` | Canal WebSocket (`JoinSession`, `ReceiveAgentReply`) |
| `Static` | `/` | Interface Web de chat e telemetria |

## Configuração (`appsettings.json` / `user-secrets`)

```powershell
dotnet user-secrets init
dotnet user-secrets set "ConnectionStrings:Redis" "localhost:6379,password=sua_senha"
```
