import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { SettingsService } from '../../core/services/settings.service';
import { SoulseekService } from '../../core/services/soulseek.service';
import { SpotifyService } from '../../core/services/spotify.service';
import { Toggle } from '../../shared/toggle/toggle';

@Component({
  selector: 'app-settings-page',
  imports: [Toggle],
  templateUrl: './settings-page.html',
  styleUrl: './settings-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsPage implements OnInit {
  protected readonly settings = inject(SettingsService);
  protected readonly spotify = inject(SpotifyService);
  protected readonly soulseek = inject(SoulseekService);

  /** Paramètres de retour du callback OAuth : ?spotify=connected|error&message=… */
  readonly spotifyResult = input<string | undefined>(undefined, { alias: 'spotify' });
  readonly message = input<string>();

  private readonly current = computed(() => this.settings.current()?.settings);

  // Carte Spotify
  protected readonly clientId = linkedSignal(() => this.current()?.spotifyClientId ?? '');
  protected readonly clientIdSaving = signal(false);
  protected readonly clientIdError = signal<string | null>(null);
  protected readonly clientIdSaved = signal(false);
  protected readonly clientIdChanged = computed(() => this.clientId().trim() !== (this.current()?.spotifyClientId ?? ''));

  // Carte Soulseek : le mot de passe n'est jamais relu, seulement remplacé.
  protected readonly soulseekUsername = linkedSignal(() => this.current()?.soulseekUsername ?? '');
  protected readonly soulseekPassword = signal('');
  protected readonly hasSoulseekPassword = computed(() => this.settings.current()?.hasSoulseekPassword ?? false);
  protected readonly soulseekSaving = signal(false);
  protected readonly soulseekError = signal<string | null>(null);
  protected readonly soulseekSaved = signal(false);

  // Cartes Téléchargement et Qualité : brouillon local, enregistré d'un bloc.
  protected readonly youtubeFallback = linkedSignal(() => this.current()?.youtubeFallback ?? true);
  protected readonly destinationFolder = linkedSignal(() => this.current()?.destinationFolder ?? '');
  protected readonly namingPattern = linkedSignal(() => this.current()?.namingPattern ?? '');
  protected readonly maxConcurrentDownloads = linkedSignal(() => String(this.current()?.maxConcurrentDownloads ?? ''));
  protected readonly matchThreshold = linkedSignal(() => this.current()?.matchThreshold.toFixed(2) ?? '');
  protected readonly durationTolerance = linkedSignal(() => String(this.current()?.durationToleranceSeconds ?? ''));
  protected readonly qualityOrder = computed(() => this.current()?.qualityOrder ?? []);
  protected readonly defaultDestination = computed(() => this.settings.current()?.defaultDestinationFolder ?? '');

  protected readonly saving = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly saved = signal(false);

  ngOnInit(): void {
    void this.settings.load();
    void this.spotify.refresh();
    this.soulseek.watch();
  }

  protected editSoulseek(field: { set(value: string): void }, event: Event): void {
    field.set((event.target as HTMLInputElement).value);
    this.soulseekSaved.set(false);
    this.soulseekError.set(null);
  }

  protected async saveSoulseek(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    this.soulseekSaving.set(true);
    const password = this.soulseekPassword();
    const outcome = await this.settings.update(
      { soulseekUsername: this.soulseekUsername().trim() || null },
      password === '' ? undefined : password,
    );
    this.soulseekSaving.set(false);
    this.soulseekSaved.set(outcome.ok);
    this.soulseekError.set(outcome.ok ? null : outcome.message);
    if (outcome.ok) {
      this.soulseekPassword.set('');
      // La reconnexion se fait côté API ; on relit l'état peu après.
      setTimeout(() => void this.soulseek.refresh(), 3000);
    }
  }

  protected toggleYoutubeFallback(): void {
    this.youtubeFallback.update((value) => !value);
    this.saved.set(false);
  }

  /** Met à jour un champ du brouillon depuis un événement de saisie. */
  protected edit(field: { set(value: string): void }, event: Event): void {
    field.set((event.target as HTMLInputElement).value);
    this.saved.set(false);
    this.saveError.set(null);
  }

  protected onClientIdInput(event: Event): void {
    this.clientId.set((event.target as HTMLInputElement).value);
    this.clientIdSaved.set(false);
    this.clientIdError.set(null);
  }

  protected async saveClientId(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    this.clientIdSaving.set(true);
    const outcome = await this.settings.update({ spotifyClientId: this.clientId().trim() || null });
    this.clientIdSaving.set(false);

    if (outcome.ok) {
      this.clientIdSaved.set(true);
      await this.spotify.refresh();
    } else {
      this.clientIdError.set(outcome.message);
    }
  }

  protected async saveDownloadSettings(event: SubmitEvent): Promise<void> {
    event.preventDefault();
    this.saving.set(true);
    const outcome = await this.settings.update({
      destinationFolder: this.destinationFolder().trim() || null,
      namingPattern: this.namingPattern(),
      maxConcurrentDownloads: Number(this.maxConcurrentDownloads()),
      matchThreshold: Number(this.matchThreshold().replace(',', '.')),
      durationToleranceSeconds: Number(this.durationTolerance()),
      youtubeFallback: this.youtubeFallback(),
    });
    this.saving.set(false);
    this.saved.set(outcome.ok);
    this.saveError.set(outcome.ok ? null : outcome.message);
  }
}
