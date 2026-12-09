using MassTransit;
using Microsoft.EntityFrameworkCore;
using Scheduling.Domain.Service.Domain;
using System.Reflection.Emit;

namespace Scheduling.Domain.Service.Data;

public sealed class SchedulingDbContext(DbContextOptions<SchedulingDbContext> options) : DbContext(options)
{
    public DbSet<CustomerEquipment> CustomerEquipments => Set<CustomerEquipment>();
    public DbSet<ServiceVisit> ServiceVisits => Set<ServiceVisit>();
    public DbSet<ProcessedIdempotencyKey> ProcessedIdempotencyKeys => Set<ProcessedIdempotencyKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CustomerEquipment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Cpf).IsUnique();
            e.Property(x => x.Cpf).HasMaxLength(11).IsRequired();
        });

        modelBuilder.Entity<ServiceVisit>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.ProtocolNumber).IsUnique();
            e.Property(x => x.ChargedFee).HasPrecision(10, 2);
        });

        modelBuilder.Entity<ProcessedIdempotencyKey>(e =>
        {
            e.HasKey(x => x.IdempotencyKey);
            e.Property(x => x.IdempotencyKey).HasMaxLength(128);
        });
    }
}