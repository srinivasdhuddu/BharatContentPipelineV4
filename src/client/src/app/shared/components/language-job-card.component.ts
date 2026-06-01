import { Component, Input, Output, EventEmitter, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  LanguageJobDto, StageStatus, PipelineStage, ReviewResult,
  STAGE_STATUS_META, PIPELINE_STAGE_META, LANGUAGE_META, Language
} from '../../core/models/pipeline.models';

@Component({
  selector: 'app-language-job-card',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="bg-slate-800/60 border border-slate-700/50 rounded-xl overflow-hidden hover:border-slate-600/70 transition-all">
      
      <!-- Header -->
      <div class="px-4 py-3 border-b border-slate-700/50 flex items-center justify-between">
        <div class="flex items-center gap-3">
          <span class="text-2xl">{{ languageFlag }}</span>
          <div>
            <div class="flex items-center gap-2">
              <span class="text-white font-semibold text-sm">{{ languageName }}</span>
              <span class="text-slate-500 text-xs font-mono">({{ job.languageCode.toUpperCase() }})</span>
            </div>
            <div class="text-slate-500 text-xs mt-0.5">
              ID: {{ job.id.slice(0, 8) }}
            </div>
          </div>
        </div>
        
        <!-- Quick Actions -->
        <div class="flex items-center gap-2">
          @if (job.hasFailures) {
            <button (click)="retryFailed.emit()" 
                    class="p-1.5 text-amber-400 hover:bg-amber-900/30 rounded-lg transition-colors"
                    title="Retry failed stages">
              <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" 
                      d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"/>
              </svg>
            </button>
          }
          <button (click)="expanded.set(!expanded())" 
                  class="p-1.5 text-slate-400 hover:bg-slate-700/50 rounded-lg transition-colors">
            <svg class="w-4 h-4 transition-transform" [class.rotate-180]="expanded()" fill="none" stroke="currentColor" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 9l-7 7-7-7"/>
            </svg>
          </button>
        </div>
      </div>
      
      <!-- Pipeline Flow -->
      <div class="px-4 py-3">
        <div class="flex items-center justify-between gap-1">
          @for (stage of stages; track stage.stage; let i = $index) {
            <div class="flex-1 flex flex-col items-center">
              <!-- Stage Icon -->
              <div [class]="getStageCircleClass(stage.status)" 
                   class="w-8 h-8 rounded-full flex items-center justify-center text-xs font-bold relative">
                @if (stage.status === StageStatus.Processing) {
                  <span class="animate-pulse">{{ PIPELINE_STAGE_META[stage.stage].icon }}</span>
                } @else if (stage.status === StageStatus.Retrying) {
                  <span class="animate-spin">⟳</span>
                } @else if (stage.status === StageStatus.Completed) {
                  <span class="text-green-400">✓</span>
                } @else if (stage.status === StageStatus.Skipped) {
                  <span class="text-green-400">✓</span>
                } @else if (stage.status === StageStatus.Failed) {
                  <span class="text-red-400">✗</span>
                } @else {
                  <span class="text-slate-500">{{ PIPELINE_STAGE_META[stage.stage].icon }}</span>
                }
                
                <!-- Retry badge -->
                @if (stage.retryCount > 0) {
                  <span class="absolute -top-1 -right-1 w-4 h-4 bg-amber-500 text-black text-[10px] font-bold rounded-full flex items-center justify-center">
                    {{ stage.retryCount }}
                  </span>
                }
              </div>
              
              <!-- Stage Label -->
              <span class="text-[10px] mt-1 text-center" [class]="getStageTextClass(stage.status)">
                {{ PIPELINE_STAGE_META[stage.stage].label }}
              </span>
            </div>
            
            <!-- Connector -->
            @if (i < stages.length - 1) {
              <div class="flex-shrink-0 w-4 h-0.5 mt-[-8px]" [class]="getConnectorClass(stage.status)"></div>
            }
          }
        </div>
        
        <!-- Progress Bar -->
        <div class="mt-3 bg-slate-700/50 rounded-full h-1.5 overflow-hidden">
          <div class="h-full rounded-full transition-all duration-500" 
               [class]="job.hasFailures ? 'bg-red-500' : 'bg-gradient-to-r from-blue-500 to-emerald-500'"
               [style.width.%]="job.progressPercent">
          </div>
        </div>
        
        <!-- Status Text -->
        <div class="mt-2 flex items-center justify-between text-xs">
          <span [class]="getStatusClass()">{{ job.statusText }}</span>
          <span class="text-slate-500">{{ job.progressPercent }}%</span>
        </div>
      </div>
      
      <!-- Expanded Details -->
      @if (expanded()) {
        <div class="border-t border-slate-700/50 animate-fadeIn">
          
          <!-- Current Stage Details -->
          @if (currentStageInfo) {
            <div class="px-4 py-3 bg-slate-900/30">
              <div class="flex items-start justify-between">
                <div>
                  <p class="text-slate-300 text-sm font-medium">
                    {{ PIPELINE_STAGE_META[getCurrentStage()].label }} Stage
                  </p>
                  <p class="text-slate-500 text-xs mt-0.5">
                    Status: {{ STAGE_STATUS_META[currentStageInfo.status].label }}
                  </p>
                </div>
                
                @if (currentStageInfo.status === StageStatus.Retrying && currentStageInfo.secondsUntilRetry) {
                  <div class="text-right">
                    <span class="text-amber-400 text-xs">Next retry in</span>
                    <p class="text-amber-300 font-mono text-lg">{{ currentStageInfo.secondsUntilRetry }}s</p>
                  </div>
                }
              </div>
              
              @if (currentStageInfo.errorMessage) {
                <div class="mt-2 p-2 bg-red-900/20 border border-red-800/50 rounded-lg">
                  <p class="text-red-300 text-xs">{{ currentStageInfo.errorMessage }}</p>
                </div>
              }
            </div>
          }
          
          <!-- Outputs Section -->
          <div class="px-4 py-3 border-t border-slate-700/30">
            <p class="text-slate-400 text-xs font-semibold uppercase tracking-wider mb-2">Outputs</p>
            <div class="grid grid-cols-2 gap-2 text-xs">
              <div class="flex items-center gap-2">
                <span [class]="job.outputs.hasTitle ? 'text-green-400' : 'text-slate-600'">
                  {{ job.outputs.hasTitle ? '✓' : '○' }}
                </span>
                <span class="text-slate-300">Title</span>
                @if (job.outputs.hasTitle) {
                  <button (click)="editContent.emit('title')" class="text-blue-400 hover:text-blue-300 ml-auto">Edit</button>
                }
              </div>
              <div class="flex items-center gap-2">
                <span [class]="job.outputs.hasDescription ? 'text-green-400' : 'text-slate-600'">
                  {{ job.outputs.hasDescription ? '✓' : '○' }}
                </span>
                <span class="text-slate-300">Description</span>
                @if (job.outputs.hasDescription) {
                  <button (click)="editContent.emit('description')" class="text-blue-400 hover:text-blue-300 ml-auto">Edit</button>
                }
              </div>
              <div class="flex items-center gap-2">
                <span [class]="job.outputs.hasNarration ? 'text-green-400' : 'text-slate-600'">
                  {{ job.outputs.hasNarration ? '✓' : '○' }}
                </span>
                <span class="text-slate-300">Narration</span>
                @if (job.outputs.hasNarration) {
                  <button (click)="editContent.emit('narration')" class="text-blue-400 hover:text-blue-300 ml-auto">Edit</button>
                }
              </div>
              <div class="flex items-center gap-2">
                <span [class]="job.outputs.hasTags ? 'text-green-400' : 'text-slate-600'">
                  {{ job.outputs.hasTags ? '✓' : '○' }}
                </span>
                <span class="text-slate-300">Tags</span>
                @if (job.outputs.hasTags) {
                  <button (click)="editContent.emit('tags')" class="text-blue-400 hover:text-blue-300 ml-auto">Edit</button>
                }
              </div>
              <div class="flex items-center gap-2">
                <span [class]="job.outputs.hasVoiceAudio ? 'text-green-400' : 'text-slate-600'">
                  {{ job.outputs.hasVoiceAudio ? '✓' : '○' }}
                </span>
                <span class="text-slate-300">Voice Audio</span>
                @if (job.outputs.hasVoiceAudio) {
                  <button (click)="previewAudio.emit()" class="text-blue-400 hover:text-blue-300 ml-auto">Play</button>
                }
              </div>
              <div class="flex items-center gap-2">
                <span [class]="job.outputs.hasVideo ? 'text-green-400' : 'text-slate-600'">
                  {{ job.outputs.hasVideo ? '✓' : '○' }}
                </span>
                <span class="text-slate-300">Video</span>
                @if (job.outputs.hasVideo) {
                  <button (click)="previewVideo.emit()" class="text-blue-400 hover:text-blue-300 ml-auto">Watch</button>
                }
              </div>
            </div>
          </div>
          
          <!-- Review Section -->
          @if (job.reviewSummary) {
            <div class="px-4 py-3 border-t border-slate-700/30">
              <p class="text-slate-400 text-xs font-semibold uppercase tracking-wider mb-2">AI Review</p>
              <div class="flex items-center gap-3">
                <span [class]="getReviewBadgeClass(job.reviewSummary.overallResult)" class="px-2 py-0.5 rounded text-xs font-medium">
                  {{ job.reviewSummary.overallResultName }}
                </span>
                <span class="text-slate-500 text-xs">
                  {{ job.reviewSummary.passedChecks }}/{{ job.reviewSummary.totalChecks }} passed
                </span>
                @if (job.reviewSummary.unresolvedIssues > 0) {
                  <span class="text-amber-400 text-xs">
                    {{ job.reviewSummary.unresolvedIssues }} unresolved
                  </span>
                }
              </div>
            </div>
          }
          
          <!-- Cost & Meta -->
          <div class="px-4 py-3 border-t border-slate-700/30 flex items-center justify-between text-xs">
            <div class="flex items-center gap-4">
              <span class="text-slate-500">
                Est. {{ formatCost(job.costs.totalEstimatedUsd) }}
              </span>
              <span class="text-slate-500">
                v{{ job.currentVersion }}
              </span>
              @if (job.humanActionCount > 0) {
                <span class="text-purple-400">
                  {{ job.humanActionCount }} edits
                </span>
              }
            </div>
            
            <div class="flex items-center gap-2">
              @if (job.isApproved && !job.youTubeUrl) {
                <button (click)="manualUpload.emit()" class="px-2 py-1 bg-red-600 hover:bg-red-500 text-white rounded text-xs">
                  Upload to YouTube
                </button>
              }
              @if (job.youTubeUrl) {
                <a [href]="job.youTubeUrl" target="_blank" class="text-red-400 hover:text-red-300 flex items-center gap-1">
                  <svg class="w-4 h-4" viewBox="0 0 24 24" fill="currentColor">
                    <path d="M23.498 6.186a3.016 3.016 0 0 0-2.122-2.136C19.505 3.545 12 3.545 12 3.545s-7.505 0-9.377.505A3.017 3.017 0 0 0 .502 6.186C0 8.07 0 12 0 12s0 3.93.502 5.814a3.016 3.016 0 0 0 2.122 2.136c1.871.505 9.376.505 9.376.505s7.505 0 9.377-.505a3.015 3.015 0 0 0 2.122-2.136C24 15.93 24 12 24 12s0-3.93-.502-5.814z"/>
                    <path fill="white" d="M9.545 15.568V8.432L15.818 12l-6.273 3.568z"/>
                  </svg>
                  Watch
                </a>
              }
            </div>
          </div>
        </div>
      }
    </div>
  `,
  styles: [`
    @keyframes fadeIn {
      from { opacity: 0; transform: translateY(-10px); }
      to { opacity: 1; transform: translateY(0); }
    }
    .animate-fadeIn {
      animation: fadeIn 0.2s ease-out;
    }
  `]
})
export class LanguageJobCardComponent {
  @Input({ required: true }) job!: LanguageJobDto;
  
  @Output() retryFailed = new EventEmitter<void>();
  @Output() editContent = new EventEmitter<string>();
  @Output() previewAudio = new EventEmitter<void>();
  @Output() previewVideo = new EventEmitter<void>();
  @Output() manualUpload = new EventEmitter<void>();
  
  expanded = signal(false);
  
  StageStatus = StageStatus;
  PipelineStage = PipelineStage;
  STAGE_STATUS_META = STAGE_STATUS_META;
  PIPELINE_STAGE_META = PIPELINE_STAGE_META;
  
  // Language flags
  private languageFlags: Record<Language, string> = {
    [Language.English]: '🇬🇧',
    [Language.Hindi]: '🇮🇳',
    [Language.Telugu]: '🇮🇳',
    [Language.Tamil]: '🇮🇳',
    [Language.Kannada]: '🇮🇳',
    [Language.Malayalam]: '🇮🇳',
    [Language.Bengali]: '🇮🇳',
    [Language.Marathi]: '🇮🇳',
    [Language.Gujarati]: '🇮🇳',
    [Language.Punjabi]: '🇮🇳',
    [Language.Odia]: '🇮🇳',
  };
  
  get languageFlag(): string {
    return this.languageFlags[this.job.language] || '🌐';
  }
  
  get languageName(): string {
    return LANGUAGE_META[this.job.language]?.label || this.job.languageCode;
  }
  
  get stages() {
    return [
      { stage: PipelineStage.Script, ...this.job.script },
      { stage: PipelineStage.Translation, ...this.job.translation },
      { stage: PipelineStage.Voice, ...this.job.voice },
      { stage: PipelineStage.Video, ...this.job.video },
      { stage: PipelineStage.Review, ...this.job.review },
      { stage: PipelineStage.Upload, ...this.job.upload },
    ];
  }
  
  get currentStageInfo() {
    const current = this.stages.find(s => 
      s.status === StageStatus.Processing || 
      s.status === StageStatus.Retrying ||
      s.status === StageStatus.Failed
    );
    return current || this.stages.find(s => s.status === StageStatus.Pending);
  }
  
  getCurrentStage(): PipelineStage {
    return this.currentStageInfo?.stage || PipelineStage.Script;
  }
  
  getStageCircleClass(status: StageStatus): string {
    const base = 'border-2 ';
    switch (status) {
      case StageStatus.Completed: return base + 'bg-green-900/50 border-green-500';
      case StageStatus.Processing: return base + 'bg-blue-900/50 border-blue-500 animate-pulse';
      case StageStatus.Retrying: return base + 'bg-amber-900/50 border-amber-500';
      case StageStatus.Failed: return base + 'bg-red-900/50 border-red-500';
      case StageStatus.Skipped: return base + 'bg-green-900/50 border-green-500'; // Same as Completed
      default: return base + 'bg-slate-800/50 border-slate-600';
    }
  }
  
  getStageTextClass(status: StageStatus): string {
    switch (status) {
      case StageStatus.Completed: return 'text-green-400';
      case StageStatus.Skipped: return 'text-green-400'; // Same as Completed
      case StageStatus.Processing: return 'text-blue-400';
      case StageStatus.Retrying: return 'text-amber-400';
      case StageStatus.Failed: return 'text-red-400';
      default: return 'text-slate-500';
    }
  }
  
  getConnectorClass(status: StageStatus): string {
    switch (status) {
      case StageStatus.Completed: return 'bg-green-500';
      case StageStatus.Skipped: return 'bg-green-500'; // Same as Completed
      case StageStatus.Processing:
      case StageStatus.Retrying: return 'bg-blue-500';
      default: return 'bg-slate-600';
    }
  }
  
  getStatusClass(): string {
    if (this.job.hasFailures) return 'text-red-400';
    if (this.job.isProcessing) return 'text-blue-400';
    if (this.job.isComplete) return 'text-green-400';
    return 'text-slate-400';
  }
  
  getReviewBadgeClass(result: ReviewResult): string {
    switch (result) {
      case ReviewResult.Passed: return 'bg-green-900/50 text-green-300';
      case ReviewResult.Warning: return 'bg-amber-900/50 text-amber-300';
      case ReviewResult.Error: return 'bg-red-900/50 text-red-300';
      default: return 'bg-slate-700 text-slate-300';
    }
  }
  
  formatCost(value: number | undefined): string {
    if (value === undefined || value === null) return '$0.00';
    return '$' + value.toFixed(2);
  }
}
