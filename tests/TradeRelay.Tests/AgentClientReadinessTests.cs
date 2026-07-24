using TradeRelay.Desktop.Services;
using Xunit;

namespace TradeRelay.Tests;

public sealed class AgentClientReadinessTests
{
    [Fact]
    public void ReadyRequiresInitializeToolDiscoveryAndSystemStatus()
    {
        var time = new FixedTimeProvider(
            new DateTimeOffset(2026, 7, 24, 10, 0, 0, TimeSpan.Zero));
        var service = new AgentClientReadinessService(time);
        service.Register("client-1", "Codex");

        service.MarkPaired("client-1");
        Assert.Equal(
            AgentClientReadinessState.Paired,
            service.GetClient("client-1")!.State);

        service.MarkInitialized("client-1");
        service.MarkToolsDiscovered("client-1");
        Assert.Equal(
            AgentClientReadinessState.Verifying,
            service.GetClient("client-1")!.State);

        service.MarkSystemStatusVerified("client-1");
        AgentClientReadinessSnapshot ready = service.GetClient("client-1")!;
        Assert.Equal(AgentClientReadinessState.Ready, ready.State);
        Assert.True(ready.Initialized);
        Assert.True(ready.ToolsDiscovered);
        Assert.True(ready.SystemStatusVerified);
        Assert.Equal(time.GetUtcNow(), ready.LastVerifiedUtc);
    }

    [Fact]
    public void ServerRestartInvalidatesProtocolReadinessWithoutRevivingRevokedClients()
    {
        var service = new AgentClientReadinessService(TimeProvider.System);
        service.Register("ready", "Claude Code");
        service.MarkPaired("ready");
        service.MarkInitialized("ready");
        service.MarkToolsDiscovered("ready");
        service.MarkSystemStatusVerified("ready");
        service.Register("revoked", "Codex");
        service.MarkRevoked("revoked");

        service.InvalidateActiveConnections("Server restarted.");

        AgentClientReadinessSnapshot reset = service.GetClient("ready")!;
        Assert.Equal(AgentClientReadinessState.Paired, reset.State);
        Assert.False(reset.Initialized);
        Assert.False(reset.ToolsDiscovered);
        Assert.False(reset.SystemStatusVerified);
        Assert.Equal(
            AgentClientReadinessState.Revoked,
            service.GetClient("revoked")!.State);
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
