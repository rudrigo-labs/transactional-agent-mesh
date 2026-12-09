# Scheduling.Domain.Service

Microsserviço detentor das regras de negócio, estado transacional e emissão de eventos de domínio de assistência técnica.

## Responsabilidades

1. **Consulta de Garantia:** Verifica o cadastro do cliente por CPF e calcula se o equipamento ainda está coberto pela garantia.
2. **Cálculo de Taxa e Agenda:** Aplica regra de isenção (R$ 0,00 dentro da garantia) ou tabela de deslocamento por equipamento (ex.: R$ 150,00 para Ar-Condicionado fora da garantia) e retorna janelas disponíveis.
3. **Agendamento Idempotente:** Exige o header `X-Idempotency-Key` no `POST /api/internal/visits/schedule`. Caso a chave já tenha sido processada, retorna o protocolo existente sem duplicar registros nem reenviar eventos.
4. **Integração Orientada a Eventos:** Publica `VisitScheduledEvent` no RabbitMQ após a persistência bem-sucedida.

## Massa de Dados Inicial (Seed)

| CPF | Cliente | Equipamento | Garantia |
|---|---|---|---|
| `11122233344` | Mariana Costa | Geladeira | Dentro da garantia |
| `55566677788` | Carlos Andrade | ArCondicionado | Fora da garantia |

## Endpoints Internos

| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/api/internal/customers/{cpf}/warranty` | Consulta status de garantia |
| `GET` | `/api/internal/visits/calculate-fee?cep=...&equipmentType=...` | Calcula taxa e horários |
| `POST` | `/api/internal/visits/schedule` | Confirma agendamento (requer `X-Idempotency-Key`) |
