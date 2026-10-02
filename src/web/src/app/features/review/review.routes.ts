import { Routes } from '@angular/router';
import { ReviewPage } from './review-page';

export const REVIEW_ROUTES: Routes = [
  { path: '', component: ReviewPage, title: 'À vérifier · PlaylistFetcher' },
  { path: ':id', component: ReviewPage, title: 'À vérifier · PlaylistFetcher' },
];
