# PlaylistFetcher

Application de bureau à usage personnel : à partir du lien d'une playlist Spotify, retrouve chaque titre sur Soulseek (ou YouTube en repli), le télécharge, le tague et le range.

## Prérequis (Windows)

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- [Node.js](https://nodejs.org) (LTS)
- `yt-dlp` et `ffmpeg` dans le `PATH` (ex. `winget install yt-dlp.yt-dlp Gyan.FFmpeg`)
- Un compte [Soulseek](https://www.slsknet.org) (gratuit, créé en se connectant une première fois avec n'importe quel couple identifiant / mot de passe libre)
- Une application Spotify (voir ci-dessous)

## Lancer

```
cd src/web && npm install && npm run build   # une fois, le build est servi par l'API
cd ../..
dotnet run --project src/PlaylistFetcher.Api
```

Puis ouvrir http://127.0.0.1:5543. Pour développer le front avec rechargement : `cd src/web && npm start`.

## Configuration (écran Réglages, une seule fois)

Les réglages sont stockés dans `%APPDATA%\PlaylistFetcher\settings.json`, hors du dépôt. Les secrets (mot de passe Soulseek, tokens Spotify) sont chiffrés avec DPAPI : ils ne fonctionnent que pour le compte Windows qui les a saisis.

### Spotify

1. Créer une application sur https://developer.spotify.com/dashboard.
2. Ajouter comme Redirect URI : `http://127.0.0.1:5543/callback`
3. Si l'application est en mode développement, ajouter son compte Spotify dans *User Management*.
4. Copier le **Client ID** dans Réglages. Aucun secret client n'est nécessaire (OAuth PKCE).

Limite de l'API Spotify : seules les playlists dont on est **propriétaire ou collaborateur** sont lisibles. Pour une playlist tierce, la copier dans ses propres playlists, ou passer par l'import texte/CSV.

### Soulseek

- Identifiant et mot de passe : écran Réglages.
- Port d'écoute : 50300 par défaut. Pour le changer, éditer `SoulseekListenPort` (1024–65535) dans `settings.json` puis redémarrer l'application. Autoriser le port dans le pare-feu Windows au premier lancement.
- Aucun partage de fichiers n'est configuré.

### Autres réglages

Dossier de destination, modèle de nommage, téléchargements simultanés, ordre de qualité, seuil de matching, tolérance de durée, repli YouTube : écran Réglages. Les poids du matcher (`MatchWeights`) ne se modifient que dans `settings.json`.

## Tests

```
dotnet test
```

## Avertissement

Outil à usage strictement personnel. Respecte les conditions d'utilisation de Spotify, de Soulseek et de YouTube, ainsi que le droit d'auteur de ton pays.
