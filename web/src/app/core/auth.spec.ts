import { HttpErrorResponse } from '@angular/common/http';
import { describe, expect, it } from 'vitest';
import { ApiError, toApiError } from './api-error';
import { jwtExpiry } from './auth.service';

const b64 = (o: object) => btoa(JSON.stringify(o)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

describe('jwtExpiry', () => {
  it('reads the exp claim of a base64url JWT', () => {
    expect(jwtExpiry(`${b64({ alg: 'HS256' })}.${b64({ uid: 'x', exp: 1893456000 })}.sig`)).toBe(1893456000);
  });
  it('returns null for garbage', () => {
    expect(jwtExpiry('nope')).toBeNull();
    expect(jwtExpiry(`${b64({})}.${b64({ uid: 'x' })}.s`)).toBeNull();
  });
});

describe('toApiError', () => {
  it('explains a dead server', () => {
    const e = toApiError(new HttpErrorResponse({ status: 0 }));
    expect(e).toBeInstanceOf(ApiError);
    expect(e.message).toMatch(/can't reach the server/i);
  });
  it('prefers the server message', () => {
    expect(toApiError(new HttpErrorResponse({ status: 409, error: { error: 'That email is already registered.' } })).message).toBe('That email is already registered.');
  });
  it('has friendly fallbacks', () => {
    expect(toApiError(new HttpErrorResponse({ status: 429 })).message).toMatch(/too many requests/i);
    expect(toApiError(new HttpErrorResponse({ status: 401 })).message).toMatch(/session expired/i);
    expect(toApiError(new HttpErrorResponse({ status: 500 })).message).toMatch(/server had a problem/i);
  });
  it('wraps unknown errors', () => {
    expect(toApiError(new Error('boom')).message).toBe('boom');
  });
});
