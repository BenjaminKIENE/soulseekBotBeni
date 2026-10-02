import { ChangeDetectionStrategy, Component, effect, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { PlaylistsService } from '../../core/services/playlists.service';
import { ProgressBar } from '../../shared/progress-bar/progress-bar';
import { StateBadge } from '../../shared/state-badge/state-badge';

@Component({
  selector: 'app-queue-page',
  imports: [RouterLink, ProgressBar, StateBadge],
  templateUrl: './queue-page.html',
  styleUrl: './queue-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class QueuePage {
  protected readonly playlists = inject(PlaylistsService);

  /** Paramètre de route ; absent sur /queue (on affiche alors la dernière playlist importée). */
  readonly id = input<string>();

  constructor() {
    effect(() => {
      void this.playlists.loadQueue(this.id());
    });
  }
}
