import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../http/problem';
import { SpotifyStatus } from '../models/api.models';

@Injectable({ providedIn: 'root' })
export class SpotifyService {
  private readonly http = inject(HttpClient);

  readonly status = signal<SpotifyStatus | null>(null);
  readonly error = signal<string | null>(null);

  /** Libellé court pour la barre latérale. */
  readonly connectionLabel = computed(() => {
    const status = this.status();
    if (!status) return '…';
    return status.connected ? 'connecté' : 'non connecté';
  });

  async refresh(): Promise<void> {
    try {
      this.status.set(await firstValueFrom(this.http.get<SpotifyStatus>('/api/spotify/status')));
      this.error.set(null);
    } catch (error) {
      this.error.set(problemMessage(error));
    }
  }

  /** Navigation complète : l'API redirige vers Spotify, puis revient sur /settings. */
  connect(): void {
    window.location.assign('/api/spotify/login');
  }

  async disconnect(): Promise<void> {
    try {
      await firstValueFrom(this.http.post('/api/spotify/logout', null));
    } catch (error) {
      this.error.set(problemMessage(error));
    }
    await this.refresh();
  }
}
