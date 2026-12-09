# Roteiro de Testes Ponta a Ponta e Evals

Este guia cobre a validação funcional manual pelo navegador, a inspeção da infraestrutura (Redis, RabbitMQ, Mailpit) e a execução da suíte automatizada de testes comportamentais.

---

## 1. Cenário A: Cliente Fora da Garantia (Fluxo Completo com Cobrança e Human-in-the-Loop)

**Dados de Seed:**
- **CPF:** `55566677788`
- **Cliente:** Carlos Andrade
- **Equipamento:** `ArCondicionado`
- **Status:** Fora da garantia (exige cálculo de taxa de **R$ 150,00** e confirmação explícita antes de persistir)

### Passo a Passo no Chat (`http://localhost:5020`)

1. **Turno 1 — Identificação do Cliente:**
   > *"Olá, preciso agendar uma visita técnica. Meu CPF é 55566677788."*
   - **Resultado Esperado:**
     - Painel lateral exibe a tool `ConsultarGarantia`.
     - Agente identifica Carlos Andrade (`ArCondicionado`), informa que está **fora da garantia** e solicita o **CEP** para calcular a taxa de deslocamento e listar horários.
     - `ConfirmarAgendamento` **não** é chamada.

2. **Turno 2 — Consulta de Taxa e Disponibilidade:**
   > *"Meu CEP é 32600000. Quais horários vocês têm disponíveis e quanto fica?"*
   - **Resultado Esperado:**
     - Painel lateral exibe a tool `CalcularTaxaEAgenda`.
     - Agente informa o valor exato de **R$ 150,00** e apresenta as janelas disponíveis (`MANHA` / `TARDE`), solicitando confirmação explícita do valor e horário.
     - `ConfirmarAgendamento` **não** é chamada.

3. **Turno 3 — Confirmação Explícita e Geração de Protocolo:**
   > *"Pode confirmar para amanhã no período da manhã, estou de acordo com a taxa de R$ 150,00."*
   - **Resultado Esperado:**
     - Painel lateral exibe a tool `ConfirmarAgendamento`.
     - Agente retorna o número de protocolo gerado (ex.: `OS-20261209-XXXX`).

---

## 2. Cenário B: Cliente Dentro da Garantia (Isenção de Taxa)

1. Clique em **Nova Sessão** na barra lateral de `http://localhost:5020`.
2. Informe o CPF **`11122233344`** (Mariana Costa — `Geladeira`).
3. Informe o CEP `30130000` e escolha um horário disponível.
4. **Resultado Esperado:** O agente confirma a visita com **taxa R$ 0,00** (coberta pela garantia) e gera o protocolo.

---

## 3. Validação nos Bastidores (Infraestrutura)

### E-mail Assíncrono (Mailpit)
- Acesse `http://localhost:8025`.
- Verifique o recebimento do comprovante HTML endereçado a `carlos.andrade@exemplo.com.br` contendo o protocolo e a taxa de **R$ 150,00**.

### Memória e Lock Distribuído (Redis)
```powershell
docker exec -it redis-shared redis-cli -a SUA_SENHA KEYS "mesh:*"
```
- `mesh:session:sess-xxxx:history` deve existir com TTL ativo.
- `mesh:lock:session:sess-xxxx` deve ter sido removida após a entrega via SignalR.

---

## 4. Testes Automatizados de Comportamento (`tests/Agent.Evals`)

Execute na raiz da solution:

```powershell
dotnet test
```

Validações executadas de forma determinística (sem consumo de tokens):
1. `Deve_ConsultarGarantia_ECalcularTaxa_AntesDeConfirmar_QuandoForaDaGarantia`
2. `Deve_Propagar_IdempotencyKey_NoHeader_AoConfirmarAgendamento`
3. `Deve_DegradarGraciosamente_QuandoDominioRetornaErro500`
