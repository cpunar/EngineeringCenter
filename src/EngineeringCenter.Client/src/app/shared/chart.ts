import { Component, ElementRef, Input, OnChanges, OnDestroy, AfterViewInit, ViewChild } from '@angular/core';
import { Chart } from 'chart.js/auto';
import { Series } from './dashboard-kit';

// Small wrapper around Chart.js that follows the light/dark theme.
// Pass `data` for one set of values, or `series` for several lines (a timeline per category).
@Component({
  selector: 'app-chart',
  standalone: true,
  template: `<div class="chart-box" [class.tall]="tall"><canvas #cv></canvas></div>`
})
export class ChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @Input() type: 'bar' | 'doughnut' | 'line' = 'bar';
  @Input() labels: string[] = [];
  @Input() data: number[] = [];
  @Input() series: Series[] | null = null;
  @Input() stacked = false;
  @Input() horizontal = false;
  @Input() tall = false;
  @Input() colors: string[] | null = null;
  @ViewChild('cv') cv!: ElementRef<HTMLCanvasElement>;

  private chart: Chart | null = null;
  private onTheme = () => this.render();

  private css(name: string, fallback: string) {
    return getComputedStyle(document.documentElement).getPropertyValue(name).trim() || fallback;
  }

  ngAfterViewInit() { this.render(); window.addEventListener('themechange', this.onTheme); }
  ngOnChanges() { if (this.cv) this.render(); }
  ngOnDestroy() { window.removeEventListener('themechange', this.onTheme); this.chart?.destroy(); }

  private render() {
    this.chart?.destroy();
    const text = this.css('--text', '#222');
    const grid = this.css('--border', '#ddd');
    const palette = this.colors ?? [
      this.css('--primary', '#0e7490'), this.css('--info', '#1d4ed8'), this.css('--success', '#15803d'),
      this.css('--warn', '#b45309'), this.css('--danger', '#b91c1c'), '#7c3aed', '#db2777', '#0891b2', '#65a30d', '#6b7280'
    ];
    const multi = this.type === 'doughnut';
    const many = !!this.series?.length;

    const datasets: any[] = many
      ? this.series!.map((s, i) => ({
          label: s.name,
          data: s.values,
          borderColor: palette[i % palette.length],
          backgroundColor: palette[i % palette.length],
          tension: .3, fill: false, pointRadius: 2,
          borderRadius: this.type === 'bar' ? 6 : 0
        }))
      : [{
          data: this.data,
          backgroundColor: multi || this.colors ? this.labels.map((_, i) => palette[i % palette.length]) : palette[0],
          borderColor: this.type === 'line' ? palette[0] : (multi ? this.css('--surface', '#fff') : undefined),
          tension: .3, fill: false, borderRadius: this.type === 'bar' ? 6 : 0
        }];

    this.chart = new Chart(this.cv.nativeElement, {
      type: this.type,
      data: { labels: this.labels, datasets },
      options: {
        indexAxis: this.horizontal ? 'y' : 'x',
        responsive: true, maintainAspectRatio: false,
        plugins: { legend: { display: multi || many, position: 'bottom', labels: { color: text, font: { size: 12 } } } },
        scales: multi ? {} : {
          x: { stacked: this.stacked, ticks: { color: text }, grid: { color: grid } },
          y: { stacked: this.stacked, ticks: { color: text, precision: 0 }, grid: { color: grid }, beginAtZero: true }
        }
      }
    });
  }
}
