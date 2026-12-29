import { describe, expect, it } from 'vitest';
import { niceScale } from './line-chart';

describe('niceScale', () => {
  it('chooses tidy axes', () => {
    expect(niceScale(4.54)).toEqual({ top: 5, step: 1 });
    expect(niceScale(10)).toEqual({ top: 10, step: 2 });
    expect(niceScale(0.97)).toEqual({ top: 1, step: 0.2 });
    expect(niceScale(37)).toEqual({ top: 40, step: 10 });
  });
  it('always covers the data with at most six intervals', () => {
    for (const v of [0.03, 0.4, 1.2, 3.3, 7, 19.6, 85, 240, 1999]) {
      const { top, step } = niceScale(v);
      expect(top).toBeGreaterThanOrEqual(v - 1e-9);
      expect(Math.round(top / step)).toBeLessThanOrEqual(6);
    }
  });
  it('handles empty or invalid input', () => {
    expect(niceScale(0).top).toBe(1);
    expect(niceScale(NaN).top).toBe(1);
  });
});
