import { PlaylistDetail, PlaylistSummary, StateCounts, TrackDto, TrackProgressMessage, TrackState } from './api.models';

export type TrackProgress = Pick<TrackProgressMessage, 'percent' | 'status'>;

// Modèles prêts à afficher : les composants n'ont aucun calcul à faire.

export interface PlaylistCard {
  id: string;
  name: string;
  trackCountLabel: string;
  percentDone: number;
  statusLabel: string;
}

export interface TrackRow {
  id: string;
  number: string;
  title: string;
  artists: string;
  duration: string;
  source: string;
  quality: string;
  score: string;
  state: TrackState;
  /** Précision affichée à côté de l'état (« 62 % », « introuvable »…). */
  stateDetail: string | null;
}

export interface QueueView {
  id: string;
  name: string;
  subtitle: string;
  percentDone: number;
  isPaused: boolean;
  canRetry: boolean;
  counts: StateCounts;
  rows: TrackRow[];
}

const EMPTY = '—';

export function formatDuration(totalSeconds: number): string {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}:${seconds.toString().padStart(2, '0')}`;
}

/** Décompte par catégorie d'affichage (même regroupement que l'API). */
export function countStates(tracks: TrackDto[]): StateCounts {
  const counts: StateCounts = { done: 0, inProgress: 0, needsReview: 0, failed: 0, pending: 0 };
  for (const track of tracks) {
    switch (track.state) {
      case 'Done':
        counts.done++;
        break;
      case 'NeedsReview':
        counts.needsReview++;
        break;
      case 'Failed':
        counts.failed++;
        break;
      case 'Pending':
        counts.pending++;
        break;
      default:
        counts.inProgress++;
    }
  }
  return counts;
}

function total(counts: StateCounts): number {
  return counts.done + counts.inProgress + counts.needsReview + counts.failed + counts.pending;
}

function percentDone(counts: StateCounts): number {
  const all = total(counts);
  return all === 0 ? 0 : Math.round((counts.done / all) * 100);
}

function plural(count: number, singular: string, pluralForm = `${singular}s`): string {
  return `${count} ${count > 1 ? pluralForm : singular}`;
}

/** Libellé d'avancement d'une playlist, comme dans la maquette « Importer ». */
function statusLabel(counts: StateCounts): string {
  const parts: string[] = [];
  if (counts.done > 0) parts.push(plural(counts.done, 'terminé'));
  if (counts.inProgress > 0) parts.push(`${counts.inProgress} en cours`);
  if (counts.needsReview > 0) parts.push(`${counts.needsReview} à vérifier`);
  if (counts.failed > 0) parts.push(plural(counts.failed, 'échec'));
  return parts.length > 0 ? parts.join(' · ') : 'En attente';
}

export function toPlaylistCard(summary: PlaylistSummary): PlaylistCard {
  return {
    id: summary.id,
    name: summary.name,
    trackCountLabel: plural(summary.trackCount, 'titre'),
    percentDone: percentDone(summary.counts),
    statusLabel: statusLabel(summary.counts),
  };
}

function stateDetail(track: TrackDto, progress: TrackProgress | undefined): string | null {
  if (track.state === 'Downloading') {
    if (progress?.status) return progress.status;
    return progress?.percent == null ? null : `${progress.percent} %`;
  }
  if (track.state === 'Failed') return track.stateReason;
  return null;
}

function toTrackRow(track: TrackDto, digits: number, progress: TrackProgress | undefined): TrackRow {
  return {
    id: track.id,
    number: track.position.toString().padStart(digits, '0'),
    title: track.title,
    artists: track.artists.join(', '),
    duration: formatDuration(track.durationSeconds),
    source: track.source ?? EMPTY,
    quality: track.quality ?? EMPTY,
    score: track.score === null ? EMPTY : track.score.toFixed(2),
    state: track.state,
    stateDetail: stateDetail(track, progress),
  };
}

/** @param progress avancement des téléchargements en cours, par identifiant de titre. */
export function toQueueView(detail: PlaylistDetail, progress: ReadonlyMap<string, TrackProgress>): QueueView {
  const counts = countStates(detail.tracks);
  const percent = percentDone(counts);
  const digits = Math.max(2, detail.tracks.length.toString().length);
  return {
    id: detail.id,
    name: detail.name,
    subtitle: `${plural(detail.tracks.length, 'titre')} · ${plural(counts.done, 'terminé')} · ${percent} %`,
    percentDone: percent,
    isPaused: detail.isPaused,
    canRetry: counts.failed + counts.needsReview > 0,
    counts,
    rows: detail.tracks.map((t) => toTrackRow(t, digits, progress.get(t.id))),
  };
}
