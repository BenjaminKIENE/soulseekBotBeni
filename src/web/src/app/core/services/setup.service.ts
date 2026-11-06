import { Injectable, computed, inject } from '@angular/core';
import { SettingsService } from './settings.service';
import { SoulseekService } from './soulseek.service';
import { SpotifyService } from './spotify.service';

export interface SetupStep {
  id: string;
  label: string;
  detail: string;
  done: boolean;
}

/** Étapes de première configuration, déduites de l'état réel des réglages et des connexions. */
@Injectable({ providedIn: 'root' })
export class SetupService {
  private readonly settings = inject(SettingsService);
  private readonly spotify = inject(SpotifyService);
  private readonly soulseek = inject(SoulseekService);

  /** Vide tant que les états ne sont pas chargés, pour ne pas afficher d'étapes à tort. */
  readonly steps = computed<SetupStep[]>(() => {
    const spotify = this.spotify.status();
    const settings = this.settings.current();
    if (!spotify || !settings) return [];

    return [
      {
        id: 'spotify-client-id',
        label: 'Créer une application Spotify et saisir son Client ID',
        detail: `Dashboard développeur Spotify, avec la Redirect URI ${spotify.redirectUri} et votre compte dans « User Management ».`,
        done: spotify.clientIdConfigured,
      },
      {
        id: 'spotify-account',
        label: 'Connecter votre compte Spotify',
        detail: 'Autorise la lecture de vos playlists.',
        done: spotify.connected,
      },
      {
        id: 'soulseek-account',
        label: 'Renseigner votre compte Soulseek',
        detail: 'Identifiant et mot de passe ; un nouveau compte se crée en se connectant avec un identifiant libre.',
        done: !!settings.settings.soulseekUsername && settings.hasSoulseekPassword,
      },
    ];
  });

  readonly incomplete = computed(() => this.steps().some((step) => !step.done));

  async load(): Promise<void> {
    await Promise.all([this.settings.load(), this.spotify.refresh()]);
  }
}
