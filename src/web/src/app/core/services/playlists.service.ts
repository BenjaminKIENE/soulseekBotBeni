import { HttpClient } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { debounceTime, firstValueFrom, merge } from 'rxjs';
import { problemMessage } from '../http/problem';
import { ImportPlaylistResponse, PlaylistDetail, PlaylistSummary, RetagResult, TrackChangedMessage } from '../models/api.models';
import { PlaylistCard, QueueView, TrackProgress, toPlaylistCard, toQueueView } from '../models/view.models';
import { QueueHubService } from '../realtime/queue-hub.service';

export type ImportOutcome =
  | { ok: true; playlistId: string; alreadyImported: boolean }
  | { ok: false; message: string };

export type ActionOutcome = { ok: true } | { ok: false; message: string };

@Injectable({ providedIn: 'root' })
export class PlaylistsService {
  private readonly http = inject(HttpClient);
  private readonly hub = inject(QueueHubService);

  readonly recent = signal<PlaylistCard[]>([]);
  readonly recentError = signal<string | null>(null);

  /** Playlist affichée dans la File d'attente, mise à jour en temps réel. */
  private readonly detail = signal<PlaylistDetail | null>(null);
  private readonly progress = signal<ReadonlyMap<string, TrackProgress>>(new Map());
  readonly queue = computed<QueueView | null>(() => {
    const detail = this.detail();
    return detail ? toQueueView(detail, this.progress()) : null;
  });
  readonly queueLoading = signal(false);
  readonly queueError = signal<string | null>(null);

  constructor() {
    const destroyRef = inject(DestroyRef);
    this.hub.start();

    this.hub.trackChanged$.pipe(takeUntilDestroyed(destroyRef)).subscribe((m) => this.applyTrackChange(m));
    this.hub.trackProgress$.pipe(takeUntilDestroyed(destroyRef)).subscribe((m) => {
      if (this.detail()?.id !== m.playlistId) return;
      this.progress.update((map) => new Map(map).set(m.trackId, { percent: m.percent, status: m.status }));
    });
    this.hub.playlistChanged$.pipe(takeUntilDestroyed(destroyRef)).subscribe((m) => {
      if (this.detail()?.id === m.playlistId) void this.reloadQueue();
    });
    this.hub.reconnected$.pipe(takeUntilDestroyed(destroyRef)).subscribe(() => void this.reloadQueue());

    // Liste des playlists récentes : rafraîchie au plus une fois par seconde pendant les téléchargements.
    merge(this.hub.trackChanged$, this.hub.playlistChanged$, this.hub.reconnected$)
      .pipe(debounceTime(1000), takeUntilDestroyed(destroyRef))
      .subscribe(() => void this.loadRecent());
  }

  async loadRecent(): Promise<void> {
    try {
      const list = await firstValueFrom(this.http.get<PlaylistSummary[]>('/api/playlists'));
      this.recent.set(list.map(toPlaylistCard));
      this.recentError.set(null);
    } catch (error) {
      this.recentError.set(problemMessage(error));
    }
  }

  async import(link: string): Promise<ImportOutcome> {
    try {
      const response = await firstValueFrom(
        this.http.post<ImportPlaylistResponse>('/api/playlists', { link: link.trim() }),
      );
      await this.loadRecent();
      return { ok: true, playlistId: response.playlist.id, alreadyImported: response.alreadyImported };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }

  /** Charge la file d'une playlist ; sans identifiant, la plus récemment importée. */
  async loadQueue(id: string | undefined): Promise<void> {
    this.queueLoading.set(true);
    this.queueError.set(null);
    try {
      const targetId = id ?? (await this.latestId());
      if (!targetId) {
        this.detail.set(null);
        return;
      }
      this.progress.set(new Map());
      this.detail.set(await firstValueFrom(this.http.get<PlaylistDetail>(`/api/playlists/${targetId}`)));
    } catch (error) {
      this.detail.set(null);
      this.queueError.set(problemMessage(error));
    } finally {
      this.queueLoading.set(false);
    }
  }

  pause(): Promise<ActionOutcome> {
    return this.queueAction('pause');
  }

  resume(): Promise<ActionOutcome> {
    return this.queueAction('resume');
  }

  retry(): Promise<ActionOutcome> {
    return this.queueAction('retry');
  }

  async openFolder(): Promise<ActionOutcome> {
    const id = this.detail()?.id;
    if (!id) return { ok: false, message: 'Aucune playlist affichée.' };
    try {
      await firstValueFrom(this.http.post(`/api/playlists/${id}/open-folder`, null));
      return { ok: true };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }

  /** Relit les métadonnées sur Spotify et réécrit les tags des fichiers déjà téléchargés. */
  async retag(): Promise<{ ok: true; summary: string; errors: string[] } | { ok: false; message: string }> {
    const id = this.detail()?.id;
    if (!id) return { ok: false, message: 'Aucune playlist affichée.' };
    try {
      const result = await firstValueFrom(this.http.post<RetagResult>(`/api/playlists/${id}/retag`, null));
      const files = `${result.retagged} fichier${result.retagged > 1 ? 's' : ''}`;
      return { ok: true, summary: `Tags mis à jour : ${files}.`, errors: result.errors };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }

  private async queueAction(action: 'pause' | 'resume' | 'retry'): Promise<ActionOutcome> {
    const id = this.detail()?.id;
    if (!id) return { ok: false, message: 'Aucune playlist affichée.' };
    try {
      this.detail.set(await firstValueFrom(this.http.post<PlaylistDetail>(`/api/playlists/${id}/${action}`, null)));
      return { ok: true };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }

  private async reloadQueue(): Promise<void> {
    const id = this.detail()?.id;
    if (!id) return;
    try {
      this.detail.set(await firstValueFrom(this.http.get<PlaylistDetail>(`/api/playlists/${id}`)));
    } catch {
      // Conserve l'affichage courant ; la prochaine reconnexion rechargera.
    }
  }

  private applyTrackChange(message: TrackChangedMessage): void {
    const detail = this.detail();
    if (!detail || detail.id !== message.playlistId) return;

    this.detail.set({
      ...detail,
      tracks: detail.tracks.map((t) => (t.id === message.track.id ? message.track : t)),
    });
    if (message.track.state !== 'Downloading') {
      this.progress.update((map) => {
        const next = new Map(map);
        next.delete(message.track.id);
        return next;
      });
    }
  }

  private async latestId(): Promise<string | undefined> {
    const list = await firstValueFrom(this.http.get<PlaylistSummary[]>('/api/playlists'));
    return list[0]?.id;
  }
}
