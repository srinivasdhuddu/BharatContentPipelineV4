// Cinema OS Phase X · A.9 (KAN-11)
// Role-aware workspace state + Cinema OS contracts mirrored from
// SharedLibrary.Director (kept minimal — extend as additional fields surface).

import { Injectable, signal, computed } from '@angular/core';

export type CinemaRole = 'creator' | 'director' | 'mythologist' | 'edtech' | 'cartoon';

export type RenderMode =
  | 'Slideshow'
  | 'Parallax2_5D'
  | 'Cinematic3D'
  | 'TalkingCharacter'
  | 'Hybrid'
  | 'Auto';

export type RenderTier = 'FastPreview' | 'CinemaX' | 'CinemaY';

export type VoiceProvider = 'sarvam' | 'indictts';

export interface CharacterVoice {
  characterId: string;
  provider: VoiceProvider;
  voiceId?: string;
}

// Mirrors SharedLibrary.Director.DirectorBeat.
export interface DirectorBeat {
  id: string;
  sceneId: string;
  kind: 'dialogue' | 'action' | 'establishing' | 'visual' | 'transition' | 'revelation';
  emotion: string;
  durationSec: number;
  speaker?: string;
  characters: string[];
  dialogueText?: string;
  actionDescription?: string;
  visualDescription?: string;
  environmentId?: string;
}

export interface ShotEntry {
  index: number;
  beatId: string;
  sceneId: string;
  engine: 'Parallax2_5D' | 'Cinematic3D' | 'TalkingCharacter2D' | 'TalkingCharacter3D' | 'Slideshow';
  shot: string;
  lens: string;
  camera: string;
  lighting: string;
  durationSec: number;
  voiceSpeaker?: string;
  lipsync: boolean;
  emotion: string;
  bgmMood: string;
  cutToNext: string;
  environmentId?: string;
  characters: string[];
  dialogue?: string;
}

export interface ShotPlan {
  planId: string;
  scriptId: string;
  totalDurationSec: number;
  shots: ShotEntry[];
  cognitiveBundleHash: string;
}

export interface ScriptAnalysis {
  scriptId: string;
  totalBeats: number;
  totalScenes: number;
  totalDurationSec: number;
  dialogueRatio: number;
  density: { tSec: number; beatsPerMin: number }[];
  emotionArc: { tSec: number; emotion: string; intensity: number }[];
  speakerBalance: { speaker: string; seconds: number; share: number }[];
  pacing: { sceneId: string; beatCount: number; durationSec: number; avgBeatSec: number }[];
}

@Injectable({ providedIn: 'root' })
export class CinemaWorkspaceState {
  readonly role = signal<CinemaRole>('creator');

  readonly topic = signal('');
  readonly durationMin = signal(6);
  readonly renderMode = signal<RenderMode>('Auto');
  readonly renderTier = signal<RenderTier>('CinemaX');

  // Set by environment / runtime config; default false until RemoteCinemaTier is configured.
  readonly cinemaYAvailable = signal(false);

  readonly voices = signal<CharacterVoice[]>([
    { characterId: 'narrator', provider: 'sarvam' }
  ]);

  readonly analysis = signal<ScriptAnalysis | null>(null);
  readonly plan = signal<ShotPlan | null>(null);

  readonly defaults = computed(() => roleDefaults(this.role()));

  setRole(r: CinemaRole): void {
    this.role.set(r);
    const d = roleDefaults(r);
    this.renderMode.set(d.renderMode);
  }

  setVoice(characterId: string, provider: VoiceProvider): void {
    const list = this.voices().slice();
    const i = list.findIndex(v => v.characterId === characterId);
    if (i >= 0) list[i] = { ...list[i], provider };
    else list.push({ characterId, provider });
    this.voices.set(list);
  }
}

export interface RoleDefaults {
  label: string;
  blurb: string;
  renderMode: RenderMode;
  showShotPlan: boolean;
  showAnalyzer: boolean;
}

export function roleDefaults(role: CinemaRole): RoleDefaults {
  switch (role) {
    case 'creator':
      return { label: 'Creator', blurb: 'One topic in, one cinematic short out.', renderMode: 'Auto', showShotPlan: false, showAnalyzer: true };
    case 'director':
      return { label: 'Director', blurb: 'Per-shot control over engine, lens, lighting, cut.', renderMode: 'Hybrid', showShotPlan: true, showAnalyzer: true };
    case 'mythologist':
      return { label: 'Mythologist', blurb: 'Bible-grounded scenes — Krishna/Arjuna/Hanuman ready.', renderMode: 'Cinematic3D', showShotPlan: true, showAnalyzer: true };
    case 'edtech':
      return { label: 'EdTech', blurb: 'Narrator-led explainers with generous pacing.', renderMode: 'Parallax2_5D', showShotPlan: false, showAnalyzer: true };
    case 'cartoon':
      return { label: 'Cartoon', blurb: 'Stylised 2D/2.5D for kids and short loops.', renderMode: 'Slideshow', showShotPlan: false, showAnalyzer: false };
  }
}
