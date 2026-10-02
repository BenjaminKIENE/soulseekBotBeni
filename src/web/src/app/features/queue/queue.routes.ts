import { Routes } from '@angular/router';
import { QueuePage } from './queue-page';

export const QUEUE_ROUTES: Routes = [
  { path: '', component: QueuePage, title: "File d'attente · PlaylistFetcher" },
  { path: ':id', component: QueuePage, title: "File d'attente · PlaylistFetcher" },
];
