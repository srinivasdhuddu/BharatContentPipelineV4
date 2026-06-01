import { Injectable, inject, signal, computed } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, catchError, map, tap, throwError, of, interval } from 'rxjs';
import { switchMap, startWith, shareReplay } from 'rxjs/operators';
import {
  CreateJobRequest, CreateJobResponse, JobStatus, JobStatusResponse, ApiResponse,
  DashboardStats, WeeklyActivity, RecentJob, ApprovalRequest,
  AnalyticsStats, PipelineStageTime, LanguageVideoCount, NicheVideoCount,
  BgmUsageHeatmap, TopBgmTrack, CharacterUsageStat,
  MusicTrack, CharacterPortrait, ReviewJob,
  // New imports for production-grade pipeline
  PrimaryApprovalRequest, PrimaryApprovalResponse, ApproveUploadRequest, StageApprovalRequest,
  EditScriptRequest, EditContentRequest, RegenerateRequest,
  ScriptDto, TranslationDto, ContentVersionDto, JobDetailResponse,
  Language, PipelineStage, VersionType, HumanInvolvementSummaryDto
} from '../models/pipeline.models';
import { environment } from '../../../environments/environment';

/** API response structure from the backend */
interface ApiJobResponse {
  jobId?: string;
  id?: string;
  topic: string;
  niche: number;
  status: number;
  error?: string;
  created?: string;
  createdAt?: string;
  updated?: string;
  updatedAt?: string;
  variants?: ApiVariantResponse[];
}

interface ApiVariantResponse {
  language: number;
  statusName: string;
  youTubeUrl?: string;
  videoFilePath?: string;
  error?: string;
}

@Injectable({ providedIn: 'root' })
export class PipelineService {
  private readonly http = inject(HttpClient);
  private readonly apiUrl = environment.apiUrl;

  // ── Reactive state ────────────────────────────────────────────────────────────
  private readonly _jobs = signal<JobStatusResponse[]>([]);
  private readonly _stats = signal<DashboardStats | null>(null);
  private readonly _loading = signal(false);
  private readonly _error = signal<string | null>(null);

  readonly jobs = this._jobs.asReadonly();
  readonly stats = this._stats.asReadonly();
  readonly loading = this._loading.asReadonly();
  readonly error = this._error.asReadonly();

  // ── Computed stats from signal ────────────────────────────────────────────────
  getStats() {
    const stats = this._stats();
    if (stats) {
      return {
        total: stats.totalJobs,
        active: stats.activeJobs,
        completed: stats.completedJobs,
        failed: stats.failedJobs,
        awaiting: stats.awaitingApproval,
        totalVideos: stats.totalVideosPublished,
      };
    }
    // Fallback to computed from jobs if stats not loaded
    const jobs = this._jobs();
    return {
      total: jobs.length,
      active: jobs.filter(j => j.status > JobStatus.Pending && j.status < JobStatus.AwaitingApproval).length,
      completed: jobs.filter(j => j.status === JobStatus.Completed).length,
      failed: jobs.filter(j => j.status === JobStatus.Failed).length,
      awaiting: jobs.filter(j => j.status === JobStatus.AwaitingApproval).length,
      totalVideos: jobs.filter(j => j.status === JobStatus.Completed)
        .reduce((sum, j) => sum + j.variants.filter(v => v.youTubeUrl).length, 0),
    };
  }

  // ── API Calls ─────────────────────────────────────────────────────────────────

  /**
   * Fetch dashboard statistics from the API
   */
  getDashboardStats(): Observable<DashboardStats> {
    this._loading.set(true);
    return this.http.get<DashboardStats>(`${this.apiUrl}/api/stats/dashboard`).pipe(
      tap(stats => {
        this._stats.set(stats);
        this._loading.set(false);
      }),
      catchError(err => {
        this._loading.set(false);
        this._error.set('Failed to load dashboard stats');
        console.error('Dashboard stats error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Fetch weekly activity data for charts
   */
  getWeeklyActivity(): Observable<WeeklyActivity> {
    return this.http.get<WeeklyActivity>(`${this.apiUrl}/api/stats/weekly-activity`).pipe(
      catchError(err => {
        console.error('Weekly activity error:', err);
        // Return empty data on error
        return of({ days: [], scriptsCreated: [], videosPublished: [] });
      })
    );
  }

  /**
   * Fetch recent jobs for the dashboard
   */
  getRecentJobs(limit: number = 10): Observable<RecentJob[]> {
    return this.http.get<RecentJob[]>(`${this.apiUrl}/api/stats/recent-jobs?limit=${limit}`).pipe(
      catchError(err => {
        console.error('Recent jobs error:', err);
        return of([]);
      })
    );
  }

  /**
   * List all jobs with pagination
   */
  listJobs(page: number = 1, pageSize: number = 20): Observable<JobStatusResponse[]> {
    this._loading.set(true);
    return this.http.get<ApiResponse<JobStatusResponse[]>>(
      `${this.apiUrl}/api/orchestrator/jobs?page=${page}&pageSize=${pageSize}`
    ).pipe(
      map(response => {
        if (response.success) {
          // Map API response to frontend model (convert property names)
          return response.data.map(j => this.mapJobResponse(j));
        }
        throw new Error(response.message || 'Failed to fetch jobs');
      }),
      tap(jobs => {
        this._jobs.set(jobs);
        this._loading.set(false);
      }),
      catchError(err => {
        this._loading.set(false);
        this._error.set('Failed to load jobs');
        console.error('List jobs error:', err);
        return of([]);
      })
    );
  }

  /**
   * Get a single job by ID
   */
  getJob(jobId: string): Observable<JobStatusResponse> {
    return this.http.get<ApiResponse<JobStatusResponse>>(
      `${this.apiUrl}/api/orchestrator/jobs/${jobId}`
    ).pipe(
      map(response => {
        if (response.success) {
          return this.mapJobResponse(response.data);
        }
        throw new Error(response.message || 'Job not found');
      }),
      catchError(err => {
        console.error('Get job error:', err);
        return throwError(() => new Error('Job not found'));
      })
    );
  }

  /**
   * Create a new content pipeline job.
   * 
   * Note: Uses the new `/api/pipeline/jobs` endpoint which supports enhanced features
   * like primary language selection. The legacy `/api/orchestrator/jobs` endpoint
   * is still available for backward compatibility but may be deprecated in the future.
   */
  createJob(request: CreateJobRequest): Observable<string> {
    this._loading.set(true);
    return this.http.post<ApiResponse<CreateJobResponse>>(
      `${this.apiUrl}/api/pipeline/jobs`,
      request
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data.jobId;
        }
        throw new Error(response.message || 'Failed to create job');
      }),
      tap(() => {
        this._loading.set(false);
        // Refresh jobs list after creating
        this.listJobs().subscribe();
      }),
      catchError(err => {
        this._loading.set(false);
        this._error.set('Failed to create job');
        console.error('Create job error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Get detailed job status with all language pipelines.
   * Uses the new Pipeline API which provides per-language stage tracking.
   */
  getJobDetail(jobId: string): Observable<JobDetailResponse> {
    return this.http.get<ApiResponse<JobDetailResponse>>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}`
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Job not found');
      }),
      catchError(err => {
        console.error('Get job detail error:', err);
        return throwError(() => new Error('Job not found'));
      })
    );
  }

  /**
   * Resume a paused or failed job from its current state
   */
  resumeJob(jobId: string): Observable<void> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}/resume`,
      {}
    ).pipe(
      map(() => void 0),
      tap(() => this.listJobs().subscribe()),
      catchError(err => {
        console.error('Resume job error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Retry a specific stage for a language
   */
  retryStage(jobId: string, language: Language, stage: PipelineStage): Observable<void> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}/languages/${language}/stages/${stage}/retry`,
      {}
    ).pipe(
      map(() => void 0),
      catchError(err => {
        console.error('Retry stage error:', err);
        return throwError(() => err);
      })
    );
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // APPROVAL API METHODS
  // ══════════════════════════════════════════════════════════════════════════════

  /**
   * Approve primary language and optionally trigger secondary languages
   */
  approvePrimaryLanguage(jobId: string, request: PrimaryApprovalRequest): Observable<PrimaryApprovalResponse> {
    return this.http.post<{ message: string; scriptLocked: boolean; secondaryLanguagesTriggered: boolean }>(
      `${this.apiUrl}/api/approval/jobs/${jobId}/primary/approve`,
      request
    ).pipe(
      map(response => ({ scriptLocked: response.scriptLocked, secondaryLanguagesTriggered: response.secondaryLanguagesTriggered })),
      tap(() => this.listJobs().subscribe()),
      catchError(err => {
        console.error('Approve primary language error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Trigger secondary languages manually
   */
  triggerSecondaryLanguages(jobId: string): Observable<void> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/approval/jobs/${jobId}/trigger-secondary`,
      {}
    ).pipe(
      map(() => void 0),
      tap(() => this.listJobs().subscribe()),
      catchError(err => {
        console.error('Trigger secondary languages error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Approve languages for YouTube upload
   */
  approveForUpload(jobId: string, request: ApproveUploadRequest): Observable<{ approvedCount: number }> {
    return this.http.post<{ message: string; approvedCount: number; immediateUpload: boolean }>(
      `${this.apiUrl}/api/approval/jobs/${jobId}/upload/approve`,
      request
    ).pipe(
      map(response => ({ approvedCount: response.approvedCount })),
      tap(() => this.listJobs().subscribe()),
      catchError(err => {
        console.error('Approve for upload error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Approve a specific stage
   */
  approveStage(jobId: string, language: Language, stage: PipelineStage, request: StageApprovalRequest): Observable<void> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/approval/jobs/${jobId}/languages/${language}/stages/${stage}/approve`,
      request
    ).pipe(
      map(() => void 0),
      catchError(err => {
        console.error('Approve stage error:', err);
        return throwError(() => err);
      })
    );
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // UPLOAD MANAGEMENT API METHODS
  // ══════════════════════════════════════════════════════════════════════════════

  /**
   * Set auto-upload preference for a language (true = automatic, false = manual)
   * Returns channel configuration status when enabling automatic mode.
   */
  setAutoUpload(jobId: string, language: Language, autoUpload: boolean): Observable<{
    autoUpload: boolean;
    message: string;
    channelConfigured: boolean;
    channelName?: string;
    missingConfig?: string[];
  }> {
    return this.http.patch<ApiResponse<{
      autoUpload: boolean;
      message: string;
      channelConfigured: boolean;
      channelName?: string;
      missingConfig?: string[];
    }>>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}/languages/${language}/auto-upload`,
      { autoUpload }
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Failed to set auto-upload');
      }),
      catchError(err => {
        console.error('Set auto-upload error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Get channel configuration status for a language
   */
  getChannelConfig(jobId: string, language: Language): Observable<{
    language: string;
    languageName: string;
    isConfigured: boolean;
    channelId?: string;
    channelName?: string;
    hasOAuthToken: boolean;
    missingFields: string[];
  }> {
    return this.http.get<ApiResponse<{
      language: string;
      languageName: string;
      isConfigured: boolean;
      channelId?: string;
      channelName?: string;
      hasOAuthToken: boolean;
      missingFields: string[];
    }>>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}/languages/${language}/channel-config`
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Failed to get channel config');
      }),
      catchError(err => {
        console.error('Get channel config error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Save YouTube URL after manual upload
   */
  saveManualUpload(jobId: string, language: Language, youTubeUrl: string): Observable<{
    youTubeUrl: string;
    youTubeVideoId: string;
    monitoringStatus: string;
    nextPolicyCheckAt?: string;
  }> {
    return this.http.post<ApiResponse<{
      youTubeUrl: string;
      youTubeVideoId: string;
      monitoringStatus: string;
      nextPolicyCheckAt?: string;
    }>>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}/languages/${language}/manual-upload`,
      { youTubeUrl }
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Failed to save manual upload');
      }),
      catchError(err => {
        console.error('Save manual upload error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Trigger automatic upload for approved languages
   */
  triggerUpload(jobId: string, languages?: Language[]): Observable<{
    message: string;
    languagesTriggered: number;
    languages: string[];
  }> {
    return this.http.post<ApiResponse<{
      message: string;
      languagesTriggered: number;
      languages: string[];
    }>>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}/trigger-upload`,
      { languages }
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Failed to trigger upload');
      }),
      catchError(err => {
        console.error('Trigger upload error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Get upload status for all languages in a job
   */
  getUploadStatus(jobId: string): Observable<{
    jobId: string;
    languages: Array<{
      language: number;
      languageName: string;
      videoStatus: number;
      reviewStatus: number;
      uploadStatus: number;
      autoUpload: boolean;
      isApprovedForUpload: boolean;
      youTubeUrl?: string;
      youTubeVideoId?: string;
      readyForUpload: boolean;
    }>;
    summary: {
      total: number;
      readyForUpload: number;
      uploaded: number;
      autoUploadEnabled: number;
      manualUpload: number;
    };
  }> {
    return this.http.get<ApiResponse<any>>(
      `${this.apiUrl}/api/pipeline/jobs/${jobId}/upload-status`
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Failed to get upload status');
      }),
      catchError(err => {
        console.error('Get upload status error:', err);
        return throwError(() => err);
      })
    );
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // CONTENT API METHODS
  // ══════════════════════════════════════════════════════════════════════════════

  /**
   * Get the current script for a job
   */
  getScript(jobId: string): Observable<ScriptDto> {
    return this.http.get<ApiResponse<ScriptDto>>(
      `${this.apiUrl}/api/content/jobs/${jobId}/script`
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Script not found');
      }),
      catchError(err => {
        console.error('Get script error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Edit the script manually (creates a new version)
   */
  editScript(jobId: string, request: EditScriptRequest): Observable<ScriptDto> {
    return this.http.put<ApiResponse<ScriptDto>>(
      `${this.apiUrl}/api/content/jobs/${jobId}/script`,
      request
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Failed to edit script');
      }),
      catchError(err => {
        console.error('Edit script error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Regenerate script with feedback
   */
  regenerateScript(jobId: string, feedback: string): Observable<void> {
    const request: RegenerateRequest = { feedback };
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/content/jobs/${jobId}/script/regenerate`,
      request
    ).pipe(
      map(() => void 0),
      catchError(err => {
        console.error('Regenerate script error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Get translation for a specific language
   */
  getTranslation(jobId: string, language: Language): Observable<TranslationDto> {
    return this.http.get<ApiResponse<TranslationDto>>(
      `${this.apiUrl}/api/content/jobs/${jobId}/languages/${language}/translation`
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Translation not found');
      }),
      catchError(err => {
        console.error('Get translation error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Edit translation manually (creates a new version)
   */
  editTranslation(jobId: string, language: Language, request: EditContentRequest): Observable<TranslationDto> {
    return this.http.put<ApiResponse<TranslationDto>>(
      `${this.apiUrl}/api/content/jobs/${jobId}/languages/${language}/translation`,
      request
    ).pipe(
      map(response => {
        if (response.success) {
          return response.data;
        }
        throw new Error(response.message || 'Failed to edit translation');
      }),
      catchError(err => {
        console.error('Edit translation error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Get script version history
   */
  getScriptVersions(jobId: string): Observable<ContentVersionDto[]> {
    return this.http.get<ApiResponse<ContentVersionDto[]>>(
      `${this.apiUrl}/api/content/jobs/${jobId}/script/versions`
    ).pipe(
      map(response => response.success ? response.data : []),
      catchError(err => {
        console.error('Get script versions error:', err);
        return of([]);
      })
    );
  }

  /**
   * Get translation version history
   */
  getTranslationVersions(jobId: string, language: Language): Observable<ContentVersionDto[]> {
    return this.http.get<ApiResponse<ContentVersionDto[]>>(
      `${this.apiUrl}/api/content/jobs/${jobId}/languages/${language}/translation/versions`
    ).pipe(
      map(response => response.success ? response.data : []),
      catchError(err => {
        console.error('Get translation versions error:', err);
        return of([]);
      })
    );
  }

  /**
   * Restore a previous version
   */
  restoreVersion(versionId: string, type: VersionType): Observable<void> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/content/versions/${versionId}/restore?type=${type}`,
      {}
    ).pipe(
      map(() => void 0),
      catchError(err => {
        console.error('Restore version error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Approve or reject a job for YouTube upload (legacy endpoint)
   */
  approveJob(jobId: string, approved: boolean, note?: string): Observable<void> {
    const request: ApprovalRequest = { approved, rejectionNote: note };
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/orchestrator/jobs/${jobId}/approve`,
      request
    ).pipe(
      map(() => void 0),
      tap(() => {
        // Refresh jobs list after approval
        this.listJobs().subscribe();
      }),
      catchError(err => {
        console.error('Approve job error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Auto-refresh dashboard stats periodically
   */
  autoRefreshStats(intervalMs: number = 30000): Observable<DashboardStats> {
    return interval(intervalMs).pipe(
      startWith(0),
      switchMap(() => this.getDashboardStats()),
      shareReplay(1)
    );
  }

  /**
   * Auto-refresh job status (for job detail page)
   */
  watchJob(jobId: string, intervalMs: number = 5000): Observable<JobStatusResponse> {
    return interval(intervalMs).pipe(
      startWith(0),
      switchMap(() => this.getJob(jobId)),
      shareReplay(1)
    );
  }

  // ── Analytics API Calls ────────────────────────────────────────────────────────

  /**
   * Fetch analytics statistics
   */
  getAnalyticsStats(period: string = '30d'): Observable<AnalyticsStats> {
    return this.http.get<AnalyticsStats>(`${this.apiUrl}/api/stats/analytics?period=${period}`).pipe(
      catchError(err => {
        console.error('Analytics stats error:', err);
        // Return default stats on error
        return of({
          totalVideos: 0,
          languagesCovered: 11,
          avgPipelineTimeHours: 0,
          bgmTracksUsed: 0,
          charactersCreated: 0,
          reviewPassRate: 0
        });
      })
    );
  }

  /**
   * Fetch pipeline stage timing data
   */
  getPipelineStageTimes(): Observable<PipelineStageTime[]> {
    return this.http.get<PipelineStageTime[]>(`${this.apiUrl}/api/stats/pipeline-times`).pipe(
      catchError(err => {
        console.error('Pipeline times error:', err);
        return of([]);
      })
    );
  }

  /**
   * Fetch videos per language
   */
  getVideosPerLanguage(): Observable<LanguageVideoCount[]> {
    return this.http.get<LanguageVideoCount[]>(`${this.apiUrl}/api/stats/videos-per-language`).pipe(
      catchError(err => {
        console.error('Videos per language error:', err);
        return of([]);
      })
    );
  }

  /**
   * Fetch videos per niche
   */
  getVideosPerNiche(): Observable<NicheVideoCount[]> {
    return this.http.get<NicheVideoCount[]>(`${this.apiUrl}/api/stats/videos-per-niche`).pipe(
      catchError(err => {
        console.error('Videos per niche error:', err);
        return of([]);
      })
    );
  }

  /**
   * Fetch BGM usage heatmap data
   */
  getBgmUsageHeatmap(): Observable<BgmUsageHeatmap[]> {
    return this.http.get<BgmUsageHeatmap[]>(`${this.apiUrl}/api/stats/bgm-heatmap`).pipe(
      catchError(err => {
        console.error('BGM heatmap error:', err);
        return of([]);
      })
    );
  }

  /**
   * Fetch top BGM tracks
   */
  getTopBgmTracks(limit: number = 5): Observable<TopBgmTrack[]> {
    return this.http.get<TopBgmTrack[]>(`${this.apiUrl}/api/stats/top-bgm?limit=${limit}`).pipe(
      catchError(err => {
        console.error('Top BGM error:', err);
        return of([]);
      })
    );
  }

  /**
   * Fetch character usage statistics
   */
  getCharacterUsageStats(limit: number = 10): Observable<CharacterUsageStat[]> {
    return this.http.get<CharacterUsageStat[]>(`${this.apiUrl}/api/stats/character-usage?limit=${limit}`).pipe(
      catchError(err => {
        console.error('Character usage error:', err);
        return of([]);
      })
    );
  }

  // ── Music Library API Calls ───────────────────────────────────────────────────

  /**
   * List all music tracks with optional filters
   */
  listMusicTracks(filters?: { niche?: string; mood?: string; category?: string; search?: string }): Observable<MusicTrack[]> {
    let params = new URLSearchParams();
    if (filters?.niche && filters.niche !== 'All') params.append('niche', filters.niche);
    if (filters?.mood && filters.mood !== 'All') params.append('mood', filters.mood);
    if (filters?.category && filters.category !== 'All') params.append('category', filters.category);
    if (filters?.search) params.append('search', filters.search);

    const queryString = params.toString();
    const url = `${this.apiUrl}/api/media/music${queryString ? '?' + queryString : ''}`;

  // Disabled: backend endpoint not implemented
  console.warn('listMusicTracks is disabled: /api/media/music not implemented');
  return of([]);
  }

  /**
   * Get a single music track by ID
   */
  getMusicTrack(trackId: string): Observable<MusicTrack | null> {
  // Disabled: backend endpoint not implemented
  console.warn('getMusicTrack is disabled: /api/media/music/:id not implemented');
  return of(null);
  }

  // ── Characters API Calls ──────────────────────────────────────────────────────

  /**
   * List all character portraits with optional filters
   */
  listCharacters(filters?: { niche?: string; jobId?: string; search?: string }): Observable<CharacterPortrait[]> {
    let params = new URLSearchParams();
    if (filters?.niche && filters.niche !== 'All') params.append('niche', filters.niche);
    if (filters?.jobId && filters.jobId !== 'All') params.append('jobId', filters.jobId);
    if (filters?.search) params.append('search', filters.search);

    const queryString = params.toString();
    const url = `${this.apiUrl}/api/media/characters${queryString ? '?' + queryString : ''}`;

  // Disabled: backend endpoint not implemented
  console.warn('listCharacters is disabled: /api/media/characters not implemented');
  return of([]);
  }

  /**
   * Get a single character by ID
   */
  getCharacter(characterId: string): Observable<CharacterPortrait | null> {
  // Disabled: backend endpoint not implemented
  console.warn('getCharacter is disabled: /api/media/characters/:id not implemented');
  return of(null);
  }

  /**
   * Regenerate a character portrait
   */
  regenerateCharacter(characterId: string): Observable<CharacterPortrait> {
    return this.http.post<CharacterPortrait>(
      `${this.apiUrl}/api/media/characters/${characterId}/regenerate`,
      {}
    ).pipe(
      catchError(err => {
        console.error('Regenerate character error:', err);
        return throwError(() => err);
      })
    );
  }

  // ── Review Queue API Calls ────────────────────────────────────────────────────

  /**
   * Get jobs awaiting approval (review queue)
   */
  getReviewQueue(): Observable<ReviewJob[]> {
    return this.http.get<ApiResponse<ReviewJob[]>>(`${this.apiUrl}/api/orchestrator/review-queue`).pipe(
      map(response => response.success ? response.data : []),
      catchError(err => {
        console.error('Review queue error:', err);
        return of([]);
      })
    );
  }

  /**
   * Submit review decision for a job
   */
  submitReview(jobId: string, decision: 'approve' | 'reject' | 'request-changes', note?: string): Observable<void> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/orchestrator/jobs/${jobId}/review`,
      { decision, note }
    ).pipe(
      map(() => void 0),
      tap(() => {
        // Refresh jobs list after review
        this.listJobs().subscribe();
      }),
      catchError(err => {
        console.error('Submit review error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Update job metadata (title, description) during review
   */
  updateJobMetadata(jobId: string, updates: { title?: string; description?: string }): Observable<void> {
    return this.http.patch<{ message: string }>(
      `${this.apiUrl}/api/orchestrator/jobs/${jobId}`,
      updates
    ).pipe(
      map(() => void 0),
      catchError(err => {
        console.error('Update job metadata error:', err);
        return throwError(() => err);
      })
    );
  }

  /**
   * Change BGM for a job
   */
  changeJobBgm(jobId: string, bgmTrackId: string): Observable<void> {
    return this.http.post<{ message: string }>(
      `${this.apiUrl}/api/orchestrator/jobs/${jobId}/change-bgm`,
      { bgmTrackId }
    ).pipe(
      map(() => void 0),
      catchError(err => {
        console.error('Change BGM error:', err);
        return throwError(() => err);
      })
    );
  }

  // ── Private helpers ────────────────────────────────────────────────────────────

  private mapJobResponse(apiJob: ApiJobResponse): JobStatusResponse {
    return {
      jobId: apiJob.jobId || apiJob.id || '',
      topic: apiJob.topic,
      niche: apiJob.niche,
      status: apiJob.status,
      error: apiJob.error,
      created: apiJob.created || apiJob.createdAt || '',
      updated: apiJob.updated || apiJob.updatedAt || '',
      variants: (apiJob.variants || []).map((v: ApiVariantResponse) => ({
        language: v.language,
        statusName: v.statusName,
        youTubeUrl: v.youTubeUrl,
        videoFilePath: v.videoFilePath,
        error: v.error
      }))
    };
  }

  // ── Service Health API ────────────────────────────────────────────────────────

  /**
   * Get health status of all microservices
   */
  getServicesHealth(): Observable<ServiceHealthResponse> {
    return this.http.get<ServiceHealthResponse>(`${this.apiUrl}/api/stats/services-health`).pipe(
      catchError(err => {
        console.error('Services health error:', err);
        // Return default offline status on error
        return of({
          services: [
            { name: 'Script Service', online: false },
            { name: 'Translation Service', online: false },
            { name: 'Voice Service', online: false },
            { name: 'Video Service', online: false },
            { name: 'YouTube Service', online: false }
          ],
          checkedAt: new Date().toISOString()
        });
      })
    );
  }
}

// Service health types
export interface ServiceHealthResponse {
  services: ServiceHealthStatus[];
  checkedAt: string;
}

export interface ServiceHealthStatus {
  name: string;
  online: boolean;
  responseTimeMs?: number;
  error?: string;
}
