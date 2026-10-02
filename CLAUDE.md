# PlaylistFetcher

Application de bureau à usage strictement personnel (non distribuée) : à partir du lien d'une playlist Spotify, retrouver chaque titre sur Soulseek ou YouTube, le télécharger, le taguer et le ranger.

## Stack

- **Backend** : ASP.NET Core (.NET 8+), API locale sur `127.0.0.1`, SignalR pour la progression temps réel
- **Frontend** : Angular (standalone components, signals), servi par le backend
- **Persistance** : SQLite via EF Core
- **Soulseek** : lib `Soulseek.NET`
- **YouTube** : `yt-dlp` + `ffmpeg` en sous-processus (binaires attendus dans le PATH)
- **Tags** : `TagLibSharp`
- **Tests** : xUnit côté .NET
- **Packaging** : Tauri avec backend en sidecar, en toute dernière phase seulement

## Structure cible

```
/src
  /PlaylistFetcher.Api          # endpoints, hub SignalR, composition root
  /PlaylistFetcher.Core         # modèle, interfaces, matcher, machine à états
  /PlaylistFetcher.Infrastructure
      /Spotify                  # IPlaylistSource
      /Soulseek                 # ISourceProvider
      /Youtube                  # ISourceProvider
      /Persistence              # EF Core + SQLite
      /Tagging
  /web                          # Angular
/tests
  /PlaylistFetcher.Core.Tests
```

## Abstractions clés

- `IPlaylistSource` : renvoie une liste de `Track` normalisés (titre, artistes, album, durée, ISRC). Implémentation Spotify + une implémentation d'import texte/CSV en secours.
- `ISourceProvider` : `SearchAsync(Track)` → `Candidate[]`, `DownloadAsync(Candidate)` avec progression.
- `IMatcher` : note chaque `Candidate` de 0 à 1.
- `DownloadQueue` : concurrence limitée, retry, fallback Soulseek → YouTube.

## Frontend (Angular)

```
/src/web/src
  /app
    /core        # services API, client SignalR, modèles TS, interceptors
    /layout      # shell + barre latérale
    /shared      # composants UI réutilisables (bouton, badge d'état, barre de progression)
    /features
      /import    # écran 1 : coller un lien, playlists récentes
      /queue     # écran 2 : file d'attente et tableau des titres
      /review    # écran 3 : validation manuelle des candidats
      /settings  # écran 4 : réglages
  /styles
    _tokens.scss # couleurs, typographie, espacements des maquettes
    styles.scss  # styles globaux uniquement
```

- Un composant = trois fichiers distincts : `.ts`, `.html`, `.scss`. Jamais de `template:` ni de `styles:` inline.
- Aucune logique métier dans les templates ni dans les composants : les composants affichent, les services de `/core` parlent à l'API.
- Les features ne s'importent pas entre elles ; ce qui est partagé va dans `/shared` ou `/core`.
- Couleurs et tailles uniquement via les variables de `_tokens.scss`, pas de valeurs en dur dans les composants.
- Routes en lazy loading, une par feature.
- Référence visuelle : maquettes validées (thème sombre, accent ambre, IBM Plex Sans/Mono).

## Machine à états d'un titre

`Pending → Searching → Matched → Downloading → Tagging → Done`
Sorties d'erreur : `Failed`, `NeedsReview` (score sous le seuil, validation manuelle dans l'UI).
Chaque transition est persistée : l'application doit pouvoir reprendre après un arrêt.

## Matching

Score pondéré, poids configurables :

- similarité floue titre + artiste, après normalisation (casse, accents, `feat.`, `(Remastered)`, `- Radio Edit`…)
- écart de durée (tolérance ±3 s, pénalité au-delà)
- qualité : FLAC > MP3 320 > autres
- Soulseek uniquement : slot libre, longueur de file, vitesse du pair

Le matcher est du code pur, sans I/O : il doit être couvert par des tests unitaires avec des cas réels.

## Contraintes Spotify (API modifiée en février 2026)

- OAuth **Authorization Code + PKCE**, redirect sur `http://127.0.0.1:{port}/callback`. Pas de Client Credentials.
- Lecture d'une playlist : `GET /playlists/{id}/items` (l'ancien `/tracks` n'existe plus, les champs `tracks` sont renommés `items`).
- Pas d'endpoints batch : ne pas en utiliser.
- Refresh token à durée limitée : gérer proprement la ré-authentification.
- **Inconnue levée (phase 1, testé le 2026-10-02 avec un spike console depuis supprimé, cf. historique git, app en mode développement)** : seules les playlists dont l'utilisateur est **propriétaire ou collaborateur** sont lisibles.
  - Playlist à soi (publique) : `GET /playlists/{id}` contient `items`, `GET /playlists/{id}/items` → 200 avec les titres (ISRC présent).
  - Playlist publique d'un autre utilisateur : `GET /playlists/{id}` → 200, métadonnées seules (nom, owner, sans champ `items`) ; `GET /playlists/{id}/items` → **403 Forbidden**.
  - Playlist générée par Spotify (ID en `37i9dQZF1…`, Daily Mix, « This Is »…) : `GET /playlists/{id}` → **404 Resource not found**.
  - Conséquence : pour une playlist tierce, l'utilisateur doit la copier dans ses propres playlists, sinon passer par l'import texte/CSV.
- Ne pas se fier à ses souvenirs de l'API : vérifier la doc officielle avant d'écrire un appel.

## Phases

1. **Spike Spotify** : OAuth PKCE + lecture d'une playlist à soi, puis d'une playlist tierce. Sortie console. Lever l'inconnue ci-dessus.
2. **Socle** : solution, modèle, SQLite, machine à états, UI Angular minimale (coller un lien, voir la liste des titres).
3. **YouTube** : provider `yt-dlp`, pipeline complet de bout en bout sur une source.
4. **Soulseek** : provider, matcher complet, fallback.
5. **Finition** : tagging, pochette, renommage, reprise après arrêt, écran `NeedsReview`.
6. **Packaging Tauri** (optionnel).

Ne jamais entamer une phase avant validation de la précédente.

## Règles de travail

- Avant de coder une phase : proposer un plan court et attendre la validation.
- Petits incréments, un commit par étape fonctionnelle.
- Corrections ciblées : pas de refactor hors du périmètre demandé.
- Toute logique pure (matcher, normalisation, machine à états) arrive avec ses tests ; lancer `dotnet test` avant de déclarer une étape terminée.
- En cas de doute sur une API ou une lib : le dire et vérifier, ne pas inventer.
- Réponses en français, concises.

## Configuration et secrets

- Les réglages se saisissent une seule fois dans l'écran Réglages et sont persistés localement : l'utilisateur ne doit jamais les ressaisir au redémarrage.
- Source de vérité unique côté backend : `ISettingsStore`, exposé par `GET/PUT /api/settings`. Le front ne stocke rien lui-même (pas de `localStorage`).
- Stockage : un fichier `settings.json` dans le dossier de données utilisateur de l'OS (`Environment.SpecialFolder.ApplicationData`/PlaylistFetcher), donc hors du dépôt.
- Réglages concernés : Client ID Spotify, identifiant Soulseek, dossier de destination, modèle de nommage, téléchargements simultanés, ordre de qualité, seuil de matching, tolérance de durée, repli YouTube.
- Secrets (mot de passe Soulseek, tokens OAuth Spotify) : jamais en clair dans `settings.json`. Les chiffrer avant écriture (proposer la solution adaptée à l'OS cible avant d'implémenter) et ne jamais les renvoyer au front : l'API indique seulement s'ils sont renseignés.
- Aucun secret ni token dans le dépôt.

## Contraintes de l'environnement (constatées)

- Norton Antivirus inspecte le HTTPS avec sa propre autorité racine : yt-dlp doit utiliser le magasin Windows (`--compat-options no-certifi`), ne pas désactiver la vérification des certificats.
- Norton (Data Protector) interdit à l'application de modifier ou supprimer un fichier existant du dossier Musique créé par un autre programme, mais pas d'y déposer un nouveau fichier : téléchargement et tags se font dans `%LOCALAPPDATA%\PlaylistFetcher\staging`, puis le fichier terminé est déplacé.
- Soulseek : port d'écoute 50300, aucun partage.

## Commandes

```
dotnet build
dotnet test
dotnet run --project src/PlaylistFetcher.Api
cd src/web && npm start
```
