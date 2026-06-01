// ── Enums (mirror SharedLibrary C# enums) ────────────────────────────────────

export enum Niche {
  HinduPhilosophy   = 0,
  VedasAndUpanishads = 1,
  IndianHistory     = 2,
  MoralStories      = 3,
  TechForBharat     = 4,
  BhagavadGita      = 5,
  SocialInspiration = 6,
  IndianCulture     = 7,
}

export enum Language {
  English  = 0,
  Hindi    = 1,
  Telugu   = 2,
  Tamil    = 3,
  Kannada  = 4,
  Malayalam = 5,
  Bengali  = 6,
  Marathi  = 7,
  Gujarati = 8,
  Punjabi  = 9,
  Odia     = 10,
}

export enum JobStatus {
  Pending          = 0,
  GeneratingScript = 1,
  ScriptReady      = 2,
  Translating      = 3,
  TranslationReady = 4,
  GeneratingVoice  = 5,
  VoiceReady       = 6,
  GeneratingVideo  = 7,
  VideoReady       = 8,
  AwaitingApproval = 9,
  Approved         = 10,
  Rejected         = 11,
  Uploading        = 12,
  Completed        = 13,
  Failed           = 14,
}

// ── DTOs (mirror SharedLibrary C# DTOs) ──────────────────────────────────────

/**
 * V3.1 render-engine selector. Matches SharedLibrary.Enums.RenderMode ([Flags]).
 *  - Slideshow (0)              : legacy Shotstack slideshow path
 *  - CinematicBasic (1)         : Parallax2_5D — parallax + Ken Burns (RM.2 default)
 *  - Cinematic (7)              : 2.5D | WorldSim | CharacterAnimated (legacy combo)
 *  - BlenderParametric (8)      : RM.3 — high-quality 3D for complex scenes
 *  - BlenderAutoDirected (16)   : RM.4 — emotion-driven Blender + IRenderDirector
 */
export enum RenderMode {
  Slideshow           = 0,
  CinematicBasic      = 1,                       // Parallax2_5D
  Cinematic           = 1 | (1 << 1) | (1 << 2), // 2.5D | WorldSim | CharacterAnimated = 7
  BlenderParametric   = 1 << 3,                  // 8
  BlenderAutoDirected = 1 << 4,                  // 16
}

/**
 * Optional V3.1 style-lock hints. Forwarded to StyleService /api/style/lock
 * when RenderMode is Cinematic or Both.
 */
export interface StyleHint {
  artStyle?: string;       // e.g. "realistic-cinematic", "watercolor", "anime"
  colorPalette?: string;   // e.g. "warm-earthy", "cool-blue", "vibrant"
  textureStyle?: string;   // e.g. "smooth", "painterly", "grainy"
}

export interface CreateJobRequest {
  topic: string;
  niche: Niche;
  toneStyle: string;
  durationMinutes: number;
  primaryLanguage?: Language;
  renderMode?: RenderMode;   // V3.1 — defaults server-side to Slideshow
  styleHint?: StyleHint;     // V3.1 — only consumed for Cinematic/Both
}

/**
 * Response from job creation endpoint.
 */
export interface CreateJobResponse {
  jobId: string;
  topic: string;
  languageCount: number;
  estimates: DurationEstimate;
}

/**
 * Request for primary language approval.
 */
export interface PrimaryApprovalRequest {
  approved: boolean;
  rejectionNote?: string;
  triggerSecondaryLanguages: boolean;
  reviewDurationSeconds?: number;
}

/**
 * Response from primary language approval.
 */
export interface PrimaryApprovalResponse {
  scriptLocked: boolean;
  secondaryLanguagesTriggered: boolean;
}

/**
 * Request for upload approval.
 */
export interface ApproveUploadRequest {
  languages?: Language[];
  immediateUpload: boolean;
}

/**
 * Request for stage approval.
 */
export interface StageApprovalRequest {
  approved: boolean;
  rejectionNote?: string;
}

/**
 * Request to edit script.
 */
export interface EditScriptRequest {
  title?: string;
  description?: string;
  narrationText?: string;
  tags?: string[];
  thumbnailText?: string;
  changeNote?: string;
}

/**
 * Request to edit translation or other content.
 */
export interface EditContentRequest {
  title?: string;
  description?: string;
  narrationText?: string;
  tags?: string[];
  changeNote?: string;
}

/**
 * Request to regenerate content with feedback.
 */
export interface RegenerateRequest {
  feedback: string;
}

export interface VariantStatus {
  language: Language;
  statusName: string;
  youTubeUrl?: string;
  videoFilePath?: string;
  error?: string;
  // Individual stage statuses from new pipeline model
  scriptStatus?: StageStatus;
  translationStatus?: StageStatus;
  voiceStatus?: StageStatus;
  videoStatus?: StageStatus;
  reviewStatus?: StageStatus;
  uploadStatus?: StageStatus;
}

export interface JobStatusResponse {
  jobId: string;
  topic: string;
  niche: Niche;
  status: JobStatus;
  error?: string;
  created: string;
  updated: string;
  primaryLanguage?: Language;
  variants: VariantStatus[];
}

export interface ApiResponse<T> {
  success: boolean;
  data: T;
  message?: string;
}

export interface ApprovalRequest {
  approved: boolean;
  rejectionNote?: string;
  languages?: Language[];
}

// ── Dashboard Stats DTOs ────────────────────────────────────────────────────────

export interface DashboardStats {
  totalJobs: number;
  pendingJobs: number;
  activeJobs: number;
  completedJobs: number;
  failedJobs: number;
  awaitingApproval: number;
  totalVideosPublished: number;
  successRate: number;
  weeklyScriptsCreated: number[];
  weeklyVideosPublished: number[];
  jobsByNiche: NicheCount[];
  videosByLanguage: LanguageCount[];
  recentActivity: ActivityLog[];
  lastUpdatedAt: string;
}

export interface WeeklyActivity {
  days: string[];
  scriptsCreated: number[];
  videosPublished: number[];
}

export interface NicheCount {
  niche: Niche;
  count: number;
}

export interface LanguageCount {
  language: Language;
  count: number;
}

export interface ActivityLog {
  id: number;
  jobId?: string;
  activityType: string;
  description: string;
  createdAt: string;
}

export interface RecentJob {
  id: string;
  topic: string;
  niche: Niche;
  status: JobStatus;
  createdAt: string;
  updatedAt: string;
  variantCount: number;
  completedVariants: number;
}

// ── Display helpers ───────────────────────────────────────────────────────────

export const NICHE_META: Record<Niche, { label: string; icon: string; hashtags: string[]; color: string }> = {
  [Niche.HinduPhilosophy]:   { label: 'Hindu Philosophy',    icon: '🕉️',  hashtags: ['#HinduPhilosophy', '#Dharma', '#Vedanta'],        color: 'amber'   },
  [Niche.VedasAndUpanishads]:{ label: 'Vedas & Upanishads',  icon: '📜',  hashtags: ['#Vedas', '#Upanishads', '#VedicWisdom'],           color: 'yellow'  },
  [Niche.IndianHistory]:     { label: 'Indian History',       icon: '🏛️',  hashtags: ['#IndianHistory', '#BharatHistory', '#AncientIndia'], color: 'orange' },
  [Niche.MoralStories]:      { label: 'Moral Stories',        icon: '📖',  hashtags: ['#MoralStories', '#Panchatantra', '#IndianStories'], color: 'green'  },
  [Niche.TechForBharat]:     { label: 'Tech for Bharat',      icon: '💻',  hashtags: ['#TechForBharat', '#DigitalIndia', '#ISRO'],        color: 'blue'   },
  [Niche.BhagavadGita]:      { label: 'Bhagavad Gita',        icon: '🪷',  hashtags: ['#BhagavadGita', '#GitaWisdom', '#Krishna'],        color: 'purple' },
  [Niche.SocialInspiration]: { label: 'Social Inspiration',   icon: '✨',  hashtags: ['#Inspiration', '#IndiaRising', '#YouthIndia'],     color: 'pink'   },
  [Niche.IndianCulture]:     { label: 'Indian Culture',        icon: '🎭',  hashtags: ['#IndianCulture', '#BharatSanskrti', '#Heritage'],  color: 'rose'   },
};

export const LANGUAGE_META: Record<Language, { label: string; code: string; script: string }> = {
  [Language.English]:  { label: 'English',   code: 'EN', script: 'Latin'    },
  [Language.Hindi]:    { label: 'Hindi',     code: 'HI', script: 'Devanagari' },
  [Language.Telugu]:   { label: 'Telugu',    code: 'TE', script: 'Telugu'   },
  [Language.Tamil]:    { label: 'Tamil',     code: 'TA', script: 'Tamil'    },
  [Language.Kannada]:  { label: 'Kannada',   code: 'KN', script: 'Kannada'  },
  [Language.Malayalam]:{ label: 'Malayalam', code: 'ML', script: 'Malayalam'},
  [Language.Bengali]:  { label: 'Bengali',   code: 'BN', script: 'Bengali'  },
  [Language.Marathi]:  { label: 'Marathi',   code: 'MR', script: 'Devanagari' },
  [Language.Gujarati]: { label: 'Gujarati',  code: 'GU', script: 'Gujarati' },
  [Language.Punjabi]:  { label: 'Punjabi',   code: 'PA', script: 'Gurmukhi' },
  [Language.Odia]:     { label: 'Odia',      code: 'OD', script: 'Odia'     },
};

export const STATUS_META: Record<JobStatus, { label: string; color: string; step: number }> = {
  [JobStatus.Pending]:          { label: 'Pending',            color: 'slate',   step: 0 },
  [JobStatus.GeneratingScript]: { label: 'Generating Script',  color: 'blue',    step: 1 },
  [JobStatus.ScriptReady]:      { label: 'Script Ready',       color: 'cyan',    step: 1 },
  [JobStatus.Translating]:      { label: 'Translating',        color: 'violet',  step: 2 },
  [JobStatus.TranslationReady]: { label: 'Translation Ready',  color: 'purple',  step: 2 },
  [JobStatus.GeneratingVoice]:  { label: 'Generating Voice',   color: 'indigo',  step: 3 },
  [JobStatus.VoiceReady]:       { label: 'Voice Ready',        color: 'indigo',  step: 3 },
  [JobStatus.GeneratingVideo]:  { label: 'Generating Video',   color: 'sky',     step: 4 },
  [JobStatus.VideoReady]:       { label: 'Video Ready',        color: 'sky',     step: 4 },
  [JobStatus.AwaitingApproval]: { label: 'Awaiting Approval',  color: 'amber',   step: 4 },
  [JobStatus.Approved]:         { label: 'Approved',           color: 'emerald', step: 5 },
  [JobStatus.Rejected]:         { label: 'Rejected',           color: 'red',     step: 5 },
  [JobStatus.Uploading]:        { label: 'Uploading',          color: 'teal',    step: 5 },
  [JobStatus.Completed]:        { label: 'Completed',          color: 'green',   step: 6 },
  [JobStatus.Failed]:           { label: 'Failed',             color: 'red',     step: 0 },
};

export const PIPELINE_STEPS = [
  { label: 'Script',       icon: '✍️',  statuses: [JobStatus.GeneratingScript, JobStatus.ScriptReady] },
  { label: 'Translation',  icon: '🌐',  statuses: [JobStatus.Translating, JobStatus.TranslationReady] },
  { label: 'Voice',        icon: '🎙️',  statuses: [JobStatus.GeneratingVoice, JobStatus.VoiceReady] },
  { label: 'Video',        icon: '🎬',  statuses: [JobStatus.GeneratingVideo, JobStatus.VideoReady, JobStatus.AwaitingApproval] },
  { label: 'Approval',     icon: '✅',  statuses: [JobStatus.Approved, JobStatus.Rejected] },
  { label: 'Upload',       icon: '📤',  statuses: [JobStatus.Uploading, JobStatus.Completed] },
];

export function getStepStatus(jobStatus: JobStatus, stepIndex: number): 'done' | 'active' | 'pending' | 'failed' {
  if (jobStatus === JobStatus.Failed) return stepIndex === 0 ? 'failed' : 'pending';
  const meta = STATUS_META[jobStatus];
  if (meta.step > stepIndex) return 'done';
  if (meta.step === stepIndex) return 'active';
  return 'pending';
}

// ══════════════════════════════════════════════════════════════════════════════
// ENHANCED PER-LANGUAGE PIPELINE MODELS
// ══════════════════════════════════════════════════════════════════════════════

/**
 * Status of a single pipeline stage.
 */
export enum StageStatus {
  Pending = 0,
  Processing = 1,
  Completed = 2,
  Failed = 3,
  Retrying = 4,
  Skipped = 5,
  AwaitingEdit = 6,
  Warning = 7
}

/**
 * Pipeline stage identifiers.
 */
export enum PipelineStage {
  Script = 0,
  Translation = 1,
  Voice = 2,
  Video = 3,
  Review = 4,
  Upload = 5
}

/**
 * Review result from AI policy check.
 */
export enum ReviewResult {
  Pending = 0,
  Passed = 1,
  Warning = 2,
  Error = 3
}

/**
 * Stage status display metadata.
 */
export const STAGE_STATUS_META: Record<StageStatus, { label: string; color: string; icon: string }> = {
  [StageStatus.Pending]: { label: 'Pending', color: 'slate', icon: '○' },
  [StageStatus.Processing]: { label: 'Processing', color: 'blue', icon: '◉' },
  [StageStatus.Completed]: { label: 'Completed', color: 'green', icon: '✓' },
  [StageStatus.Failed]: { label: 'Failed', color: 'red', icon: '✗' },
  [StageStatus.Retrying]: { label: 'Retrying', color: 'amber', icon: '⟳' },
  [StageStatus.Skipped]: { label: 'Skipped', color: 'gray', icon: '—' },
  [StageStatus.AwaitingEdit]: { label: 'Awaiting Edit', color: 'purple', icon: '✎' },
  [StageStatus.Warning]: { label: 'Warning', color: 'yellow', icon: '⚠' },
};

/**
 * Pipeline stage display metadata.
 */
export const PIPELINE_STAGE_META: Record<PipelineStage, { label: string; icon: string }> = {
  [PipelineStage.Script]: { label: 'Script', icon: '📝' },
  [PipelineStage.Translation]: { label: 'Translation', icon: '🌐' },
  [PipelineStage.Voice]: { label: 'Voice', icon: '🎙️' },
  [PipelineStage.Video]: { label: 'Video', icon: '🎬' },
  [PipelineStage.Review]: { label: 'Review', icon: '🛡️' },
  [PipelineStage.Upload]: { label: 'Upload', icon: '📤' },
};

/**
 * Individual stage status for a language job.
 */
export interface StageStatusDto {
  status: StageStatus;
  statusName: string;
  retryCount: number;
  maxRetries: number;
  errorMessage?: string;
  errorCode?: string;
  nextRetryAt?: string;
  secondsUntilRetry?: number;
  startedAt?: string;
  completedAt?: string;
  durationMs?: number;
  canRetry: boolean;
  manualOverride: boolean;
}

/**
 * Available outputs for a language job.
 */
export interface OutputsAvailability {
  hasTitle: boolean;
  hasDescription: boolean;
  hasNarration: boolean;
  hasTags: boolean;
  hasVoiceAudio: boolean;
  hasVideo: boolean;
  hasThumbnail: boolean;
  voiceAudioUrl?: string;
  videoUrl?: string;
  thumbnailUrl?: string;
  voiceDurationSec?: number;
  videoDurationSec?: number;
}

/**
 * Cost summary for a language job.
 */
export interface CostSummary {
  translationCostUsd: number;
  voiceCostUsd: number;
  videoCostUsd: number;
  totalEstimatedUsd: number;
  actualCostUsd: number;
}

/**
 * Review item for a single field.
 */
export interface ReviewItemDto {
  field: string;
  result: ReviewResult;
  resultName: string;
  message?: string;
  suggestedFix?: string;
  suggestionAccepted: boolean;
  manuallyResolved: boolean;
}

/**
 * Review summary for a language job.
 */
export interface ReviewSummaryDto {
  overallResult: ReviewResult;
  overallResultName: string;
  totalChecks: number;
  passedChecks: number;
  warningChecks: number;
  errorChecks: number;
  unresolvedIssues: number;
  isApprovedForUpload: boolean;
  items: ReviewItemDto[];
}

/**
 * Per-language job DTO with full stage tracking.
 */
export interface LanguageJobDto {
  id: string;
  jobId: string;
  language: Language;
  languageCode: string;
  languageName: string;
  
  // Stage statuses
  script: StageStatusDto;
  translation: StageStatusDto;
  voice: StageStatusDto;
  video: StageStatusDto;
  review: StageStatusDto;
  upload: StageStatusDto;
  
  // Current state
  currentStageName: string;
  statusText: string;
  progressPercent: number;
  hasFailures: boolean;
  isComplete: boolean;
  isProcessing: boolean;
  
  // Outputs
  outputs: OutputsAvailability;
  
  // Translation content (for non-English languages)
  translatedContent?: TranslatedContentDto;
  
  // Costs
  costs: CostSummary;
  
  // Review
  reviewSummary?: ReviewSummaryDto;
  
  // Human actions
  humanActionCount: number;
  currentVersion: number;
  
  // Upload settings
  autoUpload: boolean;
  isApproved: boolean;
  youTubeUrl?: string;
}

/**
 * Translated content for non-English languages.
 */
export interface TranslatedContentDto {
  title: string;
  description: string;
  narrationText: string;
  tags: string[];
  thumbnailText?: string;
  version: number;
}

/**
 * Master script DTO.
 */
export interface ScriptDto {
  id: string;
  title: string;
  description: string;
  narrationText: string;
  tags: string[];
  thumbnailText: string;
  wordCount: number;
  version: number;
  isEdited: boolean;
}

/**
 * Complete job detail response with all language jobs.
 */
export interface JobDetailResponse {
  jobId: string;
  topic: string;
  niche: Niche;
  toneStyle: string;
  durationMinutes: number;
  status: JobStatus;
  errorMessage?: string;
  createdAt: string;
  updatedAt: string;
  primaryLanguage?: Language;
  script?: ScriptDto;
  languageJobs: LanguageJobDto[];
  overallProgressPercent: number;
  totalEstimatedCostUsd: number;
  totalActualCostUsd: number;
  totalHumanActions: number;
}

/**
 * Duration estimate for job creation preview.
 */
export interface DurationEstimate {
  durationMinutes: number;
  estimatedWordCount: number;
  estimatedSceneCount: number;
  estimatedCostUsd: number;
  estimatedProcessingMinutes: number;
}

/**
 * Human action entry for history.
 */
export interface HumanActionDto {
  id: string;
  actionType: string;
  stage?: string;
  language?: Language;
  description: string;
  performedBy: string;
  performedAt: string;
}

/**
 * Content version for history.
 */
export interface ContentVersionDto {
  id: string;
  versionNumber: number;
  contentType: string;
  source: string;
  createdBy: string;
  createdAt: string;
  changeNote?: string;
  isActive: boolean;
}

// ══════════════════════════════════════════════════════════════════════════════
// DURATION ESTIMATE HELPERS
// ══════════════════════════════════════════════════════════════════════════════

/**
 * Calculate estimates based on duration.
 * ~150 words per minute for natural speech.
 */
export function calculateDurationEstimates(durationMinutes: number): DurationEstimate {
  const wordsPerMinute = 150;
  const scenesPerMinute = 1.5; // ~40 seconds per scene
  const costPerLanguage = 0.50; // rough estimate for voice + video
  const processingMinutesPerLanguage = 5;
  const languageCount = 11;
  
  return {
    durationMinutes,
    estimatedWordCount: Math.round(durationMinutes * wordsPerMinute),
    estimatedSceneCount: Math.round(durationMinutes * scenesPerMinute),
    estimatedCostUsd: Math.round(languageCount * costPerLanguage * 100) / 100,
    estimatedProcessingMinutes: Math.round(languageCount * processingMinutesPerLanguage / 2), // parallel processing
  };
}

// ── Analytics Models ──────────────────────────────────────────────────────────

export interface AnalyticsStats {
  totalVideos: number;
  languagesCovered: number;
  avgPipelineTimeHours: number;
  bgmTracksUsed: number;
  charactersCreated: number;
  reviewPassRate: number;
}

export interface AnalyticsTrend {
  label: string;
  value: number;
  change: number;
}

export interface PipelineStageTime {
  stage: string;
  averageMinutes: number;
  bestMinutes: number;
}

export interface LanguageVideoCount {
  language: Language;
  count: number;
}

export interface NicheVideoCount {
  niche: Niche;
  count: number;
}

export interface BgmUsageHeatmap {
  niche: string;
  mood: string;
  count: number;
}

export interface TopBgmTrack {
  title: string;
  niche: string;
  mood: string;
  usageCount: number;
}

export interface CharacterUsageStat {
  name: string;
  role: string;
  sceneCount: number;
}

// ── Music Library Models ──────────────────────────────────────────────────────

export interface MusicTrack {
  id: string;
  title: string;
  artist: string;
  duration: string;
  durationSeconds: number;
  category: string;
  niche: string;
  mood: string;
  bpm: number;
  tags: string[];
  url?: string;
  usageCount: number;
  dateAdded: string;
}

export const MUSIC_MOODS = ['Peaceful', 'Energetic', 'Inspiring', 'Dramatic', 'Happy', 'Melancholic', 'Mysterious', 'Romantic', 'Tense'] as const;
export type MusicMood = typeof MUSIC_MOODS[number];

export const MUSIC_CATEGORIES = ['Background', 'Intro', 'Outro', 'Ambient', 'Upbeat', 'Cinematic', 'Electronic'] as const;
export type MusicCategory = typeof MUSIC_CATEGORIES[number];

// ── Characters Models ─────────────────────────────────────────────────────────

export interface CharacterPortrait {
  id: string;
  name: string;
  role: string;
  portraitUrl: string;
  jobId: string;
  jobTitle: string;
  niche: Niche;
  createdAt: string;
  traits: string[];
  description: string;
  usageCount: number;
}

// ── Review Models ─────────────────────────────────────────────────────────────

export interface ReviewJob {
  jobId: string;
  topic: string;
  description: string;
  niche: Niche;
  toneStyle?: string;
  createdAt?: string;
  submittedAt: string;
  variants: ReviewVariant[];
  characters?: ReviewCharacter[];
  currentBgm?: ReviewBgmTrack | null;
}

export interface ReviewVariant {
  languageJobId?: string;
  language: Language;
  title?: string;
  videoUrl?: string;
  audioUrl?: string;
  thumbnailUrl?: string;
  duration?: string;
  fileSize?: string;
  status?: 'ready' | 'processing';
  reviewStatus?: string;
  isApproved?: boolean;
}

export interface ReviewCharacter {
  id: string;
  name: string;
  role: string;
  portraitUrl: string;
}

export interface ReviewBgmTrack {
  id: string;
  name: string;
  artist: string;
  duration: string;
  genre: string;
}

// ══════════════════════════════════════════════════════════════════════════════
// VERSION TYPE ENUM
// ══════════════════════════════════════════════════════════════════════════════

export enum VersionType {
  Script = 0,
  Translation = 1,
  Voice = 2,
  Video = 3
}

// ══════════════════════════════════════════════════════════════════════════════
// TRANSLATION DTO
// ══════════════════════════════════════════════════════════════════════════════

export interface TranslationDto {
  id: string;
  language: Language;
  title: string;
  description: string;
  narrationText: string;
  tags: string[];
  thumbnailText?: string;
  wordCount: number;
  version: number;
  isEdited: boolean;
}

// ══════════════════════════════════════════════════════════════════════════════
// PROVENANCE ENTRY DTO
// ══════════════════════════════════════════════════════════════════════════════

export interface ProvenanceEntryDto {
  id: string;
  jobId: string;
  languageJobId?: string;
  language?: Language;
  stage?: PipelineStage;
  action: string;
  description: string;
  performedBy: string;
  performedAt: string;
  fieldModified?: string;
  reviewDuration?: string;
}

// ══════════════════════════════════════════════════════════════════════════════
// HUMAN INVOLVEMENT SUMMARY DTO
// ══════════════════════════════════════════════════════════════════════════════

export interface HumanInvolvementSummaryDto {
  totalHumanActions: number;
  totalAutomatedActions: number;
  automationRate: number;
  entries: ProvenanceEntryDto[];
}
