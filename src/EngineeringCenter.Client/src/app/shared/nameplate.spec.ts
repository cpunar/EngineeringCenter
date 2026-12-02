import { parseNameplate } from './nameplate';

describe('parseNameplate', () => {
  it('reads model and serial from labelled lines', () => {
    const g = parseNameplate('PHILIPS\nModel: MP50\nS/N: DE12345678\n220V 50Hz');
    expect(g.model).toBe('MP50');
    expect(g.serial).toBe('DE12345678');
  });

  it('understands the usual label variants', () => {
    expect(parseNameplate('SERIAL NO. 99887766').serial).toBe('99887766');
    expect(parseNameplate('SN 55-ABC-01').serial).toBe('55-ABC-01');
    expect(parseNameplate('Type: VE-300').model).toBe('VE-300');
    expect(parseNameplate('REF 7040-12').model).toBe('7040-12');
  });

  it('does not read the serial line as the model', () => {
    const g = parseNameplate('SER NO: ABC12345');
    expect(g.serial).toBe('ABC12345');
    expect(g.model).toBe('');
  });

  it('returns empty values when nothing is recognised', () => {
    expect(parseNameplate('')).toEqual({ model: '', serial: '' });
    expect(parseNameplate('just some words\n12345')).toEqual({ model: '', serial: '' });
  });
});
