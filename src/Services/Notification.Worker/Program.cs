using BuildingBlocks.Messaging;
using BuildingBlocks.Observability;
using Notification.Worker.Consumers;

var builder = Host.CreateApplicationBuilder(args);

builder.AddMeshObservability("notification-worker");

builder.Services.AddMeshMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<VisitScheduledConsumer>();
});

var host = builder.Build();
host.Run();