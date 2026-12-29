import { describe, expect, it } from 'vitest';
import { REFERENCE_OBJECTS, SYMPTOM_GROUPS, area, areaCm2, greeting, percent, polygonArea, prettyLabel, relativeTime, triageMeta, trendMeta } from './format';

describe('geometry', () => {
  const square: [number, number][] = [[0, 0], [100, 0], [100, 100], [0, 100]];

  it('computes polygon area with the shoelace formula', () => {
    expect(polygonArea(square)).toBe(10000);
    expect(polygonArea([[0, 0], [10, 0]])).toBe(0);
  });

  it('is independent of winding direction', () => {
    expect(polygonArea([...square].reverse())).toBe(10000);
  });

  it('converts pixels to cm² using a reference object (matches the server maths)', () => {
    // a US quarter drawn 242.6 px wide is 10 px/mm, so 100x100 px = 10x10 mm = 1 cm²
    expect(areaCm2(square, 242.6, 24.26)).toBeCloseTo(1, 9);
  });

  it('refuses nonsense input', () => {
    expect(areaCm2(square, 0, 24)).toBe(0);
    expect(areaCm2(square, 100, 0)).toBe(0);
    expect(areaCm2(square.slice(0, 2), 100, 24)).toBe(0);
  });

  it('lists the reference objects the API understands', () => {
    expect(REFERENCE_OBJECTS.map(r => r.id)).toEqual(expect.arrayContaining(['us_quarter', 'eur_1']));
  });
});

describe('formatting', () => {
  it('prettifies labels', () => { expect(prettyLabel('Stab_wound')).toBe('Stab wound'); expect(prettyLabel(null)).toBe(''); });
  it('formats percentages', () => { expect(percent(0.874)).toBe('87%'); });
  it('formats areas', () => {
    expect(area(0.8)).toBe('0.80 cm²');
    expect(area(12.34)).toBe('12.3 cm²');
    expect(area(null)).toBe('');
  });
  it('greets by time of day', () => {
    expect(greeting(8)).toBe('Good morning');
    expect(greeting(14)).toBe('Good afternoon');
    expect(greeting(20)).toBe('Good evening');
    expect(greeting(2)).toBe('Hello');
  });
  it('formats relative time', () => {
    const now = Date.parse('2026-12-10T12:00:00Z');
    expect(relativeTime('2026-12-10T11:59:50Z', now)).toBe('just now');
    expect(relativeTime('2026-12-10T10:00:00Z', now)).toBe('2 hours ago');
    expect(relativeTime('2026-12-09T12:00:00Z', now)).toBe('yesterday');
    expect(relativeTime(null, now)).toBe('');
  });
});

describe('triage and trend presentation', () => {
  it('maps urgency to tone', () => {
    expect(triageMeta('Emergency').tone).toBe('danger');
    expect(triageMeta('SeeDoctor').tone).toBe('warn');
    expect(triageMeta('HomeCare').tone).toBe('ok');
    expect(triageMeta(null).tone).toBe('neutral');
  });
  it('flags worsening and stalled wounds, and says nothing without enough data', () => {
    expect(trendMeta('Worsening')?.tone).toBe('danger');
    expect(trendMeta('Stalled')?.tone).toBe('warn');
    expect(trendMeta('Improving')?.tone).toBe('ok');
    expect(trendMeta('Insufficient')).toBeNull();
  });
});

describe('symptom questions', () => {
  it('cover every key the API understands, once each', () => {
    const keys = SYMPTOM_GROUPS.flatMap(g => g.items.map(i => i.key));
    expect(new Set(keys).size).toBe(keys.length);
    expect(keys).toHaveLength(13);
    expect(keys).toEqual(expect.arrayContaining(['bleedingNotStopping', 'embeddedObject', 'largeBurn', 'hasDiabetesOrWeakImmunity']));
  });
});
