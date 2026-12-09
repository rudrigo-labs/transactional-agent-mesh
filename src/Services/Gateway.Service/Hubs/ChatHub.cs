using Microsoft.AspNetCore.SignalR;

namespace Gateway.Service.Hubs;

public sealed class ChatHub : Hub
{
    public async Task JoinSession(string sessionId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, sessionId);
    }
}