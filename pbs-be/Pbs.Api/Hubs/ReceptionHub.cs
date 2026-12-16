using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Pbs.Api.Hubs;

// API_ID: HUB-01
[Authorize(Roles = "BARBER,STAFF,BRANCH_MANAGER,ADMIN")]
public sealed class ReceptionHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? Context.User?.FindFirstValue("sub");
        if (!string.IsNullOrWhiteSpace(userId))
            await Groups.AddToGroupAsync(Context.ConnectionId, $"user:{userId}");

        var branchId = Context.User?.FindFirstValue("branchId");
        if (!string.IsNullOrWhiteSpace(branchId))
            await Groups.AddToGroupAsync(Context.ConnectionId, $"branch:{branchId}");

        await base.OnConnectedAsync();
    }

    public async Task JoinBranch(int branchId)
    {
        var role = Context.User?.FindFirstValue(ClaimTypes.Role);
        if (role != "ADMIN")
            throw new HubException("FORBIDDEN");

        await Groups.AddToGroupAsync(Context.ConnectionId, $"branch:{branchId}");
    }
}

public interface IReceptionNotifier
{
    Task NotifyPendingBookingCreatedAsync(int branchId, object payload, CancellationToken ct = default);
    Task NotifyBoardChangedAsync(int branchId, object payload, CancellationToken ct = default);
    Task NotifyBarberAssignedAsync(int barberId, object payload, CancellationToken ct = default);
    Task NotifyReceptionAlertAsync(int branchId, object payload, CancellationToken ct = default);
}

public sealed class SignalRReceptionNotifier(IHubContext<ReceptionHub> hub) : IReceptionNotifier
{
    public Task NotifyPendingBookingCreatedAsync(int branchId, object payload, CancellationToken ct = default) =>
        hub.Clients.Group($"branch:{branchId}").SendAsync("PendingBookingCreated", payload, ct);

    public Task NotifyBoardChangedAsync(int branchId, object payload, CancellationToken ct = default) =>
        hub.Clients.Group($"branch:{branchId}").SendAsync("ReceptionBoardChanged", payload, ct);

    public Task NotifyBarberAssignedAsync(int barberId, object payload, CancellationToken ct = default) =>
        hub.Clients.Group($"user:{barberId}").SendAsync("BarberAssigned", payload, ct);

    public Task NotifyReceptionAlertAsync(int branchId, object payload, CancellationToken ct = default) =>
        hub.Clients.Group($"branch:{branchId}").SendAsync("ReceptionAlert", payload, ct);
}
