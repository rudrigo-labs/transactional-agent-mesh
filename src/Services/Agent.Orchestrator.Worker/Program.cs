using Agent.Orchestrator.Worker.Clients;
using Agent.Orchestrator.Worker.Consumers;
using Agent.Orchestrator.Worker.Memory;
using Agent.Orchestrator.Worker.Services;
using Agent.Orchestrator.Worker.Tools;
using BuildingBlocks.Messaging;
using BuildingBlocks.Observability;
using Google.GenAI;
using Microsoft.Extensions.AI;
using StackExchange.Redis;

var builder = Host.CreateApplicationBuilder(args);

builder.AddMeshObservability("agent-orchestrator-worker");

// 1. Redis para histórico de sessão
var redisConnection = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnection));
builder.Services.AddSingleton<ISessionMemoryStore, RedisSessionMemoryStore>();

// 2. HttpClient tipado com Resilience Pipeline padrão (Retry + Circuit Breaker + Timeout)
var domainUrl = builder.Configuration["Services:SchedulingDomainUrl"] ?? "http://localhost:5074";
builder.Services.AddHttpClient<SchedulingDomainClient>(client =>
{
    client.BaseAddress = new Uri(domainUrl);
    client.Timeout = TimeSpan.FromSeconds(10);
})
.AddStandardResilienceHandler();

// 3. IChatClient via SDK oficial Google.GenAI (preserva thought_signature automaticamente)
var apiKey = builder.Configuration["Llm:GeminiApiKey"]
    ?? throw new InvalidOperationException("Configure Llm:GeminiApiKey via user-secrets ou appsettings.");
var modelId = builder.Configuration["Llm:GeminiModel"] ?? "gemini-2.5-flash";

var googleClient = new Client(apiKey: apiKey);
IChatClient chatClient = googleClient.AsIChatClient(modelId);

builder.Services.AddChatClient(chatClient)
    .UseFunctionInvocation();

builder.Services.AddScoped<SchedulingAgentTools>();
builder.Services.AddScoped<AgentOrchestratorService>();

// 4. MassTransit / RabbitMQ
builder.Services.AddMeshMessaging(builder.Configuration, bus =>
{
    bus.AddConsumer<ChatMessageReceivedConsumer>();
});

var host = builder.Build();
host.Run();