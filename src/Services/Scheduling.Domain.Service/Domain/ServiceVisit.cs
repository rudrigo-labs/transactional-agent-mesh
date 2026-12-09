namespace Scheduling.Domain.Service.Domain;

public sealed class ServiceVisit
{
    public Guid Id { get; set; }
    public string ProtocolNumber { get; set; } = string.Empty;
    public string Cpf { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string EquipmentType { get; set; } = string.Empty;
    public DateOnly ScheduledDate { get; set; }
    public string Period { get; set; } = string.Empty; // MANHA | TARDE
    public decimal ChargedFee { get; set; }
    public string Status { get; set; } = "CONFIRMED";
    public DateTimeOffset CreatedAtUtc { get; set; }
}