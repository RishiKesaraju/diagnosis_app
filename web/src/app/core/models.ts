export type TriageLevel = 'HomeCare' | 'SeeDoctor' | 'Emergency';
export type TrendKind = 'Insufficient' | 'Improving' | 'Stable' | 'Worsening' | 'Stalled';

export interface AuthResponse { token: string; email: string; displayName: string | null; }
export interface ClassScore { label: string; probability: number; }
export interface Quality { sharpness: number; brightness: number; isAcceptable: boolean; tips: string[]; }
export interface FirstAidStep { title: string; detail: string; timerSeconds: number | null; }

export interface Entry {
  id: string; caseId: string; createdAt: string;
  label: string | null; confidence: number; isConfident: boolean; likelyNotAWound: boolean;
  triageLevel: TriageLevel; triageHeadline: string; reasons: string[]; needsRetake: boolean;
  topK: ClassScore[]; areaCm2: number | null; width: number; height: number; hasHeatmap: boolean;
  quality: Quality | null; firstAid: FirstAidStep[];
  painScore: number | null; note: string | null; dressingChanged: boolean;
}

export interface Trend {
  trend: TrendKind; message: string;
  changeSinceFirstPct: number | null; changeSincePreviousPct: number | null; daysTracked: number;
}

export interface CaseSummary {
  id: string; title: string; bodyLocation: string | null; createdAt: string; entryCount: number;
  latestLabel: string | null; latestTriage: TriageLevel | null; latestAt: string | null; trend: TrendKind;
  nextCheckText: string | null; checkDue: boolean; latestEntryId?: string | null; areaHistory?: number[];
}

export interface CaseDetail {
  id: string; title: string; bodyLocation: string | null; createdAt: string;
  entries: Entry[]; trend: Trend; alerts: string[];
}

export interface AutoOutline { available: boolean; demo: boolean; message: string | null; polygon: number[][]; areaPixels: number; }
export interface ChatMessage { role: 'user' | 'assistant'; content: string; createdAt: string; }
export interface Health {
  status: string; modelReady: boolean; demo: boolean; modelError?: string | null; labels: string[];
  segmenterReady: boolean; segmenterDemo: boolean; llm: string;
}

export type SymptomKey =
  | 'bleedingNotStopping' | 'deepOrGaping' | 'embeddedObject' | 'numbnessOrCannotMove'
  | 'spreadingRedness' | 'pusOrSwelling' | 'fever' | 'dirtyOrBite' | 'tetanusOverFiveYearsOrUnknown'
  | 'largeBurn' | 'burnOnSensitiveArea' | 'burnBlistersOrWhite' | 'hasDiabetesOrWeakImmunity';
