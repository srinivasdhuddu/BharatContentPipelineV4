import { Component, computed, inject, OnInit, OnDestroy, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { PipelineService } from '../../../core/services/pipeline.service';
import { StatusBadgeComponent } from '../../../shared/components/status-badge.component';
import { NicheBadgeComponent } from '../../../shared/components/niche-badge.component';
import {
  JobStatus, JobStatusResponse, Language, LANGUAGE_META, Niche, NICHE_META,
  PIPELINE_STEPS, getStepStatus, LanguageJobDto, StageStatus, PipelineStage,
  StageStatusDto, STAGE_STATUS_META, PIPELINE_STAGE_META,
  JobDetailResponse, ScriptDto, PrimaryApprovalRequest, ApproveUploadRequest,
  EditScriptRequest, ContentVersionDto, VersionType, TranslationDto
} from '../../../core/models/pipeline.models';
import { TitleCasePipe } from '@angular/common';

@Component({
  selector: 'app-job-detail',
  standalone: true,
  imports: [RouterLink, FormsModule, StatusBadgeComponent, NicheBadgeComponent, TitleCasePipe],
  template: `
  <div class="min-h-screen bg-gradient-to-b from-slate-900 to-slate-950">

    <!-- ══════════════════════════════════════════════════════════════════════════ -->
    <!-- 🟦 TOP SECTION: GLOBAL PIPELINE STATUS HEADER                             -->
    <!-- ══════════════════════════════════════════════════════════════════════════ -->
    <div class="sticky top-0 z-40 backdrop-blur-lg bg-slate-900/80 border-b border-slate-700/50">
      <div class="max-w-[1920px] mx-auto px-4 py-3">
        <div class="flex items-center gap-4">
          <!-- Back Button -->
          <a routerLink="/jobs" class="p-2 text-slate-400 hover:text-white hover:bg-slate-800 rounded-lg transition-colors shrink-0">
            <svg class="w-5 h-5" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" d="M15 19l-7-7 7-7"/>
            </svg>
          </a>
          
          @if (loading()) {
            <div class="flex-1">
              <div class="h-6 bg-slate-700 rounded animate-pulse w-1/3 mb-2"></div>
              <div class="h-4 bg-slate-700 rounded animate-pulse w-1/4"></div>
            </div>
          } @else if (job()) {
            <!-- Job Title & Meta -->
            <div class="flex-1 min-w-0">
              <h1 class="text-lg font-bold text-white truncate">{{ job()!.topic }}</h1>
              <div class="flex items-center gap-3 mt-1 flex-wrap text-xs">
                <app-niche-badge [niche]="job()!.niche" class="scale-90 origin-left"/>
                <app-status-badge [status]="job()!.status" class="scale-90"/>
                <span class="text-slate-500">{{ formatDate(job()!.created) }}</span>
              </div>
            </div>
            
            <!-- Currently Processing Indicator -->
            <div class="hidden md:flex items-center gap-4 px-4 py-2 bg-slate-800/50 rounded-xl border border-slate-700/50">
              @if (currentlyProcessingLang()) {
                <div class="flex items-center gap-2">
                  <span class="w-2 h-2 bg-blue-400 rounded-full animate-pulse"></span>
                  <span class="text-blue-400 text-sm font-medium">Processing:</span>
                  <span class="text-white text-sm font-semibold">{{ currentlyProcessingLang()!.name }}</span>
                  <span class="text-slate-500 text-xs">({{ currentlyProcessingLang()!.stage }})</span>
                </div>
              } @else if (isAllComplete()) {
                <div class="flex items-center gap-2 text-green-400">
                  <span class="text-lg">✓</span>
                  <span class="text-sm font-medium">All Languages Complete</span>
                </div>
              } @else {
                <div class="flex items-center gap-2 text-slate-400">
                  <span class="text-sm">Idle</span>
                </div>
              }
            </div>

            <!-- Execution Mode Badge -->
            <div class="hidden lg:flex flex-col items-end gap-1">
              <div class="flex items-center gap-2 text-xs">
                <span class="text-slate-500">Mode:</span>
                <span class="px-2 py-0.5 bg-amber-900/30 text-amber-300 rounded font-medium">Sequential</span>
              </div>
              <div class="flex items-center gap-2 text-xs">
                <span class="text-slate-500">Concurrency:</span>
                <span class="text-slate-300 font-mono">1/1</span>
              </div>
            </div>

            <!-- Overall Progress Circle -->
            <div class="relative w-14 h-14 shrink-0">
              <svg class="w-14 h-14 transform -rotate-90" viewBox="0 0 36 36">
                <path class="text-slate-700" stroke="currentColor" stroke-width="3" fill="none"
                      d="M18 2.0845 a 15.9155 15.9155 0 0 1 0 31.831 a 15.9155 15.9155 0 0 1 0 -31.831"/>
                <path class="text-amber-300 transition-all duration-500" stroke="currentColor" stroke-width="3" fill="none"
                      stroke-linecap="round"
                      [attr.stroke-dasharray]="overallProgress() + ', 100'"
                      d="M18 2.0845 a 15.9155 15.9155 0 0 1 0 31.831 a 15.9155 15.9155 0 0 1 0 -31.831"/>
              </svg>
              <div class="absolute inset-0 flex items-center justify-center">
                <span class="text-white text-sm font-bold">{{ overallProgress() }}%</span>
              </div>
            </div>
          }
        </div>
      </div>
    </div>

    @if (job()) {
      <!-- Error Banner -->
      @if (job()!.error) {
        <div class="max-w-[1920px] mx-auto px-4 mt-4">
          <div class="bg-red-900/30 border border-red-700/50 rounded-xl p-4 flex items-start gap-3">
            <span class="text-red-400 text-lg shrink-0">⚠️</span>
            <div>
              <p class="text-red-300 text-sm font-medium">Pipeline Error</p>
              <p class="text-red-400/80 text-xs mt-0.5">{{ job()!.error }}</p>
            </div>
          </div>
        </div>
      }

      <!-- ══════════════════════════════════════════════════════════════════════════ -->
      <!-- MAIN CONTENT: TWO PANEL LAYOUT                                            -->
      <!-- ══════════════════════════════════════════════════════════════════════════ -->
      <div class="max-w-[1920px] mx-auto px-4 py-4">
        <div class="flex flex-col lg:flex-row gap-4">

          <!-- ═══════════════════════════════════════════════════════════════════════ -->
          <!-- 🟩 LEFT PANEL: LANGUAGE PIPELINE CONTROL TOWER                         -->
          <!-- ═══════════════════════════════════════════════════════════════════════ -->
          <div class="lg:w-[400px] xl:w-[450px] shrink-0 space-y-4">

            <!-- Panel Header -->
            <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4">
              <div class="flex items-center justify-between mb-3">
                <h2 class="text-white font-semibold flex items-center gap-2">
                  <span class="text-lg">🎛️</span> Language Queue
                </h2>
                <div class="flex items-center gap-2 text-xs">
                  <span class="text-slate-500">{{ completedCount() }}/{{ totalCount() }}</span>
                  <div class="w-20 bg-slate-700 rounded-full h-1.5">
                    <div class="bg-gradient-to-r from-amber-500 to-fuchsia-500 h-1.5 rounded-full transition-all" 
                         [style.width.%]="overallProgress()"></div>
                  </div>
                </div>
              </div>
              
              <!-- Bulk Actions -->
              @if (hasFailedVariants()) {
                <button (click)="retryAllFailed()" 
                        class="w-full px-3 py-2 bg-amber-900/30 hover:bg-amber-800/50 text-amber-300 text-sm font-medium rounded-lg border border-amber-700/50 transition-colors flex items-center justify-center gap-2">
                  <svg class="w-4 h-4" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" 
                          d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"/>
                  </svg>
                  Retry All Failed
                </button>
              }
            </div>

            <!-- Language Cards (Scrollable List) -->
            <div class="space-y-2 max-h-[calc(100vh-280px)] overflow-y-auto pr-1 custom-scrollbar">
              @for (langJob of languageJobs(); track langJob.id; let i = $index) {
                <button (click)="selectLanguage(langJob)"
                        class="w-full text-left transition-all duration-200"
                        [class]="selectedLanguage()?.id === langJob.id 
                          ? 'ring-2 ring-amber-400/60 rounded-xl' 
                          : ''">
                  
                  <div class="bg-slate-800/60 border border-slate-700/50 rounded-xl overflow-hidden hover:border-slate-600/70 transition-all"
                       [class.bg-slate-700/70]="selectedLanguage()?.id === langJob.id"
                       [class.border-blue-500]="langJob.isProcessing"
                       [class.animate-pulse-border]="langJob.isProcessing">
                    
                    <!-- Card Header -->
                    <div class="px-4 py-3 flex items-center justify-between">
                      <div class="flex items-center gap-3">
                        <!-- Queue Position -->
                        <div class="w-7 h-7 rounded-full flex items-center justify-center text-xs font-bold"
                             [class]="getQueueBadgeClass(langJob)">
                          {{ i + 1 }}
                        </div>
                        
                        <!-- Language Info -->
                        <div>
                          <div class="flex items-center gap-2">
                            <span class="text-lg">{{ getLanguageFlag(langJob.language) }}</span>
                            <span class="text-white font-semibold text-sm">{{ langJob.languageName }}</span>
                            <span class="text-slate-500 text-xs font-mono">({{ langJob.languageCode }})</span>
                          </div>
                        </div>
                      </div>
                      
                      <!-- Status Badge -->
                      <div [class]="getStatusBadgeClass(langJob)" class="px-2 py-0.5 rounded-full text-xs font-medium">
                        @if (langJob.isProcessing) {
                          <span class="inline-flex items-center gap-1">
                            <span class="w-1.5 h-1.5 bg-current rounded-full animate-pulse"></span>
                            {{ langJob.currentStageName }}
                          </span>
                        } @else if (langJob.isComplete) {
                          ✓ Complete
                        } @else if (langJob.hasFailures) {
                          ✗ Failed
                        } @else {
                          Pending
                        }
                      </div>
                    </div>

                    <!-- Stage Flow Visual -->
                    <div class="px-4 pb-3">
                      <div class="flex items-center justify-between gap-0.5">
                        @for (stage of getStages(langJob); track stage.stage; let si = $index) {
                          <div class="flex-1 flex flex-col items-center">
                            <div [class]="getStageIconClass(stage.status)" 
                                 class="w-6 h-6 rounded-full flex items-center justify-center text-[10px] relative">
                              @if (stage.status === StageStatus.Processing) {
                                <span class="animate-pulse">◉</span>
                              } @else if (stage.status === StageStatus.Retrying) {
                                <span class="animate-spin text-[8px]">⟳</span>
                              } @else if (stage.status === StageStatus.Completed) {
                                ✓
                              } @else if (stage.status === StageStatus.Skipped) {
                                ✓
                              } @else if (stage.status === StageStatus.Failed) {
                                ✗
                              } @else {
                                ○
                              }
                              
                              @if (stage.retryCount > 0) {
                                <span class="absolute -top-1 -right-1 w-3 h-3 bg-amber-500 text-black text-[8px] font-bold rounded-full flex items-center justify-center">
                                  {{ stage.retryCount }}
                                </span>
                              }
                            </div>
                          </div>
                          @if (si < 5) {
                            <div class="w-2 h-px" [class]="getConnectorClass(stage.status)"></div>
                          }
                        }
                      </div>
                      
                      <!-- Stage Labels (condensed) -->
                      <div class="flex items-center justify-between mt-1 text-[9px] text-slate-500">
                        <span>Script</span>
                        <span>Trans</span>
                        <span>Voice</span>
                        <span>Video</span>
                        <span>Review</span>
                        <span>Upload</span>
                      </div>
                    </div>

                    <!-- Retry Info (if applicable) -->
                    @if (langJob.hasFailures || hasRetrying(langJob)) {
                      <div class="px-4 py-2 bg-slate-900/50 border-t border-slate-700/30">
                        @if (hasRetrying(langJob)) {
                          <div class="flex items-center justify-between text-xs">
                            <span class="text-amber-400">⟳ Retrying...</span>
                            <span class="text-amber-300 font-mono">
                              Attempt {{ getRetryInfo(langJob).count }}/{{ getRetryInfo(langJob).max }}
                            </span>
                          </div>
                        }
                        @if (langJob.hasFailures && getErrorMessage(langJob)) {
                          <p class="text-red-400 text-xs truncate mt-1">{{ getErrorMessage(langJob) }}</p>
                        }
                      </div>
                    }

                    <!-- Progress Bar -->
                    <div class="h-1 bg-slate-700/50">
                      <div class="h-full transition-all duration-500"
                           [class]="langJob.hasFailures ? 'bg-red-500' : langJob.isComplete ? 'bg-green-500' : 'bg-blue-500'"
                           [style.width.%]="langJob.progressPercent"></div>
                    </div>
                  </div>
                </button>
              }
            </div>
          </div>

          <!-- ═══════════════════════════════════════════════════════════════════════ -->
          <!-- 🟨 RIGHT PANEL: EDITOR + CONTROL PANEL                                 -->
          <!-- ═══════════════════════════════════════════════════════════════════════ -->
          <div class="flex-1 min-w-0 space-y-4">

            @if (selectedLanguage()) {
              <!-- Selected Language Header -->
              <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4">
                <div class="flex items-center justify-between">
                  <div class="flex items-center gap-3">
                    <span class="text-3xl">{{ getLanguageFlag(selectedLanguage()!.language) }}</span>
                    <div>
                      <h2 class="text-white font-bold text-lg">{{ selectedLanguage()!.languageName }}</h2>
                      <p class="text-slate-400 text-sm">{{ selectedLanguage()!.statusText }} · {{ selectedLanguage()!.progressPercent }}%</p>
                    </div>
                  </div>
                  
                  <!-- Quick Actions -->
                  <div class="flex items-center gap-2">
                    @if (selectedLanguage()!.hasFailures) {
                      <button (click)="retryLanguageJob(selectedLanguage()!.id)" 
                              class="px-3 py-1.5 bg-amber-900/50 hover:bg-amber-800/70 text-amber-300 text-xs font-medium rounded-lg border border-amber-700/50 transition-colors flex items-center gap-1.5">
                        <svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                          <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" 
                                d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"/>
                        </svg>
                        Retry
                      </button>
                    }
                    @if (selectedLanguage()!.youTubeUrl) {
                      <a [href]="selectedLanguage()!.youTubeUrl" target="_blank" 
                         class="px-3 py-1.5 bg-red-600 hover:bg-red-500 text-white text-xs font-medium rounded-lg transition-colors flex items-center gap-1.5">
                        <svg class="w-3.5 h-3.5" viewBox="0 0 24 24" fill="currentColor">
                          <path d="M23.498 6.186a3.016 3.016 0 0 0-2.122-2.136C19.505 3.545 12 3.545 12 3.545s-7.505 0-9.377.505A3.017 3.017 0 0 0 .502 6.186C0 8.07 0 12 0 12s0 3.93.502 5.814a3.016 3.016 0 0 0 2.122 2.136c1.871.505 9.376.505 9.376.505s7.505 0 9.377-.505a3.015 3.015 0 0 0 2.122-2.136C24 15.93 24 12 24 12s0-3.93-.502-5.814z"/>
                          <path fill="white" d="M9.545 15.568V8.432L15.818 12l-6.273 3.568z"/>
                        </svg>
                        Watch on YouTube
                      </a>
                    }
                  </div>
                </div>
              </div>

              <!-- Section 1: Script Editor -->
              @if (isPrimaryLanguage(selectedLanguage()!.language)) {
                <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl overflow-hidden">
                  <div class="flex items-center justify-between px-5 py-4 border-b border-slate-700/50">
                    <div class="flex items-center gap-3">
                      <h3 class="text-white font-semibold flex items-center gap-2">
                        <span>📝</span> Script Editor
                        <span class="px-2 py-0.5 bg-amber-500/15 text-amber-300 text-xs rounded-full">Primary</span>
                      </h3>
                      @if (jobDetail()?.script?.isEdited) {
                        <span class="px-2 py-0.5 bg-purple-900/50 text-purple-300 text-xs rounded-full">Edited</span>
                      }
                      <span class="text-slate-500 text-xs">v{{ jobDetail()?.script?.version || 1 }}</span>
                    </div>
                    <button (click)="scriptEditorExpanded.set(!scriptEditorExpanded())"
                            class="p-1.5 text-slate-400 hover:text-white hover:bg-slate-700/50 rounded-lg transition-colors">
                      <svg class="w-4 h-4 transition-transform" [class.rotate-180]="scriptEditorExpanded()" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 9l-7 7-7-7"/>
                      </svg>
                    </button>
                  </div>

                  <!-- INLINE APPROVAL BAR — visible immediately when script is awaiting review -->
                  @if (showApprovalControls()) {
                    <div class="px-5 py-4 bg-gradient-to-r from-amber-900/30 via-fuchsia-500/10 to-amber-900/30 border-b border-amber-700/40">
                      <div class="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-3">
                        <div class="flex items-start gap-3">
                          <div class="text-2xl">🔒</div>
                          <div>
                            <div class="text-white font-semibold text-sm">Awaiting your approval</div>
                            <div class="text-amber-200/70 text-xs">
                              Approve to lock this script and start Voice + Video. Request changes to regenerate with feedback.
                            </div>
                          </div>
                        </div>
                        <div class="flex items-center gap-2 flex-wrap">
                          <button (click)="openPrimaryApprovalModal(true)"
                                  class="px-4 py-2 bg-emerald-600 hover:bg-emerald-500 text-white text-sm font-semibold rounded-lg transition-colors shadow-lg shadow-emerald-900/30">
                            ✓ Approve &amp; Lock
                          </button>
                          <button (click)="openPrimaryApprovalModal(false)"
                                  class="px-3 py-2 bg-red-900/50 hover:bg-red-800/70 text-red-300 text-sm font-medium rounded-lg border border-red-800 transition-colors">
                            ✕ Request Changes
                          </button>
                          <label class="flex items-center gap-2 text-slate-300 text-xs whitespace-nowrap">
                            <input type="checkbox" [(ngModel)]="triggerSecondaryOnApprove"
                                   class="rounded border-slate-600 bg-slate-900 text-amber-300 focus:ring-amber-400/60">
                            Auto-start secondaries
                          </label>
                        </div>
                      </div>
                    </div>
                  }
                  
                  @if (scriptEditorExpanded()) {
                    <div class="p-5 space-y-4">
                      <!-- Title -->
                      <div class="group">
                        <div class="flex items-center justify-between mb-1">
                          <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">Title</label>
                          <button (click)="openScriptEditor('title')" class="text-blue-400 hover:text-blue-300 text-xs opacity-0 group-hover:opacity-100 transition-opacity">Edit</button>
                        </div>
                        <p class="text-white text-sm bg-slate-900/30 rounded-lg px-3 py-2">{{ jobDetail()?.script?.title || 'Not generated yet' }}</p>
                      </div>
                      
                      <!-- Description -->
                      <div class="group">
                        <div class="flex items-center justify-between mb-1">
                          <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">Description</label>
                          <button (click)="openScriptEditor('description')" class="text-blue-400 hover:text-blue-300 text-xs opacity-0 group-hover:opacity-100 transition-opacity">Edit</button>
                        </div>
                        <p class="text-slate-300 text-sm bg-slate-900/30 rounded-lg px-3 py-2 line-clamp-3">{{ jobDetail()?.script?.description || 'Not generated yet' }}</p>
                      </div>
                      
                      <!-- Narration -->
                      <div class="group">
                        <div class="flex items-center justify-between mb-1">
                          <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">
                            Narration ({{ jobDetail()?.script?.wordCount || 0 }} words)
                          </label>
                          <button (click)="openScriptEditor('narration')" class="text-blue-400 hover:text-blue-300 text-xs opacity-0 group-hover:opacity-100 transition-opacity">Edit</button>
                        </div>
                        <p class="text-slate-300 text-sm bg-slate-900/30 rounded-lg px-3 py-2 line-clamp-5 whitespace-pre-wrap">{{ jobDetail()?.script?.narrationText || 'Not generated yet' }}</p>
                      </div>
                      
                      <!-- Tags -->
                      <div class="group">
                        <div class="flex items-center justify-between mb-1">
                          <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">Tags</label>
                          <button (click)="openScriptEditor('tags')" class="text-blue-400 hover:text-blue-300 text-xs opacity-0 group-hover:opacity-100 transition-opacity">Edit</button>
                        </div>
                        <div class="flex flex-wrap gap-1.5">
                          @for (tag of jobDetail()?.script?.tags || []; track tag) {
                            <span class="px-2 py-0.5 bg-slate-700/50 text-slate-300 text-xs rounded-full">#{{ tag }}</span>
                          } @empty {
                            <span class="text-slate-500 text-sm">No tags yet</span>
                          }
                        </div>
                      </div>
                      
                      <!-- Actions -->
                      <div class="flex items-center gap-3 pt-3 border-t border-slate-700/50">
                        <button (click)="openVersionHistory()" class="text-slate-400 hover:text-white text-xs flex items-center gap-1 transition-colors">
                          <svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M12 8v4l3 3m6-3a9 9 0 11-18 0 9 9 0 0118 0z"/>
                          </svg>
                          Version History
                        </button>
                        <button (click)="openRegenerateModal()" class="text-amber-400 hover:text-amber-300 text-xs flex items-center gap-1 transition-colors">
                          <svg class="w-3.5 h-3.5" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                            <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M4 4v5h.582m15.356 2A8.001 8.001 0 004.582 9m0 0H9m11 11v-5h-.581m0 0a8.003 8.003 0 01-15.357-2m15.357 2H15"/>
                          </svg>
                          Regenerate with Feedback
                        </button>
                      </div>
                    </div>
                  }
                </div>
              } @else {
                <!-- Section 2: Translation Editor (for non-primary languages) -->
                <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl overflow-hidden">
                  <div class="flex items-center justify-between px-5 py-4 border-b border-slate-700/50">
                    <div class="flex items-center gap-3">
                      <h3 class="text-white font-semibold flex items-center gap-2">
                        <span>🌐</span> Translation
                      </h3>
                      <span class="px-2 py-0.5 bg-blue-900/30 text-blue-300 text-xs rounded-full">{{ selectedLanguage()!.languageName }}</span>
                      @if (selectedLanguage()!.translatedContent?.version) {
                        <span class="text-slate-500 text-xs">v{{ selectedLanguage()!.translatedContent?.version }}</span>
                      }
                    </div>
                    <button (click)="translationExpanded.set(!translationExpanded())" 
                            class="p-1.5 text-slate-400 hover:text-white hover:bg-slate-700/50 rounded-lg transition-colors">
                      <svg class="w-4 h-4 transition-transform" [class.rotate-180]="translationExpanded()" fill="none" stroke="currentColor" viewBox="0 0 24 24">
                        <path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M19 9l-7 7-7-7"/>
                      </svg>
                    </button>
                  </div>
                  
                  @if (translationExpanded()) {
                    <div class="p-5 space-y-4">
                      @if (selectedLanguage()!.translatedContent) {
                        <!-- Translated Title -->
                        <div class="group">
                          <div class="flex items-center justify-between mb-1">
                            <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">Title ({{ selectedLanguage()!.languageName }})</label>
                          </div>
                          <p class="text-white text-sm bg-slate-900/30 rounded-lg px-3 py-2">{{ selectedLanguage()!.translatedContent!.title || 'Not translated yet' }}</p>
                        </div>
                        
                        <!-- Translated Description -->
                        <div class="group">
                          <div class="flex items-center justify-between mb-1">
                            <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">Description ({{ selectedLanguage()!.languageName }})</label>
                          </div>
                          <p class="text-slate-300 text-sm bg-slate-900/30 rounded-lg px-3 py-2 line-clamp-3">{{ selectedLanguage()!.translatedContent!.description || 'Not translated yet' }}</p>
                        </div>
                        
                        <!-- Translated Narration -->
                        <div class="group">
                          <div class="flex items-center justify-between mb-1">
                            <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">
                              Narration ({{ selectedLanguage()!.languageName }})
                            </label>
                          </div>
                          <p class="text-slate-300 text-sm bg-slate-900/30 rounded-lg px-3 py-2 line-clamp-5 whitespace-pre-wrap">{{ selectedLanguage()!.translatedContent!.narrationText || 'Not translated yet' }}</p>
                        </div>
                        
                        <!-- Translated Tags -->
                        <div class="group">
                          <div class="flex items-center justify-between mb-1">
                            <label class="text-slate-400 text-xs font-semibold uppercase tracking-wider">Tags ({{ selectedLanguage()!.languageName }})</label>
                          </div>
                          <div class="flex flex-wrap gap-1.5">
                            @for (tag of selectedLanguage()!.translatedContent!.tags || []; track tag) {
                              <span class="px-2 py-0.5 bg-slate-700/50 text-slate-300 text-xs rounded-full">#{{ tag }}</span>
                            } @empty {
                              <span class="text-slate-500 text-sm">No tags yet</span>
                            }
                          </div>
                        </div>
                      } @else {
                        <div class="text-center py-8 text-slate-500">
                          <span class="text-3xl mb-2 block">🌐</span>
                          <p class="text-sm">Translation pending for {{ selectedLanguage()!.languageName }}</p>
                          <p class="text-xs mt-1">Translation stage: {{ selectedLanguage()!.translation.statusName }}</p>
                        </div>
                      }
                    </div>
                  }
                </div>
              }

              <!-- Section 3: Voice & Video Preview -->
              <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl overflow-hidden">
                <div class="flex items-center justify-between px-5 py-4 border-b border-slate-700/50">
                  <h3 class="text-white font-semibold flex items-center gap-2">
                    <span>🎬</span> Media Preview
                  </h3>
                </div>
                <div class="p-5">
                  <div class="grid grid-cols-2 gap-4">
                    <!-- Voice Audio -->
                    <div class="bg-slate-900/30 rounded-xl p-4">
                      <div class="flex items-center justify-between mb-3">
                        <span class="text-slate-400 text-xs font-semibold uppercase">🎙️ Voice</span>
                        @if (selectedLanguage()!.outputs.hasVoiceAudio) {
                          <span class="px-2 py-0.5 bg-green-900/30 text-green-300 text-xs rounded-full">Ready</span>
                        } @else {
                          <span class="px-2 py-0.5 bg-slate-700 text-slate-400 text-xs rounded-full">Pending</span>
                        }
                      </div>
                      @if (selectedLanguage()!.outputs.hasVoiceAudio) {
                        <button (click)="previewAudio(selectedLanguage()!)" 
                                class="w-full px-3 py-2 bg-indigo-600 hover:bg-indigo-500 text-white text-sm rounded-lg transition-colors flex items-center justify-center gap-2">
                          <svg class="w-4 h-4" fill="currentColor" viewBox="0 0 20 20">
                            <path fill-rule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zM9.555 7.168A1 1 0 008 8v4a1 1 0 001.555.832l3-2a1 1 0 000-1.664l-3-2z" clip-rule="evenodd"/>
                          </svg>
                          Play Audio
                        </button>
                      } @else {
                        <div class="text-center py-2 text-slate-500 text-xs">
                          Voice generation pending
                        </div>
                      }
                    </div>
                    
                    <!-- Video -->
                    <div class="bg-slate-900/30 rounded-xl p-4">
                      <div class="flex items-center justify-between mb-3">
                        <span class="text-slate-400 text-xs font-semibold uppercase">🎬 Video</span>
                        @if (selectedLanguage()!.outputs.hasVideo) {
                          <span class="px-2 py-0.5 bg-green-900/30 text-green-300 text-xs rounded-full">Ready</span>
                        } @else {
                          <span class="px-2 py-0.5 bg-slate-700 text-slate-400 text-xs rounded-full">Pending</span>
                        }
                      </div>
                      @if (selectedLanguage()!.outputs.hasVideo) {
                        <button (click)="previewVideo(selectedLanguage()!)" 
                                class="w-full px-3 py-2 bg-sky-600 hover:bg-sky-500 text-white text-sm rounded-lg transition-colors flex items-center justify-center gap-2">
                          <svg class="w-4 h-4" fill="currentColor" viewBox="0 0 20 20">
                            <path fill-rule="evenodd" d="M10 18a8 8 0 100-16 8 8 0 000 16zM9.555 7.168A1 1 0 008 8v4a1 1 0 001.555.832l3-2a1 1 0 000-1.664l-3-2z" clip-rule="evenodd"/>
                          </svg>
                          Watch Video
                        </button>
                      } @else {
                        <div class="text-center py-2 text-slate-500 text-xs">
                          Video generation pending
                        </div>
                      }
                    </div>
                  </div>
                </div>
              </div>

              <!-- Section 4: Approval Controls — rendered INLINE inside the Script Editor header
                   so the Approve/Reject buttons sit right next to the content being approved.
                   The old standalone card lived down below the Media Preview which the user
                   had to scroll past; see the inline banner at line ~350. -->

              <!-- Section 5: Upload Controls (shown when ready for upload) -->
              @if (showUploadControls()) {
                <div class="bg-gradient-to-br from-emerald-900/20 to-teal-900/20 border border-emerald-700/50 rounded-xl p-5">
                  <div class="flex items-start gap-4">
                    <div class="text-3xl">📤</div>
                    <div class="flex-1">
                      <h3 class="text-white font-semibold mb-1">Upload to YouTube</h3>
                      <p class="text-slate-400 text-sm mb-4">
                        Video is ready! Choose how to upload this language variant.
                      </p>
                      
                      <!-- Upload Mode Toggle -->
                      <div class="mb-4 p-3 bg-slate-900/30 rounded-lg">
                        <div class="flex items-center gap-4">
                          <span class="text-slate-400 text-sm">Upload Mode:</span>
                          <div class="flex items-center gap-1 bg-slate-800 rounded-lg p-1 relative">
                            @if (switchingUploadMode()) {
                              <div class="absolute inset-0 bg-slate-800/80 rounded-lg flex items-center justify-center z-10">
                                <span class="text-slate-400 text-xs animate-pulse">Switching...</span>
                              </div>
                            }
                            <button (click)="setUploadMode(selectedLanguage()!, false)"
                                    [disabled]="switchingUploadMode()"
                                    class="px-3 py-1.5 text-sm rounded-md transition-all disabled:opacity-50"
                                    [class]="!selectedLanguage()!.autoUpload 
                                      ? 'bg-gradient-to-r from-amber-500 to-fuchsia-500 text-white' 
                                      : 'text-slate-400 hover:text-white'">
                              📎 Manual
                            </button>
                            <button (click)="setUploadMode(selectedLanguage()!, true)"
                                    [disabled]="switchingUploadMode()"
                                    class="px-3 py-1.5 text-sm rounded-md transition-all disabled:opacity-50"
                                    [class]="selectedLanguage()!.autoUpload 
                                      ? 'bg-emerald-600 text-white' 
                                      : 'text-slate-400 hover:text-white'">
                              🤖 Automatic
                            </button>
                          </div>
                        </div>
                        <p class="text-slate-500 text-xs mt-2">
                          @if (selectedLanguage()!.autoUpload) {
                            Automatic mode will upload via YouTube API when triggered.
                          } @else {
                            Manual mode: Upload yourself, then paste the YouTube URL below.
                          }
                        </p>
                      </div>
                      
                      @if (selectedLanguage()!.autoUpload) {
                        <!-- Automatic Upload Button -->
                        <button (click)="triggerAutoUpload(selectedLanguage()!)"
                                [disabled]="uploadingLanguage() === selectedLanguage()!.id"
                                class="px-4 py-2 bg-emerald-600 hover:bg-emerald-500 disabled:bg-slate-600 text-white text-sm font-medium rounded-lg transition-colors flex items-center gap-2">
                          @if (uploadingLanguage() === selectedLanguage()!.id) {
                            <span class="animate-spin">⟳</span> Uploading...
                          } @else {
                            🚀 Upload to YouTube
                          }
                        </button>
                      } @else {
                        <!-- Manual Upload: YouTube URL Input -->
                        <div class="space-y-3">
                          <div class="text-slate-300 text-sm">
                            <p class="mb-2">📥 <strong>Step 1:</strong> Download the video file</p>
                            @if (selectedLanguage()!.outputs?.videoUrl) {
                              <a [href]="selectedLanguage()!.outputs?.videoUrl"
                                 download
                                 class="inline-flex items-center gap-2 px-3 py-1.5 bg-sky-600 hover:bg-sky-500 text-white text-sm rounded-lg transition-colors">
                                📥 Download Video
                              </a>
                            }
                          </div>
                          <div class="text-slate-300 text-sm">
                            <p class="mb-2">📤 <strong>Step 2:</strong> Upload to YouTube manually</p>
                          </div>
                          <div class="text-slate-300 text-sm">
                            <p class="mb-2">🔗 <strong>Step 3:</strong> Paste the YouTube URL below</p>
                            <div class="flex gap-2">
                              <input type="text" 
                                     [(ngModel)]="manualYouTubeUrl"
                                     placeholder="https://www.youtube.com/watch?v=..."
                                     class="flex-1 px-3 py-2 bg-slate-900 border border-slate-600 rounded-lg text-white text-sm focus:border-amber-400/70 focus:outline-none">
                              <button (click)="saveManualUpload(selectedLanguage()!)"
                                      [disabled]="!manualYouTubeUrl || savingManualUpload()"
                                      class="px-4 py-2 bg-emerald-600 hover:bg-emerald-500 disabled:bg-slate-600 text-white text-sm font-medium rounded-lg transition-colors">
                                @if (savingManualUpload()) {
                                  Saving...
                                } @else {
                                  ✓ Save URL
                                }
                              </button>
                            </div>
                          </div>
                        </div>
                      }
                    </div>
                  </div>
                </div>
              }

              <!-- Section 6: Upload Complete (shown when uploaded) -->
              @if (selectedLanguage()?.youTubeUrl) {
                <div class="bg-gradient-to-br from-green-900/20 to-emerald-900/20 border border-green-700/50 rounded-xl p-5">
                  <div class="flex items-start gap-4">
                    <div class="text-3xl">✅</div>
                    <div class="flex-1">
                      <h3 class="text-white font-semibold mb-1">Uploaded to YouTube</h3>
                      <p class="text-slate-400 text-sm mb-3">
                        This video has been published to YouTube.
                      </p>
                      <a [href]="selectedLanguage()!.youTubeUrl" 
                         target="_blank"
                         class="inline-flex items-center gap-2 px-4 py-2 bg-red-600 hover:bg-red-500 text-white text-sm font-medium rounded-lg transition-colors">
                        <svg class="w-5 h-5" viewBox="0 0 24 24" fill="currentColor">
                          <path d="M23.498 6.186a3.016 3.016 0 0 0-2.122-2.136C19.505 3.545 12 3.545 12 3.545s-7.505 0-9.377.505A3.017 3.017 0 0 0 .502 6.186C0 8.07 0 12 0 12s0 3.93.502 5.814a3.016 3.016 0 0 0 2.122 2.136c1.871.505 9.376.505 9.376.505s7.505 0 9.377-.505a3.015 3.015 0 0 0 2.122-2.136C24 15.93 24 12 24 12s0-3.93-.502-5.814zM9.545 15.568V8.432L15.818 12l-6.273 3.568z"/>
                        </svg>
                        Watch on YouTube
                      </a>
                    </div>
                  </div>
                </div>
              }

              <!-- Outputs Checklist -->
              <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
                <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
                  <span>📋</span> Outputs Checklist
                </h3>
                <div class="grid grid-cols-2 md:grid-cols-3 gap-3">
                  @for (output of getOutputsList(selectedLanguage()!); track output.key) {
                    <div class="flex items-center gap-2 p-2 rounded-lg bg-slate-900/30">
                      <span [class]="output.available ? 'text-green-400' : 'text-slate-600'" class="text-sm">
                        {{ output.available ? '✓' : '○' }}
                      </span>
                      <span class="text-slate-300 text-sm">{{ output.label }}</span>
                    </div>
                  }
                </div>
              </div>

            } @else {
              <!-- No Language Selected -->
              <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-12 text-center">
                <div class="text-5xl mb-4">👈</div>
                <h3 class="text-white font-semibold text-lg mb-2">Select a Language</h3>
                <p class="text-slate-400 text-sm">Click on a language card to view and edit its content</p>
              </div>
            }
          </div>
        </div>

        <!-- ══════════════════════════════════════════════════════════════════════════ -->
        <!-- 🟧 BOTTOM SECTION: QUEUE VIEW                                             -->
        <!-- ══════════════════════════════════════════════════════════════════════════ -->
        <div class="mt-6 bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4">
          <h3 class="text-white font-semibold mb-3 flex items-center gap-2">
            <span>📊</span> Pipeline Queue
          </h3>
          <div class="flex items-center gap-2 overflow-x-auto pb-2 custom-scrollbar">
            @for (langJob of languageJobs(); track langJob.id; let i = $index) {
              <div class="flex items-center gap-2 shrink-0">
                <button (click)="selectLanguage(langJob)"
                        class="px-3 py-2 rounded-lg flex items-center gap-2 transition-all"
                        [class]="getQueueItemClass(langJob)">
                  <span class="text-xs font-bold w-5 h-5 rounded-full flex items-center justify-center"
                        [class]="getQueueNumberClass(langJob)">
                    {{ i + 1 }}
                  </span>
                  <span class="text-sm font-medium">{{ langJob.languageCode }}</span>
                  @if (langJob.isComplete) {
                    <span class="text-green-400 text-xs">✓</span>
                  } @else if (langJob.isProcessing) {
                    <span class="w-1.5 h-1.5 bg-blue-400 rounded-full animate-pulse"></span>
                  } @else if (langJob.hasFailures) {
                    <span class="text-red-400 text-xs">✗</span>
                  }
                </button>
                @if (i < languageJobs().length - 1) {
                  <span class="text-slate-600">→</span>
                }
              </div>
            }
          </div>
        </div>

        <!-- Job Metadata -->
        <div class="mt-4 bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5">
          <h3 class="text-white font-semibold mb-4 flex items-center gap-2">
            <span>ℹ️</span> Job Details
          </h3>
          <div class="grid grid-cols-2 md:grid-cols-4 gap-4 text-sm">
            <div>
              <p class="text-slate-500 text-xs mb-1">Job ID</p>
              <p class="text-slate-300 font-mono text-xs truncate">{{ job()!.jobId }}</p>
            </div>
            <div>
              <p class="text-slate-500 text-xs mb-1">Niche</p>
              <app-niche-badge [niche]="job()!.niche"/>
            </div>
            <div>
              <p class="text-slate-500 text-xs mb-1">Created</p>
              <p class="text-slate-300 text-xs">{{ formatDateFull(job()!.created) }}</p>
            </div>
            <div>
              <p class="text-slate-500 text-xs mb-1">Last Updated</p>
              <p class="text-slate-300 text-xs">{{ formatDateFull(job()!.updated) }}</p>
            </div>
          </div>
        </div>
      </div>
    }

    <!-- ══════════════════════════════════════════════════════════════════════════ -->
    <!-- MODALS                                                                    -->
    <!-- ══════════════════════════════════════════════════════════════════════════ -->

    <!-- Script Editor Modal -->
    @if (showScriptEditorModal()) {
      <div class="fixed inset-0 bg-black/70 backdrop-blur-sm z-50 flex items-center justify-center p-4"
           (click)="showScriptEditorModal.set(false)">
        <div class="bg-slate-950/60 border border-white/10 rounded-2xl p-6 w-full max-w-2xl shadow-2xl max-h-[80vh] overflow-y-auto"
             (click)="$event.stopPropagation()">
          <h3 class="text-white text-lg font-bold mb-4">Edit {{ editingField() | titlecase }}</h3>
          
          @if (editingField() === 'title') {
            <input type="text" [(ngModel)]="editingTitle"
                   class="w-full bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70 mb-4">
          } @else if (editingField() === 'description') {
            <textarea [(ngModel)]="editingDescription"
                      rows="8"
                      class="w-full bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70 resize-none mb-4">
            </textarea>
          } @else if (editingField() === 'narration') {
            <textarea [(ngModel)]="editingNarration"
                      rows="8"
                      class="w-full bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70 resize-none mb-4">
            </textarea>
          } @else if (editingField() === 'tags') {
            <input type="text" [(ngModel)]="editingTagsString"
                   placeholder="Comma-separated tags (e.g., dharma, philosophy, wisdom)"
                   class="w-full bg-slate-900 border border-slate-700 text-slate-200 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70 mb-4">
          }
          
          <div class="mb-4">
            <label class="text-slate-400 text-xs mb-1 block">Change Note (optional)</label>
            <input type="text" [(ngModel)]="editChangeNote" placeholder="Brief description of your changes"
                   class="w-full bg-slate-900 border border-slate-700 text-slate-200 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
          </div>
          
          <div class="flex gap-3">
            <button (click)="showScriptEditorModal.set(false)"
                    class="flex-1 px-4 py-2.5 bg-slate-700 hover:bg-slate-600 text-slate-200 font-medium rounded-lg transition-colors text-sm">
              Cancel
            </button>
            <button (click)="saveScriptEdit()"
                    [disabled]="savingScript()"
                    class="flex-1 px-4 py-2.5 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-medium rounded-lg transition-colors text-sm disabled:opacity-50">
              @if (savingScript()) {
                <svg class="w-4 h-4 animate-spin inline mr-1" fill="none" viewBox="0 0 24 24">
                  <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"/>
                  <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z"/>
                </svg>
              }
              Save Changes
            </button>
          </div>
        </div>
      </div>
    }

    <!-- Primary Approval Modal -->
    @if (showPrimaryApprovalModal()) {
      <div class="fixed inset-0 bg-black/70 backdrop-blur-sm z-50 flex items-center justify-center p-4"
           (click)="showPrimaryApprovalModal.set(false)">
        <div class="bg-slate-950/60 border border-white/10 rounded-2xl p-6 w-full max-w-md shadow-2xl"
             (click)="$event.stopPropagation()">
          <h3 class="text-white text-lg font-bold mb-2">
            {{ primaryApprovalApprove() ? '🔒 Approve & Lock Script' : '✕ Request Changes' }}
          </h3>
          <p class="text-slate-400 text-sm mb-5">
            @if (primaryApprovalApprove()) {
              This will lock the script as the source of truth. It cannot be changed after this.
              @if (triggerSecondaryOnApprove) {
                <span class="text-amber-400 block mt-2">Secondary language pipelines will be triggered automatically.</span>
              }
            } @else {
              Provide feedback for script improvements. The script will be regenerated based on your feedback.
            }
          </p>
          @if (!primaryApprovalApprove()) {
            <textarea [(ngModel)]="primaryRejectionNote" placeholder="Describe the changes needed..."
                      rows="3"
                      class="w-full bg-slate-900 border border-slate-700 text-slate-200 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70 resize-none mb-4">
            </textarea>
          }
          <div class="flex gap-3">
            <button (click)="showPrimaryApprovalModal.set(false)"
                    class="flex-1 px-4 py-2.5 bg-slate-700 hover:bg-slate-600 text-slate-200 font-medium rounded-lg transition-colors text-sm">
              Cancel
            </button>
            <button (click)="confirmPrimaryApproval()"
                    [disabled]="approvingPrimary()"
                    [class]="primaryApprovalApprove()
                      ? 'flex-1 px-4 py-2.5 bg-emerald-600 hover:bg-emerald-500 text-white font-medium rounded-lg transition-colors text-sm disabled:opacity-50'
                      : 'flex-1 px-4 py-2.5 bg-amber-600 hover:bg-amber-500 text-white font-medium rounded-lg transition-colors text-sm disabled:opacity-50'">
              @if (approvingPrimary()) {
                <svg class="w-4 h-4 animate-spin inline mr-1" fill="none" viewBox="0 0 24 24">
                  <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"/>
                  <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z"/>
                </svg>
              }
              {{ primaryApprovalApprove() ? 'Approve & Lock' : 'Submit Feedback' }}
            </button>
          </div>
        </div>
      </div>
    }

    <!-- Regenerate Modal -->
    @if (showRegenerateModal()) {
      <div class="fixed inset-0 bg-black/70 backdrop-blur-sm z-50 flex items-center justify-center p-4"
           (click)="showRegenerateModal.set(false)">
        <div class="bg-slate-950/60 border border-white/10 rounded-2xl p-6 w-full max-w-md shadow-2xl"
             (click)="$event.stopPropagation()">
          <h3 class="text-white text-lg font-bold mb-2">🔄 Regenerate Script</h3>
          <p class="text-slate-400 text-sm mb-4">
            Provide feedback to guide the AI in generating a new version. Be specific about what should change.
          </p>
          <textarea [(ngModel)]="regenerateFeedback" placeholder="e.g., Make the introduction more engaging, add more historical context..."
                    rows="4"
                    class="w-full bg-slate-900 border border-slate-700 text-slate-200 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70 resize-none mb-4">
          </textarea>
          <div class="flex gap-3">
            <button (click)="showRegenerateModal.set(false)"
                    class="flex-1 px-4 py-2.5 bg-slate-700 hover:bg-slate-600 text-slate-200 font-medium rounded-lg transition-colors text-sm">
              Cancel
            </button>
            <button (click)="confirmRegenerate()"
                    [disabled]="regenerating() || !regenerateFeedback.trim()"
                    class="flex-1 px-4 py-2.5 bg-amber-500 hover:bg-amber-400 text-white font-medium rounded-lg transition-colors text-sm disabled:opacity-50">
              @if (regenerating()) {
                <svg class="w-4 h-4 animate-spin inline mr-1" fill="none" viewBox="0 0 24 24">
                  <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"/>
                  <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z"/>
                </svg>
              }
              Regenerate
            </button>
          </div>
        </div>
      </div>
    }

    <!-- Version History Modal -->
    @if (showVersionHistoryModal()) {
      <div class="fixed inset-0 bg-black/70 backdrop-blur-sm z-50 flex items-center justify-center p-4"
           (click)="showVersionHistoryModal.set(false)">
        <div class="bg-slate-950/60 border border-white/10 rounded-2xl p-6 w-full max-w-lg shadow-2xl"
             (click)="$event.stopPropagation()">
          <h3 class="text-white text-lg font-bold mb-4">📜 Version History</h3>
          
          @if (loadingVersions()) {
            <div class="flex justify-center py-8">
              <svg class="w-8 h-8 animate-spin text-amber-300" fill="none" viewBox="0 0 24 24">
                <circle class="opacity-25" cx="12" cy="12" r="10" stroke="currentColor" stroke-width="4"/>
                <path class="opacity-75" fill="currentColor" d="M4 12a8 8 0 018-8V0C5.373 0 0 5.373 0 12h4z"/>
              </svg>
            </div>
          } @else {
            <div class="space-y-2 max-h-80 overflow-y-auto">
              @for (version of scriptVersions(); track version.id) {
                <div class="flex items-center justify-between p-3 bg-slate-900/50 rounded-lg border border-slate-700/50"
                     [class.border-amber-400/70]="version.isActive">
                  <div class="flex items-center gap-3">
                    <span class="text-slate-300 text-sm font-medium">v{{ version.versionNumber }}</span>
                    <span class="px-2 py-0.5 text-xs rounded-full"
                          [class]="version.source === 'Human Edit' ? 'bg-purple-900/50 text-purple-300' : 'bg-blue-900/50 text-blue-300'">
                      {{ version.source }}
                    </span>
                    @if (version.isActive) {
                      <span class="px-2 py-0.5 bg-green-900/50 text-green-300 text-xs rounded-full">Active</span>
                    }
                  </div>
                  <div class="text-right">
                    <p class="text-slate-500 text-xs">{{ formatDateShort(version.createdAt) }}</p>
                    @if (!version.isActive) {
                      <button (click)="restoreVersion(version.id)" class="text-blue-400 hover:text-blue-300 text-xs">Restore</button>
                    }
                  </div>
                </div>
              } @empty {
                <p class="text-slate-500 text-center py-4">No version history available</p>
              }
            </div>
          }
          
          <div class="mt-4">
            <button (click)="showVersionHistoryModal.set(false)"
                    class="w-full px-4 py-2.5 bg-slate-700 hover:bg-slate-600 text-slate-200 font-medium rounded-lg transition-colors text-sm">
              Close
            </button>
          </div>
        </div>
      </div>
    }

    <!-- Channel Configuration Required Dialog -->
    @if (showChannelConfigDialog()) {
      <div class="fixed inset-0 bg-black/70 z-50 flex items-center justify-center p-4 animate-fadeIn"
           (click)="closeChannelConfigDialog()">
        <div class="bg-slate-800 rounded-2xl shadow-2xl max-w-lg w-full p-6 border border-slate-700"
             (click)="$event.stopPropagation()">
          <div class="flex items-start gap-4 mb-4">
            <div class="p-3 bg-amber-900/30 rounded-xl">
              <span class="text-3xl">⚙️</span>
            </div>
            <div>
              <h3 class="text-xl font-bold text-white">Channel Configuration Required</h3>
              <p class="text-slate-400 text-sm mt-1">
                Automatic upload requires YouTube API credentials to be configured.
              </p>
            </div>
          </div>
          
          @if (channelConfigError()) {
            <div class="bg-slate-900/50 rounded-xl p-4 mb-4">
              <p class="text-amber-400 font-medium mb-2">
                {{ channelConfigError()!.channelName }}
              </p>
              <p class="text-slate-400 text-sm mb-3">
                The following configuration is missing:
              </p>
              <ul class="space-y-2">
                @for (field of channelConfigError()!.missingConfig; track field) {
                  <li class="flex items-center gap-2 text-sm">
                    <span class="text-red-400">✗</span>
                    <span class="text-slate-300">{{ field }}</span>
                  </li>
                }
              </ul>
            </div>
            
            <div class="bg-blue-900/20 border border-blue-700/50 rounded-xl p-4 mb-4">
              <p class="text-blue-300 text-sm font-medium mb-2">💡 How to configure:</p>
              <ol class="text-slate-400 text-sm space-y-1 list-decimal list-inside">
                <li>Create a YouTube Data API project in Google Cloud Console</li>
                <li>Set up OAuth 2.0 credentials for the application</li>
                <li>Configure the channel ID and OAuth tokens in environment variables</li>
                <li>Restart the services to apply changes</li>
              </ol>
            </div>
          }
          
          <div class="flex gap-3">
            <button (click)="closeChannelConfigDialog()"
                    class="flex-1 px-4 py-2.5 bg-slate-700 hover:bg-slate-600 text-slate-200 font-medium rounded-lg transition-colors text-sm">
              Use Manual Upload
            </button>
            <a href="https://console.cloud.google.com/apis/credentials" 
               target="_blank"
               class="flex-1 px-4 py-2.5 bg-blue-600 hover:bg-blue-500 text-white font-medium rounded-lg transition-colors text-sm text-center">
              Open Google Console →
            </a>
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
    
    @keyframes pulse-border {
      0%, 100% { border-color: rgb(59 130 246 / 0.5); }
      50% { border-color: rgb(59 130 246); }
    }
    .animate-pulse-border {
      animation: pulse-border 2s ease-in-out infinite;
    }
    
    .custom-scrollbar::-webkit-scrollbar {
      width: 6px;
      height: 6px;
    }
    .custom-scrollbar::-webkit-scrollbar-track {
      background: rgb(30 41 59 / 0.5);
      border-radius: 3px;
    }
    .custom-scrollbar::-webkit-scrollbar-thumb {
      background: rgb(71 85 105);
      border-radius: 3px;
    }
    .custom-scrollbar::-webkit-scrollbar-thumb:hover {
      background: rgb(100 116 139);
    }
  `]
})
export class JobDetailComponent implements OnInit, OnDestroy {
  private pollInterval: any = null;
  private readonly svc   = inject(PipelineService);
  private readonly route = inject(ActivatedRoute);

  // ══════════════════════════════════════════════════════════════════════════════
  // SIGNALS
  // ══════════════════════════════════════════════════════════════════════════════

  job = signal<JobStatusResponse | null>(null);
  jobDetail = signal<JobDetailResponse | null>(null);
  loading = signal(true);
  
  // Selected language state
  selectedLanguage = signal<LanguageJobDto | null>(null);
  
  // UI expansion states
  scriptEditorExpanded = signal(true);
  translationExpanded = signal(true);

  // Script editing state
  showScriptEditorModal = signal(false);
  editingField = signal<'title' | 'description' | 'narration' | 'tags'>('title');
  editingTitle = '';
  editingDescription = '';
  editingNarration = '';
  editingTagsString = '';
  editChangeNote = '';
  savingScript = signal(false);

  // Primary approval state
  showPrimaryApprovalModal = signal(false);
  primaryApprovalApprove = signal(true);
  primaryRejectionNote = '';
  approvingPrimary = signal(false);
  triggerSecondaryOnApprove = true;

  // Regenerate state
  showRegenerateModal = signal(false);
  regenerateFeedback = '';
  regenerating = signal(false);

  // Version history state
  showVersionHistoryModal = signal(false);
  scriptVersions = signal<ContentVersionDto[]>([]);
  loadingVersions = signal(false);

  // Upload state
  uploadingLanguage = signal<string | null>(null);
  savingManualUpload = signal(false);
  manualYouTubeUrl = '';
  
  // Upload mode switching state
  switchingUploadMode = signal(false);
  showChannelConfigDialog = signal(false);
  channelConfigError = signal<{ channelName: string; missingConfig: string[] } | null>(null);

  // Constants
  readonly JobStatus = JobStatus;
  readonly StageStatus = StageStatus;
  readonly PIPELINE_STAGE_META = PIPELINE_STAGE_META;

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

  // ══════════════════════════════════════════════════════════════════════════════
  // COMPUTED VALUES
  // ══════════════════════════════════════════════════════════════════════════════

  languageJobs = computed<LanguageJobDto[]>(() => {
    // Use the new jobDetail API which has proper languageJobs
    const detail = this.jobDetail();
    const j = this.job();
    // Use primaryLanguage from jobDetail first, then job, default to Telugu (common for this app)
    const primaryLang = detail?.primaryLanguage ?? j?.primaryLanguage ?? Language.Telugu;

    if (detail?.languageJobs && detail.languageJobs.length > 0) {
      // Patch: force autoUpload to false (Manual) for new jobs if not set.
      // Also re-derive currentStageName / progressPercent / isProcessing / isComplete
      // from the per-stage statuses, because the server leaves them at 0/false/""
      // when a stage is AwaitingEdit (the pipeline is paused for human review).
      const patched = detail.languageJobs.map(lj => {
        const stageOrder: { stage: PipelineStage; st: StageStatusDto }[] = [
          { stage: PipelineStage.Script,      st: lj.script },
          { stage: PipelineStage.Translation, st: lj.translation },
          { stage: PipelineStage.Voice,       st: lj.voice },
          { stage: PipelineStage.Video,       st: lj.video },
          { stage: PipelineStage.Review,      st: lj.review },
          { stage: PipelineStage.Upload,      st: lj.upload },
        ];
        const isDone = (s: StageStatus) => s === StageStatus.Completed || s === StageStatus.Skipped;
        const completedCount = stageOrder.filter(x => isDone(x.st.status)).length;
        const activeEntry = stageOrder.find(x =>
          x.st.status === StageStatus.Processing ||
          x.st.status === StageStatus.Retrying  ||
          x.st.status === StageStatus.AwaitingEdit ||
          x.st.status === StageStatus.Failed
        );
        const firstPending = stageOrder.find(x => x.st.status === StageStatus.Pending);
        const currentStage = activeEntry?.stage ?? firstPending?.stage ?? PipelineStage.Upload;
        const activeStatus = activeEntry?.st.status;

        const isProcessing = activeStatus === StageStatus.Processing || activeStatus === StageStatus.Retrying;
        const hasFailures  = stageOrder.some(x => x.st.status === StageStatus.Failed);
        const isComplete   = stageOrder.every(x => isDone(x.st.status));
        const awaitingEdit = activeStatus === StageStatus.AwaitingEdit;

        // Progress = completed stages + a bump for "awaiting review" (stage did complete generation).
        const progressPercent = isComplete
          ? 100
          : Math.round(((completedCount + (awaitingEdit ? 0.5 : 0)) / 6) * 100);

        const stageLabel = PIPELINE_STAGE_META[currentStage]?.label || 'Script';
        const statusText = awaitingEdit
          ? `${stageLabel} · Awaiting Review`
          : activeStatus !== undefined
            ? `${stageLabel} · ${STAGE_STATUS_META[activeStatus]?.label ?? ''}`
            : stageLabel;

        return {
          ...lj,
          autoUpload: lj.autoUpload ?? false,
          currentStageName: lj.currentStageName?.trim() ? lj.currentStageName : stageLabel,
          statusText: lj.statusText?.trim() ? lj.statusText : statusText,
          progressPercent: lj.progressPercent > 0 ? lj.progressPercent : progressPercent,
          isProcessing: lj.isProcessing || isProcessing || awaitingEdit,
          isComplete: lj.isComplete || isComplete,
          hasFailures: lj.hasFailures || hasFailures,
        } as LanguageJobDto;
      });
      return this.sortLanguageJobs(patched, primaryLang);
    }

    // Fallback to legacy variants mapping if jobDetail not available
    if (!j || !j.variants || j.variants.length === 0) return [];

    const mapped = j.variants.map((v, index) => {
      // Use individual stage statuses from API if available
      const hasStageStatuses = v.scriptStatus !== undefined && v.scriptStatus !== null;

      let currentStage: PipelineStage;
      let isActive: boolean;
      let isComplete: boolean;
      let hasFailed: boolean;
      let progressPercent: number;

      if (hasStageStatuses) {
        // Use the new stage status data from API
        const stageOrder = [
          { stage: PipelineStage.Script, status: v.scriptStatus! },
          { stage: PipelineStage.Translation, status: v.translationStatus! },
          { stage: PipelineStage.Voice, status: v.voiceStatus! },
          { stage: PipelineStage.Video, status: v.videoStatus! },
          { stage: PipelineStage.Review, status: v.reviewStatus! },
          { stage: PipelineStage.Upload, status: v.uploadStatus! },
        ];

        // Find the current stage (first non-completed/non-skipped)
        const activeStage = stageOrder.find(s =>
          s.status === StageStatus.Processing ||
          s.status === StageStatus.Retrying ||
          s.status === StageStatus.Failed ||
          s.status === StageStatus.AwaitingEdit
        );
        const pendingStage = stageOrder.find(s => s.status === StageStatus.Pending);

        currentStage = activeStage?.stage ?? pendingStage?.stage ?? PipelineStage.Upload;
        isActive = stageOrder.some(s => s.status === StageStatus.Processing || s.status === StageStatus.Retrying);
        isComplete = stageOrder.every(s =>
          s.status === StageStatus.Completed ||
          s.status === StageStatus.Skipped
        );
        hasFailed = stageOrder.some(s => s.status === StageStatus.Failed);

        // Calculate progress: count completed + skipped stages
        const completedStages = stageOrder.filter(s =>
          s.status === StageStatus.Completed || s.status === StageStatus.Skipped
        ).length;
        progressPercent = Math.round((completedStages / 6) * 100);
      } else {
        // Legacy fallback using statusName
        currentStage = this.mapStatusToPipelineStage(v.statusName);
        isActive = this.isActiveVariantStatus(v.statusName);
        isComplete = v.statusName === 'Completed' || v.statusName === 'Approved' || v.statusName === 'Uploaded' || !!v.youTubeUrl;
        hasFailed = v.statusName === 'Failed';

        const stageOrder = [PipelineStage.Script, PipelineStage.Translation, PipelineStage.Voice, PipelineStage.Video, PipelineStage.Review, PipelineStage.Upload];
        const currentStageIndex = stageOrder.indexOf(currentStage);
        progressPercent = isComplete ? 100 : Math.round((currentStageIndex / 6) * 100);
      }

      // Create stage DTOs using API stage statuses if available
      const createStageDto = (stageName: string, apiStatus: StageStatus | undefined): StageStatusDto => {
        if (apiStatus !== undefined) {
          const isSkippedOrComplete = apiStatus === StageStatus.Completed || apiStatus === StageStatus.Skipped;
          return {
            status: apiStatus,
            statusName: STAGE_STATUS_META[apiStatus]?.label || 'Pending',
            retryCount: 0,
            maxRetries: 3,
            errorMessage: apiStatus === StageStatus.Failed ? v.error : undefined,
            errorCode: undefined,
            nextRetryAt: undefined,
            secondsUntilRetry: undefined,
            startedAt: undefined,
            completedAt: isSkippedOrComplete ? new Date().toISOString() : undefined,
            durationMs: undefined,
            canRetry: apiStatus === StageStatus.Failed,
            manualOverride: false,
          };
        }
        return this.createStageStatusDto(stageName, v.statusName, currentStage);
      };

      return {
        id: `${j.jobId}-${v.language}`,
        jobId: j.jobId,
        language: v.language,
        languageCode: LANGUAGE_META[v.language]?.code || 'EN',
        languageName: LANGUAGE_META[v.language]?.label || 'Unknown',
        currentStageName: PIPELINE_STAGE_META[currentStage]?.label || 'Script',
        statusText: v.statusName,
        progressPercent,
        hasFailures: hasFailed,
        isComplete,
        isProcessing: isActive,
        currentVersion: 1,
        humanActionCount: 0,
        script: createStageDto('Script', v.scriptStatus),
        translation: createStageDto('Translation', v.translationStatus),
        voice: createStageDto('Voice', v.voiceStatus),
        video: createStageDto('Video', v.videoStatus),
        review: createStageDto('Review', v.reviewStatus),
        upload: createStageDto('Upload', v.uploadStatus),
        outputs: {
          hasTitle: true,
          hasDescription: true,
          hasNarration: true,
          hasTags: true,
          hasVoiceAudio: !!v.videoFilePath,
          hasVideo: !!v.videoFilePath,
          hasThumbnail: false,
          voiceAudioUrl: v.videoFilePath ? v.videoFilePath.replace('.mp4', '.mp3') : undefined,
          videoUrl: v.videoFilePath,
          thumbnailUrl: undefined,
        },
        costs: {
          translationCostUsd: 0.05,
          voiceCostUsd: 0.10,
          videoCostUsd: 0.05,
          totalEstimatedUsd: 0.25 + (index * 0.05),
          actualCostUsd: isComplete ? 0.20 + (index * 0.05) : 0
        },
        reviewSummary: undefined,
        autoUpload: false, // PATCH: default to Manual mode
        isApproved: isComplete,
        youTubeUrl: v.youTubeUrl,
      } as LanguageJobDto;
    });

    // Sort the mapped jobs
    return this.sortLanguageJobs(mapped, primaryLang);
  });

  currentlyProcessingLang = computed(() => {
    const langs = this.languageJobs();
    const processing = langs.find(l => l.isProcessing);
    if (processing) {
      return { name: processing.languageName, stage: processing.currentStageName };
    }
    return null;
  });

  isAllComplete = computed(() => {
    const langs = this.languageJobs();
    return langs.length > 0 && langs.every(l => l.isComplete);
  });

  overallProgress = computed(() => {
    const langs = this.languageJobs();
    if (langs.length === 0) return 0;
    const totalProgress = langs.reduce((sum, l) => sum + l.progressPercent, 0);
    return Math.round(totalProgress / langs.length);
  });

  completedCount = computed(() => this.languageJobs().filter(l => l.isComplete).length);
  totalCount = computed(() => this.languageJobs().length);

  hasFailedVariants = computed(() => {
    const j = this.job();
    return j?.variants.some(v => v.statusName === 'Failed') ?? false;
  });

  // ══════════════════════════════════════════════════════════════════════════════
  // HELPER METHODS
  // ══════════════════════════════════════════════════════════════════════════════
  
  /**
   * Sort language jobs: primary language first, then processing, then by progress
   */
  private sortLanguageJobs(jobs: LanguageJobDto[], primaryLanguage: Language): LanguageJobDto[] {
    return [...jobs].sort((a, b) => {
      // Primary language always first
      const aIsPrimary = a.language === primaryLanguage;
      const bIsPrimary = b.language === primaryLanguage;
      if (aIsPrimary && !bIsPrimary) return -1;
      if (!aIsPrimary && bIsPrimary) return 1;
      
      // Currently processing next
      if (a.isProcessing && !b.isProcessing) return -1;
      if (!a.isProcessing && b.isProcessing) return 1;
      
      // Then by progress (higher progress first)
      if (a.progressPercent !== b.progressPercent) {
        return b.progressPercent - a.progressPercent;
      }
      
      // Then by language enum order
      return a.language - b.language;
    });
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // LIFECYCLE
  // ══════════════════════════════════════════════════════════════════════════════

  ngOnInit() {
    const id = this.route.snapshot.paramMap.get('id')!;
    const fetchJob = () => {
      this.svc.getJob(id).subscribe({
        next: job => {
          this.job.set(job);
          this.loading.set(false);
          
          // Auto-select first language if none selected
          if (!this.selectedLanguage() && this.languageJobs().length > 0) {
            // Find processing language first, otherwise first in queue
            const processing = this.languageJobs().find(l => l.isProcessing);
            this.selectedLanguage.set(processing || this.languageJobs()[0]);
          }
          
          // Update selected language data if it exists
          const selected = this.selectedLanguage();
          if (selected) {
            const updated = this.languageJobs().find(l => l.id === selected.id);
            if (updated) {
              this.selectedLanguage.set(updated);
            }
          }
        },
        error: () => this.loading.set(false),
      });
      
      this.svc.getJobDetail(id).subscribe({
        next: detail => this.jobDetail.set(detail),
        error: (err) => console.warn('JobDetail API not available, using legacy data:', err?.message || 'unknown error'),
      });
    };
    
    fetchJob();
    this.pollInterval = setInterval(fetchJob, 5000); // Poll every 5 seconds for live updates
  }

  ngOnDestroy() {
    if (this.pollInterval) {
      clearInterval(this.pollInterval);
      this.pollInterval = null;
    }
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // UI HELPERS
  // ══════════════════════════════════════════════════════════════════════════════

  selectLanguage(langJob: LanguageJobDto) {
    this.selectedLanguage.set(langJob);
  }

  getLanguageFlag(lang: Language): string {
    return this.languageFlags[lang] || '🌐';
  }

  isPrimaryLanguage(lang: Language): boolean {
    // Primary language is whichever language the user picked when creating the job.
    // `jobDetail()` (the full response) is the authoritative source; `job()` is the
    // lightweight status projection and doesn't always carry PrimaryLanguage.
    // Fall back: jobDetail → job → first-queued language → English.
    const primary =
        this.jobDetail()?.primaryLanguage
        ?? this.job()?.primaryLanguage
        ?? this.languageJobs()[0]?.language
        ?? Language.English;
    return lang === primary;
  }

  getStages(langJob: LanguageJobDto) {
    return [
      { stage: PipelineStage.Script, ...langJob.script },
      { stage: PipelineStage.Translation, ...langJob.translation },
      { stage: PipelineStage.Voice, ...langJob.voice },
      { stage: PipelineStage.Video, ...langJob.video },
      { stage: PipelineStage.Review, ...langJob.review },
      { stage: PipelineStage.Upload, ...langJob.upload },
    ];
  }

  hasRetrying(langJob: LanguageJobDto): boolean {
    const stages = this.getStages(langJob);
    return stages.some(s => s.status === StageStatus.Retrying);
  }

  getRetryInfo(langJob: LanguageJobDto): { count: number; max: number } {
    const stages = this.getStages(langJob);
    const retrying = stages.find(s => s.status === StageStatus.Retrying);
    return { count: retrying?.retryCount || 0, max: retrying?.maxRetries || 3 };
  }

  getErrorMessage(langJob: LanguageJobDto): string | undefined {
    const stages = this.getStages(langJob);
    const failed = stages.find(s => s.status === StageStatus.Failed);
    return failed?.errorMessage;
  }

  getOutputsList(langJob: LanguageJobDto) {
    return [
      { key: 'title', label: 'Title', available: langJob.outputs.hasTitle },
      { key: 'description', label: 'Description', available: langJob.outputs.hasDescription },
      { key: 'narration', label: 'Narration', available: langJob.outputs.hasNarration },
      { key: 'tags', label: 'Tags', available: langJob.outputs.hasTags },
      { key: 'voice', label: 'Voice Audio', available: langJob.outputs.hasVoiceAudio },
      { key: 'video', label: 'Video', available: langJob.outputs.hasVideo },
    ];
  }

  /**
   * Approval controls are shown ONLY for the primary-language script approval gate.
   * - Primary language + ScriptStatus == AwaitingEdit → "Approve & Lock Script" card.
   *
   * Post-video "approve for YouTube" flows through {@link showUploadControls} which has
   * its own Media Preview + Approve-for-Upload UI. That avoids the old bug where a
   * "Upload Approval" card appeared for a non-primary language while it was still at
   * Script stage (nothing to approve yet, misleading).
   */
  showApprovalControls(): boolean {
    const selected = this.selectedLanguage();
    if (!selected) return false;
    return this.isPrimaryLanguage(selected.language)
        && selected.script.status === StageStatus.AwaitingEdit;
  }

  /**
   * Show upload controls when:
   * - Video is completed
   * - Review is completed
   * - Upload is pending or failed
   * - NOT already uploaded (no YouTube URL)
   */
  showUploadControls(): boolean {
    const selected = this.selectedLanguage();
    if (!selected) return false;
    
    const videoComplete = selected.video.status === StageStatus.Completed;
    const reviewComplete = selected.review.status === StageStatus.Completed || 
                          selected.review.status === StageStatus.Skipped;
    const uploadPending = selected.upload.status === StageStatus.Pending || 
                          selected.upload.status === StageStatus.Failed;
    const notUploaded = !selected.youTubeUrl;
    
    return videoComplete && reviewComplete && uploadPending && notUploaded;
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // UPLOAD ACTIONS
  // ══════════════════════════════════════════════════════════════════════════════

  /**
   * Toggle upload mode between manual and automatic.
   * Validates channel configuration before enabling automatic mode.
   */
  setUploadMode(langJob: LanguageJobDto, autoUpload: boolean) {
    const jobId = this.job()?.jobId;
    if (!jobId) return;
    
    // Prevent double-clicks while switching
    if (this.switchingUploadMode()) return;

    // Don't do anything if already in the requested mode
    if (langJob.autoUpload === autoUpload) return;

    this.switchingUploadMode.set(true);
    this.channelConfigError.set(null);

    // Optimistically update local state for immediate UI feedback
    const updated = { ...langJob, autoUpload };
    this.selectedLanguage.set(updated);

    this.svc.setAutoUpload(jobId, langJob.language, autoUpload).subscribe({
      next: (result) => {
        this.switchingUploadMode.set(false);

        // Check if the mode was actually changed (it won't if channel not configured)
        if (result.autoUpload !== autoUpload && autoUpload === true) {
          // Channel not configured - show error dialog
          this.channelConfigError.set({
            channelName: result.channelName || langJob.languageName + ' Channel',
            missingConfig: result.missingConfig || []
          });
          this.showChannelConfigDialog.set(true);
          // Revert local state
          this.selectedLanguage.set({ ...langJob, autoUpload: false });
          return;
        }

        // Update local state with confirmed value
        this.selectedLanguage.set({ ...langJob, autoUpload: result.autoUpload });
        // Don't reload job - just use local state to prevent flicker
      },
      error: (err: any) => {
        this.switchingUploadMode.set(false);
        console.error('Failed to set upload mode:', err);

        // Revert local state
        this.selectedLanguage.set(langJob);

        // Check if the error contains channel config info
        if (err?.error?.data?.missingConfig) {
          this.channelConfigError.set({
            channelName: err.error.data.channelName || langJob.languageName + ' Channel',
            missingConfig: err.error.data.missingConfig || []
          });
          this.showChannelConfigDialog.set(true);
        } else {
          alert('Failed to change upload mode. Please try again.');
        }
      }
    });
  }

  /**
   * Close the channel config error dialog
   */
  closeChannelConfigDialog() {
    this.showChannelConfigDialog.set(false);
    this.channelConfigError.set(null);
  }

  /**
   * Trigger automatic upload via YouTube API
   */
  triggerAutoUpload(langJob: LanguageJobDto) {
    const jobId = this.job()?.jobId;
    if (!jobId) return;
    
    this.uploadingLanguage.set(langJob.id);
    
    this.svc.triggerUpload(jobId, [langJob.language]).subscribe({
      next: (result: { languagesTriggered: number }) => {
        this.uploadingLanguage.set(null);
        if (result.languagesTriggered > 0) {
          // Refresh job data to see the upload in progress
          this.reloadJob();
        } else {
          alert('No languages were ready for automatic upload. Check if video and review are complete.');
        }
      },
      error: (err: any) => {
        this.uploadingLanguage.set(null);
        console.error('Failed to trigger upload:', err);
        alert('Failed to trigger upload. Please try again.');
      }
    });
  }

  /**
   * Save a manually uploaded YouTube URL
   */
  saveManualUpload(langJob: LanguageJobDto) {
    const jobId = this.job()?.jobId;
    if (!jobId || !this.manualYouTubeUrl) return;
    
    this.savingManualUpload.set(true);
    
    this.svc.saveManualUpload(jobId, langJob.language, this.manualYouTubeUrl).subscribe({
      next: (result: { youTubeUrl: string; youTubeVideoId: string; monitoringStatus: string }) => {
        this.savingManualUpload.set(false);
        this.manualYouTubeUrl = '';
        
        // Update local state with YouTube URL
        const updated = { 
          ...langJob, 
          youTubeUrl: result.youTubeUrl,
          upload: { ...langJob.upload, status: StageStatus.Completed, statusName: 'Completed' }
        };
        this.selectedLanguage.set(updated);
        
        // Refresh job data
        this.reloadJob();
        
        alert(`Video saved! YouTube ID: ${result.youTubeVideoId}\nContent policy monitoring: ${result.monitoringStatus}`);
      },
      error: (err: any) => {
        this.savingManualUpload.set(false);
        console.error('Failed to save manual upload:', err);
        alert(err.error?.message || 'Failed to save YouTube URL. Please check the URL format.');
      }
    });
  }

  /**
   * Reload job data from API
   */
  private reloadJob() {
    const id = this.job()?.jobId;
    if (!id) return;
    
    this.svc.getJob(id).subscribe({
      next: job => {
        this.job.set(job);
        // Update selected language if exists
        const selected = this.selectedLanguage();
        if (selected) {
          const updated = this.languageJobs().find(l => l.id === selected.id);
          if (updated) {
            this.selectedLanguage.set(updated);
          }
        }
      }
    });
    
    this.svc.getJobDetail(id).subscribe({
      next: detail => this.jobDetail.set(detail)
    });
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // STYLE HELPERS
  // ══════════════════════════════════════════════════════════════════════════════

  getQueueBadgeClass(langJob: LanguageJobDto): string {
    if (langJob.isComplete) return 'bg-green-600 text-white';
    if (langJob.isProcessing) return 'bg-blue-600 text-white';
    if (langJob.hasFailures) return 'bg-red-600 text-white';
    return 'bg-slate-700 text-slate-300';
  }

  getStatusBadgeClass(langJob: LanguageJobDto): string {
    if (langJob.isComplete) return 'bg-green-900/50 text-green-300';
    if (langJob.isProcessing) return 'bg-blue-900/50 text-blue-300';
    if (langJob.hasFailures) return 'bg-red-900/50 text-red-300';
    return 'bg-slate-700 text-slate-400';
  }

  getStageIconClass(status: StageStatus): string {
    const base = 'border ';
    switch (status) {
      case StageStatus.Completed: return base + 'bg-green-900/50 border-green-500 text-green-400';
      case StageStatus.Skipped: return base + 'bg-green-900/50 border-green-500 text-green-400'; // Same as Completed
      case StageStatus.Processing: return base + 'bg-blue-900/50 border-blue-500 text-blue-400';
      case StageStatus.Retrying: return base + 'bg-amber-900/50 border-amber-500 text-amber-400';
      case StageStatus.Failed: return base + 'bg-red-900/50 border-red-500 text-red-400';
      default: return base + 'bg-slate-800/50 border-slate-600 text-slate-500';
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

  getQueueItemClass(langJob: LanguageJobDto): string {
    const selected = this.selectedLanguage()?.id === langJob.id;
    const base = 'border ';
    if (selected) return base + 'bg-amber-500/15 border-amber-400/70 text-white';
    if (langJob.isComplete) return base + 'bg-green-900/20 border-green-700/50 text-green-300';
    if (langJob.isProcessing) return base + 'bg-blue-900/20 border-blue-700/50 text-blue-300';
    if (langJob.hasFailures) return base + 'bg-red-900/20 border-red-700/50 text-red-300';
    return base + 'bg-slate-800/50 border-slate-700/50 text-slate-400';
  }

  getQueueNumberClass(langJob: LanguageJobDto): string {
    if (langJob.isComplete) return 'bg-green-600 text-white';
    if (langJob.isProcessing) return 'bg-blue-600 text-white';
    if (langJob.hasFailures) return 'bg-red-600 text-white';
    return 'bg-slate-700 text-slate-400';
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // ACTIONS
  // ══════════════════════════════════════════════════════════════════════════════

  retryAllFailed() {
    const j = this.job();
    if (!j) return;
    console.log('Retrying all failed variants for job:', j.jobId);
  }

  retryLanguageJob(langJobId: string) {
    console.log('Retrying language job:', langJobId);
  }

  approveForUpload(langJob: LanguageJobDto) {
    console.log('Approving for upload:', langJob.id);
  }

  rejectLanguage(langJob: LanguageJobDto) {
    console.log('Rejecting language:', langJob.id);
  }

  previewAudio(langJob: LanguageJobDto) {
    if (langJob.outputs?.voiceAudioUrl) {
      window.open(langJob.outputs.voiceAudioUrl, '_blank');
    }
  }

  previewVideo(langJob: LanguageJobDto) {
    if (langJob.outputs?.videoUrl) {
      window.open(langJob.outputs.videoUrl, '_blank');
    }
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // SCRIPT EDITING
  // ══════════════════════════════════════════════════════════════════════════════

  openScriptEditor(field: 'title' | 'description' | 'narration' | 'tags') {
    const script = this.jobDetail()?.script;
    if (!script) return;
    
    this.editingField.set(field);
    this.editingTitle = script.title || '';
    this.editingDescription = script.description || '';
    this.editingNarration = script.narrationText || '';
    this.editingTagsString = (script.tags || []).join(', ');
    this.editChangeNote = '';
    this.showScriptEditorModal.set(true);
  }

  saveScriptEdit() {
    const jobId = this.job()?.jobId;
    if (!jobId) return;
    
    this.savingScript.set(true);
    
    const request: EditScriptRequest = {
      changeNote: this.editChangeNote || undefined
    };
    
    switch (this.editingField()) {
      case 'title':
        request.title = this.editingTitle;
        break;
      case 'description':
        request.description = this.editingDescription;
        break;
      case 'narration':
        request.narrationText = this.editingNarration;
        break;
      case 'tags':
        request.tags = this.editingTagsString.split(',').map(t => t.trim()).filter(t => t);
        break;
    }
    
    this.svc.editScript(jobId, request).subscribe({
      next: (updatedScript) => {
        this.savingScript.set(false);
        this.showScriptEditorModal.set(false);
        const detail = this.jobDetail();
        if (detail) {
          this.jobDetail.set({ ...detail, script: updatedScript });
        }
      },
      error: (err) => {
        this.savingScript.set(false);
        console.error('Failed to save script edit:', err);
      }
    });
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // PRIMARY APPROVAL
  // ══════════════════════════════════════════════════════════════════════════════

  openPrimaryApprovalModal(approve: boolean) {
    this.primaryApprovalApprove.set(approve);
    this.primaryRejectionNote = '';
    this.showPrimaryApprovalModal.set(true);
  }

  confirmPrimaryApproval() {
    const jobId = this.job()?.jobId;
    if (!jobId) return;
    
    this.approvingPrimary.set(true);
    
    if (this.primaryApprovalApprove()) {
      const request: PrimaryApprovalRequest = {
        approved: true,
        triggerSecondaryLanguages: this.triggerSecondaryOnApprove,
      };
      
      this.svc.approvePrimaryLanguage(jobId, request).subscribe({
        next: () => {
          this.approvingPrimary.set(false);
          this.showPrimaryApprovalModal.set(false);
          this.svc.getJob(jobId).subscribe(updated => this.job.set(updated));
          // Refresh sidebar badge counts (Awaiting Approval no longer includes this job).
          this.svc.listJobs().subscribe();
        },
        error: (err) => {
          this.approvingPrimary.set(false);
          console.error('Failed to approve primary language:', err);
        }
      });
    } else {
      if (this.primaryRejectionNote.trim()) {
        this.svc.regenerateScript(jobId, this.primaryRejectionNote).subscribe({
          next: () => {
            this.approvingPrimary.set(false);
            this.showPrimaryApprovalModal.set(false);
            this.svc.getJob(jobId).subscribe(updated => this.job.set(updated));
            // Refresh sidebar badge counts — rejected job is no longer awaiting.
            this.svc.listJobs().subscribe();
          },
          error: (err) => {
            this.approvingPrimary.set(false);
            console.error('Failed to regenerate script:', err);
          }
        });
      }
    }
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // REGENERATE
  // ══════════════════════════════════════════════════════════════════════════════

  openRegenerateModal() {
    this.regenerateFeedback = '';
    this.showRegenerateModal.set(true);
  }

  confirmRegenerate() {
    const jobId = this.job()?.jobId;
    if (!jobId || !this.regenerateFeedback.trim()) return;
    
    this.regenerating.set(true);
    
    this.svc.regenerateScript(jobId, this.regenerateFeedback).subscribe({
      next: () => {
        this.regenerating.set(false);
        this.showRegenerateModal.set(false);
        this.svc.getJob(jobId).subscribe(updated => this.job.set(updated));
        // Refresh sidebar badge counts — regenerating clears the AwaitingApproval state.
        this.svc.listJobs().subscribe();
      },
      error: (err) => {
        this.regenerating.set(false);
        console.error('Failed to regenerate script:', err);
      }
    });
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // VERSION HISTORY
  // ══════════════════════════════════════════════════════════════════════════════

  openVersionHistory() {
    const jobId = this.job()?.jobId;
    if (!jobId) return;
    
    this.showVersionHistoryModal.set(true);
    this.loadingVersions.set(true);
    
    this.svc.getScriptVersions(jobId).subscribe({
      next: (versions) => {
        this.scriptVersions.set(versions);
        this.loadingVersions.set(false);
      },
      error: () => {
        this.loadingVersions.set(false);
      }
    });
  }

  restoreVersion(versionId: string) {
    this.svc.restoreVersion(versionId, VersionType.Script).subscribe({
      next: () => {
        const jobId = this.job()?.jobId;
        if (jobId) {
          this.svc.getScriptVersions(jobId).subscribe(versions => this.scriptVersions.set(versions));
          this.svc.getJobDetail(jobId).subscribe(detail => this.jobDetail.set(detail));
        }
      },
      error: (err) => {
        console.error('Failed to restore version:', err);
      }
    });
  }

  // ══════════════════════════════════════════════════════════════════════════════
  // HELPERS
  // ══════════════════════════════════════════════════════════════════════════════

  private createStageStatusDto(stageName: string, currentStatus: string, currentStage: PipelineStage): StageStatusDto {
    const stageOrder = [PipelineStage.Script, PipelineStage.Translation, PipelineStage.Voice, PipelineStage.Video, PipelineStage.Review, PipelineStage.Upload];
    const stageMap: Record<string, PipelineStage> = {
      'Script': PipelineStage.Script,
      'Translation': PipelineStage.Translation,
      'Voice': PipelineStage.Voice,
      'Video': PipelineStage.Video,
      'Review': PipelineStage.Review,
      'Upload': PipelineStage.Upload,
    };
    
    const thisStage = stageMap[stageName];
    const stageIndex = stageOrder.indexOf(thisStage);
    const currentIndex = stageOrder.indexOf(currentStage);
    
    let status: StageStatus;
    if (currentStatus === 'Failed') {
      status = stageIndex <= currentIndex ? StageStatus.Failed : StageStatus.Pending;
    } else if (currentStatus === 'Completed') {
      status = StageStatus.Completed;
    } else if (stageIndex < currentIndex) {
      status = StageStatus.Completed;
    } else if (stageIndex === currentIndex) {
      status = StageStatus.Processing;
    } else {
      status = StageStatus.Pending;
    }

    return {
      status,
      statusName: STAGE_STATUS_META[status]?.label || 'Pending',
      retryCount: 0,
      maxRetries: 3,
      errorMessage: undefined,
      errorCode: undefined,
      nextRetryAt: undefined,
      secondsUntilRetry: undefined,
      startedAt: undefined,
      completedAt: undefined,
      durationMs: undefined,
      canRetry: status === StageStatus.Failed,
      manualOverride: false,
    };
  }

  private mapStatusToPipelineStage(statusName: string): PipelineStage {
    if (statusName.includes('Script')) return PipelineStage.Script;
    if (statusName.includes('Translat')) return PipelineStage.Translation;
    if (statusName.includes('Voice')) return PipelineStage.Voice;
    if (statusName.includes('Video')) return PipelineStage.Video;
    if (statusName.includes('Review') || statusName.includes('Approval')) return PipelineStage.Review;
    if (statusName.includes('Upload') || statusName.includes('Completed')) return PipelineStage.Upload;
    return PipelineStage.Script;
  }

  isActiveVariantStatus(s: string) {
    return ['GeneratingVideo', 'GeneratingVoice', 'Translating', 'GeneratingScript', 'Uploading'].includes(s);
  }

  formatDate(iso: string) {
    const d = new Date(iso);
    const now = new Date();
    const diffH = Math.round((now.getTime() - d.getTime()) / 3_600_000);
    if (diffH < 1) return 'just now';
    if (diffH < 24) return `${diffH}h ago`;
    return d.toLocaleDateString('en-IN', { month: 'short', day: 'numeric' });
  }

  formatDateFull(iso: string) {
    return new Date(iso).toLocaleString('en-IN', {
      day: 'numeric', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit'
    });
  }

  formatDateShort(iso: string) {
    return new Date(iso).toLocaleDateString('en-IN', {
      month: 'short', day: 'numeric', hour: '2-digit', minute: '2-digit'
    });
  }
}
