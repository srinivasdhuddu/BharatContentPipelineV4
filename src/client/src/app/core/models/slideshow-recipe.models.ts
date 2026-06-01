/**
 * INNOVATION-LOCK Phase 1.9 — Recipe Inspector models.
 * These mirror the C# records in SharedLibrary/Slideshow/SlideshowRecipe.cs.
 */

export interface KenBurnsRect {
  x: number; y: number; width: number; height: number;
}

export interface SlideshowShot {
  index: number;
  imagePromptSeed: string;
  durationSeconds: number;
  startRect: KenBurnsRect;
  endRect: KenBurnsRect;
  captionText: string;
  languageTag: string;
}

export interface SafeArea {
  x: number; y: number; width: number; height: number;
}

export interface SlideshowPlan {
  jobId: string;
  masterSeed: number;
  stageSeed: number;
  safeArea: SafeArea;
  shots: SlideshowShot[];
  reasons: string[];
}

export interface VoiceLine {
  shotIndex: number;
  voiceId: string;
  languageTag: string;
  text: string;
  targetDurationSeconds: number;
  startSeconds: number;
  endSeconds: number;
}

export interface CaptionEntry {
  shotIndex: number;
  text: string;
  startSeconds: number;
  endSeconds: number;
  languageTag: string;
}

export interface ReasonTraceDto {
  stageId: string;
  namespace: string;
  message: string;
  emittedAtUtc: string;
}

export interface SlideshowRecipe {
  jobId: string;
  masterSeed: number;
  kernelVersion: string;
  createdUtc: string;
  plan: SlideshowPlan;
  voice: VoiceLine[];
  captions: CaptionEntry[];
  reasons: ReasonTraceDto[];
  contentHashBlake2b: string;
  signatureHex: string;
}

export interface RecipeVerifyResult {
  valid: boolean;
  jobId: string;
  shotCount: number;
  contentHash: string;
  signatureHex: string;
  reasonCount: number;
  reasonNamespaces: string[];
}
