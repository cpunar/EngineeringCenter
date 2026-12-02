import { Component, computed, input } from '@angular/core';

const PATHS: Record<string, string[]> = {
  hospital: ['M4 21V7l8-4 8 4v14z', 'M12 9v6M9 12h6', 'M9 21v-3h6v3'],
  org: ['M4 21V4h10v17', 'M14 9h6v12', 'M2 21h20', 'M8 8h2M8 12h2M8 16h2'],
  chart: ['M5 20v-7', 'M12 20V5', 'M19 20v-11'],
  device: ['M3 5h18v12H3z', 'M8 21h8', 'M6 11h3l2-3 2 5 2-2h3'],
  doc: ['M7 3h8l4 4v14H7z', 'M14 3v5h5', 'M10 13h6M10 17h6'],
  contract: ['M7 3h8l4 4v14H7z', 'M14 3v5h5', 'M10 14l2 2 3-4'],
  alert: ['M12 3l10 18H2z', 'M12 10v5', 'M12 18h.01'],
  person: ['M12 4a3.5 3.5 0 1 0 0 7a3.5 3.5 0 1 0 0-7', 'M5 21c0-4 3-6 7-6s7 2 7 6'],
  users: ['M9 4a3.5 3.5 0 1 0 0 7a3.5 3.5 0 1 0 0-7', 'M2 21c0-4 3-6 7-6s7 2 7 6', 'M17 4.5a3 3 0 0 1 0 6', 'M19 15c1.5.7 2 2 2 4'],
  factory: ['M3 21V11l6 4v-4l6 4V5h6v16z'],
  tool: ['M14 6a4 4 0 0 0 5 5l-9 9a2.5 2.5 0 0 1-4-4l9-9'],
  box: ['M3 8l9-5 9 5v9l-9 5-9-5z', 'M3 8l9 5 9-5', 'M12 13v9'],
  sliders: ['M4 7h10', 'M18 7h2', 'M4 17h2', 'M10 17h10', 'M16 4v6', 'M8 14v6'],
  list: ['M8 4h8v3H8z', 'M6 5H5v16h14V5h-1', 'M9 12h6M9 16h6'],
  ticket: ['M3 6h18v4a2 2 0 0 0 0 4v4H3v-4a2 2 0 0 0 0-4z', 'M14 6v12'],
  calendar: ['M4 6h16v15H4z', 'M4 10h16', 'M8 3v4M16 3v4'],
  briefcase: ['M3 8h18v12H3z', 'M9 8V5h6v3', 'M3 13h18'],
  bell: ['M6 17V11a6 6 0 0 1 12 0v6l2 2H4z', 'M10 21h4'],
  sun: ['M12 8a4 4 0 1 0 0 8a4 4 0 1 0 0-8', 'M12 2v2M12 20v2M2 12h2M20 12h2M5 5l1.5 1.5M17.5 17.5L19 19M5 19l1.5-1.5M17.5 6.5L19 5'],
  moon: ['M20 14.5A8 8 0 1 1 9.5 4a6.5 6.5 0 0 0 10.5 10.5z'],
  close: ['M6 6l12 12M18 6L6 18'],
};

@Component({
  selector: 'app-icon',
  standalone: true,
  template: `<svg viewBox="0 0 24 24" width="1em" height="1em" fill="none" stroke="currentColor"
    stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
    @for (d of paths(); track $index) { <path [attr.d]="d" /> }
  </svg>`,
  styles: [`:host { display: inline-flex; line-height: 0; } svg { display: block; }`],
})
export class IconComponent {
  name = input.required<string>();
  paths = computed(() => PATHS[this.name()] ?? []);
}
