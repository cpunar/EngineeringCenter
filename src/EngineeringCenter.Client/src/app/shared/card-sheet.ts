import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ChartComponent } from './chart';
import { DetailSheetComponent } from './detail-sheet';
import { CardVM, percent } from './dashboard-kit';

// Full view of a number card: the figure, its trend, and a progress section when it has one.
@Component({
  selector: 'app-card-sheet',
  standalone: true,
  imports: [DetailSheetComponent, ChartComponent, RouterLink],
  template: `
    <app-detail-sheet [title]="card().label" (close)="close.emit()">
      <p class="sheet-figure">{{ card().value }}</p>

      @if (card().trend; as t) {
        <h3>آخر {{ t.length }} شهرًا</h3>
        <app-chart type="line" [labels]="labelsFor(t)" [data]="t" />
      } @else {
        <p class="muted small">لا تتوفر بيانات تاريخية لهذا المؤشر بعد.</p>
      }

      @if (card().progress; as p) {
        <div class="progress">
          <div class="progress-head"><span>{{ p.label }}</span><strong>{{ pct(p) }}%</strong></div>
          <div class="progress-track"><div class="progress-fill" [style.width.%]="pct(p)"></div></div>
          <p class="small muted">{{ p.value }} من {{ p.total }}</p>
        </div>
      }

      @if (card().link) {
        <a class="btn btn-primary" [routerLink]="card().link" (click)="close.emit()">فتح الصفحة</a>
      }
    </app-detail-sheet>`,
})
export class CardSheetComponent {
  card = input.required<CardVM>();
  months = input<string[]>([]);
  close = output<void>();

  pct = percent;
  labelsFor(t: number[]): string[] {
    const m = this.months();
    return t.map((_, i) => m[m.length - t.length + i] ?? '');
  }
}
