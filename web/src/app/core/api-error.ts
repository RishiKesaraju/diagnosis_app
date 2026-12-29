import { HttpErrorResponse } from '@angular/common/http';

export class ApiError extends Error {
  constructor(message: string, readonly status: number) { super(message); this.name = 'ApiError'; }
}

export function toApiError(err: unknown): ApiError {
  if (err instanceof ApiError) return err;
  if (err instanceof HttpErrorResponse) {
    if (err.status === 0) return new ApiError("Can't reach the server. Check that it is running and try again.", 0);
    const body = err.error as { error?: string } | null;
    const fromBody = body && typeof body === 'object' && typeof body.error === 'string' ? body.error : null;
    if (fromBody) return new ApiError(fromBody, err.status);
    if (err.status === 401) return new ApiError('Your session expired. Please sign in again.', 401);
    if (err.status === 413) return new ApiError('That photo is too large.', 413);
    if (err.status === 429) return new ApiError('Too many requests. Please wait a minute and try again.', 429);
    if (err.status >= 500) return new ApiError('The server had a problem. Please try again in a moment.', err.status);
    return new ApiError(`Request failed (${err.status}).`, err.status);
  }
  return new ApiError(err instanceof Error ? err.message : 'Something went wrong.', -1);
}

export const messageOf = (e: unknown) => toApiError(e).message;
