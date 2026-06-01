import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface ThumbnailScore { id: string; score: number; reason: string; }
export interface ProvenanceVerification {
  hashMatches: boolean; signatureValid: boolean;
  expectedHash: string; actualHash: string; reason: string;
}
export interface PublishStep { step: string; ok: boolean; reason: string; }
export interface PublishAuditTrail {
  jobId: string;
  provenance: {
    jobId: string; producer: string; manifestVersion: string; createdAtUtc: string;
    recipeHashBlake2b: string; videoContentHash: string;
    primitiveCallCounts: Record<string, number>;
    contentHashBlake2b: string; signatureHex: string;
  };
  verification: ProvenanceVerification;
  receipt: {
    jobId: string; channelId: string; externalVideoId: string; publishHash: string;
    chosenThumbnailId: string; publishedAtUtc: string;
    thumbnailScores: ThumbnailScore[];
    reason: string;
  };
  reasons: string[];
}
export interface ExternalUserResponse {
  userId: string; success: boolean;
  steps: PublishStep[]; reason: string;
  audit: PublishAuditTrail | null;
}

export interface PublishBody {
  jobId: string; producer?: string;
  recipeHash: string; videoContentHash: string;
  title?: string; description?: string; tags?: string[];
  language?: string;
  primitiveCallCounts?: Record<string, number>;
  thumbnails?: { id: string; width: number; height: number; laplacianVariance: number; saliencyMean: number; }[];
}

@Injectable({ providedIn: 'root' })
export class PublishService {
  private readonly http = inject(HttpClient);
  private readonly base = `${environment.apiUrl}/api/innovation-lock/publish`;

  run(body: PublishBody): Observable<PublishAuditTrail> {
    return this.http.post<PublishAuditTrail>(`${this.base}/run`, body);
  }
  external(body: PublishBody): Observable<ExternalUserResponse> {
    return this.http.post<ExternalUserResponse>(`${this.base}/external`, body);
  }
  verify(claim: PublishAuditTrail['provenance']): Observable<ProvenanceVerification> {
    return this.http.post<ProvenanceVerification>(`${this.base}/verify`, claim);
  }
}
