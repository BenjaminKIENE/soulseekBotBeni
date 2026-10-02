import { ChangeDetectionStrategy, Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ActionOutcome, PlaylistsService } from '../../core/services/playlists.service';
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

  protected readonly busy = signal(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly retagSummary = signal<string | null>(null);
  protected readonly retagErrors = signal<string[]>([]);

  constructor() {
    effect(() => {
      void this.playlists.loadQueue(this.id());
    });
  }

  protected togglePause(paused: boolean): Promise<void> {
    return this.run(() => (paused ? this.playlists.resume() : this.playlists.pause()));
  }

  protected retry(): Promise<void> {
    return this.run(() => this.playlists.retry());
  }

  protected openFolder(): Promise<void> {
    return this.run(() => this.playlists.openFolder());
  }

  protected async retag(): Promise<void> {
    this.busy.set(true);
    this.retagSummary.set(null);
    const outcome = await this.playlists.retag();
    this.busy.set(false);
    if (outcome.ok) {
      this.actionError.set(null);
      this.retagSummary.set(outcome.summary);
      this.retagErrors.set(outcome.errors);
    } else {
      this.actionError.set(outcome.message);
    }
  }

  private async run(action: () => Promise<ActionOutcome>): Promise<void> {
    this.busy.set(true);
    const outcome = await action();
    this.busy.set(false);
    this.actionError.set(outcome.ok ? null : outcome.message);
  }
}
