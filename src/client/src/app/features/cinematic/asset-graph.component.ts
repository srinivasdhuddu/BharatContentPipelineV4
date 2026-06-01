import { Component, Input, AfterViewInit, ElementRef, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';

export interface AssetGraphNode { id: string; label: string; category: string; }
export interface AssetGraphEdge { from: string; to: string; rule?: string; }

/**
 * Slice 8 — AssetGraph
 * Renders WorldState.Plan.DependencyGraph as a DAG. Ships with a tiny fallback
 * renderer so the app works without `dagre-d3` installed; consumers that add
 * dagre-d3 can subclass and replace `render()`.
 */
@Component({
  selector: 'bcp-asset-graph',
  standalone: true,
  imports: [CommonModule],
  template: `<svg #svg [attr.width]="width" [attr.height]="height"></svg>`,
})
export class AssetGraphComponent implements AfterViewInit {
  @Input() nodes: AssetGraphNode[] = [];
  @Input() edges: AssetGraphEdge[] = [];
  @Input() width = 960;
  @Input() height = 480;
  @ViewChild('svg', { static: true }) svgRef!: ElementRef<SVGSVGElement>;

  ngAfterViewInit() { this.render(); }

  /** Simple layered layout: group nodes by category row, draw edges as lines. */
  protected render() {
    const svg = this.svgRef.nativeElement;
    svg.innerHTML = '';
    const rows = new Map<string, AssetGraphNode[]>();
    for (const n of this.nodes) {
      const list = rows.get(n.category) ?? [];
      list.push(n); rows.set(n.category, list);
    }
    const rowOrder = Array.from(rows.keys());
    const xy = new Map<string, { x: number; y: number }>();
    const rowH = this.height / Math.max(1, rowOrder.length);
    rowOrder.forEach((cat, r) => {
      const cols = rows.get(cat)!;
      const colW = this.width / Math.max(1, cols.length);
      cols.forEach((n, c) => xy.set(n.id, {
        x: colW * c + colW / 2, y: rowH * r + rowH / 2
      }));
    });
    for (const e of this.edges) {
      const a = xy.get(e.from), b = xy.get(e.to);
      if (!a || !b) continue;
      const line = document.createElementNS('http://www.w3.org/2000/svg', 'line');
      line.setAttribute('x1', `${a.x}`); line.setAttribute('y1', `${a.y}`);
      line.setAttribute('x2', `${b.x}`); line.setAttribute('y2', `${b.y}`);
      line.setAttribute('stroke', '#888');
      svg.appendChild(line);
    }
    for (const [id, p] of xy) {
      const n = this.nodes.find(x => x.id === id)!;
      const g = document.createElementNS('http://www.w3.org/2000/svg', 'g');
      const r = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
      r.setAttribute('x', `${p.x - 60}`); r.setAttribute('y', `${p.y - 18}`);
      r.setAttribute('width', '120'); r.setAttribute('height', '36');
      r.setAttribute('rx', '6'); r.setAttribute('fill', '#fff'); r.setAttribute('stroke', '#333');
      const t = document.createElementNS('http://www.w3.org/2000/svg', 'text');
      t.setAttribute('x', `${p.x}`); t.setAttribute('y', `${p.y + 4}`);
      t.setAttribute('text-anchor', 'middle'); t.setAttribute('font-size', '12');
      t.textContent = n.label;
      g.appendChild(r); g.appendChild(t);
      svg.appendChild(g);
    }
  }
}
