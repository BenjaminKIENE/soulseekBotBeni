import { Injectable, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { PlaylistChangedMessage, TrackChangedMessage, TrackProgressMessage } from '../models/api.models';

/** Connexion SignalR au hub de la file ; reconnexion automatique. */
@Injectable({ providedIn: 'root' })
export class QueueHubService {
  private connection: HubConnection | null = null;

  readonly connected = signal(false);
  readonly trackChanged$ = new Subject<TrackChangedMessage>();
  readonly trackProgress$ = new Subject<TrackProgressMessage>();
  readonly playlistChanged$ = new Subject<PlaylistChangedMessage>();
  /** Émis après une reconnexion : des événements ont pu être manqués, il faut recharger. */
  readonly reconnected$ = new Subject<void>();

  start(): void {
    if (this.connection) return;

    const connection = new HubConnectionBuilder()
      .withUrl('/hubs/queue')
      .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
      .configureLogging(LogLevel.Warning)
      .build();

    connection.on('trackChanged', (m: TrackChangedMessage) => this.trackChanged$.next(m));
    connection.on('trackProgress', (m: TrackProgressMessage) => this.trackProgress$.next(m));
    connection.on('playlistChanged', (m: PlaylistChangedMessage) => this.playlistChanged$.next(m));
    connection.onreconnecting(() => this.connected.set(false));
    connection.onreconnected(() => {
      this.connected.set(true);
      this.reconnected$.next();
    });
    connection.onclose(() => this.connected.set(false));

    this.connection = connection;
    void this.connect();
  }

  /** Premier démarrage : réessaie tant que l'API n'est pas joignable. */
  private async connect(): Promise<void> {
    const connection = this.connection;
    if (!connection || connection.state !== HubConnectionState.Disconnected) return;
    try {
      await connection.start();
      this.connected.set(true);
      this.reconnected$.next();
    } catch {
      setTimeout(() => void this.connect(), 5000);
    }
  }
}
