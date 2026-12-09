namespace BuildingBlocks.Contracts.Dtos;

public sealed record WarrantyStatusResponse(
    string Cpf,
    string CustomerName,
    string CustomerEmail,
    string EquipmentType,
    string SerialNumber,
    bool IsUnderWarranty,
    DateOnly? WarrantyExpiresAt);

public sealed record VisitFeeResponse(
    string Cep,
    string EquipmentType,
    decimal FeeAmount,
    IReadOnlyList<AvailableSlotDto> AvailableSlots);

public sealed record AvailableSlotDto(
    DateOnly Date,
    string Period); // MANHA | TARDE

public sealed record ScheduleVisitRequest(
    string Cpf,
    DateOnly ScheduledDate,
    string Period);

public sealed record ScheduleVisitResponse(
    string ProtocolNumber,
    string Status,
    DateOnly ScheduledDate,
    string Period,
    decimal ChargedFee,
    bool WasIdempotentReplay);