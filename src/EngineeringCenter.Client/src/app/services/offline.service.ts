import { Injectable, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';

export interface QueuedPost { id: string; url: string; body: any; label: string; at: number; error?: string; }

// Keeps small POSTs (reports, status changes, notes) when there is no connection and sends them in order
// when it returns. It works only after the app has been used online: it does not load anything by itself.
@Injectable({ providedIn: 'root' })
export class OfflineService {
  private http = inject(HttpClient);
  private key = 'offlineQueue';
  queue = signal<QueuedPost[]>(this.load());
  online = signal(typeof navigator === 'undefined' ? true : navigator.onLine);
  flushing = signal(false);

  constructor() {
    window.addEventListener('online', () => { this.online.set(true); this.flush(); });
    window.addEventListener('offline', () => this.online.set(false));
    if (navigator.onLine) this.flush();
  }

  private load(): QueuedPost[] {
    try { return JSON.parse(localStorage.getItem(this.key) ?? '[]'); } catch { return []; }
  }
  private save(q: QueuedPost[]) {
    this.queue.set(q);
    try { localStorage.setItem(this.key, JSON.stringify(q)); } catch { /* storage blocked: the queue stays in memory only */ }
  }

  private post(url: string, body: any) { return new Promise<void>((res, rej) => this.http.post(url, body).subscribe({ next: () => res(), error: e => rej(e) })); }
  private isNetwork(e: any) { return e?.status === 0; }
  private message(e: any) {
    if (e?.status === 401) return 'انتهت الجلسة: سجّل الدخول ثم أعد الإرسال';
    return typeof e?.error === 'string' && e.error ? e.error : 'رفض الخادم هذا التغيير';
  }

  // 'sent' = done now; 'queued' = saved on the phone and will be sent later. A server refusal is thrown to the caller.
  async send(url: string, body: any, label: string): Promise<'sent' | 'queued'> {
    // keep the order: if something is already waiting, this one waits behind it
    if (navigator.onLine && this.queue().length === 0) {
      try { await this.post(url, body); return 'sent'; }
      catch (e) { if (!this.isNetwork(e)) throw e; }
    }
    this.save([...this.queue(), { id: crypto.randomUUID(), url, body, label, at: Date.now() }]);
    if (navigator.onLine) this.flush();
    return 'queued';
  }

  async flush() {
    if (this.flushing() || !navigator.onLine) return;
    this.flushing.set(true);
    let sentAny = false;
    try {
      for (const item of this.queue().filter(i => !i.error)) {
        try { await this.post(item.url, item.body); this.save(this.queue().filter(i => i.id !== item.id)); sentAny = true; }
        catch (e) {
          if (this.isNetwork(e)) break;                                   // still no connection: try again later
          this.save(this.queue().map(i => i.id === item.id ? { ...i, error: this.message(e) } : i));
        }
      }
    } finally { this.flushing.set(false); }
    if (sentAny) window.dispatchEvent(new CustomEvent('offline-flushed'));
  }

  discard(id: string) { this.save(this.queue().filter(i => i.id !== id)); }
  retry(id: string) { this.save(this.queue().map(i => i.id === id ? { ...i, error: undefined } : i)); this.flush(); }
}
