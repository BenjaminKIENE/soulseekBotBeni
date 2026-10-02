import { HttpClient } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { SoulseekConnectionState, SoulseekStatus } from '../models/api.models';

const LABELS: Record<SoulseekConnectionState, string> = {
  NotConfigured: 'non configuré',
  Connecting: 'connexion…',
  Connected: 'connecté',
  Disconnected: 'déconnecté',
  LoginRejected: 'refusé',
  Error: 'erreur',
};

/** État de la connexion Soulseek, rafraîchi périodiquement (la connexion vit côté API). */
@Injectable({ providedIn: 'root' })
export class SoulseekService {
  private readonly http = inject(HttpClient);
  private timer: ReturnType<typeof setInterval> | null = null;

  readonly status = signal<SoulseekStatus | null>(null);
  readonly connectionLabel = computed(() => {
    const status = this.status();
    return status ? LABELS[status.state] : '…';
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      if (this.timer) clearInterval(this.timer);
    });
  }

  /** Démarre le suivi (idempotent). */
  watch(): void {
    if (this.timer) return;
    void this.refresh();
    this.timer = setInterval(() => void this.refresh(), 10000);
  }

  async refresh(): Promise<void> {
    try {
      this.status.set(await firstValueFrom(this.http.get<SoulseekStatus>('/api/soulseek/status')));
    } catch {
      this.status.set(null);
    }
  }
}
