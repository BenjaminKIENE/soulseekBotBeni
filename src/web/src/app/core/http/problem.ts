import { HttpErrorResponse } from '@angular/common/http';

/** Message lisible depuis une erreur HTTP (ProblemDetails renvoyé par l'API, ou erreur réseau). */
export function problemMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 0) {
      return "Impossible de joindre l'API locale. Est-elle démarrée ?";
    }
    const body = error.error as { title?: string; errors?: Record<string, string[]> } | null;
    if (body?.errors) {
      return Object.values(body.errors).flat().join(' ');
    }
    if (body?.title) {
      return body.title;
    }
    return `Erreur ${error.status}.`;
  }
  return 'Erreur inattendue.';
}
