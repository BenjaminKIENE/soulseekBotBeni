import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { SettingsService } from '../../core/services/settings.service';
import { SpotifyService } from '../../core/services/spotify.service';

@Component({
  selector: 'app-settings-page',
  templateUrl: './settings-page.html',
  styleUrl: './settings-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage implements OnInit {
  protected readonly settings = inject(SettingsService);
  protected readonly spotify = inject(SpotifyService);

  /** Paramètres de retour du callback OAuth : ?spotify=connected|error&message=… */
  readonly spotifyResult = input<string | undefined>(undefined, { alias: 'spotify' });
  readonly message = input<string>();

  protected readonly clientId = linkedSignal(() => this.settings.current()?.settings.spotifyClientId ?? '');
  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly saved = signal(false);

  protected readonly clientIdChanged = computed(
    () => this.clientId().trim() !== (this.settings.current()?.settings.spotifyClientId ?? ''),
  );

  ngOnInit(): void {
    void this.settings.load();
    void this.spotify.refresh();
  }

  protected onClientIdInput(event: Event): void {
    this.clientId.set((event.target as HTMLInputElement).value);
    this.saved.set(false);
    this.saveError.set(null);
  }

  protected async saveClientId(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    this.saving.set(true);
    const outcome = await this.settings.update({ spotifyClientId: this.clientId().trim() || null });
    this.saving.set(false);

    if (outcome.ok) {
      this.saved.set(true);
      await this.spotify.refresh();
    } else {
      this.saveError.set(outcome.message);
    }
  }
}
