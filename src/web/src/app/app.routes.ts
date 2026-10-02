import { Routes } from '@angular/router';
import { Shell } from './layout/shell/shell';

export const routes: Routes = [
  {
    path: '',
    component: Shell,
    children: [
      { path: '', pathMatch: 'full', redirectTo: 'import' },
      { path: 'import', loadChildren: () => import('./features/import/import.routes').then((m) => m.IMPORT_ROUTES) },
      { path: 'queue', loadChildren: () => import('./features/queue/queue.routes').then((m) => m.QUEUE_ROUTES) },
      { path: 'review', loadChildren: () => import('./features/review/review.routes').then((m) => m.REVIEW_ROUTES) },
      {
        path: 'settings',
        loadChildren: () => import('./features/settings/settings.routes').then((m) => m.SETTINGS_ROUTES),
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
