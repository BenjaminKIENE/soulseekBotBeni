using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using PlaylistFetcher.Core.Model;
using PlaylistFetcher.Core.Pipeline;
using TagLib;

namespace PlaylistFetcher.Infrastructure.Tagging;

/// <summary>
/// Tags via TagLibSharp 2.3.0 (FLAC, MP3, M4A, Ogg/Opus, WAV…) : titre, artistes, artistes de l'album, album, année,
/// pistes et disque, ISRC, pochette. Les champs non gérés ici (genre, commentaire…) sont laissés tels quels.
/// </summary>
public sealed class TagLibTagWriter(IHttpClientFactory httpFactory, ILogger<TagLibTagWriter> logger) : ITagWriter
{
    public const string HttpClientName = "covers";

    /// <summary>Une pochette par album : téléchargée une fois pour tous ses titres.</summary>
    private readonly ConcurrentDictionary<string, Lazy<Task<byte[]?>>> _covers = new();

    public async Task WriteAsync(string filePath, Track metadata, CancellationToken ct)
    {
        var cover = metadata.CoverUrl is { } url ? await GetCoverAsync(url, ct) : null;
        await Task.Run(() => Write(filePath, metadata, cover), ct);
    }

    private static void Write(string filePath, Track metadata, byte[]? cover)
    {
        using var file = TagLib.File.Create(filePath);
        var tag = file.Tag;

        tag.Title = metadata.Title;
        tag.Performers = [.. metadata.Artists];
        tag.AlbumArtists = metadata.AlbumArtists.Count > 0 ? [.. metadata.AlbumArtists] : [.. metadata.Artists.Take(1)];
        tag.Album = metadata.Album;
        tag.Year = (uint)(metadata.Year ?? 0);
        tag.Track = (uint)(metadata.TrackNumber ?? 0);
        tag.Disc = (uint)(metadata.DiscNumber ?? 0);
        if (metadata.Isrc is not null)
            tag.ISRC = metadata.Isrc;

        if (cover is not null)
        {
            tag.Pictures =
            [
                new Picture(new ByteVector(cover))
                {
                    Type = PictureType.FrontCover,
                    MimeType = "image/jpeg",
                    Description = "Cover",
                },
            ];
        }

        file.Save();
    }

    private async Task<byte[]?> GetCoverAsync(string url, CancellationToken ct)
    {
        var lazy = _covers.GetOrAdd(url, u => new Lazy<Task<byte[]?>>(() => DownloadCoverAsync(u)));
        var cover = await lazy.Value.WaitAsync(ct);
        if (cover is null)
            _covers.TryRemove(url, out _); // échec : nouvel essai au prochain titre
        return cover;
    }

    private async Task<byte[]?> DownloadCoverAsync(string url)
    {
        try
        {
            var http = httpFactory.CreateClient(HttpClientName);
            return await http.GetByteArrayAsync(url);
        }
        catch (HttpRequestException ex)
        {
            logger.LogWarning(ex, "Pochette indisponible : {Url}", url);
            return null;
        }
    }
}
