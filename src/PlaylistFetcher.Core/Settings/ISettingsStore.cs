namespace PlaylistFetcher.Core.Settings;

/// <summary>Noms des secrets stockés chiffrés, jamais renvoyés au front.</summary>
public static class SecretNames
{
    public const string SoulseekPassword = "soulseekPassword";
    public const string SpotifyTokens = "spotifyTokens";
}

/// <summary>Source de vérité unique des réglages et secrets, persistés localement.</summary>
public interface ISettingsStore
{
    Task<AppSettings> GetAsync(CancellationToken ct);
    Task SaveAsync(AppSettings settings, CancellationToken ct);

    Task<string?> GetSecretAsync(string name, CancellationToken ct);

    /// <summary>Enregistre un secret ; <c>null</c> le supprime.</summary>
    Task SetSecretAsync(string name, string? value, CancellationToken ct);

    Task<bool> HasSecretAsync(string name, CancellationToken ct);
}
