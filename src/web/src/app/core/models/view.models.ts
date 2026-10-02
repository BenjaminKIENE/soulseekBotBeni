import { PlaylistDetail, PlaylistSummary, StateCounts, TrackDto, TrackState } from './api.models';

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
  state: TrackState;
  stateReason: string | null;
}

export interface QueueView {
  id: string;
  name: string;
  subtitle: string;
  percentDone: number;
  counts: StateCounts;
  rows: TrackRow[];
}

export function formatDuration(totalSeconds: number): string {
  const minutes = Math.floor(totalSeconds / 60);
  const seconds = totalSeconds % 60;
  return `${minutes}:${seconds.toString().padStart(2, '0')}`;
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

function toTrackRow(track: TrackDto, digits: number): TrackRow {
  return {
    id: track.id,
    number: track.position.toString().padStart(digits, '0'),
    title: track.title,
    artists: track.artists.join(', '),
    duration: formatDuration(track.durationSeconds),
    state: track.state,
    stateReason: track.stateReason,
  };
}

export function toQueueView(detail: PlaylistDetail): QueueView {
  const percent = percentDone(detail.counts);
  const digits = Math.max(2, detail.tracks.length.toString().length);
  return {
    id: detail.id,
    name: detail.name,
    subtitle: `${plural(detail.tracks.length, 'titre')} · ${plural(detail.counts.done, 'terminé')} · ${percent} %`,
    percentDone: percent,
    counts: detail.counts,
    rows: detail.tracks.map((t) => toTrackRow(t, digits)),
  };
}
