import { HttpClient, HttpEvent } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AuthResponse, AutoOutline, CaseDetail, CaseSummary, ChatMessage, Entry, Health,
} from './models';

@Injectable({ providedIn: 'root' })
export class ApiService {
  private readonly http = inject(HttpClient);

  health() { return this.http.get<Health>('/api/health'); }

  register(email: string, password: string, displayName: string | null) {
    return this.http.post<AuthResponse>('/api/auth/register', { email, password, displayName });
  }
  login(email: string, password: string) {
    return this.http.post<AuthResponse>('/api/auth/login', { email, password });
  }
  deleteAccount() { return this.http.delete<void>('/api/account'); }

  cases() { return this.http.get<CaseSummary[]>('/api/cases'); }
  createCase(title: string, bodyLocation: string | null) {
    return this.http.post<CaseSummary>('/api/cases', { title, bodyLocation });
  }
  case(id: string) { return this.http.get<CaseDetail>(`/api/cases/${id}`); }
  deleteCase(id: string) { return this.http.delete<void>(`/api/cases/${id}`); }

  /** Emits upload-progress events, then the created entry. */
  addEntry(caseId: string, form: FormData): Observable<HttpEvent<Entry>> {
    return this.http.post<Entry>(`/api/cases/${caseId}/entries`, form, { reportProgress: true, observe: 'events' });
  }
  deleteEntry(id: string) { return this.http.delete<void>(`/api/entries/${id}`); }
  measure(entryId: string, body: { referenceMm: number; referencePixels: number; polygon: number[][] }) {
    return this.http.post<Entry>(`/api/entries/${entryId}/measure`, body);
  }
  autoOutline(entryId: string) { return this.http.post<AutoOutline>(`/api/entries/${entryId}/auto-outline`, {}); }
  diary(entryId: string, body: { pain?: number | null; note?: string | null; dressingChanged?: boolean | null }) {
    return this.http.post<Entry>(`/api/entries/${entryId}/diary`, body);
  }
  feedback(entryId: string, body: { correctLabel: string | null; consentToTrain: boolean }) {
    return this.http.post<void>(`/api/entries/${entryId}/feedback`, body);
  }

  chat(caseId: string) { return this.http.get<ChatMessage[]>(`/api/cases/${caseId}/chat`); }
  sendChat(caseId: string, message: string) {
    return this.http.post<{ reply: string }>(`/api/cases/${caseId}/chat`, { message });
  }

  entryImage(id: string) { return this.http.get(`/api/entries/${id}/image`, { responseType: 'blob' }); }
  entryHeatmap(id: string) { return this.http.get(`/api/entries/${id}/heatmap`, { responseType: 'blob' }); }
  report(caseId: string) { return this.http.get(`/api/cases/${caseId}/report.pdf`, { responseType: 'blob' }); }
}
