using System.Collections.Concurrent;

namespace TradeRelay.Desktop.Services;

internal enum AgentClientReadinessState
{
    AuthenticationRequired,
    PairingPending,
    Paired,
    Verifying,
    Ready,
    Expired,
    Revoked,
    Degraded,
}

internal sealed record AgentClientReadinessSnapshot(
    string ClientId,
    string ClientName,
    AgentClientReadinessState State,
    bool Initialized,
    bool ToolsDiscovered,
    bool SystemStatusVerified,
    DateTimeOffset? LastVerifiedUtc,
    string? SafeError);

internal sealed class AgentClientReadinessService(TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<string, AgentClientReadinessSnapshot> _clients =
        new(StringComparer.Ordinal);

    public event EventHandler<AgentClientReadinessSnapshot>? Changed;

    public IReadOnlyList<AgentClientReadinessSnapshot> GetClients() =>
        _clients.Values
            .OrderBy(client => client.ClientName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

    public AgentClientReadinessSnapshot? GetClient(string clientId) =>
        _clients.GetValueOrDefault(clientId);

    public void Register(string clientId, string clientName)
    {
        AgentClientReadinessSnapshot snapshot = _clients.AddOrUpdate(
            clientId,
            _ => new AgentClientReadinessSnapshot(
                clientId,
                clientName,
                AgentClientReadinessState.AuthenticationRequired,
                Initialized: false,
                ToolsDiscovered: false,
                SystemStatusVerified: false,
                LastVerifiedUtc: null,
                SafeError: null),
            (_, current) => current with { ClientName = clientName });
        Changed?.Invoke(this, snapshot);
    }

    public void MarkPairingPending(string clientId) =>
        Update(clientId, current => current with
        {
            State = AgentClientReadinessState.PairingPending,
            SafeError = null,
        });

    public void MarkPaired(string clientId) =>
        Update(clientId, current => current with
        {
            State = AgentClientReadinessState.Paired,
            Initialized = false,
            ToolsDiscovered = false,
            SystemStatusVerified = false,
            LastVerifiedUtc = null,
            SafeError = null,
        });

    public void MarkInitialized(string clientId) =>
        Update(clientId, current => current with
        {
            State = current.SystemStatusVerified
                ? AgentClientReadinessState.Ready
                : AgentClientReadinessState.Verifying,
            Initialized = true,
            SafeError = null,
        });

    public void MarkToolsDiscovered(string clientId) =>
        Update(clientId, current => current with
        {
            State = current.SystemStatusVerified
                ? AgentClientReadinessState.Ready
                : AgentClientReadinessState.Verifying,
            ToolsDiscovered = true,
            SafeError = null,
        });

    public void MarkSystemStatusVerified(string clientId) =>
        Update(clientId, current => current with
        {
            State = current.Initialized && current.ToolsDiscovered
                ? AgentClientReadinessState.Ready
                : AgentClientReadinessState.Verifying,
            SystemStatusVerified = true,
            LastVerifiedUtc = timeProvider.GetUtcNow(),
            SafeError = null,
        });

    public void MarkExpired(string clientId) =>
        Update(clientId, current => current with
        {
            State = AgentClientReadinessState.Expired,
            SafeError = "The pairing request expired. Start authentication again.",
        });

    public void MarkRevoked(string clientId) =>
        Update(clientId, current => current with
        {
            State = AgentClientReadinessState.Revoked,
            Initialized = false,
            ToolsDiscovered = false,
            SystemStatusVerified = false,
            LastVerifiedUtc = null,
            SafeError = "Access was revoked. Re-pair this client to reconnect.",
        });

    public void InvalidateActiveConnections(string reason)
    {
        foreach (string clientId in _clients.Keys)
        {
            Update(clientId, current => current.State == AgentClientReadinessState.Revoked
                ? current
                : current with
                {
                    State = AgentClientReadinessState.Paired,
                    Initialized = false,
                    ToolsDiscovered = false,
                    SystemStatusVerified = false,
                    LastVerifiedUtc = null,
                    SafeError = reason,
                });
        }
    }

    private void Update(
        string clientId,
        Func<AgentClientReadinessSnapshot, AgentClientReadinessSnapshot> update)
    {
        AgentClientReadinessSnapshot? updated = null;
        _clients.AddOrUpdate(
            clientId,
            _ =>
            {
                updated = new AgentClientReadinessSnapshot(
                    clientId,
                    "Local MCP client",
                    AgentClientReadinessState.AuthenticationRequired,
                    Initialized: false,
                    ToolsDiscovered: false,
                    SystemStatusVerified: false,
                    LastVerifiedUtc: null,
                    SafeError: null);
                updated = update(updated);
                return updated;
            },
            (_, current) =>
            {
                updated = update(current);
                return updated;
            });

        Changed?.Invoke(this, updated!);
    }
}
