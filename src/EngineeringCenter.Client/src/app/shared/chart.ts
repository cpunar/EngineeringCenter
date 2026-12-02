import { Component, ElementRef, Input, OnChanges, OnDestroy, AfterViewInit, ViewChild } from '@angular/core';
import { Chart } from 'chart.js/auto';

// Small wrapper around Chart.js that follows the light/dark theme.
@Component({
  selector: 'app-chart',
  standalone: true,
  template: `<div class="chart-box" [class.tall]="tall"><canvas #cv></canvas></div>`
})
export class ChartComponent implements AfterViewInit, OnChanges, OnDestroy {
  @Input() type: 'bar' | 'doughnut' | 'line' = 'bar';
  @Input() labels: string[] = [];
  @Input() data: number[] = [];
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
    const text = this.css('--text', '#1d1d1f');
    const grid = this.css('--border', '#e3e3e8');
    const palette = this.colors ?? [
      this.css('--primary', '#0071e3'), this.css('--info', '#00707a'), this.css('--success', '#1d7a38'),
      this.css('--warn', '#9a4a00'), this.css('--danger', '#c20f1f'), '#5E5CE6', '#FF2D55', '#00A3B4', '#63B53E', '#8E8E93'
    ];
    const multi = this.type === 'doughnut';
    this.chart = new Chart(this.cv.nativeElement, {
      type: this.type,
      data: {
        labels: this.labels,
        datasets: [{
          data: this.data,
          backgroundColor: multi || this.colors ? this.labels.map((_, i) => palette[i % palette.length]) : palette[0],
          borderColor: this.type === 'line' ? palette[0] : (multi ? this.css('--surface', '#fff') : undefined),
          tension: .3, fill: false, borderRadius: this.type === 'bar' ? 6 : 0
        }]
      },
      options: {
        indexAxis: this.horizontal ? 'y' : 'x',
        responsive: true, maintainAspectRatio: false,
        plugins: { legend: { display: multi, position: 'bottom', labels: { color: text, font: { size: 12 } } } },
        scales: multi ? {} : {
          x: { ticks: { color: text }, grid: { color: grid } },
          y: { ticks: { color: text, precision: 0 }, grid: { color: grid }, beginAtZero: true }
        }
      }
    });
  }
}
