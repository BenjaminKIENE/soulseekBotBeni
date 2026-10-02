import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { problemMessage } from '../http/problem';
import { ImportPlaylistResponse, PlaylistDetail, PlaylistSummary } from '../models/api.models';
import { PlaylistCard, QueueView, toPlaylistCard, toQueueView } from '../models/view.models';

export type ImportOutcome =
  | { ok: true; playlistId: string; alreadyImported: boolean }
  | { ok: false; message: string };

@Injectable({ providedIn: 'root' })
export class PlaylistsService {
  private readonly http = inject(HttpClient);

  readonly recent = signal<PlaylistCard[]>([]);
  readonly recentError = signal<string | null>(null);

  readonly queue = signal<QueueView | null>(null);
  readonly queueLoading = signal(false);
  readonly queueError = signal<string | null>(null);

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
        this.queue.set(null);
        return;
      }
      const detail = await firstValueFrom(this.http.get<PlaylistDetail>(`/api/playlists/${targetId}`));
      this.queue.set(toQueueView(detail));
    } catch (error) {
      this.queue.set(null);
      this.queueError.set(problemMessage(error));
    } finally {
      this.queueLoading.set(false);
    }
  }

  private async latestId(): Promise<string | undefined> {
    const list = await firstValueFrom(this.http.get<PlaylistSummary[]>('/api/playlists'));
    return list[0]?.id;
  }
}
