using Microsoft.EntityFrameworkCore;
using Scheduling.Domain.Service.Domain;

namespace Scheduling.Domain.Service.Data;

public static class DbInitializer
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SchedulingDbContext>();

        await db.Database.EnsureCreatedAsync();

        if (await db.CustomerEquipments.AnyAsync())
            return;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        db.CustomerEquipments.AddRange(
            new CustomerEquipment
            {
                Id = Guid.NewGuid(),
                Cpf = "11122233344",
                CustomerName = "Mariana Costa",
                CustomerEmail = "mariana.costa@exemplo.com.br",
                EquipmentType = "Geladeira",
                SerialNumber = "GLD-2026-9981",
                WarrantyExpiresAt = today.AddMonths(8) // DENTRO DA GARANTIA
            },
            new CustomerEquipment
            {
                Id = Guid.NewGuid(),
                Cpf = "55566677788",
                CustomerName = "Carlos Andrade",
                CustomerEmail = "carlos.andrade@exemplo.com.br",
                EquipmentType = "ArCondicionado",
                SerialNumber = "ARC-2023-4410",
                WarrantyExpiresAt = today.AddMonths(-4) // FORA DA GARANTIA
            });

        await db.SaveChangesAsync();
    }
}