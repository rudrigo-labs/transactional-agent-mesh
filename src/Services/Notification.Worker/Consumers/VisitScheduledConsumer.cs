using System.Net.Mail;
using BuildingBlocks.Contracts.Events;
using MassTransit;

namespace Notification.Worker.Consumers;

public sealed class VisitScheduledConsumer(
    ILogger<VisitScheduledConsumer> logger,
    IConfiguration configuration) : IConsumer<VisitScheduledEvent>
{
    public async Task Consume(ConsumeContext<VisitScheduledEvent> context)
    {
        var evt = context.Message;

        logger.LogInformation(
            "Processando envio de comprovante | Protocolo: {Protocol} | Cliente: {Email}",
            evt.ProtocolNumber,
            evt.CustomerEmail);

        var smtpHost = configuration["Smtp:Host"] ?? "localhost";
        var smtpPort = configuration.GetValue<int?>("Smtp:Port") ?? 1025;
        var fromAddress = configuration["Smtp:From"] ?? "atendimento@assistencia-mesh.local";

        var feeDisplay = evt.VisitFee == 0
            ? "<strong style='color:#16a34a;'>Isento (Coberto pela Garantia)</strong>"
            : $"<strong>R$ {evt.VisitFee:N2}</strong>";

        var htmlBody = $"""
            <div style="font-family:Segoe UI,Arial,sans-serif;max-width:560px;margin:auto;border:1px solid #e2e8f0;border-radius:8px;padding:24px;">
                <h2 style="color:#0f172a;margin-top:0;">Agendamento Técnico Confirmado</h2>
                <p>Olá, <strong>{evt.CustomerName}</strong>,</p>
                <p>Sua visita técnica foi registrada com sucesso. Confira os detalhes abaixo:</p>
                <table style="width:100%;border-collapse:collapse;margin:16px 0;">
                    <tr>
                        <td style="padding:8px;border-bottom:1px solid #f1f5f9;color:#64748b;">Protocolo</td>
                        <td style="padding:8px;border-bottom:1px solid #f1f5f9;"><strong>{evt.ProtocolNumber}</strong></td>
                    </tr>
                    <tr>
                        <td style="padding:8px;border-bottom:1px solid #f1f5f9;color:#64748b;">Equipamento</td>
                        <td style="padding:8px;border-bottom:1px solid #f1f5f9;">{evt.EquipmentType}</td>
                    </tr>
                    <tr>
                        <td style="padding:8px;border-bottom:1px solid #f1f5f9;color:#64748b;">Data e Período</td>
                        <td style="padding:8px;border-bottom:1px solid #f1f5f9;">{evt.ScheduledDate:dd/MM/yyyy} — {evt.Period}</td>
                    </tr>
                    <tr>
                        <td style="padding:8px;color:#64748b;">Taxa de Visita</td>
                        <td style="padding:8px;">{feeDisplay}</td>
                    </tr>
                </table>
                <p style="font-size:12px;color:#94a3b8;margin-bottom:0;">
                    Mensagem enviada automaticamente pelo Notification.Worker via RabbitMQ.
                </p>
            </div>
            """;

        using var message = new MailMessage
        {
            From = new MailAddress(fromAddress, "Assistência Técnica"),
            Subject = $"Comprovante de Agendamento — Protocolo {evt.ProtocolNumber}",
            Body = htmlBody,
            IsBodyHtml = true
        };
        message.To.Add(evt.CustomerEmail);

        using var smtpClient = new SmtpClient(smtpHost, smtpPort)
        {
            EnableSsl = false
        };

        await smtpClient.SendMailAsync(message, context.CancellationToken);

        logger.LogInformation(
            "Comprovante entregue ao Mailpit com sucesso | Protocolo: {Protocol}",
            evt.ProtocolNumber);
    }
}