// Shapes and helpers shared by the dashboard pages.
export interface Progress { label: string; value: number; total: number; }
export interface Series { name: string; values: number[]; }

export interface CardVM {
  key: string;
  label: string;
  value: string | number;
  tone: '' | 'success' | 'danger' | 'warn' | 'info';
  link?: string;
  trend: number[] | null;      // one value per month, oldest first
  progress?: Progress;         // only for cards that have a time dimension
}

export interface ChartVM {
  id: string;
  title: string;
  type: 'bar' | 'doughnut' | 'line';
  horizontal: boolean;
  labels: string[];
  data: number[];
  colors: string[] | null;
  timeline: Series[] | null;   // history per category, when the backend provides it
  timelineColors: string[] | null;
}

export const MONTHS = ['يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر'];

// "2026-11" becomes the Arabic month name; anything else is returned as it is.
export function monthName(m: string): string {
  return /^\d{4}-\d{2}/.test(m) ? MONTHS[+m.slice(5, 7) - 1] : m;
}

export function percent(p: Progress): number {
  return p.total > 0 ? Math.min(100, Math.round((p.value / p.total) * 100)) : 0;
}
