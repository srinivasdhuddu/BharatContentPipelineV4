import { Component, inject, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, takeUntil } from 'rxjs';
import { PipelineService } from '../../core/services/pipeline.service';
import { CharacterPortrait, NICHE_META, Niche } from '../../core/models/pipeline.models';

@Component({
  selector: 'app-characters',
  standalone: true,
  imports: [FormsModule, RouterLink],
  template: `
  <div class="flex h-full gap-6">

    <!-- Main Content -->
    <div class="flex-1 space-y-6 overflow-y-auto">

      <!-- Page Header -->
      <div class="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
        <div>
          <h1 class="text-2xl font-bold text-white flex items-center gap-2">
            <span class="text-2xl">👥</span> Character Gallery
          </h1>
          <p class="text-slate-400 text-sm mt-0.5">Browse AI-generated characters used in your videos</p>
        </div>
        <div class="text-sm text-slate-400">
          {{ filteredCharacters().length }} characters
          @if (activeFiltersCount() > 0) {
            <button (click)="clearFilters()" class="ml-2 text-amber-300 hover:text-amber-200">
              Clear filters
            </button>
          }
        </div>
      </div>

      <!-- Filters -->
      <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4">
        <div class="grid sm:grid-cols-3 gap-4">
          <!-- Search -->
          <input type="text" [(ngModel)]="searchQuery" placeholder="Search by name, role, or trait..."
                 class="bg-slate-900 border border-slate-700 text-slate-200 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
          <!-- Niche -->
          <select [(ngModel)]="selectedNiche"
                  class="bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
            <option value="All">All Niches</option>
            @for (niche of nicheOptions; track niche.value) {
              <option [value]="niche.value">{{ niche.label }}</option>
            }
          </select>
          <!-- Job -->
          <select [(ngModel)]="selectedJob"
                  class="bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
            <option value="All">All Jobs</option>
            @for (job of jobOptions(); track job) {
              <option [value]="job">{{ job }}</option>
            }
          </select>
        </div>
      </div>

      <!-- Loading State -->
      @if (loading()) {
        <div class="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 gap-4">
          @for (i of [1,2,3,4,5,6,7,8,9,10]; track i) {
            <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4 animate-pulse">
              <div class="w-20 h-20 bg-slate-700 rounded-full mx-auto mb-3"></div>
              <div class="h-4 bg-slate-700 rounded w-2/3 mx-auto mb-2"></div>
              <div class="h-3 bg-slate-700 rounded w-1/2 mx-auto"></div>
            </div>
          }
        </div>
      } @else if (filteredCharacters().length === 0) {
        <!-- Empty State -->
        <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-12 text-center">
          <div class="text-6xl mb-4">👤</div>
          <h2 class="text-xl font-bold text-white mb-2">No Characters Found</h2>
          <p class="text-slate-400 mb-4">Try adjusting your filters or search query.</p>
          <button (click)="clearFilters()"
                  class="px-4 py-2 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-medium rounded-lg transition-colors">
            Clear Filters
          </button>
        </div>
      } @else {
        <!-- Characters by Job -->
        @for (group of charactersByJob(); track group.jobTitle) {
          <div class="space-y-3">
            <div class="flex items-center justify-between">
              <h3 class="text-white font-semibold flex items-center gap-2">
                <span class="text-lg">🎬</span>
                {{ group.jobTitle }}
              </h3>
              <span class="text-slate-500 text-sm">{{ group.characters.length }} characters</span>
            </div>

            <div class="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-5 gap-4">
              @for (char of group.characters; track char.id) {
                <div (click)="selectCharacter(char)"
                     [class]="selectedCharacter()?.id === char.id ? 'border-amber-400/70 bg-slate-800' : 'border-slate-700/50 bg-slate-800/50 hover:bg-slate-800 hover:border-slate-600'"
                     class="border rounded-xl p-4 cursor-pointer transition-all text-center group">
                  <!-- Avatar -->
                  <div class="w-20 h-20 mx-auto rounded-full flex items-center justify-center text-white text-2xl font-bold mb-3 transition-transform group-hover:scale-105"
                       [style.background]="getCharacterGradient(char.name)">
                    @if (char.portraitUrl) {
                      <img [src]="char.portraitUrl" [alt]="char.name" class="w-full h-full rounded-full object-cover">
                    } @else {
                      {{ getInitials(char.name) }}
                    }
                  </div>

                  <!-- Name & Role -->
                  <p class="text-white font-medium truncate">{{ char.name }}</p>
                  <p class="text-slate-400 text-sm truncate">{{ char.role }}</p>

                  <!-- Usage -->
                  <p class="text-amber-300 text-xs mt-2">{{ char.usageCount }} scenes</p>
                </div>
              }
            </div>
          </div>
        }
      }
    </div>

    <!-- Detail Panel -->
    @if (selectedCharacter(); as char) {
      <div class="hidden lg:block w-80 shrink-0 bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5 h-fit sticky top-0">
        <div class="flex items-center justify-between mb-4">
          <h3 class="text-white font-semibold">Character Details</h3>
          <button (click)="closeDetail()" class="text-slate-400 hover:text-white">
            <svg class="w-5 h-5" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" d="M6 18L18 6M6 6l12 12"/>
            </svg>
          </button>
        </div>

        <!-- Large Avatar -->
        <div class="w-32 h-32 mx-auto rounded-full flex items-center justify-center text-white text-4xl font-bold mb-4"
             [style.background]="getCharacterGradient(char.name)">
          @if (char.portraitUrl) {
            <img [src]="char.portraitUrl" [alt]="char.name" class="w-full h-full rounded-full object-cover">
          } @else {
            {{ getInitials(char.name) }}
          }
        </div>

        <h4 class="text-white font-bold text-xl text-center">{{ char.name }}</h4>
        <p class="text-amber-300 text-center">{{ char.role }}</p>

        <!-- Description -->
        @if (char.description) {
          <p class="text-slate-400 text-sm mt-4 text-center">{{ char.description }}</p>
        }

        <!-- Traits -->
        @if (char.traits.length > 0) {
          <div class="mt-4">
            <p class="text-slate-500 text-xs uppercase tracking-wider mb-2">Traits</p>
            <div class="flex flex-wrap gap-1 justify-center">
              @for (trait of char.traits; track trait) {
                <span class="px-2 py-1 bg-slate-700 text-slate-300 text-xs rounded-full">{{ trait }}</span>
              }
            </div>
          </div>
        }

        <!-- Stats -->
        <div class="mt-6 space-y-3">
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">From Job</span>
            <a [routerLink]="['/jobs', char.jobId]" class="text-amber-300 hover:text-amber-200 truncate max-w-[150px]">
              {{ char.jobTitle }}
            </a>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Niche</span>
            <span class="text-white flex items-center gap-1">
              <span>{{ getNicheIcon(char.niche) }}</span>
              {{ getNicheName(char.niche) }}
            </span>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Created</span>
            <span class="text-white">{{ formatDate(char.createdAt) }}</span>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Usage</span>
            <span class="text-white">{{ char.usageCount }} scenes</span>
          </div>
        </div>

        <!-- Actions -->
        <div class="mt-6 space-y-2">
          <button (click)="regenerateCharacter(char)"
                  [disabled]="regenerating()"
                  class="w-full px-4 py-2.5 bg-purple-600 hover:bg-purple-700 disabled:opacity-50 text-white font-medium rounded-lg transition-colors flex items-center justify-center gap-2">
            @if (regenerating()) {
              <span class="animate-spin">↻</span> Regenerating...
            } @else {
              <span>🔄</span> Regenerate Portrait
            }
          </button>
          <button class="w-full px-4 py-2.5 bg-slate-700 hover:bg-slate-600 text-white font-medium rounded-lg transition-colors flex items-center justify-center gap-2">
            <span>⬇️</span> Download Portrait
          </button>
        </div>
      </div>
    }

  </div>
  `,
})
export class CharactersComponent implements OnInit, OnDestroy {
  private readonly svc = inject(PipelineService);
  private readonly destroy$ = new Subject<void>();

  // State
  loading = signal(true);
  characters = signal<CharacterPortrait[]>([]);
  selectedCharacter = signal<CharacterPortrait | null>(null);
  regenerating = signal(false);

  // Filters
  searchQuery = '';
  selectedNiche: string = 'All';
  selectedJob = 'All';

  nicheOptions = Object.entries(NICHE_META).map(([val, meta]) => ({
    value: val,
    label: meta.label
  }));

  jobOptions = computed(() => {
    const jobs = new Set(this.characters().map(c => c.jobTitle));
    return Array.from(jobs);
  });

  filteredCharacters = computed(() => {
    return this.characters().filter(char => {
      const matchesSearch = !this.searchQuery ||
        char.name.toLowerCase().includes(this.searchQuery.toLowerCase()) ||
        char.role.toLowerCase().includes(this.searchQuery.toLowerCase()) ||
        char.traits.some(t => t.toLowerCase().includes(this.searchQuery.toLowerCase()));
      const matchesNiche = this.selectedNiche === 'All' || String(char.niche) === this.selectedNiche;
      const matchesJob = this.selectedJob === 'All' || char.jobTitle === this.selectedJob;
      return matchesSearch && matchesNiche && matchesJob;
    });
  });

  charactersByJob = computed(() => {
    const filtered = this.filteredCharacters();
    const grouped = new Map<string, CharacterPortrait[]>();

    filtered.forEach(char => {
      const existing = grouped.get(char.jobTitle) || [];
      existing.push(char);
      grouped.set(char.jobTitle, existing);
    });

    return Array.from(grouped.entries()).map(([jobTitle, characters]) => ({
      jobTitle,
      characters
    }));
  });

  activeFiltersCount = computed(() => {
    let count = 0;
    if (this.selectedNiche !== 'All') count++;
    if (this.selectedJob !== 'All') count++;
    if (this.searchQuery.trim()) count++;
    return count;
  });

  ngOnInit() {
    this.loadCharacters();
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
  }

  private loadCharacters() {
    this.loading.set(true);
    this.svc.listCharacters().pipe(takeUntil(this.destroy$)).subscribe({
      next: (chars) => {
        if (chars.length === 0) {
          this.characters.set(this.getMockCharacters());
        } else {
          this.characters.set(chars);
        }
        this.loading.set(false);
      },
      error: () => {
        this.characters.set(this.getMockCharacters());
        this.loading.set(false);
      }
    });
  }

  private getMockCharacters(): CharacterPortrait[] {
    return [
      { id: 'char-001', name: 'Priya', role: 'Yoga Instructor', portraitUrl: '', jobId: 'JOB-003', jobTitle: 'Benefits of Yoga for Beginners', niche: Niche.HinduPhilosophy, createdAt: '2024-01-15', traits: ['Calm', 'Graceful', 'Encouraging'], description: 'A serene yoga instructor demonstrating poses.', usageCount: 24 },
      { id: 'char-002', name: 'Raj', role: 'Beginner Student', portraitUrl: '', jobId: 'JOB-003', jobTitle: 'Benefits of Yoga for Beginners', niche: Niche.HinduPhilosophy, createdAt: '2024-01-15', traits: ['Curious', 'Enthusiastic'], description: 'A young professional discovering yoga.', usageCount: 18 },
      { id: 'char-003', name: 'Dr. Meera', role: 'Health Expert', portraitUrl: '', jobId: 'JOB-003', jobTitle: 'Benefits of Yoga for Beginners', niche: Niche.HinduPhilosophy, createdAt: '2024-01-15', traits: ['Knowledgeable', 'Professional'], description: 'A medical professional explaining health benefits.', usageCount: 12 },
      { id: 'char-005', name: 'Ustad Rafi', role: 'Music Master', portraitUrl: '', jobId: 'JOB-007', jobTitle: 'Introduction to Indian Classical Music', niche: Niche.IndianCulture, createdAt: '2024-01-18', traits: ['Masterful', 'Patient', 'Revered'], description: 'A renowned classical musician teaching ragas.', usageCount: 32 },
      { id: 'char-006', name: 'Anjali', role: 'Young Vocalist', portraitUrl: '', jobId: 'JOB-007', jobTitle: 'Introduction to Indian Classical Music', niche: Niche.IndianCulture, createdAt: '2024-01-18', traits: ['Talented', 'Dedicated'], description: 'A promising young singer learning classical techniques.', usageCount: 28 },
      { id: 'char-008', name: 'Chef Imran', role: 'Master Chef', portraitUrl: '', jobId: 'JOB-009', jobTitle: 'Cooking Traditional Biryani', niche: Niche.IndianCulture, createdAt: '2024-01-20', traits: ['Expert', 'Passionate'], description: 'A celebrated chef known for authentic biryani.', usageCount: 45 },
      { id: 'char-009', name: 'Ammi', role: 'Home Cook', portraitUrl: '', jobId: 'JOB-009', jobTitle: 'Cooking Traditional Biryani', niche: Niche.IndianCulture, createdAt: '2024-01-20', traits: ['Nurturing', 'Traditional'], description: 'A grandmother sharing family recipes.', usageCount: 38 },
      { id: 'char-011', name: 'Arjun', role: 'Software Engineer', portraitUrl: '', jobId: 'JOB-012', jobTitle: 'AI Tools for Beginners', niche: Niche.TechForBharat, createdAt: '2024-01-22', traits: ['Smart', 'Approachable'], description: 'A tech professional explaining AI concepts.', usageCount: 56 },
      { id: 'char-012', name: 'Neha', role: 'Student', portraitUrl: '', jobId: 'JOB-012', jobTitle: 'AI Tools for Beginners', niche: Niche.TechForBharat, createdAt: '2024-01-22', traits: ['Curious', 'Quick Learner'], description: 'A college student discovering AI applications.', usageCount: 42 },
    ];
  }

  clearFilters() {
    this.searchQuery = '';
    this.selectedNiche = 'All';
    this.selectedJob = 'All';
  }

  selectCharacter(char: CharacterPortrait) {
    this.selectedCharacter.set(char);
  }

  closeDetail() {
    this.selectedCharacter.set(null);
  }

  regenerateCharacter(char: CharacterPortrait) {
    this.regenerating.set(true);
    this.svc.regenerateCharacter(char.id).pipe(takeUntil(this.destroy$)).subscribe({
      next: (updated) => {
        this.characters.update(chars =>
          chars.map(c => c.id === char.id ? updated : c)
        );
        this.selectedCharacter.set(updated);
        this.regenerating.set(false);
      },
      error: () => {
        // Mock success for demo
        setTimeout(() => this.regenerating.set(false), 2000);
      }
    });
  }

  getCharacterGradient(name: string): string {
    const gradients = [
      'linear-gradient(135deg, #667eea 0%, #764ba2 100%)',
      'linear-gradient(135deg, #f093fb 0%, #f5576c 100%)',
      'linear-gradient(135deg, #4facfe 0%, #00f2fe 100%)',
      'linear-gradient(135deg, #43e97b 0%, #38f9d7 100%)',
      'linear-gradient(135deg, #fa709a 0%, #fee140 100%)',
      'linear-gradient(135deg, #a8edea 0%, #fed6e3 100%)',
      'linear-gradient(135deg, #d299c2 0%, #fef9d7 100%)',
      'linear-gradient(135deg, #89f7fe 0%, #66a6ff 100%)',
    ];
    const index = name.charCodeAt(0) % gradients.length;
    return gradients[index];
  }

  getInitials(name: string): string {
    return name.split(' ').map(n => n[0]).join('').toUpperCase().slice(0, 2);
  }

  getNicheIcon(niche: Niche): string {
    return NICHE_META[niche]?.icon ?? '📄';
  }

  getNicheName(niche: Niche): string {
    return NICHE_META[niche]?.label ?? 'Unknown';
  }

  formatDate(iso: string): string {
    return new Date(iso).toLocaleDateString('en-IN', { month: 'short', day: 'numeric', year: 'numeric' });
  }
}
