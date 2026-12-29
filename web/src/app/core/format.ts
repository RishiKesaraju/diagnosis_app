import { TriageLevel, TrendKind } from './models';

export type Tone = 'ok' | 'warn' | 'danger' | 'primary' | 'neutral';

export const prettyLabel = (l: string | null | undefined): string =>
  l ? l.replaceAll('_', ' ') : '';

export function triageMeta(level: TriageLevel | null | undefined): { label: string; tone: Tone; icon: string } {
  switch (level) {
    case 'Emergency': return { label: 'Emergency', tone: 'danger', icon: 'alert' };
    case 'SeeDoctor': return { label: 'See a clinician', tone: 'warn', icon: 'stethoscope' };
    case 'HomeCare': return { label: 'Home care', tone: 'ok', icon: 'check-circle' };
    default: return { label: 'No check yet', tone: 'neutral', icon: 'clock' };
  }
}

export function trendMeta(t: TrendKind | null | undefined): { label: string; tone: Tone; icon: string } | null {
  switch (t) {
    case 'Improving': return { label: 'Improving', tone: 'ok', icon: 'trend-down' };
    case 'Stable': return { label: 'Stable', tone: 'neutral', icon: 'minus' };
    case 'Worsening': return { label: 'Getting larger', tone: 'danger', icon: 'trend-up' };
    case 'Stalled': return { label: 'Not healing as expected', tone: 'warn', icon: 'pause' };
    default: return null;
  }
}

const rtf = new Intl.RelativeTimeFormat('en', { numeric: 'auto' });
export function relativeTime(iso: string | null | undefined, now = Date.now()): string {
  if (!iso) return '';
  const diff = (new Date(iso).getTime() - now) / 1000;
  const abs = Math.abs(diff);
  if (abs < 60) return 'just now';
  if (abs < 3600) return rtf.format(Math.round(diff / 60), 'minute');
  if (abs < 86400) return rtf.format(Math.round(diff / 3600), 'hour');
  if (abs < 86400 * 30) return rtf.format(Math.round(diff / 86400), 'day');
  return rtf.format(Math.round(diff / (86400 * 30)), 'month');
}

export const formatDate = (iso: string, opts: Intl.DateTimeFormatOptions = { month: 'short', day: 'numeric', year: 'numeric' }) =>
  new Intl.DateTimeFormat('en', opts).format(new Date(iso));
export const formatDateTime = (iso: string) =>
  new Intl.DateTimeFormat('en', { month: 'short', day: 'numeric', hour: 'numeric', minute: '2-digit' }).format(new Date(iso));

export function greeting(hour = new Date().getHours()): string {
  if (hour < 5) return 'Hello';
  if (hour < 12) return 'Good morning';
  if (hour < 18) return 'Good afternoon';
  return 'Good evening';
}

export const percent = (p: number) => `${Math.round(p * 100)}%`;
export const area = (a: number | null | undefined) => (a == null ? '' : `${a < 10 ? a.toFixed(2) : a.toFixed(1)} cm²`);
export const clamp = (v: number, lo: number, hi: number) => Math.min(hi, Math.max(lo, v));

/** Shoelace formula; points in any consistent unit. */
export function polygonArea(pts: ReadonlyArray<readonly [number, number]>): number {
  if (pts.length < 3) return 0;
  let s = 0;
  for (let i = 0; i < pts.length; i++) {
    const [x1, y1] = pts[i]; const [x2, y2] = pts[(i + 1) % pts.length];
    s += x1 * y2 - x2 * y1;
  }
  return Math.abs(s) / 2;
}

export const REFERENCE_OBJECTS: ReadonlyArray<{ id: string; label: string; mm: number }> = [
  { id: 'us_quarter', label: 'US quarter', mm: 24.26 },
  { id: 'us_penny', label: 'US penny', mm: 19.05 },
  { id: 'us_nickel', label: 'US nickel', mm: 21.21 },
  { id: 'us_dime', label: 'US dime', mm: 17.91 },
  { id: 'eur_1', label: 'Euro €1', mm: 23.25 },
  { id: 'credit_card_width', label: 'Credit card (width)', mm: 85.6 },
];

/** Same maths as the server: area in cm² from a polygon in pixels and a reference length in pixels. */
export function areaCm2(poly: ReadonlyArray<readonly [number, number]>, refPx: number, refMm: number): number {
  if (refPx <= 0 || refMm <= 0 || poly.length < 3) return 0;
  const pxPerMm = refPx / refMm;
  return polygonArea(poly) / (pxPerMm * pxPerMm) / 100;
}

export const SYMPTOM_GROUPS: ReadonlyArray<{
  title: string; hint?: string;
  items: ReadonlyArray<{ key: import('./models').SymptomKey; text: string }>;
}> = [
  { title: 'Bleeding and depth', items: [
    { key: 'bleedingNotStopping', text: "Bleeding hasn't stopped after 10 minutes of firm pressure" },
    { key: 'deepOrGaping', text: "It's deep, or the edges gape open" },
    { key: 'embeddedObject', text: 'Something is stuck in the wound' },
    { key: 'numbnessOrCannotMove', text: "Numbness, or I can't move the area normally" },
  ]},
  { title: 'Signs of infection', items: [
    { key: 'spreadingRedness', text: 'Redness is spreading, or there are red streaks' },
    { key: 'pusOrSwelling', text: 'Pus, or swelling that is increasing' },
    { key: 'fever', text: 'I have a fever' },
    { key: 'dirtyOrBite', text: 'Dirty wound, or an animal or human bite' },
  ]},
  { title: 'Burns only', hint: 'Skip these if it is not a burn.', items: [
    { key: 'largeBurn', text: 'Bigger than the palm of my hand' },
    { key: 'burnOnSensitiveArea', text: 'On the face, hands, feet, groin or over a joint' },
    { key: 'burnBlistersOrWhite', text: 'Blisters, or looks white or charred' },
  ]},
  { title: 'About you', items: [
    { key: 'tetanusOverFiveYearsOrUnknown', text: 'My tetanus shot was over 5 years ago, or I am not sure' },
    { key: 'hasDiabetesOrWeakImmunity', text: 'I have diabetes or a weakened immune system' },
  ]},
];

export const BODY_LOCATIONS = [
  'Head / face', 'Neck', 'Shoulder', 'Arm', 'Elbow', 'Hand / fingers', 'Chest', 'Abdomen',
  'Back', 'Hip', 'Leg', 'Knee', 'Foot / toes', 'Other',
] as const;

export const FEEDBACK_LABELS = ['Abrasions', 'Burns', 'Cut', 'Ingrown_nails', 'Laceration', 'Stab_wound', 'Not_a_wound'] as const;
