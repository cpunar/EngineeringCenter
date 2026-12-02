import { Component, input, output, signal } from '@angular/core';
import { ChartComponent } from './chart';
import { ChartVM } from './dashboard-kit';

// A chart card. Click it to open the full view. When history exists, "عبر الزمن" shows the timeline.
@Component({
  selector: 'app-chart-card',
  standalone: true,
  imports: [ChartComponent],
  template: `
    <div class="card chart-card" tabindex="0" role="button" [attr.aria-label]="chart().title"
         (click)="open.emit()" (keydown.enter)="open.emit()">
      <div class="chart-card-head">
        <h3>{{ chart().title }}</h3>
        @if (chart().timeline) {
          <div class="tabs tabs-sm" (click)="$event.stopPropagation()" (keydown.enter)="$event.stopPropagation()">
            <button class="tab" type="button" [class.active]="!time()" (click)="time.set(false)">الآن</button>
            <button class="tab" type="button" [class.active]="time()" (click)="time.set(true)">عبر الزمن</button>
          </div>
        }
      </div>
      @if (time() && chart().timeline) {
        <app-chart type="line" [labels]="months()" [series]="chart().timeline" [colors]="chart().timelineColors" />
      } @else {
        <app-chart [type]="chart().type" [horizontal]="chart().horizontal"
          [labels]="chart().labels" [data]="chart().data" [colors]="chart().colors" />
      }
    </div>`,
})
export class ChartCardComponent {
  chart = input.required<ChartVM>();
  months = input<string[]>([]);
  open = output<void>();
  time = signal(false);
}
