import { lightPercentToRaw, lightRawToPercent, mapStatus, normalizeStatus } from './status';

describe('status helpers', () => {
  it('maps the API OverWatered to the app TooMuchWater', () => expect(normalizeStatus('OverWatered')).toBe('TooMuchWater'));
  it('accepts old numeric statuses', () => expect(normalizeStatus(2)).toBe('NeedsWater'));
  it('treats unknown or missing values as NoData', () => {
    expect(normalizeStatus('Banana')).toBe('NoData');
    expect(normalizeStatus(null)).toBe('NoData');
  });
  it('keeps the plant voice sent by the API', () =>
    expect(mapStatus('p1', { status: 'NeedsWater', message: "I'm a little thirsty. Could I have some water?", computedAt: '2026-12-03T10:00:00Z' }).message)
      .toBe("I'm a little thirsty. Could I have some water?"));
  it('converts light percent to raw LDR and back (higher raw = darker)', () => {
    expect(lightPercentToRaw(60)).toBe(1638);
    expect(lightRawToPercent(1638)).toBe(60);
    expect(lightPercentToRaw(100)).toBe(0);
    expect(lightPercentToRaw(0)).toBe(4095);
  });
});
