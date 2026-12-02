import { Component, computed, input, output } from '@angular/core';
import { SparklineComponent } from './sparkline';

// A number card with a mini trend. Clicking it asks the page to open the full view.
@Component({
  selector: 'app-stat-card',
  standalone: true,
  imports: [SparklineComponent],
  template: `
    <button type="button" class="stat" [attr.data-tone]="tone()" (click)="open.emit()">
      <span class="lbl">{{ label() }}</span>
      <span class="num">{{ value() }}</span>
      <span class="delta">{{ delta() }}</span>
      <app-sparkline [values]="trend()" />
    </button>`,
  styles: [`
    :host { display: block; }
    .stat {
      --tone: var(--primary);
      display: flex; flex-direction: column; gap: var(--space-2);
      width: 100%; height: 100%; padding: var(--space-5);
      border: 1px solid var(--border); border-radius: var(--radius);
      background: var(--surface); box-shadow: var(--shadow);
      color: var(--text); text-align: start; cursor: pointer;
      font-variant-numeric: tabular-nums; transition: var(--transition);
    }
    .stat[data-tone=success] { --tone: var(--success); }
    .stat[data-tone=danger] { --tone: var(--danger); }
    .stat[data-tone=warn] { --tone: var(--warn); }
    .stat[data-tone=info] { --tone: var(--info); }
    .stat:hover { border-color: var(--border-strong); }
    .stat:active { transform: scale(var(--press-scale)); }
    .stat:focus-visible { outline: 2px solid var(--primary); outline-offset: 2px; }
    .lbl { color: var(--muted); font-size: var(--text-sm); }
    .num { color: var(--tone); font-size: var(--text-display); font-weight: 600; line-height: 1.15; }
    .delta { min-height: 18px; color: var(--muted); font-size: var(--text-sm); }
    app-sparkline { color: var(--tone); margin-top: auto; }
  `],
})
export class StatCardComponent {
  label = input.required<string>();
  value = input.required<string | number>();
  tone = input<'' | 'success' | 'danger' | 'warn' | 'info'>('');
  trend = input<number[] | null>(null);
  open = output<void>();

  // change since the previous month, when there is a trend
  delta = computed(() => {
    const t = this.trend();
    if (!t || t.length < 2) return '';
    const d = t[t.length - 1] - t[t.length - 2];
    return d === 0 ? 'بدون تغيير عن الشهر السابق' : `${d > 0 ? '+' : ''}${d} عن الشهر السابق`;
  });
}
