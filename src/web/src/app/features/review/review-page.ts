import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ActionOutcome } from '../../core/services/playlists.service';
import { ReviewService } from '../../core/services/review.service';

@Component({
  selector: 'app-review-page',
  imports: [RouterLink],
  templateUrl: './review-page.html',
  styleUrl: './review-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ReviewPage implements OnInit {
  private readonly router = inject(Router);
  protected readonly review = inject(ReviewService);

  /** Titre sélectionné (paramètre de route) ; à défaut, le premier de la liste. */
  readonly id = input<string>();

  protected readonly detail = computed(() => this.review.detail(this.id()));

  protected readonly busy = signal(false);
  protected readonly actionError = signal<string | null>(null);
  protected readonly searchOpen = linkedSignal({ source: () => this.detail()?.trackId, computation: () => false });
  protected readonly query = linkedSignal(() => {
    const detail = this.detail();
    return detail ? `${detail.artists} ${detail.title}` : '';
  });

  ngOnInit(): void {
    void this.review.load();
  }

  protected onQueryInput(event: Event): void {
    this.query.set((event.target as HTMLInputElement).value);
  }

  protected choose(trackId: string, index: number): Promise<void> {
    return this.runAndAdvance(() => this.review.choose(trackId, index));
  }

  protected async preview(url: string): Promise<void> {
    const outcome = await this.review.preview(url);
    this.actionError.set(outcome.ok ? null : outcome.message);
  }

  protected ignore(trackId: string): Promise<void> {
    return this.runAndAdvance(() => this.review.ignore(trackId));
  }

  protected async search(event: SubmitEvent, trackId: string): Promise<void> {
    event.preventDefault();
    this.busy.set(true);
    const outcome = await this.review.search(trackId, this.query());
    this.busy.set(false);
    this.actionError.set(outcome.ok ? null : outcome.message);
    if (outcome.ok) this.searchOpen.set(false);
  }

  /** Le titre traité quitte la liste : on passe au suivant. */
  private async runAndAdvance(action: () => Promise<ActionOutcome>): Promise<void> {
    this.busy.set(true);
    const outcome = await action();
    this.busy.set(false);
    this.actionError.set(outcome.ok ? null : outcome.message);
    if (outcome.ok) await this.router.navigate(['/review']);
  }
}
