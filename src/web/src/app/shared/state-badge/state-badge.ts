import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { TrackState } from '../../core/models/api.models';

type Tone = 'done' | 'active' | 'review' | 'failed' | 'idle';

const PRESENTATION: Record<TrackState, { label: string; tone: Tone }> = {
  Pending: { label: 'En attente', tone: 'idle' },
  Searching: { label: 'Recherche', tone: 'active' },
  Matched: { label: 'Trouvé', tone: 'active' },
  Downloading: { label: 'Téléchargement', tone: 'active' },
  Tagging: { label: 'Tags en cours', tone: 'active' },
  Done: { label: 'Terminé', tone: 'done' },
  Failed: { label: 'Échec', tone: 'failed' },
  NeedsReview: { label: 'À vérifier', tone: 'review' },
};

@Component({
  selector: 'app-state-badge',
  templateUrl: './state-badge.html',
  styleUrl: './state-badge.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StateBadge {
  readonly state = input.required<TrackState>();
  /** Précision affichée après le libellé (ex. « introuvable »). */
  readonly detail = input<string | null>(null);

  protected readonly presentation = computed(() => PRESENTATION[this.state()]);
}
