import { Component, inject, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { PipelineService } from '../../core/services/pipeline.service';
import { NicheBadgeComponent } from '../../shared/components/niche-badge.component';
import {
  ReviewJob, ReviewVariant, ReviewCharacter, ReviewBgmTrack,
  LANGUAGE_META, NICHE_META, Language, Niche, JobStatus
} from '../../core/models/pipeline.models';

@Component({
  selector: 'app-review',
  standalone: true,
  imports: [FormsModule, RouterLink, NicheBadgeComponent],
  template: `
  <div class="space-y-6 max-w-7xl mx-auto">

    <!-- Page Header -->
    <div class="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
      <div>
        <h1 class="text-2xl font-bold text-white flex items-center gap-2">
          <span class="text-2xl">📝</span> Review Queue
        </h1>
        <p class="text-slate-400 text-sm mt-0.5">Approve or reject videos before publishing to YouTube</p>
      </div>
      @if (pendingCount() > 0) {
        <div class="bg-amber-500/20 border border-amber-500/40 px-4 py-2 rounded-lg">
          <span class="text-amber-400 font-medium">{{ pendingCount() }} videos awaiting review</span>
        </div>
      }
    </div>

    <!-- Loading State -->
    @if (loading()) {
      <div class="space-y-4">
        @for (i of [1,2,3]; track i) {
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-6 animate-pulse">
            <div class="h-6 bg-slate-700 rounded w-1/3 mb-4"></div>
            <div class="h-4 bg-slate-700 rounded w-2/3"></div>
          </div>
        }
      </div>
    } @else if (pendingJobs().length === 0) {
      <!-- Empty State -->
      <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-12 text-center">
        <div class="text-6xl mb-4">✅</div>
        <h2 class="text-xl font-bold text-white mb-2">All Caught Up!</h2>
        <p class="text-slate-400 mb-4">No videos are currently awaiting review.</p>
        <a routerLink="/jobs/new"
           class="inline-flex items-center gap-2 px-4 py-2 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-medium rounded-lg transition-colors">
          <span>🚀</span> Create New Content
        </a>
      </div>
    } @else {
      <!-- Review Cards -->
      <div class="space-y-6">
        @for (job of pendingJobs(); track job.jobId) {
          <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl overflow-hidden">
            <!-- Header -->
            <div class="px-6 py-4 border-b border-slate-700/50 flex items-center justify-between">
              <div class="flex items-center gap-4">
                <span class="text-2xl">{{ getNicheIcon(job.niche) }}</span>
                <div>
                  @if (editingJobId() === job.jobId) {
                    <input [(ngModel)]="editTitle"
                           class="bg-slate-900 border border-slate-600 text-white rounded px-2 py-1 text-lg font-semibold w-full"
                           (keyup.enter)="saveEdits(job)"
                           (keyup.escape)="cancelEdits()">
                  } @else {
                    <h3 class="text-lg font-semibold text-white">{{ job.topic }}</h3>
                  }
                  <div class="flex items-center gap-2 mt-1">
                    <app-niche-badge [niche]="job.niche"/>
                    <span class="text-slate-500 text-xs">{{ formatDate(job.submittedAt) }}</span>
                  </div>
                </div>
              </div>
              <div class="flex items-center gap-2">
                @if (editingJobId() === job.jobId) {
                  <button (click)="saveEdits(job)"
                          class="px-3 py-1.5 bg-green-600 hover:bg-green-700 text-white text-sm rounded-lg transition-colors">
                    Save
                  </button>
                  <button (click)="cancelEdits()"
                          class="px-3 py-1.5 bg-slate-700 hover:bg-slate-600 text-white text-sm rounded-lg transition-colors">
                    Cancel
                  </button>
                } @else {
                  <button (click)="startEditing(job)"
                          class="p-2 text-slate-400 hover:text-white hover:bg-slate-700 rounded-lg transition-colors"
                          title="Edit title & description">
                    <svg class="w-5 h-5" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
                      <path stroke-linecap="round" stroke-linejoin="round" d="M11 5H6a2 2 0 00-2 2v11a2 2 0 002 2h11a2 2 0 002-2v-5m-1.414-9.414a2 2 0 112.828 2.828L11.828 15H9v-2.828l8.586-8.586z"/>
                    </svg>
                  </button>
                }
              </div>
            </div>

            <!-- Description -->
            @if (job.description) {
              <div class="px-6 py-3 bg-slate-900/30 border-b border-slate-700/50">
                @if (editingJobId() === job.jobId) {
                  <textarea [(ngModel)]="editDescription"
                            rows="2"
                            class="w-full bg-slate-900 border border-slate-600 text-slate-300 rounded px-3 py-2 text-sm resize-none"></textarea>
                } @else {
                  <p class="text-slate-300 text-sm">{{ job.description }}</p>
                }
              </div>
            }

            <!-- Language Variants Tabs -->
            <div class="px-6 pt-4">
              <div class="flex gap-1 overflow-x-auto pb-2">
                @for (variant of job.variants; track variant.language; let i = $index) {
                  <button (click)="selectVariant(job.jobId, i)"
                          [class]="selectedVariantIndex()[job.jobId] === i
                            ? 'bg-gradient-to-br from-amber-500/20 to-fuchsia-500/15 border-amber-400/70 text-amber-300'
                            : 'bg-slate-900/50 border-slate-700 text-slate-400 hover:text-white'"
                          class="px-3 py-1.5 text-sm font-medium border rounded-lg transition-colors whitespace-nowrap">
                    {{ getLanguageCode(variant.language) }}
                  </button>
                }
              </div>
            </div>

            <!-- Selected Variant Preview -->
            @if (getSelectedVariant(job); as variant) {
              <div class="px-6 py-4">
                <div class="grid md:grid-cols-2 gap-6">
                  <!-- Video Preview -->
                  <div class="bg-slate-900 rounded-xl aspect-video flex items-center justify-center relative overflow-hidden">
                    @if (variant.videoUrl) {
                      <video [src]="getVideoUrl(variant.videoUrl)" 
                             class="w-full h-full object-cover" 
                             controls 
                             preload="metadata">
                        Your browser does not support video playback.
                      </video>
                    } @else if (variant.thumbnailUrl) {
                      <img [src]="variant.thumbnailUrl" alt="Video thumbnail" class="w-full h-full object-cover">
                    } @else {
                      <div class="text-center">
                        <span class="text-4xl">🎬</span>
                        <p class="text-slate-500 text-sm mt-2">{{ getLanguageName(variant.language) }} Video</p>
                      </div>
                    }
                    @if (!variant.videoUrl) {
                    <div class="absolute bottom-2 right-2 bg-black/70 px-2 py-1 rounded text-white text-xs">
                      {{ variant.duration || '--:--' }}
                    </div>
                    }
                    @if (variant.status === 'processing') {
                      <div class="absolute inset-0 bg-slate-900/80 flex items-center justify-center">
                        <div class="text-center">
                          <div class="animate-spin w-8 h-8 border-2 border-amber-400/70 border-t-transparent rounded-full mx-auto mb-2"></div>
                          <p class="text-slate-400 text-sm">Processing...</p>
                        </div>
                      </div>
                    }
                  </div>

                  <!-- Variant Details -->
                  <div class="space-y-4">
                    <div>
                      <p class="text-slate-400 text-xs uppercase tracking-wider mb-1">Language</p>
                      <p class="text-white font-medium">{{ getLanguageName(variant.language) }}</p>
                    </div>
                    <div>
                      <p class="text-slate-400 text-xs uppercase tracking-wider mb-1">Duration</p>
                      <p class="text-white font-medium">{{ variant.duration }}</p>
                    </div>
                    <div>
                      <p class="text-slate-400 text-xs uppercase tracking-wider mb-1">File Size</p>
                      <p class="text-white font-medium">{{ variant.fileSize }}</p>
                    </div>
                    <div>
                      <p class="text-slate-400 text-xs uppercase tracking-wider mb-1">Status</p>
                      <span [class]="variant.status === 'ready' ? 'text-green-400' : 'text-amber-400'"
                            class="font-medium">
                        {{ variant.status === 'ready' ? '✓ Ready' : '⏳ Processing' }}
                      </span>
                    </div>
                  </div>
                </div>
              </div>
            }

            <!-- Characters Section -->
            @if (job.characters && job.characters.length > 0) {
              <div class="px-6 py-4 border-t border-slate-700/50">
                <p class="text-slate-400 text-xs uppercase tracking-wider mb-3">Characters</p>
                <div class="flex gap-3 overflow-x-auto pb-2">
                  @for (char of job.characters; track char.id) {
                    <div class="flex flex-col items-center shrink-0">
                      <div class="w-14 h-14 rounded-full bg-gradient-to-br from-purple-500 to-pink-500 flex items-center justify-center text-white font-bold text-lg mb-1">
                        {{ char.name.charAt(0) }}
                      </div>
                      <p class="text-slate-300 text-xs font-medium">{{ char.name }}</p>
                      <p class="text-slate-500 text-xs">{{ char.role }}</p>
                    </div>
                  }
                </div>
              </div>
            }

            <!-- BGM Section -->
            @if (job.currentBgm) {
              <div class="px-6 py-4 border-t border-slate-700/50">
                <p class="text-slate-400 text-xs uppercase tracking-wider mb-3">Background Music</p>
                <div class="flex items-center gap-4 bg-slate-900/50 rounded-lg p-3">
                  <div class="w-10 h-10 bg-gradient-to-br from-green-500 to-emerald-600 rounded-lg flex items-center justify-center text-white">
                    🎵
                  </div>
                  <div class="flex-1 min-w-0">
                    <p class="text-white font-medium truncate">{{ job.currentBgm.name }}</p>
                    <p class="text-slate-400 text-xs">{{ job.currentBgm.artist }} · {{ job.currentBgm.duration }}</p>
                  </div>
                  <button (click)="toggleBgmSelector(job.jobId)"
                          class="px-3 py-1.5 text-sm text-slate-400 hover:text-white border border-slate-700 hover:border-slate-600 rounded-lg transition-colors">
                    Change
                  </button>
                </div>
              </div>
            }

            <!-- Action Buttons -->
            <div class="px-6 py-4 bg-slate-900/30 border-t border-slate-700/50 flex flex-wrap items-center gap-3">
              <button (click)="showConfirmation('approve', job)"
                      class="flex-1 sm:flex-none px-6 py-2.5 bg-green-600 hover:bg-green-700 text-white font-medium rounded-lg transition-colors flex items-center justify-center gap-2">
                <span>✓</span> Approve
              </button>
              <button (click)="showConfirmation('reject', job)"
                      class="flex-1 sm:flex-none px-6 py-2.5 bg-red-600 hover:bg-red-700 text-white font-medium rounded-lg transition-colors flex items-center justify-center gap-2">
                <span>✕</span> Reject
              </button>
              <button (click)="showConfirmation('request-changes', job)"
                      class="flex-1 sm:flex-none px-6 py-2.5 bg-amber-600 hover:bg-amber-700 text-white font-medium rounded-lg transition-colors flex items-center justify-center gap-2">
                <span>↻</span> Request Changes
              </button>
              <a [routerLink]="['/jobs', job.jobId]"
                 class="ml-auto text-slate-400 hover:text-white text-sm transition-colors">
                View Full Details →
              </a>
            </div>
          </div>
        }
      </div>
    }

    <!-- Confirmation Modal -->
    @if (confirmationModal().show) {
      <div class="fixed inset-0 z-50 flex items-center justify-center p-4 bg-black/60 backdrop-blur-sm"
           (click)="cancelConfirmation()">
        <div class="bg-slate-950/60 border border-white/10 rounded-xl p-6 w-full max-w-md shadow-2xl"
             (click)="$event.stopPropagation()">
          <h3 class="text-lg font-bold text-white mb-4">{{ getModalTitle() }}</h3>

          @if (confirmationModal().action !== 'approve') {
            <div class="mb-4">
              <label class="block text-slate-400 text-sm mb-2">
                {{ confirmationModal().action === 'reject' ? 'Reason for rejection' : 'Requested changes' }}
              </label>
              <textarea [(ngModel)]="confirmationReason"
                        rows="3"
                        placeholder="Enter your feedback..."
                        class="w-full bg-slate-900 border border-slate-700 text-white rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70 resize-none"></textarea>
            </div>
          }

          <div class="flex gap-3">
            <button (click)="cancelConfirmation()"
                    class="flex-1 px-4 py-2 bg-slate-700 hover:bg-slate-600 text-white rounded-lg transition-colors">
              Cancel
            </button>
            <button (click)="confirmAction()"
                    [class]="getModalButtonClass()"
                    class="flex-1 px-4 py-2 text-white rounded-lg transition-colors font-medium">
              Confirm
            </button>
          </div>
        </div>
      </div>
    }

  </div>
  `,
})
export class ReviewComponent implements OnInit, OnDestroy {
  private readonly svc = inject(PipelineService);
  private readonly destroy$ = new Subject<void>();

  // State
  loading = signal(true);
  pendingJobs = signal<ReviewJob[]>([]);
  selectedVariantIndex = signal<Record<string, number>>({});
  editingJobId = signal<string | null>(null);
  editTitle = '';
  editDescription = '';
  confirmationReason = '';

  confirmationModal = signal<{ show: boolean; action: string; job: ReviewJob | null }>({
    show: false,
    action: '',
    job: null
  });

  pendingCount = computed(() => this.pendingJobs().length);

  ngOnInit() {
    this.loadReviewQueue();
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadReviewQueue() {
    this.loading.set(true);
    this.svc.getReviewQueue().pipe(takeUntil(this.destroy$)).subscribe({
      next: (jobs) => {
        this.pendingJobs.set(jobs);
        // Initialize variant selection
        const indices: Record<string, number> = {};
        jobs.forEach(j => indices[j.jobId] = 0);
        this.selectedVariantIndex.set(indices);
        this.loading.set(false);
      },
      error: () => {
        this.loading.set(false);
      }
    });
  }

  selectVariant(jobId: string, index: number) {
    this.selectedVariantIndex.update(prev => ({ ...prev, [jobId]: index }));
  }

  getSelectedVariant(job: ReviewJob): ReviewVariant | undefined {
    const index = this.selectedVariantIndex()[job.jobId] ?? 0;
    return job.variants[index];
  }

  startEditing(job: ReviewJob) {
    this.editingJobId.set(job.jobId);
    this.editTitle = job.topic;
    this.editDescription = job.description;
  }

  cancelEdits() {
    this.editingJobId.set(null);
    this.editTitle = '';
    this.editDescription = '';
  }

  saveEdits(job: ReviewJob) {
    this.svc.updateJobMetadata(job.jobId, {
      title: this.editTitle,
      description: this.editDescription
    }).subscribe({
      next: () => {
        // Update local state
        this.pendingJobs.update(jobs =>
          jobs.map(j => j.jobId === job.jobId
            ? { ...j, topic: this.editTitle, description: this.editDescription }
            : j
          )
        );
        this.cancelEdits();
      }
    });
  }

  toggleBgmSelector(jobId: string) {
    // In a full implementation, this would open a BGM selection modal
    console.log('Open BGM selector for job:', jobId);
  }

  showConfirmation(action: string, job: ReviewJob) {
    this.confirmationModal.set({ show: true, action, job });
    this.confirmationReason = '';
  }

  cancelConfirmation() {
    this.confirmationModal.set({ show: false, action: '', job: null });
    this.confirmationReason = '';
  }

  confirmAction() {
    const modal = this.confirmationModal();
    if (!modal.job) return;

    const action = modal.action as 'approve' | 'reject' | 'request-changes';
    this.svc.submitReview(modal.job.jobId, action, this.confirmationReason).subscribe({
      next: () => {
        // Remove from local list
        this.pendingJobs.update(jobs => jobs.filter(j => j.jobId !== modal.job!.jobId));
        this.cancelConfirmation();
      }
    });
  }

  getModalTitle(): string {
    const action = this.confirmationModal().action;
    switch (action) {
      case 'approve': return 'Approve for Publishing';
      case 'reject': return 'Reject Video';
      case 'request-changes': return 'Request Changes';
      default: return 'Confirm';
    }
  }

  getModalButtonClass(): string {
    const action = this.confirmationModal().action;
    switch (action) {
      case 'approve': return 'bg-green-600 hover:bg-green-700';
      case 'reject': return 'bg-red-600 hover:bg-red-700';
      case 'request-changes': return 'bg-amber-600 hover:bg-amber-700';
      default: return 'bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400';
    }
  }

  getNicheIcon(niche: Niche | string): string {
    // Handle string niche names from API
    if (typeof niche === 'string') {
      const nicheMap: Record<string, string> = {
        'HinduPhilosophy': '🕉️',
        'VedasAndUpanishads': '📜',
        'IndianHistory': '🏛️',
        'MoralStories': '📖',
        'TechForBharat': '💻',
        'BhagavadGita': '🪷',
        'SocialInspiration': '✨',
        'IndianCulture': '🎭',
      };
      return nicheMap[niche] ?? '📄';
    }
    return NICHE_META[niche]?.icon ?? '📄';
  }

  getLanguageName(lang: Language | string): string {
    // Handle string language names from API
    if (typeof lang === 'string') {
      const langMap: Record<string, string> = {
        'English': 'English', 'Hindi': 'Hindi', 'Telugu': 'Telugu',
        'Tamil': 'Tamil', 'Kannada': 'Kannada', 'Malayalam': 'Malayalam',
        'Bengali': 'Bengali', 'Marathi': 'Marathi', 'Gujarati': 'Gujarati',
        'Punjabi': 'Punjabi', 'Odia': 'Odia'
      };
      return langMap[lang] ?? lang;
    }
    return LANGUAGE_META[lang]?.label ?? 'Unknown';
  }

  getLanguageCode(lang: Language | string): string {
    // Handle string language names from API
    if (typeof lang === 'string') {
      const codeMap: Record<string, string> = {
        'English': 'EN', 'Hindi': 'HI', 'Telugu': 'TE',
        'Tamil': 'TA', 'Kannada': 'KN', 'Malayalam': 'ML',
        'Bengali': 'BN', 'Marathi': 'MR', 'Gujarati': 'GU',
        'Punjabi': 'PA', 'Odia': 'OD'
      };
      return codeMap[lang] ?? '??';
    }
    return LANGUAGE_META[lang]?.code ?? '??';
  }

  getVideoUrl(url: string): string {
    if (!url) return '';
    // If it's already an absolute URL, return as-is
    if (url.startsWith('http://') || url.startsWith('https://')) {
      return url;
    }
    // Otherwise prepend the API base URL
    return `http://localhost:5000${url.startsWith('/') ? url : '/' + url}`;
  }

  formatDate(iso: string): string {
    if (!iso) return '';
    try {
      const d = new Date(iso);
      if (isNaN(d.getTime())) return '';
      return d.toLocaleDateString('en-IN', { month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit' });
    } catch {
      return '';
    }
  }
}
