using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core.Settings;
using Soulseek;

namespace PlaylistFetcher.Infrastructure.Soulseek;

public enum SoulseekConnectionState
{
    NotConfigured,
    Connecting,
    Connected,
    Disconnected,
    LoginRejected,
    Error,
}

public sealed record SoulseekStatus(SoulseekConnectionState State, string? Username, string? Message);

public sealed class SoulseekUnavailableException(string message) : Exception(message);

/// <summary>
/// Connexion unique au réseau Soulseek (Soulseek.NET 10.0.2) : connexion au démarrage avec les identifiants
/// des réglages, reconnexion avec délai croissant après une coupure, arrêt si les identifiants sont refusés.
/// Aucun partage : les demandes de recherche, de navigation et de téléchargement des autres pairs restent sans réponse.
/// </summary>
public sealed class SoulseekSession(ISettingsStore settings, ILogger<SoulseekSession> logger) : BackgroundService
{
    /// <summary>Version mineure propre au client, exigée par le réseau (doit être supérieure à 100).</summary>
    private const int MinorVersion = 2609;

    /// <summary>Port entrant : permet aux pairs d'initier la connexion (autorisation pare-feu au premier lancement).</summary>
    public const int ListenPort = 50300;

    private static readonly TimeSpan[] ReconnectDelays =
        [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(60), TimeSpan.FromMinutes(5)];
    private static readonly TimeSpan LoginWait = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _wake = new(0);
    private readonly Lock _lock = new();
    private SoulseekClient? _client;
    private SoulseekStatus _status = new(SoulseekConnectionState.Disconnected, null, null);
    private TaskCompletionSource _loggedIn = NewLoginSignal();

    public SoulseekStatus Status
    {
        get { lock (_lock) return _status; }
    }

    /// <summary>Identifiants modifiés : se reconnecter.</summary>
    public void RequestReconnect()
    {
        lock (_lock)
            _client?.Disconnect("Identifiants modifiés.");
        _wake.Release();
    }

    /// <summary>Client connecté et authentifié ; attend la connexion en cours, au plus <see cref="LoginWait"/>.</summary>
    public async Task<ISoulseekClient> GetClientAsync(CancellationToken ct)
    {
        Task loggedIn;
        lock (_lock)
        {
            if (_client is { } client && client.State.HasFlag(SoulseekClientStates.LoggedIn))
                return client;
            if (_status.State is SoulseekConnectionState.NotConfigured or SoulseekConnectionState.LoginRejected)
                throw new SoulseekUnavailableException(_status.Message ?? "Soulseek n'est pas configuré.");
            loggedIn = _loggedIn.Task;
        }

        try
        {
            await loggedIn.WaitAsync(LoginWait, ct);
        }
        catch (TimeoutException)
        {
            throw new SoulseekUnavailableException(Status.Message ?? "Soulseek n'est pas connecté.");
        }

        lock (_lock)
            return _client ?? throw new SoulseekUnavailableException("Soulseek n'est pas connecté.");
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var failures = 0;
        while (!stoppingToken.IsCancellationRequested)
        {
            var connected = await ConnectOnceAsync(stoppingToken);
            if (connected)
            {
                failures = 0;
                await WaitForDisconnectOrWakeAsync(stoppingToken);
                continue;
            }

            // Identifiants absents ou refusés : attendre une modification des réglages.
            var state = Status.State;
            if (state is SoulseekConnectionState.NotConfigured or SoulseekConnectionState.LoginRejected)
            {
                await WaitAsync(Timeout.InfiniteTimeSpan, stoppingToken);
                continue;
            }

            var delay = ReconnectDelays[Math.Min(failures++, ReconnectDelays.Length - 1)];
            logger.LogInformation("Nouvelle tentative de connexion Soulseek dans {Delay}.", delay);
            await WaitAsync(delay, stoppingToken);
        }

        lock (_lock)
            _client?.Dispose();
    }

    private async Task<bool> ConnectOnceAsync(CancellationToken ct)
    {
        var appSettings = await settings.GetAsync(ct);
        var username = appSettings.SoulseekUsername;
        var password = await settings.GetSecretAsync(SecretNames.SoulseekPassword, ct);
        if (username is null || password is null)
        {
            SetStatus(SoulseekConnectionState.NotConfigured, username, "Renseignez l'identifiant et le mot de passe Soulseek dans les Réglages.");
            return false;
        }

        var client = new SoulseekClient(MinorVersion, new SoulseekClientOptions(
            enableListener: true,
            listenPort: ListenPort,
            enableDistributedNetwork: false,
            acceptDistributedChildren: false,
            autoAcknowledgePrivateMessages: false));

        lock (_lock)
        {
            _client?.Dispose();
            _client = client;
        }
        SetStatus(SoulseekConnectionState.Connecting, username, null);

        try
        {
            await client.ConnectAsync(username, password, ct);
            SetStatus(SoulseekConnectionState.Connected, username, null);
            logger.LogInformation("Connecté à Soulseek en tant que {Username}.", username);
            return true;
        }
        catch (LoginRejectedException ex)
        {
            SetStatus(SoulseekConnectionState.LoginRejected, username, $"Identifiants Soulseek refusés : {ex.Message}");
        }
        catch (ListenException ex)
        {
            SetStatus(SoulseekConnectionState.Error, username, $"Port {ListenPort} indisponible : {ex.Message}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Connexion Soulseek échouée.");
            SetStatus(SoulseekConnectionState.Error, username, $"Connexion Soulseek impossible : {ex.Message}");
        }
        return false;
    }

    private async Task WaitForDisconnectOrWakeAsync(CancellationToken ct)
    {
        SoulseekClient? client;
        lock (_lock)
            client = _client;
        if (client is null)
            return;

        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnDisconnected(object? sender, SoulseekClientDisconnectedEventArgs e) => disconnected.TrySetResult();
        client.Disconnected += OnDisconnected;
        try
        {
            if (!client.State.HasFlag(SoulseekClientStates.Connected))
                disconnected.TrySetResult();
            await Task.WhenAny(disconnected.Task, _wake.WaitAsync(ct));
        }
        finally
        {
            client.Disconnected -= OnDisconnected;
        }

        ct.ThrowIfCancellationRequested();
        SetStatus(SoulseekConnectionState.Disconnected, Status.Username, "Déconnecté de Soulseek.");
        logger.LogWarning("Déconnecté de Soulseek.");
    }

    private async Task WaitAsync(TimeSpan delay, CancellationToken ct)
    {
        try
        {
            await _wake.WaitAsync(delay, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
    }

    private void SetStatus(SoulseekConnectionState state, string? username, string? message)
    {
        lock (_lock)
        {
            _status = new SoulseekStatus(state, username, message);
            if (state == SoulseekConnectionState.Connected)
                _loggedIn.TrySetResult();
            else if (_loggedIn.Task.IsCompleted)
                _loggedIn = NewLoginSignal();
        }
    }

    private static TaskCompletionSource NewLoginSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}
