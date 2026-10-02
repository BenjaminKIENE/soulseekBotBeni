using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core.Settings;

namespace PlaylistFetcher.Infrastructure.Settings;

/// <summary>
/// settings.json dans le dossier de données utilisateur. Les secrets y sont stockés chiffrés
/// par <see cref="ISecretProtector"/>. Écriture atomique (fichier temporaire puis remplacement).
/// </summary>
public sealed class JsonSettingsStore(string path, ISecretProtector protector, ILogger<JsonSettingsStore> logger) : ISettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private readonly SemaphoreSlim _lock = new(1, 1);

    private sealed class SettingsFile
    {
        public AppSettings Settings { get; set; } = new();
        public Dictionary<string, string> Secrets { get; set; } = [];
    }

    public async Task<AppSettings> GetAsync(CancellationToken ct) =>
        (await ReadAsync(ct)).Settings;

    public Task SaveAsync(AppSettings settings, CancellationToken ct) =>
        UpdateAsync(file => file.Settings = settings, ct);

    public async Task<string?> GetSecretAsync(string name, CancellationToken ct)
    {
        var file = await ReadAsync(ct);
        if (!file.Secrets.TryGetValue(name, out var cipher))
            return null;

        try
        {
            return protector.Unprotect(cipher);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            // Fichier copié depuis une autre session ou une autre machine : le secret est à ressaisir.
            logger.LogWarning(ex, "Secret {Name} illisible, considéré comme absent.", name);
            return null;
        }
    }

    public Task SetSecretAsync(string name, string? value, CancellationToken ct) =>
        UpdateAsync(file =>
        {
            if (value is null)
                file.Secrets.Remove(name);
            else
                file.Secrets[name] = protector.Protect(value);
        }, ct);

    public async Task<bool> HasSecretAsync(string name, CancellationToken ct) =>
        await GetSecretAsync(name, ct) is not null;

    private async Task<SettingsFile> ReadAsync(CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            return await ReadUnlockedAsync(ct);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task UpdateAsync(Action<SettingsFile> change, CancellationToken ct)
    {
        await _lock.WaitAsync(ct);
        try
        {
            var file = await ReadUnlockedAsync(ct);
            change(file);

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            await using (var stream = File.Create(temp))
                await JsonSerializer.SerializeAsync(stream, file, JsonOptions, ct);
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            _lock.Release();
        }
    }

    private async Task<SettingsFile> ReadUnlockedAsync(CancellationToken ct)
    {
        if (!File.Exists(path))
            return new SettingsFile();

        await using var stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<SettingsFile>(stream, JsonOptions, ct) ?? new SettingsFile();
    }
}
