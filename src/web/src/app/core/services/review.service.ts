import { HttpClient } from '@angular/common/http';
import { DestroyRef, Injectable, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { debounceTime, firstValueFrom, merge } from 'rxjs';
import { problemMessage } from '../http/problem';
import { ReviewItemDto } from '../models/api.models';
import { ReviewDetailView, ReviewListEntry, toReviewDetail, toReviewListEntry } from '../models/review.models';
import { QueueHubService } from '../realtime/queue-hub.service';
import { ActionOutcome } from './playlists.service';

/** Titres à vérifier : liste, compteur de la barre latérale, actions Choisir / Recherche manuelle / Ignorer. */
@Injectable({ providedIn: 'root' })
export class ReviewService {
  private readonly http = inject(HttpClient);
  private readonly hub = inject(QueueHubService);

  private readonly items = signal<ReviewItemDto[]>([]);
  readonly count = signal(0);
  readonly loaded = signal(false);
  readonly error = signal<string | null>(null);

  readonly list = computed<ReviewListEntry[]>(() => this.items().map(toReviewListEntry));

  constructor() {
    this.hub.start();
    merge(this.hub.trackChanged$, this.hub.playlistChanged$, this.hub.reconnected$)
      .pipe(debounceTime(800), takeUntilDestroyed(inject(DestroyRef)))
      .subscribe(() => void (this.loaded() ? this.load() : this.refreshCount()));
  }

  detail(trackId: string | undefined): ReviewDetailView | null {
    const items = this.items();
    const item = items.find((i) => i.trackId === trackId) ?? items[0];
    return item ? toReviewDetail(item) : null;
  }

  async load(): Promise<void> {
    try {
      const items = await firstValueFrom(this.http.get<ReviewItemDto[]>('/api/review'));
      this.items.set(items);
      this.count.set(items.length);
      this.error.set(null);
    } catch (error) {
      this.error.set(problemMessage(error));
    } finally {
      this.loaded.set(true);
    }
  }

  async refreshCount(): Promise<void> {
    try {
      this.count.set((await firstValueFrom(this.http.get<{ count: number }>('/api/review/count'))).count);
    } catch {
      // Le compteur reste à sa dernière valeur.
    }
  }

  async choose(trackId: string, index: number): Promise<ActionOutcome> {
    return this.act(() => firstValueFrom(this.http.post(`/api/tracks/${trackId}/choose`, { index })), trackId);
  }

  async ignore(trackId: string): Promise<ActionOutcome> {
    return this.act(() => firstValueFrom(this.http.post(`/api/tracks/${trackId}/ignore`, null)), trackId);
  }

  /** Écoute : l'API ouvre le lien dans Chrome (fonctionne aussi dans la fenêtre de l'application de bureau). */
  async preview(url: string): Promise<ActionOutcome> {
    try {
      await firstValueFrom(this.http.post('/api/open-url', { url }));
      return { ok: true };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }

  async search(trackId: string, query: string): Promise<ActionOutcome> {
    try {
      const updated = await firstValueFrom(this.http.post<ReviewItemDto>(`/api/tracks/${trackId}/search`, { query }));
      this.items.update((items) => items.map((i) => (i.trackId === trackId ? updated : i)));
      return { ok: true };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }

  /** Action qui retire le titre de la liste (il repart en file ou passe en échec). */
  private async act(request: () => Promise<unknown>, trackId: string): Promise<ActionOutcome> {
    try {
      await request();
      this.items.update((items) => items.filter((i) => i.trackId !== trackId));
      this.count.set(this.items().length);
      return { ok: true };
    } catch (error) {
      return { ok: false, message: problemMessage(error) };
    }
  }
}
