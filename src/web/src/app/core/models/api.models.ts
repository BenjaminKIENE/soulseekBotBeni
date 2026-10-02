// Contrats de l'API (miroir des DTO de PlaylistFetcher.Api).

export type TrackState =
  | 'Pending'
  | 'Searching'
  | 'Matched'
  | 'Downloading'
  | 'Tagging'
  | 'Done'
  | 'Failed'
  | 'NeedsReview';

export interface StateCounts {
  done: number;
  inProgress: number;
  needsReview: number;
  failed: number;
  pending: number;
}

export interface PlaylistSummary {
  id: string;
  name: string;
  importedAt: string;
  trackCount: number;
  counts: StateCounts;
}

export interface TrackDto {
  id: string;
  position: number;
  title: string;
  artists: string[];
  album: string;
  durationSeconds: number;
  isrc: string | null;
  state: TrackState;
  stateReason: string | null;
  source: string | null;
  quality: string | null;
  score: number | null;
}

export interface TrackChangedMessage {
  playlistId: string;
  track: TrackDto;
}

export interface TrackProgressMessage {
  playlistId: string;
  trackId: string;
  percent: number | null;
  /** Attente chez le pair (« En file chez le pair · 14 »), prioritaire sur le pourcentage. */
  status: string | null;
}

export interface PlaylistChangedMessage {
  playlistId: string;
}

export interface PlaylistDetail {
  id: string;
  name: string;
  owner: string | null;
  sourceUrl: string;
  importedAt: string;
  isPaused: boolean;
  counts: StateCounts;
  tracks: TrackDto[];
}

export interface ImportPlaylistResponse {
  playlist: PlaylistDetail;
  alreadyImported: boolean;
}

export interface AppSettings {
  spotifyClientId: string | null;
  soulseekUsername: string | null;
  destinationFolder: string | null;
  namingPattern: string;
  maxConcurrentDownloads: number;
  qualityOrder: string[];
  matchThreshold: number;
  durationToleranceSeconds: number;
  youtubeFallback: boolean;
  matchWeights: { text: number; duration: number; quality: number };
}

export interface SettingsResponse {
  settings: AppSettings;
  hasSoulseekPassword: boolean;
  spotifyConnected: boolean;
  defaultDestinationFolder: string;
}

export interface ToolStatus {
  name: string;
  found: boolean;
  version: string | null;
}

export interface ReviewCandidateDto {
  index: number;
  source: string;
  title: string;
  context: string | null;
  fileName: string;
  durationSeconds: number | null;
  qualityLabel: string;
  peerUsername: string | null;
  hasFreeSlot: boolean | null;
  queueLength: number | null;
  uploadSpeed: number | null;
  score: number;
  notes: string[];
  previewUrl: string | null;
}

export interface ReviewItemDto {
  trackId: string;
  playlistId: string;
  playlistName: string;
  title: string;
  artists: string[];
  album: string;
  durationSeconds: number;
  isrc: string | null;
  stateReason: string | null;
  threshold: number;
  candidates: ReviewCandidateDto[];
}

export interface RetagResult {
  updated: number;
  retagged: number;
  errors: string[];
}

export type SoulseekConnectionState =
  | 'NotConfigured'
  | 'Connecting'
  | 'Connected'
  | 'Disconnected'
  | 'LoginRejected'
  | 'Error';

export interface SoulseekStatus {
  state: SoulseekConnectionState;
  username: string | null;
  message: string | null;
}

export interface SpotifyStatus {
  clientIdConfigured: boolean;
  connected: boolean;
  displayName: string | null;
  redirectUri: string;
}
