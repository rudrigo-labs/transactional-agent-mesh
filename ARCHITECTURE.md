# Decisões de Arquitetura (ADRs)

Este documento registra as principais decisões arquiteturais do **Transactional Agent Mesh**, seus contextos e *trade-offs*.

---

## ADR-001: Desacoplamento via Mensageria entre Gateway e Orquestrador
- **Status:** Aceito
- **Contexto:** Chamadas de inferência com múltiplos passos de *Function Calling* levam entre 1,5s e 6s. Manter conexões HTTP abertas bloqueia *threads*, esgota *thread pools* sob carga e dificulta o controle de *backpressure*.
- **Decisão:** O `Gateway.Service` valida a entrada, adquire um lock distribuído no Redis (`SET NX` com TTL de 30s) e publica `ChatMessageReceivedEvent` no RabbitMQ retornando `202 Accepted`. A resposta retorna via SignalR quando `AgentReplyReadyEvent` é consumido.
- **Consequência:** Escalabilidade horizontal independente dos workers de IA e proteção contra rajadas de mensagens concorrentes na mesma sessão.

---

## ADR-002: Abstração de Modelo com `IChatClient` (`Microsoft.Extensions.AI`)
- **Status:** Aceito
- **Contexto:** Provedores de LLM evoluem rapidamente e possuem diferenças de protocolo (como o repasse obrigatório de `thought_signature` nos modelos Gemini 2.5+).
- **Decisão:** Todo o `AgentOrchestratorService` e a suíte `Agent.Evals` dependem exclusivamente da interface `IChatClient`. A troca entre modelos locais (Ollama) e nuvem (Google Gemini via `Google.GenAI`) ocorre apenas na composição da injeção de dependência (`Program.cs`).
- **Consequência:** Zero *vendor lock-in* no domínio cognitivo e execução de testes comportamentais determinísticos em CI/CD sem custo de tokens ou dependência de rede.

---

## ADR-003: Idempotência Ponta a Ponta em Ações com Efeito Colateral
- **Status:** Aceito
- **Contexto:** Modelos de linguagem podem repetir chamadas de ferramentas em cenários de ambiguidade ou *retries* de rede (*retry storms*).
- **Decisão:** O orquestrador injeta uma `IdempotencyKey` determinística por turno (`{sessionId}:turn-{n}`) no contexto e o `SchedulingDomainClient` a propaga no header `X-Idempotency-Key`. O `Scheduling.Domain.Service` verifica a chave antes de persistir ou publicar `VisitScheduledEvent`.
- **Consequência:** Garantia de *exactly-once effect* na criação de protocolos de atendimento e no disparo de comprovantes por e-mail pelo `Notification.Worker`.

---

## ADR-004: Human-in-the-Loop via Contrato de Prompt e Separação de Tools
- **Status:** Aceito
- **Contexto:** Um agente autônomo não deve gerar cobrança financeira ou reservar agenda sem consentimento explícito do usuário.
- **Decisão:** Separação estrita entre ferramentas de consulta (`ConsultarGarantia`, `CalcularTaxaEAgenda`) e escrita (`ConfirmarAgendamento`), reforçada por regras invioláveis no `SystemPrompt` e validada continuamente pelos testes automatizados em `tests/Agent.Evals`.
- **Consequência:** Governança auditável sobre ações mutáveis e eliminação de agendamentos acidentais.
