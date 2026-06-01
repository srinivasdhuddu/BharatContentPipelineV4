import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { PipelineService } from '../../../core/services/pipeline.service';
import { StatusBadgeComponent } from '../../../shared/components/status-badge.component';
import { NicheBadgeComponent } from '../../../shared/components/niche-badge.component';
import { JobStatus, JobStatusResponse, Language, Niche, NICHE_META } from '../../../core/models/pipeline.models';

@Component({
  selector: 'app-job-list',
  standalone: true,
  imports: [RouterLink, FormsModule, StatusBadgeComponent, NicheBadgeComponent],
  template: `
  <div class="space-y-5 max-w-7xl mx-auto px-2 sm:px-0">

    <!-- Cinematic header -->
    <section class="relative overflow-hidden rounded-2xl border border-white/10 bg-slate-900/40 backdrop-blur-xl p-6">
      <div class="absolute -top-16 -right-16 w-64 h-64 rounded-full bg-amber-500/15 blur-3xl"></div>
      <div class="absolute -bottom-16 -left-16 w-72 h-72 rounded-full bg-cyan-500/10 blur-3xl"></div>
      <div class="relative flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
        <div>
          <div class="inline-flex items-center gap-2 px-3 py-1 rounded-full bg-white/5 border border-white/10 mb-2">
            <span class="w-1.5 h-1.5 rounded-full bg-amber-400 animate-pulse"></span>
            <span class="text-[11px] font-medium uppercase tracking-widest text-slate-300">Pipeline</span>
          </div>
          <h1 class="text-3xl font-bold bg-gradient-to-r from-white to-slate-300 bg-clip-text text-transparent">All Jobs</h1>
          <p class="text-slate-400 text-sm mt-1">
            <span class="text-amber-300 font-semibold">{{ filtered().length }}</span>
            <span class="text-slate-500"> of </span>
            <span class="text-slate-300 font-medium">{{ allJobs().length }}</span>
            <span class="text-slate-500"> jobs in this view</span>
          </p>
        </div>
        <a routerLink="/jobs/new"
           class="inline-flex items-center gap-2 px-5 py-2.5 rounded-xl bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-semibold text-sm transition-all shadow-lg shadow-fuchsia-500/30">
          <svg class="w-4 h-4" fill="none" stroke="currentColor" stroke-width="2.5" viewBox="0 0 24 24">
            <path stroke-linecap="round" stroke-linejoin="round" d="M12 4v16m8-8H4"/>
          </svg>
          New Job
        </a>
      </div>
    </section>

    <!-- Filters -->
    <div class="rounded-xl border border-white/10 bg-slate-900/40 backdrop-blur-xl p-3 flex flex-col sm:flex-row gap-2 sm:gap-3">
      <div class="relative flex-1">
        <svg class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-slate-500" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
          <path stroke-linecap="round" stroke-linejoin="round" d="M21 21l-6-6m2-5a7 7 0 11-14 0 7 7 0 0114 0"/>
        </svg>
        <input type="text" [(ngModel)]="searchQuery" (ngModelChange)="onSearchChange($event)" placeholder="Search topics..."
               class="w-full bg-slate-950/60 border border-white/10 text-slate-100 placeholder-slate-500 rounded-lg pl-9 pr-4 py-2 text-sm focus:outline-none focus:border-amber-400/60 focus:ring-2 focus:ring-amber-400/20 transition-all"/>
      </div>

      <div class="flex gap-2 sm:gap-3">
        <select [ngModel]="nicheFilter()" (ngModelChange)="onNicheFilterChange($event)"
                class="flex-1 sm:flex-none bg-slate-950/60 border border-white/10 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/60 min-w-0 sm:min-w-[140px]">
          <option value="">All Niches</option>
          @for (n of nicheOptions; track n.value) {
            <option [value]="n.value">{{ n.icon }} {{ n.label }}</option>
          }
        </select>

        <select [ngModel]="statusFilter()" (ngModelChange)="onStatusFilterChange($event)"
                class="flex-1 sm:flex-none bg-slate-950/60 border border-white/10 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/60 min-w-0 sm:min-w-[130px]">
          <option value="">All Statuses</option>
          <option value="active">Active</option>
          <option value="awaiting">Awaiting Approval</option>
          <option value="completed">Completed</option>
          <option value="failed">Failed</option>
        </select>
      </div>
    </div>

    <!-- Table -->
    <div class="rounded-2xl border border-white/10 bg-slate-900/40 backdrop-blur-xl overflow-hidden overflow-x-auto">
      <table class="w-full text-sm min-w-[640px]">
        <thead>
          <tr class="border-b border-white/5 bg-white/5">
            <th class="px-5 py-3.5 text-left text-[11px] font-semibold text-slate-400 uppercase tracking-widest">Topic</th>
            <th class="px-4 py-3.5 text-left text-[11px] font-semibold text-slate-400 uppercase tracking-widest">Niche</th>
            <th class="px-4 py-3.5 text-left text-[11px] font-semibold text-slate-400 uppercase tracking-widest">Status</th>
            <th class="px-4 py-3.5 text-left text-[11px] font-semibold text-slate-400 uppercase tracking-widest">Progress</th>
            <th class="px-4 py-3.5 text-left text-[11px] font-semibold text-slate-400 uppercase tracking-widest hidden md:table-cell">Created</th>
            <th class="px-4 py-3.5 text-left text-[11px] font-semibold text-slate-400 uppercase tracking-widest">Action</th>
          </tr>
        </thead>
        <tbody class="divide-y divide-white/5">
          @if (loading()) {
            @for (sk of [1,2,3,4]; track sk) {
              <tr>
                <td colspan="6" class="px-5 py-4">
                  <div class="h-4 bg-white/10 rounded animate-pulse w-3/4"></div>
                </td>
              </tr>
            }
          }
          @if (!loading() && filtered().length === 0) {
            <tr>
              <td colspan="6" class="px-5 py-16 text-center">
                <div class="text-5xl mb-2">🔍</div>
                <p class="text-slate-400 text-sm">No jobs match your filters</p>
              </td>
            </tr>
          }
          @for (job of filtered(); track job.jobId) {
            <tr class="hover:bg-white/5 transition-colors group">
              <td class="px-5 py-3.5">
                <p class="text-slate-100 font-medium truncate max-w-[220px] sm:max-w-xs group-hover:text-white transition-colors text-sm">
                  {{ job.topic }}
                </p>
              </td>
              <td class="px-4 py-3.5">
                <app-niche-badge [niche]="job.niche"/>
              </td>
              <td class="px-4 py-3.5">
                <app-status-badge [status]="job.status"/>
              </td>
              <td class="px-4 py-3.5">
                <div class="flex items-center gap-2">
                  <div class="flex-1 bg-slate-950/60 rounded-full h-1.5 w-20 overflow-hidden">
                    <div class="h-1.5 rounded-full transition-all bg-gradient-to-r from-amber-400 to-fuchsia-500 shadow-sm shadow-fuchsia-500/50"
                         [style.width.%]="variantProgress(job)">
                    </div>
                  </div>
                  <span class="text-slate-400 text-xs whitespace-nowrap">
                    {{ completedVariants(job) }}/{{ job.variants.length }}
                  </span>
                </div>
              </td>
              <td class="px-4 py-3.5 hidden md:table-cell">
                <span class="text-slate-400 text-xs">{{ formatDate(job.created) }}</span>
              </td>
              <td class="px-4 py-3.5">
                <a [routerLink]="['/jobs', job.jobId]"
                   class="inline-flex items-center gap-1 text-amber-300 hover:text-amber-200 text-xs font-semibold transition-colors">
                  View
                  <svg class="w-3 h-3" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
                    <path stroke-linecap="round" stroke-linejoin="round" d="M9 5l7 7-7 7"/>
                  </svg>
                </a>
              </td>
            </tr>
          }
        </tbody>
      </table>
    </div>

  </div>
  `,
})
export class JobListComponent implements OnInit {
  private readonly svc = inject(PipelineService);

  allJobs  = signal<JobStatusResponse[]>([]);
  loading  = signal(true);
  
  // Use signals for filter values to ensure proper reactivity
  searchQuery = '';
  nicheFilter = signal('');
  statusFilter = signal('');

  nicheOptions = Object.entries(NICHE_META).map(([val, meta]) => ({
    value: val, label: meta.label, icon: meta.icon
  }));

  ngOnInit() {
    this.svc.listJobs().subscribe(jobs => {
      this.allJobs.set(jobs);
      this.loading.set(false);
    });
  }

  // Change handlers to update signal values
  onSearchChange(value: string) {
    this.searchQuery = value;
  }

  onNicheFilterChange(value: string) {
    this.nicheFilter.set(value);
  }

  onStatusFilterChange(value: string) {
    this.statusFilter.set(value);
  }

  filtered = computed(() => {
    let jobs = this.allJobs();
    const query = this.searchQuery;
    const niche = this.nicheFilter();
    const status = this.statusFilter();
    
    if (query) {
      const q = query.toLowerCase();
      jobs = jobs.filter(j => j.topic.toLowerCase().includes(q));
    }
    if (niche !== '') {
      jobs = jobs.filter(j => j.niche === +niche);
    }
    if (status === 'active') {
      jobs = jobs.filter(j => j.status > JobStatus.Pending && j.status < JobStatus.AwaitingApproval);
    } else if (status === 'awaiting') {
      jobs = jobs.filter(j => j.status === JobStatus.AwaitingApproval);
    } else if (status === 'completed') {
      jobs = jobs.filter(j => j.status === JobStatus.Completed);
    } else if (status === 'failed') {
      jobs = jobs.filter(j => j.status === JobStatus.Failed);
    }
    return jobs;
  });

  completedVariants(job: JobStatusResponse) {
    return job.variants.filter(v => v.youTubeUrl).length;
  }

  variantProgress(job: JobStatusResponse) {
    if (job.variants.length === 0) {
      // Log warning for data integrity check - jobs should have variants
      console.warn(`Job ${job.jobId} has no variants - this may indicate a job creation issue`);
      return 0;
    }
    return Math.round((this.completedVariants(job) / job.variants.length) * 100);
  }

  formatDate(iso: string) {
    if (!iso) {
      console.warn('Missing date value in job data');
      return '';
    }
    const d = new Date(iso);
    return d.toLocaleDateString('en-IN', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
  }
}
