import { Component, computed, input } from '@angular/core';

// A tiny trend line. It takes its colour from the parent (currentColor).
@Component({
  selector: 'app-sparkline',
  standalone: true,
  template: `
    @if (path(); as p) {
      <svg viewBox="0 0 100 28" preserveAspectRatio="none" aria-hidden="true">
        <path class="area" [attr.d]="p.area" />
        <path class="line" [attr.d]="p.line" />
      </svg>
    }`,
  styles: [`
    :host { display: block; height: 28px; }
    svg { display: block; width: 100%; height: 100%; overflow: visible; }
    .line { fill: none; stroke: currentColor; stroke-width: 1.5; stroke-linecap: round; stroke-linejoin: round; vector-effect: non-scaling-stroke; }
    .area { fill: currentColor; opacity: .1; stroke: none; }
  `],
})
export class SparklineComponent {
  values = input<number[] | null>(null);

  path = computed(() => {
    const v = this.values();
    if (!v || v.length < 2) return null;
    const min = Math.min(...v), max = Math.max(...v), span = max - min || 1;
    const pts = v.map((n, i) => [(i / (v.length - 1)) * 100, 25 - ((n - min) / span) * 22]);
    const line = pts.map((p, i) => `${i ? 'L' : 'M'}${p[0].toFixed(2)} ${p[1].toFixed(2)}`).join(' ');
    return { line, area: `${line} L100 28 L0 28 Z` };
  });
}
