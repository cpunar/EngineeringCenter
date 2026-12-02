import { Component, HostListener, input, output } from '@angular/core';
import { IconComponent } from './icon';

// The full-view window used by cards and charts.
@Component({
  selector: 'app-detail-sheet',
  standalone: true,
  imports: [IconComponent],
  template: `
    <div class="backdrop" (click)="close.emit()">
      <div class="sheet" (click)="$event.stopPropagation()" role="dialog" aria-modal="true" [attr.aria-label]="title()">
        <div class="sheet-head">
          <h2>{{ title() }}</h2>
          <button class="btn btn-ghost btn-sm" type="button" (click)="close.emit()" aria-label="إغلاق"><app-icon name="close" /></button>
        </div>
        <div class="sheet-body"><ng-content /></div>
      </div>
    </div>`,
})
export class DetailSheetComponent {
  title = input.required<string>();
  close = output<void>();
  @HostListener('document:keydown.escape') onEscape() { this.close.emit(); }
}
