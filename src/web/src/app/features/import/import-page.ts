import { ChangeDetectionStrategy, Component, OnInit, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { PlaylistsService } from '../../core/services/playlists.service';
import { ProgressBar } from '../../shared/progress-bar/progress-bar';
import { SetupChecklist } from '../../shared/setup-checklist/setup-checklist';

@Component({
  selector: 'app-import-page',
  imports: [RouterLink, ProgressBar, SetupChecklist],
  templateUrl: './import-page.html',
  styleUrl: './import-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ImportPage implements OnInit {
  private readonly router = inject(Router);
  protected readonly playlists = inject(PlaylistsService);

  protected readonly link = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly canSubmit = computed(() => !this.busy() && this.link().trim() !== '');

  ngOnInit(): void {
    void this.playlists.loadRecent();
  }

  protected onLinkInput(event: Event): void {
    this.link.set((event.target as HTMLInputElement).value);
    this.error.set(null);
  }

  protected async analyse(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    if (!this.canSubmit()) return;

    this.busy.set(true);
    const outcome = await this.playlists.import(this.link());
    this.busy.set(false);

    if (outcome.ok) {
      await this.router.navigate(['/queue', outcome.playlistId]);
    } else {
      this.error.set(outcome.message);
    }
  }
}
