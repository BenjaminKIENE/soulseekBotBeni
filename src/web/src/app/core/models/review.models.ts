import { ReviewCandidateDto, ReviewItemDto } from './api.models';
import { formatDuration } from './view.models';

// Modèles d'affichage de l'écran « À vérifier » (maquette 3).

export interface ReviewListEntry {
  trackId: string;
  title: string;
  artists: string;
}

export interface ReviewCandidateView {
  index: number;
  score: string;
  fileName: string;
  /** « Soulseek · FLAC · 6:12 · slot libre » */
  details: string;
  /** Remarques du matcher, ou null. */
  notes: string | null;
  previewUrl: string | null;
}

export interface ReviewDetailView {
  trackId: string;
  title: string;
  artists: string;
  /** « Album : Kite Season · Durée : 4:47 · ISRC : … » */
  reference: string;
  playlistName: string;
  /** « Aucun candidat au-dessus du seuil de validation automatique (0.80) », ou la raison d'un échec. */
  message: string;
  candidateCount: string;
  candidates: ReviewCandidateView[];
}

export function toReviewListEntry(item: ReviewItemDto): ReviewListEntry {
  return { trackId: item.trackId, title: item.title, artists: item.artists.join(', ') };
}

function peerDetail(c: ReviewCandidateDto): string | null {
  if (c.peerUsername === null) return null;
  if (c.queueLength) return `${c.queueLength} en file chez le pair`;
  return c.hasFreeSlot ? 'slot libre' : 'pas de slot libre';
}

function toCandidateView(c: ReviewCandidateDto): ReviewCandidateView {
  const parts = [c.source, c.qualityLabel === c.source ? null : c.qualityLabel];
  if (c.durationSeconds !== null) parts.push(formatDuration(c.durationSeconds));
  parts.push(peerDetail(c));
  return {
    index: c.index,
    score: c.score.toFixed(2),
    fileName: c.fileName,
    details: parts.filter((p): p is string => !!p).join(' · '),
    notes: c.notes.length > 0 ? c.notes.join(', ') : null,
    previewUrl: c.previewUrl,
  };
}

export function toReviewDetail(item: ReviewItemDto): ReviewDetailView {
  const reference = [`Album : ${item.album}`, `Durée : ${formatDuration(item.durationSeconds)}`];
  if (item.isrc) reference.push(`ISRC : ${item.isrc}`);

  const failedChoice = item.stateReason?.startsWith('échec') ?? false;
  const count = item.candidates.length;
  return {
    trackId: item.trackId,
    title: item.title,
    artists: item.artists.join(', '),
    reference: reference.join(' · '),
    playlistName: item.playlistName,
    message: failedChoice
      ? `Le candidat choisi n'a pas pu être téléchargé : ${item.stateReason!.replace(/^échec du candidat choisi : /, '')}`
      : `Aucun candidat au-dessus du seuil de validation automatique (${item.threshold.toFixed(2)})`,
    candidateCount: `${count} candidat${count > 1 ? 's' : ''}`,
    candidates: item.candidates.map(toCandidateView),
  };
}
