using PlaylistFetcher.Core.Model;

namespace PlaylistFetcher.Core.Pipeline;

/// <summary>Écrit les tags (et la pochette) d'un fichier audio à partir des métadonnées du titre.</summary>
public interface ITagWriter
{
    Task WriteAsync(string filePath, Track metadata, CancellationToken ct);
}
