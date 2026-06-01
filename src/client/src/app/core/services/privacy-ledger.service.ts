import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpHeaders } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface PrivacyScopeSnapshot {
  scopeId: string;
  epsilonMax: number;
  deltaMax: number;
  epsilonSpent: number;
  deltaSpent: number;
  chargeCount: number;
  frozen: boolean;
  regime: string;
}

export interface ReleaseRequest {
  scopeId: string;
  label: string;
  trueValue: number;
  l2Sensitivity?: number;
  epsilon?: number;
  delta?: number;
}

export interface PrivateInsightResult {
  released: boolean;
  noisyValue: number;
  sigma: number;
  epsilon: number;
  delta: number;
  scopeSnapshot: PrivacyScopeSnapshot;
  reason: string;
}

/**
 * INNOVATION-LOCK Phase 3 — privacy ledger client.
 */
@Injectable({ providedIn: 'root' })
export class PrivacyLedgerService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/api/innovation-lock/privacy`;

  scopes(): Observable<{ scopes: PrivacyScopeSnapshot[] }> {
    return this.http.get<{ scopes: PrivacyScopeSnapshot[] }>(`${this.base}/scopes`);
  }

  release(req: ReleaseRequest): Observable<PrivateInsightResult> {
    return this.http.post<PrivateInsightResult>(`${this.base}/release`, req);
  }

  reset(): Observable<unknown> {
    return this.http.post(`${this.base}/reset`, null,
      { headers: new HttpHeaders({ 'X-Test-Reset': '1' }) });
  }
}
