import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { ToolStatus } from '../models/api.models';

/** Outils externes (yt-dlp, ffmpeg) détectés par l'API. */
@Injectable({ providedIn: 'root' })
export class ToolsService {
  private readonly http = inject(HttpClient);

  readonly tools = signal<ToolStatus[] | null>(null);

  /** Libellé court pour la barre latérale : yt-dlp n'est utilisable qu'avec ffmpeg. */
  readonly ytDlpLabel = computed(() => {
    const tools = this.tools();
    if (!tools) return '…';
    const ytDlp = tools.find((t) => t.name === 'yt-dlp');
    const ffmpeg = tools.find((t) => t.name === 'ffmpeg');
    if (!ytDlp?.found) return 'absent';
    return ffmpeg?.found ? 'détecté' : 'ffmpeg absent';
  });

  async refresh(): Promise<void> {
    try {
      this.tools.set(await firstValueFrom(this.http.get<ToolStatus[]>('/api/tools/status')));
    } catch {
      this.tools.set([]);
    }
  }
}
