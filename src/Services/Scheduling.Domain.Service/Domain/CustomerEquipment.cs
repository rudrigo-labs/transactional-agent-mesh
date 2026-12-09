namespace Scheduling.Domain.Service.Domain;

public sealed class CustomerEquipment
{
    public Guid Id { get; set; }
    public string Cpf { get; set; } = string.Empty;
    public string CustomerName { get; set; } = string.Empty;
    public string CustomerEmail { get; set; } = string.Empty;
    public string EquipmentType { get; set; } = string.Empty; // Geladeira, Lavadora, ArCondicionado
    public string SerialNumber { get; set; } = string.Empty;
    public DateOnly WarrantyExpiresAt { get; set; }

    public bool IsUnderWarranty(DateOnly referenceDate) => WarrantyExpiresAt >= referenceDate;
}