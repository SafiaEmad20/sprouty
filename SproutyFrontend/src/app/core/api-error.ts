import { HttpErrorResponse } from '@angular/common/http';

/** Turns a backend error (ProblemDetails / validation errors / { message }) into a friendly message. */
export function apiErrorMessage(e: unknown, fallback = 'Something went wrong. Please try again.'): string {
  const err = e as HttpErrorResponse;
  const body = err?.error;
  if (isServerUnreachable(err)) return "Can't reach the server. Make sure the backend is running.";
  if (err?.status === 400 && body?.errors) {
    const first = (Object.values(body.errors) as string[][])[0]?.[0];
    if (first) return first;
  }
  if (typeof body?.detail === 'string') return body.detail;
  // The devices endpoint answers { success: false, message: "..." }.
  if (typeof body?.message === 'string' && body.message.trim()) return body.message;
  return fallback;
}

/**
 * True when the backend is not running. Directly that is status 0; through the Angular dev proxy it is a
 * 500/502/503/504 whose body is plain text (the proxy's own error), not the API's JSON error.
 */
export function isServerUnreachable(err: HttpErrorResponse | null | undefined): boolean {
  if (!err) return false;
  if (err.status === 0) return true;
  const fromProxy = [500, 502, 503, 504].includes(err.status);
  const apiJson = typeof err.error === 'object' && err.error !== null && ('title' in err.error || 'detail' in err.error || 'errors' in err.error || 'message' in err.error);
  return fromProxy && !apiJson;
}
