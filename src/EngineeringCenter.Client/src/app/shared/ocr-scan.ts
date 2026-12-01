import { Component, EventEmitter, Output } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { parseNameplate } from './nameplate';

// Photograph a device nameplate; Tesseract reads it in the browser; the person checks and edits the
// suggested model and serial and only then taps "use". Nothing is filled in or saved by itself.
@Component({
  selector: 'app-ocr-scan',
  standalone: true,
  imports: [FormsModule],
  template: `
    <label class="btn btn-ghost btn-sm" [class.disabled]="busy">📷 مسح لوحة الجهاز<input type="file" accept="image/*" capture="environment" (change)="scan($event)" hidden /></label>
    @if (busy) { <span class="small muted"> جاري القراءة… {{ progress }}%</span> }
    @if (error) { <p class="error">{{ error }}</p> }
    @if (result) {
      <div class="ocr-box">
        <p class="small muted">راجع القيم وصحّحها قبل استخدامها (القراءة قد تخطئ).</p>
        <div class="field"><label class="lbl">الموديل</label><input class="input ltr" [(ngModel)]="result.model" /></div>
        <div class="field"><label class="lbl">السيريال</label><input class="input ltr" [(ngModel)]="result.serial" /></div>
        <details><summary class="small">النص المقروء كاملًا</summary><pre class="ocr-raw">{{ result.raw }}</pre></details>
        <div class="actions" style="margin-top:8px">
          <button class="btn btn-primary btn-sm" type="button" (click)="use()">استخدام القيم</button>
          <button class="btn btn-ghost btn-sm" type="button" (click)="result = null">تجاهل</button>
        </div>
      </div>
    }`
})
export class OcrScanComponent {
  @Output() confirmed = new EventEmitter<{ model: string; serial: string }>();
  busy = false; progress = 0; error = ''; result: { model: string; serial: string; raw: string } | null = null;

  async scan(ev: Event) {
    const input = ev.target as HTMLInputElement;
    const file = input.files?.[0]; if (!file) return;
    this.busy = true; this.progress = 0; this.error = ''; this.result = null;
    try {
      // loaded only when used, so it does not weigh on the rest of the app. English letters and digits only.
      const { createWorker } = await import('tesseract.js');
      const worker = await createWorker('eng', 1, { logger: (m: any) => { if (m.status === 'recognizing text') this.progress = Math.round((m.progress ?? 0) * 100); } });
      const { data } = await worker.recognize(file);
      await worker.terminate();
      const g = parseNameplate(data.text);
      this.result = { model: g.model, serial: g.serial, raw: data.text };
    } catch {
      this.error = 'تعذرت قراءة الصورة. تأكد من الاتصال بالإنترنت أول مرة، أو اكتب القيم بنفسك.';
    } finally {
      this.busy = false; input.value = '';
    }
  }

  use() {
    if (!this.result) return;
    this.confirmed.emit({ model: this.result.model.trim(), serial: this.result.serial.trim() });
    this.result = null;
  }
}
