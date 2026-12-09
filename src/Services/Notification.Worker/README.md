# Notification.Worker

Worker dedicado ao processamento assíncrono de notificações pós-agendamento, desacoplando o tempo de resposta do servidor SMTP da experiência conversacional do usuário.

## Responsabilidades

1. **Consumo de Eventos de Domínio (`VisitScheduledConsumer`):** Escuta `VisitScheduledEvent` publicado pelo `Scheduling.Domain.Service`.
2. **Formatação e Envio de Comprovante:** Monta o e-mail HTML com número de protocolo, equipamento, data/período agendado e valor da taxa, enviando via `MailKit` / SMTP.
3. **Tolerância a Falhas:** Beneficia-se das políticas de *retry* e fila de erro (`_error`) do MassTransit caso o servidor SMTP esteja indisponível.

## Visualização Local

Com o container **Mailpit** em execução, todos os e-mails disparados podem ser inspecionados em `http://localhost:8025`.
