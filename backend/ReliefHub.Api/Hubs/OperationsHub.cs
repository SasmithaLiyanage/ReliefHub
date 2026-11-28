using Microsoft.AspNetCore.SignalR;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Api.Hubs;

public class OperationsHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, "public");

        var role = Context.User?.FindFirst("role")?.Value;
        if (!string.IsNullOrEmpty(role))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"role:{role.ToLowerInvariant()}");
        }

        var userId = Context.User?.FindFirst("sub")?.Value;
        if (!string.IsNullOrEmpty(userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");
        }

        await base.OnConnectedAsync();
    }

    public async Task JoinRoleGroup(string role)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"role:{role.ToLowerInvariant()}");
    }

    public async Task LeaveRoleGroup(string role)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"role:{role.ToLowerInvariant()}");
    }
}

public class SignalRRealtimeNotifier : IRealtimeNotifier
{
    private readonly IHubContext<OperationsHub> _hubContext;

    public SignalRRealtimeNotifier(IHubContext<OperationsHub> hubContext) => _hubContext = hubContext;

    public Task NotifyAllAsync(string eventName, object payload, CancellationToken ct = default)
        => _hubContext.Clients.All.SendAsync(eventName, payload, ct);
}
