import { chartBounds } from './history-chart';

describe('chartBounds', () => {
  it('includes the ideal range and every reading, with padding', () => {
    const { lo, hi } = chartBounds([22, 60], 40, 70);
    expect(lo).toBeLessThan(22);
    expect(hi).toBeGreaterThan(70);
  });
  it('works with no readings', () => {
    const { lo, hi } = chartBounds([], 18, 30);
    expect(lo).toBeLessThan(18);
    expect(hi).toBeGreaterThan(30);
  });
});
