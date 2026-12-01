// Pulls the model and the serial number out of the text Tesseract read from a device nameplate.
// It only SUGGESTS values: the person always checks and edits them before anything is used.
export interface NameplateGuess { model: string; serial: string; }

const SERIAL = /(?:S\s*\/\s*N|\bSN\b|SERIAL(?:\s*(?:NO|NUMBER|NUM|#))?|\bSER\b\.?(?:\s*(?:NO|#))?)\s*[:.#\-]?\s*([A-Z0-9][A-Z0-9\-\/]{3,})/i;
const MODEL = /(?:\bMODEL(?:\s*(?:NO|NUMBER|NUM|#))?|\bMOD\b\.?|\bM\s*\/\s*N\b|\bREF\b\.?|\bTYPE\b)\s*[:.#\-]?\s*([A-Z0-9][A-Z0-9\-\/\.]*(?: ?[A-Z0-9\-\/\.]+)?)/i;

export function parseNameplate(text: string): NameplateGuess {
  const guess: NameplateGuess = { model: '', serial: '' };
  for (const raw of (text ?? '').split(/\r?\n/)) {
    const line = raw.replace(/[|]/g, ' ').trim();
    if (!line) continue;
    if (!guess.serial) {
      const s = SERIAL.exec(line);
      if (s) { guess.serial = s[1].toUpperCase(); continue; }       // a serial line is never also read as a model
    }
    if (!guess.model) {
      const m = MODEL.exec(line);
      if (m) guess.model = m[1].trim().toUpperCase();
    }
  }
  return guess;
}
