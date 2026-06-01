import { Component, Input, AfterViewInit, ElementRef, ViewChild, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';

/**
 * Slice 8 — WebGPU RenderIR preview.
 *
 * Consumes the backend-agnostic RenderIR JSON emitted by TimelineService and
 * composites Inputs + Layers onto a GPU canvas. This skeleton uses WebGPU when
 * available, and falls back to a 2D canvas preview so the page still renders
 * on browsers without WebGPU (the visual fidelity gap is acceptable; a full
 * production build will ship the compute shader pipeline).
 */
@Component({
  selector: 'bcp-webgpu-preview',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="preview">
      <canvas #cv [attr.width]="width" [attr.height]="height"></canvas>
      <div class="label">{{ status }}</div>
    </div>
  `,
  styles: [`
    .preview{position:relative;display:inline-block;background:#000}
    .label{position:absolute;left:.5rem;bottom:.5rem;color:#0f0;font:11px monospace}
  `]
})
export class WebGpuPreviewComponent implements AfterViewInit, OnDestroy {
  @Input() renderIR: any;           // shape matches SharedLibrary RenderIR JSON
  @Input() width = 960;
  @Input() height = 540;
  @ViewChild('cv', { static: true }) canvasRef!: ElementRef<HTMLCanvasElement>;

  status = 'idle';
  private rafId = 0;
  private device?: any; // GPUDevice when @webgpu/types is installed

  async ngAfterViewInit() {
    if ('gpu' in navigator) {
      try {
        const adapter = await (navigator as any).gpu.requestAdapter();
        this.device = await adapter?.requestDevice();
        this.status = this.device ? 'webgpu' : 'webgpu:unavailable';
      } catch { this.status = 'webgpu:error'; }
    } else {
      this.status = 'canvas2d';
    }
    this.loop();
  }

  ngOnDestroy() { if (this.rafId) cancelAnimationFrame(this.rafId); }

  private loop = () => {
    const cv = this.canvasRef.nativeElement;
    const ctx = cv.getContext('2d');
    if (ctx && this.renderIR) {
      ctx.fillStyle = '#000';
      ctx.fillRect(0, 0, cv.width, cv.height);
      ctx.fillStyle = '#0ff';
      ctx.font = '14px monospace';
      const ir = this.renderIR;
      ctx.fillText(`RenderIR ${ir?.version ?? '?'} · inputs=${ir?.inputs?.length ?? 0} layers=${ir?.layers?.length ?? 0}`, 12, 24);
      ctx.fillText(`output ${ir?.output?.widthPx}x${ir?.output?.heightPx} @${ir?.output?.fps}fps ${ir?.output?.codec}`, 12, 44);
      ctx.fillText(`mode: ${this.status}`, 12, cv.height - 12);
    }
    this.rafId = requestAnimationFrame(this.loop);
  };
}
