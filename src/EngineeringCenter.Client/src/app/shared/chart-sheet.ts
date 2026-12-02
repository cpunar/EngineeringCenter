import { Component, input, output } from '@angular/core';
import { ChartComponent } from './chart';
import { DetailSheetComponent } from './detail-sheet';
import { ChartVM } from './dashboard-kit';

// Full view of a chart: a larger chart, the numbers behind it, and its history when available.
@Component({
  selector: 'app-chart-sheet',
  standalone: true,
  imports: [DetailSheetComponent, ChartComponent],
  template: `
    <app-detail-sheet [title]="chart().title" (close)="close.emit()">
      <app-chart [type]="chart().type" [horizontal]="chart().horizontal" [tall]="true"
        [labels]="chart().labels" [data]="chart().data" [colors]="chart().colors" />

      <div class="table-wrap" style="margin-block: var(--space-4)">
        <table>
          <thead><tr><th>البند</th><th>العدد</th><th>النسبة</th></tr></thead>
          <tbody>
            @for (l of chart().labels; track $index) {
              <tr><td>{{ l }}</td><td>{{ chart().data[$index] }}</td><td>{{ share(chart().data[$index]) }}%</td></tr>
            }
          </tbody>
        </table>
      </div>

      @if (chart().timeline; as tl) {
        <h3>عبر الزمن</h3>
        <app-chart type="line" [tall]="true" [labels]="months()" [series]="tl" [colors]="chart().timelineColors" />
      }
    </app-detail-sheet>`,
})
export class ChartSheetComponent {
  chart = input.required<ChartVM>();
  months = input<string[]>([]);
  close = output<void>();

  share(n: number): number {
    const total = this.chart().data.reduce((a, b) => a + b, 0);
    return total ? Math.round((n / total) * 100) : 0;
  }
}
