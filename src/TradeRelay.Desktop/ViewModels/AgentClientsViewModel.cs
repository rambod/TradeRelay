using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using TradeRelay.Core.Models;
using TradeRelay.Desktop.Services;

namespace TradeRelay.Desktop.ViewModels;

internal sealed partial class AgentClientsViewModel : ObservableObject, IDisposable
{
    private readonly AgentClientInstaller _installer;
    private readonly OAuthPairingService _oauth;
    private readonly LocalMcpServerHost _server;
    private readonly IUiDispatcher _dispatcher;
    private readonly AgentClientReadinessService _readiness;

    [ObservableProperty] private AgentClientStatus? _selectedClient;
    [ObservableProperty] private OAuthPairingSnapshot? _selectedPairing;
    [ObservableProperty] private OAuthClientSnapshot? _selectedOAuthClient;
    [ObservableProperty] private bool _grantTradeScope;
    [ObservableProperty] private bool _installationAcknowledged;
    [ObservableProperty] private string _preview = "Select a client and preview every command and target before installation.";
    [ObservableProperty] private string _status = "New clients pair with Read & Plan scopes. Trade scope requires explicit desktop approval.";
    [ObservableProperty] private bool _isBusy;

    public AgentClientsViewModel(
        AgentClientInstaller installer,
        OAuthPairingService oauth,
        LocalMcpServerHost server,
        IUiDispatcher dispatcher,
        AgentClientReadinessService readiness)
    {
        _installer = installer;
        _oauth = oauth;
        _server = server;
        _dispatcher = dispatcher;
        _readiness = readiness;
        _oauth.PairingChanged += OnPairingChanged; _oauth.ClientsChanged += OnClientsChanged;
        _readiness.Changed += OnReadinessChanged;
        RefreshOAuth();
        _ = DetectAsync();
    }

    public ObservableCollection<AgentClientStatus> Clients { get; } = [];
    public ObservableCollection<OAuthPairingSnapshot> PendingPairings { get; } = [];
    public ObservableCollection<OAuthClientSnapshot> PairedClients { get; } = [];
    public bool HasPendingPairing => PendingPairings.Count > 0;
    public bool CanApprovePairing => SelectedPairing?.State == OAuthPairingState.Pending;
    public bool HasTradeAuthorizedClient => PairedClients.Any(client => !client.Revoked && client.GrantedScopes.Contains(TradeRelayScopes.Trade, StringComparer.Ordinal));
    public string TradeAccessSummary => HasTradeAuthorizedClient
        ? "At least one paired agent has traderelay.trade. Desktop enablement and approvals still apply."
        : "No paired agent has traderelay.trade. Pair or re-pair a client and explicitly grant Trade before it can call write tools.";

    partial void OnSelectedClientChanged(AgentClientStatus? value) { InstallationAcknowledged = false; Preview = value is null ? "Select a client." : BuildPreview(_installer.PreviewInstall(value.Kind, _server.Snapshot.Url)); NotifyCommands(); }
    partial void OnSelectedPairingChanged(OAuthPairingSnapshot? value) { GrantTradeScope = false; OnPropertyChanged(nameof(CanApprovePairing)); ApprovePairingCommand.NotifyCanExecuteChanged(); RejectPairingCommand.NotifyCanExecuteChanged(); }
    partial void OnInstallationAcknowledgedChanged(bool value) => NotifyCommands();
    partial void OnIsBusyChanged(bool value) => NotifyCommands();

    [RelayCommand(CanExecute = nameof(CanDetect))]
    private async Task DetectAsync()
    {
        AgentClientKind? selectedKind = SelectedClient?.Kind;
        IsBusy = true;
        try
        {
            IReadOnlyList<AgentClientStatus> detected = await _installer.DetectAsync(CancellationToken.None).ConfigureAwait(false);
            _dispatcher.Post(() =>
            {
                Clients.Clear();
                foreach (AgentClientStatus client in detected) Clients.Add(client);
                SelectedClient = selectedKind is null
                    ? Clients.FirstOrDefault()
                    : Clients.FirstOrDefault(item => item.Kind == selectedKind) ??
                      Clients.FirstOrDefault();
            });
        }
        finally { _dispatcher.Post(() => IsBusy = false); }
    }

    [RelayCommand]
    private void PreviewInstall()
    {
        if (SelectedClient is null) return;
        Preview = BuildPreview(_installer.PreviewInstall(SelectedClient.Kind, _server.Snapshot.Url));
        InstallationAcknowledged = false;
    }

    [RelayCommand(CanExecute = nameof(CanInstall))]
    private async Task InstallAsync(CancellationToken cancellationToken)
    {
        if (SelectedClient is null) return;
        IsBusy = true;
        try
        {
            ClientInstallationResult result = await _installer.InstallAsync(SelectedClient.Kind, _server.Snapshot.Url, cancellationToken).ConfigureAwait(false);
            _dispatcher.Post(() => { Status = result.Message; InstallationAcknowledged = false; });
            await DetectAsync().ConfigureAwait(false);
        }
        finally { _dispatcher.Post(() => IsBusy = false); }
    }

    [RelayCommand(CanExecute = nameof(CanAuthenticate))]
    private async Task AuthenticateAsync(CancellationToken cancellationToken)
    {
        if (SelectedClient is null) return;
        IsBusy = true;
        try
        {
            ClientInstallationResult result = await _installer.AuthenticateAsync(
                SelectedClient.Kind,
                cancellationToken).ConfigureAwait(false);
            _dispatcher.Post(() => Status = result.Message);
            await DetectAsync().ConfigureAwait(false);
        }
        finally { _dispatcher.Post(() => IsBusy = false); }
    }

    [RelayCommand(CanExecute = nameof(CanUninstall))]
    private async Task UninstallAsync(CancellationToken cancellationToken)
    {
        if (SelectedClient is null) return;
        IsBusy = true;
        try
        {
            ClientInstallationResult result = await _installer.UninstallAsync(SelectedClient.Kind, cancellationToken).ConfigureAwait(false);
            _dispatcher.Post(() => Status = result.Message);
            await DetectAsync().ConfigureAwait(false);
        }
        finally { _dispatcher.Post(() => IsBusy = false); }
    }

    [RelayCommand(CanExecute = nameof(CanApprovePairing))]
    private void ApprovePairing()
    {
        if (SelectedPairing is null) return;
        Status = _oauth.Approve(SelectedPairing.PairingId, GrantTradeScope) ? $"{SelectedPairing.ClientName} pairing approved with {(GrantTradeScope ? "Read, Plan & Trade" : "Read & Plan")} scopes." : "The pairing request expired or changed.";
        RefreshOAuth();
    }

    [RelayCommand(CanExecute = nameof(CanApprovePairing))]
    private void RejectPairing()
    {
        if (SelectedPairing is null) return;
        Status = _oauth.Reject(SelectedPairing.PairingId) ? "Pairing rejected." : "The pairing request expired or changed.";
        RefreshOAuth();
    }

    [RelayCommand]
    private async Task RevokeClientAsync(CancellationToken cancellationToken)
    {
        if (SelectedOAuthClient is null) return;
        bool revoked = await _oauth.RevokeClientAsync(SelectedOAuthClient.ClientId, cancellationToken).ConfigureAwait(false);
        _dispatcher.Post(() => { Status = revoked ? "Client tokens revoked. Re-pair to grant access again." : "The client was not found."; RefreshOAuth(); });
    }

    public void Dispose()
    {
        _oauth.PairingChanged -= OnPairingChanged;
        _oauth.ClientsChanged -= OnClientsChanged;
        _readiness.Changed -= OnReadinessChanged;
    }

    private bool CanInstall() =>
        !IsBusy &&
        SelectedClient is not null &&
        InstallationAcknowledged &&
        SelectedClient.State is
            AgentClientInstallationState.Available or
            AgentClientInstallationState.AuthenticationRequired or
            AgentClientInstallationState.ConfigurationStale or
            AgentClientInstallationState.Experimental;
    private bool CanDetect() => !IsBusy;
    private bool CanAuthenticate() =>
        !IsBusy &&
        SelectedClient?.McpConfigured == true &&
        SelectedClient.State is not
            AgentClientInstallationState.Conflict and not
            AgentClientInstallationState.BrokenInstallation and not
            AgentClientInstallationState.NotDetected;
    private bool CanUninstall() =>
        !IsBusy &&
        SelectedClient is { McpConfigured: true } or { SkillInstalled: true };
    private void NotifyCommands()
    {
        InstallCommand.NotifyCanExecuteChanged();
        AuthenticateCommand.NotifyCanExecuteChanged();
        UninstallCommand.NotifyCanExecuteChanged();
        DetectCommand.NotifyCanExecuteChanged();
    }
    private void OnPairingChanged(object? sender, OAuthPairingSnapshot snapshot) => _dispatcher.Post(RefreshOAuth);
    private void OnClientsChanged(object? sender, EventArgs eventArgs) => _dispatcher.Post(RefreshOAuth);
    private void OnReadinessChanged(object? sender, AgentClientReadinessSnapshot snapshot) =>
        _dispatcher.Post(() =>
        {
            if (!IsBusy) _ = DetectAsync();
        });
    private void RefreshOAuth()
    {
        PendingPairings.Clear(); foreach (OAuthPairingSnapshot pairing in _oauth.GetPendingPairings()) PendingPairings.Add(pairing);
        PairedClients.Clear(); foreach (OAuthClientSnapshot client in _oauth.GetClients()) PairedClients.Add(client);
        SelectedPairing = PendingPairings.FirstOrDefault(); SelectedOAuthClient = PairedClients.FirstOrDefault(item => !item.Revoked) ?? PairedClients.FirstOrDefault();
        OnPropertyChanged(nameof(HasPendingPairing));
        OnPropertyChanged(nameof(HasTradeAuthorizedClient));
        OnPropertyChanged(nameof(TradeAccessSummary));
    }
    private static string BuildPreview(ClientInstallationPreview preview) => $"Commands:{Environment.NewLine}{string.Join(Environment.NewLine, preview.Commands.Select(command => $"• {command.Executable} {string.Join(' ', command.Arguments.Select(Quote))}"))}{Environment.NewLine}{Environment.NewLine}Targets:{Environment.NewLine}{string.Join(Environment.NewLine, preview.Targets.Select(target => $"• {target}"))}";
    private static string Quote(string value) => value.Any(char.IsWhiteSpace) ? $"\"{value.Replace("\"", "\\\"", StringComparison.Ordinal)}\"" : value;
}
