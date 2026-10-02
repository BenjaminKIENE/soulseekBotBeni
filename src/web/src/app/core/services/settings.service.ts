import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../http/problem';
import { AppSettings, SettingsResponse } from '../models/api.models';

export type SaveOutcome = { ok: true } | { ok: false; message: string };

/** Réglages : source de vérité côté API, rien n'est stocké dans le navigateur. */
@Injectable({ providedIn: 'root' })
export class SettingsService {
  private readonly http = inject(HttpClient);

  readonly current = signal<SettingsResponse | null>(null);
  readonly error = signal<string | null>(null);

  async load(): Promise<void> {
    try {
      this.current.set(await firstValueFrom(this.http.get<SettingsResponse>('/api/settings')));
      this.error.set(null);
    } catch (error) {
      this.error.set(problemMessage(error));
    }
  }

  /**
   * Applique une modification partielle aux réglages courants et les enregistre.
   * @param soulseekPassword undefined : inchangé ; chaîne vide : supprimé ; sinon : remplacé.
   */
  async update(changes: Partial<AppSettings>, soulseekPassword?: string): Promise<SaveOutcome> {
    const current = this.current();
    if (!current) {
      return { ok: false, message: 'Réglages non chargés.' };
    }
    try {
      const saved = await firstValueFrom(
        this.http.put<SettingsResponse>('/api/settings', {
          settings: { ...current.settings, ...changes },
          soulseekPassword: soulseekPassword ?? null,
        }),
      );
      this.current.set(saved);
      return { ok: true };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }
}
