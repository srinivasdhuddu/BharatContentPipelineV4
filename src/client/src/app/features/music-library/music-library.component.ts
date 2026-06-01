import { Component, inject, signal, computed, OnInit, OnDestroy } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Subject, takeUntil } from 'rxjs';
import { PipelineService } from '../../core/services/pipeline.service';
import { MusicTrack, MUSIC_MOODS, MUSIC_CATEGORIES } from '../../core/models/pipeline.models';

@Component({
  selector: 'app-music-library',
  standalone: true,
  imports: [FormsModule],
  template: `
  <div class="flex h-full gap-6">

    <!-- Main Content -->
    <div class="flex-1 space-y-6 overflow-y-auto">

      <!-- Page Header -->
      <div class="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
        <div>
          <h1 class="text-2xl font-bold text-white flex items-center gap-2">
            <span class="text-2xl">🎵</span> Music Library
          </h1>
          <p class="text-slate-400 text-sm mt-0.5">Browse and preview background music tracks</p>
        </div>
        <div class="text-sm text-slate-400">
          {{ filteredTracks().length }} tracks
          @if (activeFiltersCount() > 0) {
            <button (click)="clearFilters()" class="ml-2 text-amber-300 hover:text-amber-200">
              Clear filters
            </button>
          }
        </div>
      </div>

      <!-- Filters -->
      <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4">
        <div class="grid sm:grid-cols-4 gap-4">
          <!-- Search -->
          <div class="sm:col-span-1">
            <input type="text" [(ngModel)]="searchQuery" placeholder="Search tracks..."
                   class="w-full bg-slate-900 border border-slate-700 text-slate-200 placeholder-slate-500 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
          </div>
          <!-- Niche -->
          <select [(ngModel)]="selectedNiche"
                  class="bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
            <option value="All">All Niches</option>
            @for (niche of niches; track niche) {
              <option [value]="niche">{{ niche }}</option>
            }
          </select>
          <!-- Mood -->
          <select [(ngModel)]="selectedMood"
                  class="bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
            <option value="All">All Moods</option>
            @for (mood of moods; track mood) {
              <option [value]="mood">{{ mood }}</option>
            }
          </select>
          <!-- Category -->
          <select [(ngModel)]="selectedCategory"
                  class="bg-slate-900 border border-slate-700 text-slate-200 rounded-lg px-3 py-2 text-sm focus:outline-none focus:border-amber-400/70">
            <option value="All">All Categories</option>
            @for (cat of categories; track cat) {
              <option [value]="cat">{{ cat }}</option>
            }
          </select>
        </div>
      </div>

      <!-- Loading State -->
      @if (loading()) {
        <div class="space-y-3">
          @for (i of [1,2,3,4,5]; track i) {
            <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-4 animate-pulse">
              <div class="flex items-center gap-4">
                <div class="w-12 h-12 bg-slate-700 rounded-lg"></div>
                <div class="flex-1">
                  <div class="h-4 bg-slate-700 rounded w-1/3 mb-2"></div>
                  <div class="h-3 bg-slate-700 rounded w-1/4"></div>
                </div>
              </div>
            </div>
          }
        </div>
      } @else if (filteredTracks().length === 0) {
        <!-- Empty State -->
        <div class="bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-12 text-center">
          <div class="text-6xl mb-4">🎵</div>
          <h2 class="text-xl font-bold text-white mb-2">No Tracks Found</h2>
          <p class="text-slate-400 mb-4">Try adjusting your filters or search query.</p>
          <button (click)="clearFilters()"
                  class="px-4 py-2 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-medium rounded-lg transition-colors">
            Clear Filters
          </button>
        </div>
      } @else {
        <!-- Track List -->
        <div class="space-y-2">
          @for (track of filteredTracks(); track track.id) {
            <div (click)="selectTrack(track)"
                 [class]="selectedTrack()?.id === track.id ? 'border-amber-400/70/50 bg-slate-800' : 'border-slate-700/50 bg-slate-800/50 hover:bg-slate-800'"
                 class="border rounded-xl p-4 cursor-pointer transition-colors">
              <div class="flex items-center gap-4">
                <!-- Play Button -->
                <button (click)="togglePlay(track, $event)"
                        class="w-12 h-12 rounded-lg flex items-center justify-center shrink-0 transition-colors"
                        [class]="currentTrack()?.id === track.id && isPlaying() ? 'bg-gradient-to-r from-amber-500 to-fuchsia-500 text-white' : 'bg-slate-700 text-slate-300 hover:bg-slate-600'">
                  @if (currentTrack()?.id === track.id && isPlaying()) {
                    <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
                      <path d="M6 4h4v16H6V4zm8 0h4v16h-4V4z"/>
                    </svg>
                  } @else {
                    <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
                      <path d="M8 5v14l11-7z"/>
                    </svg>
                  }
                </button>

                <!-- Track Info -->
                <div class="flex-1 min-w-0">
                  <p class="text-white font-medium truncate">{{ track.title }}</p>
                  <p class="text-slate-400 text-sm truncate">{{ track.artist }}</p>
                </div>

                <!-- Tags -->
                <div class="hidden md:flex items-center gap-2">
                  <span class="px-2 py-1 bg-slate-700 text-slate-300 text-xs rounded">{{ track.mood }}</span>
                  <span class="px-2 py-1 bg-slate-700 text-slate-300 text-xs rounded">{{ track.category }}</span>
                </div>

                <!-- Duration & BPM -->
                <div class="text-right shrink-0">
                  <p class="text-white text-sm">{{ track.duration }}</p>
                  <p class="text-slate-500 text-xs">{{ track.bpm }} BPM</p>
                </div>
              </div>

              <!-- Progress Bar (when playing) -->
              @if (currentTrack()?.id === track.id) {
                <div class="mt-3 h-1 bg-slate-700 rounded-full overflow-hidden">
                  <div class="h-full bg-gradient-to-r from-amber-500 to-fuchsia-500 transition-all duration-200"
                       [style.width.%]="playProgress()"></div>
                </div>
              }
            </div>
          }
        </div>
      }
    </div>

    <!-- Detail Panel -->
    @if (selectedTrack(); as track) {
      <div class="hidden lg:block w-80 shrink-0 bg-slate-900/40 backdrop-blur-xl border border-white/10 rounded-xl p-5 h-fit sticky top-0">
        <div class="flex items-center justify-between mb-4">
          <h3 class="text-white font-semibold">Track Details</h3>
          <button (click)="closeDetail()" class="text-slate-400 hover:text-white">
            <svg class="w-5 h-5" fill="none" stroke="currentColor" stroke-width="2" viewBox="0 0 24 24">
              <path stroke-linecap="round" stroke-linejoin="round" d="M6 18L18 6M6 6l12 12"/>
            </svg>
          </button>
        </div>

        <!-- Album Art Placeholder -->
        <div class="aspect-square bg-gradient-to-br from-purple-500 to-pink-500 rounded-xl flex items-center justify-center mb-4">
          <span class="text-6xl">🎵</span>
        </div>

        <h4 class="text-white font-bold text-lg truncate">{{ track.title }}</h4>
        <p class="text-slate-400 truncate">{{ track.artist }}</p>

        <div class="mt-4 space-y-3">
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Duration</span>
            <span class="text-white">{{ track.duration }}</span>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">BPM</span>
            <span class="text-white">{{ track.bpm }}</span>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Category</span>
            <span class="text-white">{{ track.category }}</span>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Mood</span>
            <span class="text-white">{{ track.mood }}</span>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Niche</span>
            <span class="text-white">{{ track.niche }}</span>
          </div>
          <div class="flex justify-between text-sm">
            <span class="text-slate-400">Usage Count</span>
            <span class="text-white">{{ track.usageCount }} videos</span>
          </div>
        </div>

        <!-- Tags -->
        @if (track.tags.length > 0) {
          <div class="mt-4">
            <p class="text-slate-400 text-sm mb-2">Tags</p>
            <div class="flex flex-wrap gap-1">
              @for (tag of track.tags; track tag) {
                <span class="px-2 py-1 bg-slate-700 text-slate-300 text-xs rounded">{{ tag }}</span>
              }
            </div>
          </div>
        }

        <!-- Action Buttons -->
        <div class="mt-6 space-y-2">
          <button (click)="togglePlay(track, $event)"
                  class="w-full px-4 py-2.5 bg-gradient-to-r from-amber-500 to-fuchsia-500 hover:from-amber-400 hover:to-fuchsia-400 text-white font-medium rounded-lg transition-colors flex items-center justify-center gap-2">
            @if (currentTrack()?.id === track.id && isPlaying()) {
              <span>⏸</span> Pause
            } @else {
              <span>▶</span> Play Preview
            }
          </button>
        </div>
      </div>
    }

  </div>

  <!-- Now Playing Bar (Fixed Bottom) -->
  @if (currentTrack(); as track) {
    <div class="fixed bottom-0 left-0 right-0 bg-slate-900 border-t border-slate-700 px-6 py-3 z-40">
      <div class="max-w-7xl mx-auto flex items-center gap-4">
        <!-- Track Info -->
        <div class="flex items-center gap-3 flex-1 min-w-0">
          <div class="w-10 h-10 bg-gradient-to-br from-purple-500 to-pink-500 rounded flex items-center justify-center shrink-0">
            🎵
          </div>
          <div class="min-w-0">
            <p class="text-white text-sm font-medium truncate">{{ track.title }}</p>
            <p class="text-slate-400 text-xs truncate">{{ track.artist }}</p>
          </div>
        </div>

        <!-- Controls -->
        <div class="flex items-center gap-4">
          <button (click)="skipPrevious()" class="text-slate-400 hover:text-white transition-colors">
            <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
              <path d="M6 6h2v12H6zm3.5 6l8.5 6V6z"/>
            </svg>
          </button>
          <button (click)="togglePlay(track, $event)"
                  class="w-10 h-10 bg-white rounded-full flex items-center justify-center text-slate-900 hover:scale-105 transition-transform">
            @if (isPlaying()) {
              <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
                <path d="M6 4h4v16H6V4zm8 0h4v16h-4V4z"/>
              </svg>
            } @else {
              <svg class="w-5 h-5 ml-0.5" fill="currentColor" viewBox="0 0 24 24">
                <path d="M8 5v14l11-7z"/>
              </svg>
            }
          </button>
          <button (click)="skipNext()" class="text-slate-400 hover:text-white transition-colors">
            <svg class="w-5 h-5" fill="currentColor" viewBox="0 0 24 24">
              <path d="M6 18l8.5-6L6 6v12zM16 6v12h2V6h-2z"/>
            </svg>
          </button>
        </div>

        <!-- Progress -->
        <div class="hidden sm:flex items-center gap-3 flex-1">
          <span class="text-slate-400 text-xs w-10 text-right">{{ formatTime(currentTime()) }}</span>
          <div class="flex-1 h-1 bg-slate-700 rounded-full cursor-pointer" (click)="seekTo($event)">
            <div class="h-full bg-gradient-to-r from-amber-500 to-fuchsia-500 rounded-full transition-all"
                 [style.width.%]="playProgress()"></div>
          </div>
          <span class="text-slate-400 text-xs w-10">{{ track.duration }}</span>
        </div>

        <!-- Volume -->
        <div class="hidden md:flex items-center gap-2">
          <svg class="w-4 h-4 text-slate-400" fill="currentColor" viewBox="0 0 24 24">
            <path d="M3 9v6h4l5 5V4L7 9H3zm13.5 3c0-1.77-1.02-3.29-2.5-4.03v8.05c1.48-.73 2.5-2.25 2.5-4.02z"/>
          </svg>
          <input type="range" [(ngModel)]="volume" min="0" max="100"
                 class="w-20 h-1 bg-slate-700 rounded-lg appearance-none cursor-pointer accent-amber-500">
        </div>
      </div>
    </div>
  }
  `,
})
export class MusicLibraryComponent implements OnInit, OnDestroy {
  private readonly svc = inject(PipelineService);
  private readonly destroy$ = new Subject<void>();
  private progressInterval: ReturnType<typeof setInterval> | null = null;

  // State
  loading = signal(true);
  tracks = signal<MusicTrack[]>([]);
  selectedTrack = signal<MusicTrack | null>(null);
  currentTrack = signal<MusicTrack | null>(null);
  isPlaying = signal(false);
  currentTime = signal(0);
  volume = 70;

  // Filters
  searchQuery = '';
  selectedNiche = 'All';
  selectedMood = 'All';
  selectedCategory = 'All';

  niches = ['Health & Wellness', 'Technology', 'Education', 'Entertainment', 'Business', 'Cooking & Recipes', 'Travel', 'Sports', 'News'];
  moods = [...MUSIC_MOODS];
  categories = [...MUSIC_CATEGORIES];

  filteredTracks = computed(() => {
    return this.tracks().filter(track => {
      const matchesSearch = !this.searchQuery ||
        track.title.toLowerCase().includes(this.searchQuery.toLowerCase()) ||
        track.artist.toLowerCase().includes(this.searchQuery.toLowerCase()) ||
        track.tags.some(tag => tag.toLowerCase().includes(this.searchQuery.toLowerCase()));
      const matchesNiche = this.selectedNiche === 'All' || track.niche === this.selectedNiche;
      const matchesMood = this.selectedMood === 'All' || track.mood === this.selectedMood;
      const matchesCategory = this.selectedCategory === 'All' || track.category === this.selectedCategory;
      return matchesSearch && matchesNiche && matchesMood && matchesCategory;
    });
  });

  activeFiltersCount = computed(() => {
    let count = 0;
    if (this.selectedNiche !== 'All') count++;
    if (this.selectedMood !== 'All') count++;
    if (this.selectedCategory !== 'All') count++;
    if (this.searchQuery.trim()) count++;
    return count;
  });

  playProgress = computed(() => {
    const track = this.currentTrack();
    if (!track) return 0;
    return (this.currentTime() / track.durationSeconds) * 100;
  });

  ngOnInit() {
    this.loadTracks();
  }

  ngOnDestroy() {
    this.destroy$.next();
    this.destroy$.complete();
    this.stopProgress();
  }

  private loadTracks() {
    this.loading.set(true);
    this.svc.listMusicTracks().pipe(takeUntil(this.destroy$)).subscribe({
      next: (tracks) => {
        // If API returns empty, use mock data for demo
        if (tracks.length === 0) {
          this.tracks.set(this.getMockTracks());
        } else {
          this.tracks.set(tracks);
        }
        this.loading.set(false);
      },
      error: () => {
        this.tracks.set(this.getMockTracks());
        this.loading.set(false);
      }
    });
  }

  private getMockTracks(): MusicTrack[] {
    return [
      { id: '1', title: 'Morning Yoga Flow', artist: 'Zen Sounds', duration: '3:45', durationSeconds: 225, category: 'Ambient', niche: 'Health & Wellness', mood: 'Peaceful', bpm: 72, tags: ['yoga', 'meditation', 'calm'], usageCount: 156, dateAdded: '2024-01-15' },
      { id: '2', title: 'Tech Innovation', artist: 'Digital Dreams', duration: '2:58', durationSeconds: 178, category: 'Electronic', niche: 'Technology', mood: 'Inspiring', bpm: 110, tags: ['tech', 'modern', 'futuristic'], usageCount: 89, dateAdded: '2024-01-10' },
      { id: '3', title: 'Culinary Journey', artist: 'Kitchen Beats', duration: '4:12', durationSeconds: 252, category: 'Background', niche: 'Cooking & Recipes', mood: 'Happy', bpm: 95, tags: ['cooking', 'food', 'cheerful'], usageCount: 234, dateAdded: '2024-01-05' },
      { id: '4', title: 'Epic Documentary', artist: 'Cinematic Orchestra', duration: '5:30', durationSeconds: 330, category: 'Cinematic', niche: 'Education', mood: 'Dramatic', bpm: 85, tags: ['epic', 'documentary', 'orchestral'], usageCount: 178, dateAdded: '2024-01-12' },
      { id: '5', title: 'Business Success', artist: 'Corporate Sounds', duration: '3:15', durationSeconds: 195, category: 'Background', niche: 'Business', mood: 'Inspiring', bpm: 100, tags: ['corporate', 'professional'], usageCount: 312, dateAdded: '2024-01-08' },
      { id: '6', title: 'Travel Adventures', artist: 'World Music Collective', duration: '4:45', durationSeconds: 285, category: 'Upbeat', niche: 'Travel', mood: 'Energetic', bpm: 120, tags: ['adventure', 'travel', 'world'], usageCount: 267, dateAdded: '2024-01-18' },
      { id: '7', title: 'Sports Victory', artist: 'Arena Sounds', duration: '2:30', durationSeconds: 150, category: 'Upbeat', niche: 'Sports', mood: 'Energetic', bpm: 140, tags: ['sports', 'action', 'victory'], usageCount: 198, dateAdded: '2024-01-20' },
      { id: '8', title: 'Breaking News', artist: 'News Network', duration: '1:45', durationSeconds: 105, category: 'Intro', niche: 'News', mood: 'Tense', bpm: 108, tags: ['news', 'urgent', 'broadcast'], usageCount: 445, dateAdded: '2024-01-02' },
      { id: '9', title: 'Comedy Show', artist: 'Funny Tunes', duration: '2:20', durationSeconds: 140, category: 'Background', niche: 'Entertainment', mood: 'Happy', bpm: 115, tags: ['comedy', 'funny', 'playful'], usageCount: 189, dateAdded: '2024-01-14' },
      { id: '10', title: 'Peaceful Meditation', artist: 'Inner Peace', duration: '6:00', durationSeconds: 360, category: 'Ambient', niche: 'Health & Wellness', mood: 'Peaceful', bpm: 60, tags: ['meditation', 'mindfulness', 'calm'], usageCount: 423, dateAdded: '2024-01-01' },
    ];
  }

  clearFilters() {
    this.searchQuery = '';
    this.selectedNiche = 'All';
    this.selectedMood = 'All';
    this.selectedCategory = 'All';
  }

  selectTrack(track: MusicTrack) {
    this.selectedTrack.set(track);
  }

  closeDetail() {
    this.selectedTrack.set(null);
  }

  togglePlay(track: MusicTrack, event: Event) {
    event.stopPropagation();

    if (this.currentTrack()?.id === track.id) {
      if (this.isPlaying()) {
        this.pause();
      } else {
        this.play();
      }
    } else {
      this.currentTrack.set(track);
      this.currentTime.set(0);
      this.play();
    }
  }

  private play() {
    this.isPlaying.set(true);
    this.startProgress();
  }

  private pause() {
    this.isPlaying.set(false);
    this.stopProgress();
  }

  private startProgress() {
    this.stopProgress();
    this.progressInterval = setInterval(() => {
      const track = this.currentTrack();
      if (track && this.isPlaying()) {
        const newTime = this.currentTime() + 1;
        if (newTime >= track.durationSeconds) {
          this.skipNext();
        } else {
          this.currentTime.set(newTime);
        }
      }
    }, 1000);
  }

  private stopProgress() {
    if (this.progressInterval) {
      clearInterval(this.progressInterval);
      this.progressInterval = null;
    }
  }

  skipPrevious() {
    const tracks = this.filteredTracks();
    const currentIndex = tracks.findIndex(t => t.id === this.currentTrack()?.id);
    if (currentIndex > 0) {
      this.currentTrack.set(tracks[currentIndex - 1]);
      this.currentTime.set(0);
    }
  }

  skipNext() {
    const tracks = this.filteredTracks();
    const currentIndex = tracks.findIndex(t => t.id === this.currentTrack()?.id);
    if (currentIndex < tracks.length - 1) {
      this.currentTrack.set(tracks[currentIndex + 1]);
      this.currentTime.set(0);
    } else {
      this.isPlaying.set(false);
      this.stopProgress();
    }
  }

  seekTo(event: MouseEvent) {
    const track = this.currentTrack();
    if (!track) return;
    const element = event.currentTarget as HTMLElement;
    const rect = element.getBoundingClientRect();
    const percentage = (event.clientX - rect.left) / rect.width;
    this.currentTime.set(Math.floor(percentage * track.durationSeconds));
  }

  formatTime(seconds: number): string {
    const mins = Math.floor(seconds / 60);
    const secs = seconds % 60;
    return `${mins}:${secs.toString().padStart(2, '0')}`;
  }
}
