namespace PlaylistFetcher.Core.Sources;

/// <summary>Lien qu'aucune source ne sait traiter.</summary>
public sealed class UnsupportedPlaylistLinkException(string link)
    : Exception($"Lien de playlist non reconnu : {link}");

/// <summary>La source exige une (ré)authentification de l'utilisateur.</summary>
public sealed class SourceAuthenticationRequiredException(string message) : Exception(message);

/// <summary>La playlist existe mais son contenu n'est pas lisible par l'utilisateur.</summary>
public sealed class PlaylistAccessDeniedException(string message) : Exception(message);

public sealed class PlaylistNotFoundException(string message) : Exception(message);
