// UX.A.8 — Front-end SignalR client for /hubs/jobs.
//
// Emits four signals matching the four hub events:
//   • JobStateChanged  (jobId, fromState, toState)
//   • AssetGenerated   (jobId, assetKind, path)
//   • RenderProgress   (jobId, language, percent)
//   • AuditCompleted   (jobId, verdict)
//
// Dependencies: requires `@microsoft/signalr` to be added to package.json.
// During build-time guard the import via dynamic require so the bundle does not
// break when the package is not installed yet — UX.A.8 lands the contract; the
// `npm install` lands alongside the OrchestratorService Hub PR.
import { Injectable, signal } from '@angular/core';

export interface JobStateChanged   { jobId: string; fromState: string; toState: string; at: string; }
export interface AssetGenerated    { jobId: string; assetKind: string; path: string; at: string; }
export interface RenderProgress    { jobId: string; language: string; percent: number; at: string; }
export interface AuditCompleted    { jobId: string; verdict: 'pass' | 'warn' | 'fail'; at: string; }

@Injectable({ providedIn: 'root' })
export class JobsRealtimeService {
  readonly jobStateChanged  = signal<JobStateChanged | null>(null);
  readonly assetGenerated   = signal<AssetGenerated | null>(null);
  readonly renderProgress   = signal<RenderProgress | null>(null);
  readonly auditCompleted   = signal<AuditCompleted | null>(null);
  readonly connected        = signal<boolean>(false);

  // Connection placeholder — typed `any` to avoid hard-dep on @microsoft/signalr
  // until the package is installed (see file header).
  private connection: any = null;

  async connect(hubUrl = '/hubs/jobs'): Promise<void> {
    if (this.connected()) return;
    try {
      // eslint-disable-next-line @typescript-eslint/no-var-requires
      // @ts-ignore - optional peer dependency, gracefully degrades if missing
      const signalR = await import('@microsoft/signalr').catch(() => null);
      if (!signalR) {
        console.warn('[UX.A.8] @microsoft/signalr not installed; realtime disabled.');
        return;
      }
      this.connection = new (signalR as any).HubConnectionBuilder()
        .withUrl(hubUrl)
        .withAutomaticReconnect()
        .build();
      this.connection.on('JobStateChanged', (e: JobStateChanged) => this.jobStateChanged.set(e));
      this.connection.on('AssetGenerated',  (e: AssetGenerated)  => this.assetGenerated.set(e));
      this.connection.on('RenderProgress',  (e: RenderProgress)  => this.renderProgress.set(e));
      this.connection.on('AuditCompleted',  (e: AuditCompleted)  => this.auditCompleted.set(e));
      await this.connection.start();
      this.connected.set(true);
    } catch (err) {
      console.error('[UX.A.8] hub connect failed', err);
      this.connected.set(false);
    }
  }

  async disconnect(): Promise<void> {
    if (!this.connection) return;
    try { await this.connection.stop(); } catch { /* ignore */ }
    this.connected.set(false);
  }
}
