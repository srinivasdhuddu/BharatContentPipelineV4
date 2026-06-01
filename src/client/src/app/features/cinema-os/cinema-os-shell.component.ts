// Cinema OS Phase X · A.9 (KAN-11)
// Top-level workspace shell. Role switcher + lazy panels wired by the
// active CinemaRole signal. All five roles render with correct defaults.

import { Component, inject, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  CinemaRole,
  CinemaWorkspaceState,
  DirectorBeat,
  RenderMode,
  RenderTier,
  VoiceProvider,
  roleDefaults
} from './cinema-workspace.state';
import { CinemaOsApi, FirstMovieRenderResult, FirstMoviePhaseYQueued } from './cinema-os.api';
import { ShotPlanStripComponent } from './shot-plan-strip.component';
import { AnalyzerGraphsComponent } from './analyzer-graphs.component';
import { ProvenanceCardComponent } from './provenance-card.component';

const ROLES: CinemaRole[] = ['creator', 'director', 'mythologist', 'edtech', 'cartoon'];
const RENDER_MODES: RenderMode[] = ['Auto', 'Slideshow', 'Parallax2_5D', 'Cinematic3D', 'TalkingCharacter', 'Hybrid'];
const RENDER_TIERS: RenderTier[] = ['FastPreview', 'CinemaX', 'CinemaY'];
const VOICE_PROVIDERS: VoiceProvider[] = ['sarvam', 'indictts'];

@Component({
  selector: 'cinema-os-shell',
  standalone: true,
  imports: [CommonModule, FormsModule, ShotPlanStripComponent, AnalyzerGraphsComponent, ProvenanceCardComponent],
  templateUrl: './cinema-os-shell.component.html',
  styleUrl: './cinema-os-shell.component.css'
})
export class CinemaOsShellComponent {
  readonly state = inject(CinemaWorkspaceState);
  private readonly api = inject(CinemaOsApi);

  readonly roles = ROLES;
  readonly renderModes = RENDER_MODES;
  readonly renderTiers = RENDER_TIERS;
  readonly voiceProviders = VOICE_PROVIDERS;

  readonly busy = signal(false);
  readonly error = signal<string | null>(null);
  // KAN-29 (Story 5) — last render result so the operator sees the
  // resolved per-beat engines via the provenance card after a click.
  readonly renderResult = signal<FirstMovieRenderResult | null>(null);
  // KAN-25 (Story 6) — last Phase Y honest-queue notice so the operator
  // sees the runbook text inline instead of a generic error toast.
  readonly phaseYQueued = signal<FirstMoviePhaseYQueued | null>(null);

  defaults() { return roleDefaults(this.state.role()); }

  pickRole(r: CinemaRole) { this.state.setRole(r); }

  pickRenderMode(m: RenderMode) { this.state.renderMode.set(m); }

  pickRenderTier(t: RenderTier) {
    if (t === 'CinemaY' && !this.state.cinemaYAvailable()) return; // disabled
    this.state.renderTier.set(t);
  }

  setVoiceForCharacter(characterId: string, provider: VoiceProvider) {
    this.state.setVoice(characterId, provider);
  }

  async runAnalyzeAndPlan() {
    this.error.set(null);
    this.busy.set(true);
    try {
      const beats = this.synthesiseBeats();
      const scriptId = `local_${Date.now()}`;
      const analysis = await this.api.analyze(scriptId, beats);
      this.state.analysis.set(analysis);
      const plan = await this.api.plan(scriptId, beats, analysis);
      this.state.plan.set(plan);
    } catch (e: any) {
      this.error.set(e?.message ?? String(e));
    } finally {
      this.busy.set(false);
    }
  }

  async overrideShotEngine(beatId: string, engine: string) {
    if (!this.state.plan()) return;
    this.busy.set(true);
    try {
      const beats = this.synthesiseBeats();
      const overrides: Record<string, string> = { [beatId]: engine };
      const plan = await this.api.plan(this.state.plan()!.scriptId, beats, this.state.analysis(), overrides);
      this.state.plan.set(plan);
    } catch (e: any) {
      this.error.set(e?.message ?? String(e));
    } finally {
      this.busy.set(false);
    }
  }

  /**
   * KAN-29 (Story 5) — Render the current shot plan with the dropdown
   * render-mode applied as a job-wide engine override. "Auto"/"Hybrid"
   * send no override (director's per-beat choice survives). Any honest
   * failure surfaces in `renderResult` so the operator sees the failing
   * stage rather than a silent degrade.
   */
  async runRender(): Promise<void> {
    if (!this.state.plan()) return;
    this.error.set(null);
    this.renderResult.set(null);
    this.phaseYQueued.set(null);
    this.busy.set(true);
    try {
      const response = await this.api.renderFirstMovie(
        this.state.renderMode(),
        this.state.renderTier()
      );
      // KAN-25 — distinguish the honest-queue 202 response from a render
      // result. The discriminator is `queued: true` on the queued payload.
      if ((response as FirstMoviePhaseYQueued).queued === true) {
        this.phaseYQueued.set(response as FirstMoviePhaseYQueued);
      } else {
        const result = response as FirstMovieRenderResult;
        this.renderResult.set(result);
        if (!result.success) {
          this.error.set(`render-failed (stage=${result.failureStage}): ${result.failureDetail}`);
        }
      }
    } catch (e: any) {
      this.error.set(e?.message ?? String(e));
    } finally {
      this.busy.set(false);
    }
  }

  // Local preview fixture — until the topic→beats pipeline (ScriptService→Beat IR)
  // is fully wired through Ocelot, the workspace pre-fills a 6-beat dharma scene
  // so the operator can validate Analyzer + Director graphs end-to-end.
  private synthesiseBeats(): DirectorBeat[] {
    const dur = Math.max(1, this.state.durationMin());
    const totalSec = dur * 60;
    const split = [0.10, 0.18, 0.20, 0.25, 0.18, 0.09];
    const secs = split.map(s => Math.max(0.5, +(s * totalSec).toFixed(2)));
    return [
      { id: 'b1', sceneId: 's1', kind: 'establishing', emotion: 'awe',         durationSec: secs[0], characters: [],                           visualDescription: this.state.topic() || 'establishing wide' },
      { id: 'b2', sceneId: 's1', kind: 'dialogue',     emotion: 'doubt',       durationSec: secs[1], characters: ['arjuna'],         speaker: 'arjuna',  dialogueText: 'I cannot fight my own kin.' },
      { id: 'b3', sceneId: 's1', kind: 'dialogue',     emotion: 'devotional',  durationSec: secs[2], characters: ['krishna'],        speaker: 'krishna', dialogueText: 'Action without attachment is dharma.' },
      { id: 'b4', sceneId: 's2', kind: 'action',       emotion: 'epic',        durationSec: secs[3], characters: ['krishna','arjuna'],          actionDescription: 'chariot wheels lift dust' },
      { id: 'b5', sceneId: 's2', kind: 'revelation',   emotion: 'revelation',  durationSec: secs[4], characters: ['arjuna'],                    visualDescription: 'the cosmic form unfolds' },
      { id: 'b6', sceneId: 's2', kind: 'transition',   emotion: 'calm',        durationSec: secs[5], characters: [],                            visualDescription: 'fade to white' }
    ];
  }
}
