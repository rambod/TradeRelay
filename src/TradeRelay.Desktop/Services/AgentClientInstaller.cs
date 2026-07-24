using System.Diagnostics;

namespace TradeRelay.Desktop.Services;

internal enum AgentClientKind { Codex, ClaudeCode, GeminiCli }

internal enum AgentClientInstallationState
{
    NotDetected,
    Available,
    Configured,
    AuthenticationRequired,
    PairingPending,
    Paired,
    Verifying,
    Ready,
    Experimental,
    ConfigurationStale,
    Conflict,
    UnsupportedVersion,
    BrokenInstallation,
    Error,
}

internal sealed record AgentClientStatus(
    AgentClientKind Kind,
    string DisplayName,
    AgentClientInstallationState State,
    string? Version,
    string SkillTarget,
    bool McpConfigured,
    bool SkillInstalled,
    bool IsExperimental,
    string AuthenticationInstructions,
    string? SafeError);

internal sealed record ClientProcessCommand(string Executable, IReadOnlyList<string> Arguments);
internal sealed record ClientInstallationPreview(
    AgentClientKind Kind,
    IReadOnlyList<ClientProcessCommand> Commands,
    IReadOnlyList<string> Targets);
internal sealed record ClientInstallationResult(bool Success, string Code, string Message);
internal sealed record ClientProcessResult(int ExitCode, string StandardOutput, string StandardError = "");

internal interface IClientProcessRunner
{
    string? FindExecutable(string name);
    Task<ClientProcessResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken);
}

internal interface IClientFileSystem
{
    string UserHome { get; }
    bool DirectoryExists(string path);
    bool FileExists(string path);
    void CopyOwnedDirectory(string source, string target);
    void DeleteOwnedDirectory(string target);
}

internal sealed class ClientProcessRunner : IClientProcessRunner
{
    private const int OutputLimit = 400;

    public string? FindExecutable(string name)
    {
        string extension = OperatingSystem.IsWindows() ? ".exe" : string.Empty;
        foreach (string directory in (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
                     .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            string candidate = Path.Combine(directory, name + extension);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    public async Task<ClientProcessResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken)
    {
        var info = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string argument in arguments) info.ArgumentList.Add(argument);

        using Process process = Process.Start(info) ??
            throw new InvalidOperationException("The client process could not be started.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch { }

            cancellationToken.ThrowIfCancellationRequested();
            throw new TimeoutException("The client process exceeded the safe execution timeout.");
        }
        return new ClientProcessResult(
            process.ExitCode,
            Bound(await outputTask.ConfigureAwait(false)),
            Bound(await errorTask.ConfigureAwait(false)));
    }

    private static string Bound(string value) =>
        value.Length > OutputLimit ? value[..OutputLimit] : value;
}

internal sealed class ClientFileSystem : IClientFileSystem
{
    private const string Marker = ".traderelay-owned";
    public string UserHome => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    public bool DirectoryExists(string path) => Directory.Exists(path);
    public bool FileExists(string path) => File.Exists(path);

    public void CopyOwnedDirectory(string source, string target)
    {
        if (Directory.Exists(target) && !File.Exists(Path.Combine(target, Marker)))
        {
            throw new InvalidOperationException(
                "A conflicting skill directory is not owned by TradeRelay.");
        }

        Directory.CreateDirectory(target);
        foreach (string directory in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(target, Path.GetRelativePath(source, directory)));
        }
        foreach (string file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            File.Copy(file, Path.Combine(target, Path.GetRelativePath(source, file)), true);
        }
        File.WriteAllText(
            Path.Combine(target, Marker),
            "TradeRelay-owned skill installation.\n");
    }

    public void DeleteOwnedDirectory(string target)
    {
        if (!File.Exists(Path.Combine(target, Marker)))
        {
            throw new InvalidOperationException(
                "TradeRelay will not remove a directory it does not own.");
        }
        Directory.Delete(target, true);
    }
}

internal sealed class AgentClientInstaller(
    IClientProcessRunner processes,
    IClientFileSystem files,
    AgentClientReadinessService readiness)
{
    private const string Marker = ".traderelay-owned";
    private readonly string _skillSource =
        Path.Combine(AppContext.BaseDirectory, "Skills", "traderelay-operator");

    public async Task<IReadOnlyList<AgentClientStatus>> DetectAsync(
        CancellationToken cancellationToken)
    {
        var results = new List<AgentClientStatus>();
        foreach (AgentClientKind kind in Enum.GetValues<AgentClientKind>())
        {
            ClientDefinition definition = Definition(kind);
            string target = SkillTarget(kind);
            string? executable = processes.FindExecutable(definition.Executable);
            if (executable is null)
            {
                results.Add(Status(
                    kind,
                    AgentClientInstallationState.NotDetected,
                    null,
                    target,
                    false,
                    false,
                    "CLI not found. Install the client, then run detection again."));
                continue;
            }

            try
            {
                ClientProcessResult version =
                    await processes.RunAsync(executable, ["--version"], cancellationToken)
                        .ConfigureAwait(false);
                if (version.ExitCode != 0)
                {
                    results.Add(Status(
                        kind,
                        AgentClientInstallationState.BrokenInstallation,
                        null,
                        target,
                        false,
                        false,
                        "The CLI executable was found but could not start correctly."));
                    continue;
                }

                bool conflict =
                    files.DirectoryExists(target) &&
                    !files.FileExists(Path.Combine(target, Marker));
                ClientProcessResult configured = await processes.RunAsync(
                    executable,
                    ["mcp", "get", "traderelay"],
                    cancellationToken).ConfigureAwait(false);
                bool mcpConfigured = configured.ExitCode == 0;
                bool skillInstalled = files.FileExists(Path.Combine(target, Marker));

                if (conflict || mcpConfigured && !skillInstalled)
                {
                    results.Add(Status(
                        kind,
                        AgentClientInstallationState.Conflict,
                        version.StandardOutput.Trim(),
                        target,
                        mcpConfigured,
                        skillInstalled,
                        "A traderelay entry or skill not owned by TradeRelay already exists."));
                    continue;
                }

                AgentClientInstallationState state = ResolveState(
                    kind,
                    mcpConfigured,
                    skillInstalled);
                string? safeError = mcpConfigured != skillInstalled
                    ? "The client configuration is incomplete. Use Repair after reviewing the targets."
                    : null;
                results.Add(Status(
                    kind,
                    state,
                    version.StandardOutput.Trim(),
                    target,
                    mcpConfigured,
                    skillInstalled,
                    safeError));
            }
            catch (OperationCanceledException) { throw; }
            catch
            {
                results.Add(Status(
                    kind,
                    AgentClientInstallationState.BrokenInstallation,
                    null,
                    target,
                    false,
                    false,
                    "The CLI could not be inspected safely."));
            }
        }
        return results;
    }

    public ClientInstallationPreview PreviewInstall(
        AgentClientKind kind,
        string endpoint)
    {
        ClientDefinition definition = Definition(kind);
        return new ClientInstallationPreview(
            kind,
            InstallCommands(kind, definition.Executable, endpoint),
            [_skillSource, SkillTarget(kind)]);
    }

    public ClientInstallationPreview PreviewAuthentication(AgentClientKind kind)
    {
        ClientDefinition definition = Definition(kind);
        IReadOnlyList<ClientProcessCommand> commands = kind == AgentClientKind.Codex
            ? [new ClientProcessCommand(definition.Executable, ["mcp", "login", "traderelay"])]
            : [];
        return new ClientInstallationPreview(kind, commands, [AuthenticationInstructions(kind)]);
    }

    public async Task<ClientInstallationResult> InstallAsync(
        AgentClientKind kind,
        string endpoint,
        CancellationToken cancellationToken)
    {
        ClientDefinition definition = Definition(kind);
        string? executable = processes.FindExecutable(definition.Executable);
        if (executable is null)
        {
            return new(false, "CLIENT_NOT_FOUND",
                $"{definition.DisplayName} was not found. Use the displayed recovery steps.");
        }

        string target = SkillTarget(kind);
        bool skillOwned = files.FileExists(Path.Combine(target, Marker));
        if (files.DirectoryExists(target) && !skillOwned)
        {
            return new(false, "CLIENT_CONFLICT",
                "A conflicting traderelay-operator skill exists. TradeRelay did not overwrite it.");
        }
        if (!Directory.Exists(_skillSource))
        {
            return new(false, "SKILL_NOT_AVAILABLE",
                "The packaged TradeRelay operator skill is missing.");
        }

        bool configurationAdded = false;
        bool skillCopied = false;
        try
        {
            ClientProcessResult existing = await processes.RunAsync(
                executable,
                ["mcp", "get", "traderelay"],
                cancellationToken).ConfigureAwait(false);
            if (existing.ExitCode == 0 && !skillOwned)
            {
                return new(false, "CLIENT_CONFLICT",
                    "A conflicting traderelay MCP entry already exists. TradeRelay did not change it.");
            }
            if (existing.ExitCode == 0)
            {
                ClientProcessResult removed = await processes.RunAsync(
                    executable,
                    RemoveArguments(kind),
                    cancellationToken).ConfigureAwait(false);
                if (removed.ExitCode != 0)
                {
                    return new(false, "CLIENT_REPAIR_FAILED",
                        "The existing TradeRelay client entry could not be removed safely.");
                }
            }

            foreach (ClientProcessCommand command in InstallCommands(kind, executable, endpoint))
            {
                bool isConfigurationCommand =
                    command.Arguments.Take(2).SequenceEqual(["mcp", "add"]);
                if (isConfigurationCommand) configurationAdded = true;
                ClientProcessResult result = await processes.RunAsync(
                    command.Executable,
                    command.Arguments,
                    cancellationToken).ConfigureAwait(false);
                if (result.ExitCode != 0)
                {
                    await RollbackAsync(kind, executable, target, configurationAdded, skillCopied)
                        .ConfigureAwait(false);
                    return new(false, "CLIENT_INSTALL_FAILED",
                        $"{definition.DisplayName} rejected an installation step. Partial TradeRelay-owned changes were rolled back.");
                }
            }

            files.CopyOwnedDirectory(_skillSource, target);
            skillCopied = true;

            ClientProcessResult verified = await processes.RunAsync(
                executable,
                ["mcp", "get", "traderelay"],
                cancellationToken).ConfigureAwait(false);
            if (verified.ExitCode != 0)
            {
                await RollbackAsync(kind, executable, target, configurationAdded, skillCopied)
                    .ConfigureAwait(false);
                return new(false, "CLIENT_VERIFY_FAILED",
                    "The client did not confirm the TradeRelay MCP entry. Partial changes were rolled back.");
            }

            return new(true, "AUTHENTICATION_REQUIRED",
                $"{definition.DisplayName} is configured and the operator skill is installed. Authenticate next; Ready is shown only after initialize, tool discovery, and get_system_status succeed.");
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            await RollbackAsync(kind, executable, target, configurationAdded, skillCopied)
                .ConfigureAwait(false);
            return new(false, "CLIENT_INSTALL_FAILED",
                "Installation could not be completed safely. Partial TradeRelay-owned changes were rolled back.");
        }
    }

    public async Task<ClientInstallationResult> AuthenticateAsync(
        AgentClientKind kind,
        CancellationToken cancellationToken)
    {
        ClientDefinition definition = Definition(kind);
        string? executable = processes.FindExecutable(definition.Executable);
        if (executable is null)
        {
            return new(false, "CLIENT_NOT_FOUND",
                $"{definition.DisplayName} was not found.");
        }

        if (kind != AgentClientKind.Codex)
        {
            return new(false, "CLIENT_INTERACTIVE_AUTH_REQUIRED",
                AuthenticationInstructions(kind));
        }

        try
        {
            ClientProcessResult result = await processes.RunAsync(
                executable,
                ["mcp", "login", "traderelay"],
                cancellationToken).ConfigureAwait(false);
            return result.ExitCode == 0
                ? new(true, "PAIRING_STARTED",
                    "Codex authentication completed. Start a Codex session and call get_system_status to verify readiness.")
                : new(false, "CLIENT_AUTH_FAILED",
                    "Codex could not complete authentication. Review the pairing request and retry.");
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            return new(false, "CLIENT_AUTH_FAILED",
                "Codex authentication could not be started safely.");
        }
    }

    public async Task<ClientInstallationResult> UninstallAsync(
        AgentClientKind kind,
        CancellationToken cancellationToken)
    {
        ClientDefinition definition = Definition(kind);
        string? executable = processes.FindExecutable(definition.Executable);
        string target = SkillTarget(kind);
        try
        {
            if (executable is not null)
            {
                ClientProcessResult removed = await processes.RunAsync(
                    executable,
                    RemoveArguments(kind),
                    cancellationToken).ConfigureAwait(false);
                if (removed.ExitCode != 0)
                {
                    return new(false, "CLIENT_UNINSTALL_FAILED",
                        "The client did not confirm removal, so the owned skill was left unchanged.");
                }
            }
            if (files.DirectoryExists(target)) files.DeleteOwnedDirectory(target);
            return new(true, "OK",
                $"TradeRelay-owned {definition.DisplayName} configuration and skill files were removed.");
        }
        catch (OperationCanceledException) { throw; }
        catch
        {
            return new(false, "CLIENT_UNINSTALL_FAILED",
                "TradeRelay stopped because the target was not clearly owned by TradeRelay.");
        }
    }

    private async Task RollbackAsync(
        AgentClientKind kind,
        string executable,
        string target,
        bool configurationAdded,
        bool skillCopied)
    {
        try
        {
            if (configurationAdded)
            {
                await processes.RunAsync(
                    executable,
                    RemoveArguments(kind),
                    CancellationToken.None).ConfigureAwait(false);
            }
        }
        catch { }

        try
        {
            if (skillCopied && files.DirectoryExists(target))
            {
                files.DeleteOwnedDirectory(target);
            }
        }
        catch { }
    }

    private AgentClientInstallationState ResolveState(
        AgentClientKind kind,
        bool mcpConfigured,
        bool skillInstalled)
    {
        if (mcpConfigured != skillInstalled)
        {
            return AgentClientInstallationState.ConfigurationStale;
        }
        if (!mcpConfigured)
        {
            return kind == AgentClientKind.GeminiCli
                ? AgentClientInstallationState.Experimental
                : AgentClientInstallationState.Available;
        }

        AgentClientReadinessSnapshot? snapshot = readiness.GetClients()
            .Where(item => ClientNameMatches(kind, item.ClientName))
            .OrderByDescending(item => item.LastVerifiedUtc)
            .FirstOrDefault();
        if (snapshot is null)
        {
            return kind == AgentClientKind.GeminiCli
                ? AgentClientInstallationState.Experimental
                : AgentClientInstallationState.AuthenticationRequired;
        }

        return snapshot.State switch
        {
            AgentClientReadinessState.PairingPending => AgentClientInstallationState.PairingPending,
            AgentClientReadinessState.Paired => AgentClientInstallationState.Paired,
            AgentClientReadinessState.Verifying => AgentClientInstallationState.Verifying,
            AgentClientReadinessState.Ready => AgentClientInstallationState.Ready,
            AgentClientReadinessState.Expired => AgentClientInstallationState.AuthenticationRequired,
            AgentClientReadinessState.Revoked => AgentClientInstallationState.AuthenticationRequired,
            AgentClientReadinessState.Degraded => AgentClientInstallationState.ConfigurationStale,
            _ => AgentClientInstallationState.AuthenticationRequired,
        };
    }

    private AgentClientStatus Status(
        AgentClientKind kind,
        AgentClientInstallationState state,
        string? version,
        string target,
        bool mcpConfigured,
        bool skillInstalled,
        string? safeError) =>
        new(
            kind,
            Definition(kind).DisplayName,
            state,
            version,
            target,
            mcpConfigured,
            skillInstalled,
            kind == AgentClientKind.GeminiCli,
            AuthenticationInstructions(kind),
            safeError);

    private IReadOnlyList<ClientProcessCommand> InstallCommands(
        AgentClientKind kind,
        string executable,
        string endpoint) => kind switch
        {
            AgentClientKind.Codex =>
            [
                new(executable, ["mcp", "add", "traderelay", "--url", endpoint]),
        ],
            AgentClientKind.ClaudeCode =>
            [
                new(executable, ["mcp", "add", "--transport", "http", "--scope", "user", "traderelay", endpoint]),
        ],
            AgentClientKind.GeminiCli =>
            [
                new(executable, ["mcp", "add", "--transport", "http", "--scope", "user", "traderelay", endpoint]),
            new(executable, ["skills", "install", _skillSource]),
        ],
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    private static IReadOnlyList<string> RemoveArguments(AgentClientKind kind) =>
        kind switch
        {
            AgentClientKind.Codex => ["mcp", "remove", "traderelay"],
            AgentClientKind.ClaudeCode => ["mcp", "remove", "--scope", "user", "traderelay"],
            AgentClientKind.GeminiCli => ["mcp", "remove", "--scope", "user", "traderelay"],
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    private string SkillTarget(AgentClientKind kind) => kind switch
    {
        AgentClientKind.Codex =>
            Path.Combine(files.UserHome, ".agents", "skills", "traderelay-operator"),
        AgentClientKind.ClaudeCode =>
            Path.Combine(files.UserHome, ".claude", "skills", "traderelay-operator"),
        AgentClientKind.GeminiCli =>
            Path.Combine(files.UserHome, ".gemini", "skills", "traderelay-operator"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private static string AuthenticationInstructions(AgentClientKind kind) =>
        kind switch
        {
            AgentClientKind.Codex =>
                "Run codex mcp login traderelay. Approve the browser request in TradeRelay.",
            AgentClientKind.ClaudeCode =>
                "Open Claude Code, run /mcp, choose traderelay, and complete browser authentication.",
            AgentClientKind.GeminiCli =>
                "Experimental: open Gemini CLI, run /mcp auth traderelay, and complete pairing.",
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };

    private static bool ClientNameMatches(AgentClientKind kind, string value) =>
        kind switch
        {
            AgentClientKind.Codex =>
                value.Contains("codex", StringComparison.OrdinalIgnoreCase),
            AgentClientKind.ClaudeCode =>
                value.Contains("claude", StringComparison.OrdinalIgnoreCase),
            AgentClientKind.GeminiCli =>
                value.Contains("gemini", StringComparison.OrdinalIgnoreCase),
            _ => false,
        };

    private static ClientDefinition Definition(AgentClientKind kind) => kind switch
    {
        AgentClientKind.Codex => new("codex", "Codex"),
        AgentClientKind.ClaudeCode => new("claude", "Claude Code"),
        AgentClientKind.GeminiCli => new("gemini", "Gemini CLI"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    private sealed record ClientDefinition(string Executable, string DisplayName);
}
