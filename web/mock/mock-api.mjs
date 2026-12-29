// A stand-in for the ASP.NET Core API, used to develop and test the web UI without the .NET server.
// Same routes and JSON shapes. Run:  node mock/mock-api.mjs   (serves the built app from ../src/WoundAI.Api/wwwroot too)
import http from 'node:http';
import fs from 'node:fs';
import path from 'node:path';
import crypto from 'node:crypto';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const WWW = path.resolve(here, '../../src/WoundAI.Api/wwwroot');
const ASSETS = path.join(here, 'assets');
const PORT = Number(process.env.PORT ?? 5080);

const state = { users: new Map(), cases: [], chats: new Map(), nextImg: 0, health: { demo: true, llm: 'offline' } };
const id = () => crypto.randomUUID();
const hoursAgo = h => new Date(Date.now() - h * 3600e3).toISOString();

const triageHeadline = { Emergency: 'Get emergency care now', SeeDoctor: 'Have this checked by a clinician', HomeCare: 'Likely manageable at home. Keep monitoring it' };
const FIRST_AID = {
  Abrasions: [['Wash your hands', 'Use soap and water before touching the wound.', null], ['Rinse the scrape', 'Rinse under cool running water for several minutes. Gently wash the skin around it with mild soap.', 180], ['Remove loose dirt', 'Lift out loose debris with clean tweezers. If dirt is deeply embedded, have it checked.', null], ['Protect it', 'Apply a thin layer of petroleum jelly or antibiotic ointment, then cover with a non-stick dressing.', null], ['Change daily', 'Change the dressing daily or when wet or dirty. Watch for redness, warmth, pus or fever.', null]],
  Burns: [['Stop the burning', 'Move away from the heat source. Remove rings and tight clothing near the burn before it swells.', null], ['Cool the burn', 'Hold under cool (not ice-cold) running water for 20 minutes.', 1200], ["Don't use home remedies", "No ice, butter, oil or toothpaste. Don't pop blisters.", null], ['Cover loosely', 'Cover with a clean non-stick dressing or clean plastic wrap, loosely.', null]],
  Cut: [['Wash your hands', 'Use soap and water if you can.', null], ['Press firmly', 'Press a clean cloth directly on the cut. Do not lift it to check. Raise the area above heart level if possible.', 600], ['Rinse and cover', 'Once bleeding stops, rinse gently with clean running water, then apply ointment and a bandage.', null]],
};
const steps = (label, level) => [
  ...(level === 'Emergency' ? [{ title: 'Call emergency services', detail: 'Call 911 (or your local emergency number) now. Stay with the person and follow the steps below while you wait.', timerSeconds: null }] : []),
  ...(FIRST_AID[label] ?? FIRST_AID.Cut).map(([title, detail, timerSeconds]) => ({ title, detail, timerSeconds })),
];

function mkEntry(caseId, o) {
  const level = o.level ?? 'HomeCare';
  const label = o.label ?? 'Abrasions';
  return {
    id: id(), caseId, createdAt: o.at, label, confidence: o.conf ?? 0.84, isConfident: o.confident ?? true, likelyNotAWound: false,
    triageLevel: level, triageHeadline: o.headline ?? triageHeadline[level], reasons: o.reasons ?? [],
    needsRetake: false, topK: o.topK ?? [{ label, probability: o.conf ?? 0.84 }, { label: 'Cut', probability: 0.09 }, { label: 'Laceration', probability: 0.04 }],
    areaCm2: o.area ?? null, width: 960, height: 720, hasHeatmap: !!o.heat,
    quality: { sharpness: 240, brightness: 128, isAcceptable: o.tips ? false : true, tips: o.tips ?? [] },
    firstAid: steps(label, level), painScore: o.pain ?? null, note: o.note ?? null, dressingChanged: !!o.dressing,
    _img: o.img, _heat: o.heat,
  };
}
const strip = ({ _img, _heat, ...e }) => e;

function trendOf(entries) {
  const pts = entries.filter(e => e.areaCm2 != null).sort((a, b) => a.createdAt.localeCompare(b.createdAt));
  if (pts.length < 2) return { trend: 'Insufficient', message: 'Add at least two measured photos to see a healing trend.', changeSinceFirstPct: null, changeSincePreviousPct: null, daysTracked: 0 };
  const f = pts[0], p = pts.at(-2), l = pts.at(-1);
  const days = Math.round((new Date(l.createdAt) - new Date(f.createdAt)) / 864e5);
  const sf = (l.areaCm2 - f.areaCm2) / f.areaCm2 * 100, sp = (l.areaCm2 - p.areaCm2) / p.areaCm2 * 100;
  if (sp > 15) return { trend: 'Worsening', message: 'The wound area grew since the last measurement. If it keeps growing, or you see signs of infection, get it checked.', changeSinceFirstPct: sf, changeSincePreviousPct: sp, daysTracked: days };
  if (sp < -10 || sf < -20) return { trend: 'Improving', message: 'The wound is getting smaller. That is a good sign.', changeSinceFirstPct: sf, changeSincePreviousPct: sp, daysTracked: days };
  return { trend: 'Stable', message: 'No major change in size so far.', changeSinceFirstPct: sf, changeSincePreviousPct: sp, daysTracked: days };
}
function alertsOf(entries) {
  const pain = entries.filter(e => e.painScore != null).sort((a, b) => a.createdAt.localeCompare(b.createdAt)).map(e => e.painScore);
  if (!pain.length) return [];
  const l = pain.at(-1);
  if (l >= 8) return ['You reported severe pain (8 or more out of 10). Please get medical advice.'];
  if (pain.length > 1 && l - pain.at(-2) >= 2 && l >= 5) return ['Your pain is going up. Increasing pain can be a sign of infection or another problem, so consider contacting a clinician.'];
  return [];
}
function summary(c) {
  const es = [...c.entries].sort((a, b) => a.createdAt.localeCompare(b.createdAt));
  const last = es.at(-1);
  const hours = last?.triageLevel === 'HomeCare' ? 48 : 24;
  const due = last ? new Date(last.createdAt).getTime() + hours * 3600e3 : 0;
  const delta = due - Date.now();
  const text = !last ? null : last.triageLevel === 'Emergency' ? 'Get emergency care first'
    : delta <= 0 ? (-delta > 864e5 ? `Check overdue by ${Math.floor(-delta / 864e5)} day${-delta > 2 * 864e5 ? 's' : ''}` : 'Check due now')
    : delta < 20 * 3600e3 ? `Next check in ${Math.max(1, Math.round(delta / 3600e3))} h` : delta < 36 * 3600e3 ? 'Next check tomorrow' : `Next check in ${Math.round(delta / 864e5)} days`;
  return { id: c.id, title: c.title, bodyLocation: c.bodyLocation, createdAt: c.createdAt, entryCount: es.length, latestLabel: last?.label ?? null,
    latestTriage: last?.triageLevel ?? null, latestAt: last?.createdAt ?? null, trend: trendOf(es).trend, nextCheckText: text, checkDue: !!last && delta <= 0, latestEntryId: last?.id ?? null, areaHistory: es.filter(e => e.areaCm2 != null).map(e => e.areaCm2).slice(-8) };
}
const detail = c => ({ id: c.id, title: c.title, bodyLocation: c.bodyLocation, createdAt: c.createdAt,
  entries: [...c.entries].sort((a, b) => a.createdAt.localeCompare(b.createdAt)).map(strip), trend: trendOf(c.entries), alerts: alertsOf(c.entries) });

function seed() {
  state.cases = [];
  const knee = { id: id(), title: 'Left knee scrape', bodyLocation: 'Knee', createdAt: hoursAgo(24 * 13), entries: [] };
  [[24 * 12, 4.2, 6, 'Rinsed and covered'], [24 * 9, 3.3, 5, null], [24 * 6, 2.3, 3, 'Less red'], [24 * 3, 1.5, 2, null], [26, 0.8, 1, 'Scab forming']].forEach(([h, a, p, n], i) =>
    knee.entries.push(mkEntry(knee.id, { at: hoursAgo(h), area: a, pain: p, note: n, dressing: i % 2 === 0, img: `knee${i + 1}.jpg`, heat: i === 4 ? 'knee5_heat.png' : null, conf: 0.9 })));
  const burn = { id: id(), title: 'Kitchen burn, right hand', bodyLocation: 'Hand / fingers', createdAt: hoursAgo(24 * 5), entries: [] };
  [[24 * 4, 2.0, 4, 'Blister on one finger'], [24 * 2, 2.5, 5, null], [10, 3.4, 7, 'More swollen than yesterday']].forEach(([h, a, p, n], i) =>
    burn.entries.push(mkEntry(burn.id, { at: hoursAgo(h), label: 'Burns', level: 'SeeDoctor', area: a, pain: p, note: n, img: `burn${i + 1}.jpg`, heat: i === 2 ? 'burn3_heat.png' : null, conf: 0.78,
      topK: [{ label: 'Burns', probability: 0.78 }, { label: 'Abrasions', probability: 0.12 }, { label: 'Cut', probability: 0.06 }],
      reasons: ['Blistering, white or charred burns need medical assessment.', 'Spreading redness, pus, swelling or fever are signs of infection.'] })));
  const cut = { id: id(), title: 'Forearm cut', bodyLocation: 'Arm', createdAt: hoursAgo(5), entries: [] };
  cut.entries.push(mkEntry(cut.id, { at: hoursAgo(5), label: 'Cut', level: 'HomeCare', img: 'cut1.jpg', heat: 'cut1_heat.png', conf: 0.88, pain: 3, reasons: [] }));
  state.cases.push(knee, burn, cut);
}

// ---- helpers ----
// Same security headers as the ASP.NET Core app (Program.cs), so the CSP is exercised while testing.
const SEC = {
  'X-Content-Type-Options': 'nosniff', 'X-Frame-Options': 'DENY', 'Referrer-Policy': 'no-referrer',
  'Permissions-Policy': 'camera=(self), geolocation=(), microphone=()',
  'Content-Security-Policy': "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' blob: data:; font-src 'self'; connect-src 'self'; media-src 'self' blob:; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'",
};
const send = (res, status, body, type = 'application/json', extra = {}) => {
  const buf = Buffer.isBuffer(body) ? body : Buffer.from(typeof body === 'string' ? body : JSON.stringify(body));
  res.writeHead(status, { 'Content-Type': type, 'Content-Length': buf.length, 'Cache-Control': 'no-store', ...SEC, ...extra });
  res.end(buf);
};
const readBody = req => new Promise(r => { const c = []; req.on('data', d => c.push(d)); req.on('end', () => r(Buffer.concat(c))); });
const fakeJwt = email => {
  const b = o => Buffer.from(JSON.stringify(o)).toString('base64url');
  return `${b({ alg: 'none' })}.${b({ uid: email, exp: Math.floor(Date.now() / 1000) + 14 * 86400 })}.sig`;
};
const mime = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.svg': 'image/svg+xml', '.woff2': 'font/woff2', '.json': 'application/json', '.ico': 'image/x-icon' };
const PDF = Buffer.from('%PDF-1.1\n1 0 obj<</Type/Catalog/Pages 2 0 R>>endobj\n2 0 obj<</Type/Pages/Kids[3 0 R]/Count 1>>endobj\n3 0 obj<</Type/Page/Parent 2 0 R/MediaBox[0 0 300 144]>>endobj\ntrailer<</Root 1 0 R>>\n%%EOF');

const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://x');
  const p = url.pathname;
  const delay = Number(process.env.DELAY ?? 120);
  try {
    if (p.startsWith('/api/')) {
      await new Promise(r => setTimeout(r, delay));
      const m = req.method;
      if (p === '/api/health') return send(res, 200, { status: 'ok', modelReady: true, demo: state.health.demo, labels: ['Abrasions', 'Burns', 'Cut', 'Ingrown_nails', 'Laceration', 'Stab_wound'], segmenterReady: true, segmenterDemo: true, llm: state.health.llm });
      if (p === '/api/auth/register' || p === '/api/auth/login') {
        const b = JSON.parse((await readBody(req)).toString() || '{}');
        if (!b.email || !b.password) return send(res, 400, { error: 'Enter a valid email address.' });
        if (m === 'POST' && p.endsWith('login') && b.password === 'wrongpass1') return send(res, 401, { error: 'Incorrect email or password.' });
        if (p.endsWith('register') && state.users.has(b.email)) return send(res, 409, { error: 'That email is already registered.' });
        state.users.set(b.email, b);
        if (!state.cases.length && !process.env.EMPTY) seed();
        return send(res, 200, { token: fakeJwt(b.email), email: b.email, displayName: b.displayName ?? (p.endsWith('login') ? 'Rishi Kesaraju' : null) });
      }
      if (!(req.headers.authorization ?? '').startsWith('Bearer ')) return send(res, 401, { error: 'Unauthorized' });
      if (p === '/api/account' && m === 'DELETE') { state.cases = []; return send(res, 204, ''); }
      if (p === '/api/cases' && m === 'GET') return send(res, 200, state.cases.map(summary));
      if (p === '/api/cases' && m === 'POST') { const b = JSON.parse((await readBody(req)).toString()); const c = { id: id(), title: b.title, bodyLocation: b.bodyLocation ?? null, createdAt: new Date().toISOString(), entries: [] }; state.cases.push(c); return send(res, 200, summary(c)); }
      let mm;
      if ((mm = p.match(/^\/api\/cases\/([^/]+)$/))) {
        const c = state.cases.find(x => x.id === mm[1]); if (!c) return send(res, 404, { error: 'Not found' });
        if (m === 'DELETE') { state.cases = state.cases.filter(x => x !== c); return send(res, 204, ''); }
        return send(res, 200, detail(c));
      }
      if ((mm = p.match(/^\/api\/cases\/([^/]+)\/entries$/)) && m === 'POST') {
        const c = state.cases.find(x => x.id === mm[1]); if (!c) return send(res, 404, { error: 'Not found' });
        const raw = (await readBody(req)).toString('latin1');
        const field = n => (raw.match(new RegExp(`name="${n}"\\r\\n\\r\\n([^\\r]*)`)) ?? [])[1];
        const sym = JSON.parse(field('symptoms') ?? '{}');
        const emergency = sym.bleedingNotStopping || sym.embeddedObject || sym.numbnessOrCannotMove || sym.largeBurn || sym.burnOnSensitiveArea;
        const doctor = sym.deepOrGaping || sym.spreadingRedness || sym.pusOrSwelling || sym.fever || sym.dirtyOrBite || sym.burnBlistersOrWhite;
        const level = emergency ? 'Emergency' : doctor ? 'SeeDoctor' : 'HomeCare';
        const labels = ['Abrasions', 'Burns', 'Cut', 'Laceration'];
        const label = labels[state.nextImg % labels.length];
        const reasons = [];
        if (sym.bleedingNotStopping) reasons.push("Bleeding that doesn't stop after 10 minutes of firm pressure needs emergency care.");
        if (sym.deepOrGaping) reasons.push('Deep or gaping wounds often need stitches, ideally within a few hours.');
        if (sym.spreadingRedness || sym.pusOrSwelling || sym.fever) reasons.push('Spreading redness, pus, swelling or fever are signs of infection.');
        const pain = field('pain');
        const e = mkEntry(c.id, { at: new Date().toISOString(), label, level, reasons, img: ['knee3.jpg', 'burn2.jpg', 'cut1.jpg'][state.nextImg % 3], heat: ['knee5_heat.png', 'burn3_heat.png', 'cut1_heat.png'][state.nextImg % 3],
          conf: 0.71 + (state.nextImg % 3) * 0.08, pain: pain != null ? Number(pain) : null, note: field('note') || null, dressing: field('dressingChanged') === 'true',
          tips: state.nextImg % 4 === 3 ? ['The photo looks blurry. Hold steady and tap to focus on the wound.'] : null });
        state.nextImg++; c.entries.push(e);
        await new Promise(r => setTimeout(r, 700));
        return send(res, 200, strip(e));
      }
      if ((mm = p.match(/^\/api\/entries\/([^/]+)\/(image|heatmap|measure|auto-outline|diary|feedback)$/)) || (mm = p.match(/^\/api\/entries\/([^/]+)()$/))) {
        const e = state.cases.flatMap(c => c.entries).find(x => x.id === mm[1]); if (!e) return send(res, 404, { error: 'Not found' });
        const what = mm[2];
        if (!what && m === 'DELETE') { for (const c of state.cases) c.entries = c.entries.filter(x => x !== e); return send(res, 204, ''); }
        if (what === 'image') return send(res, 200, fs.readFileSync(path.join(ASSETS, e._img ?? 'knee3.jpg')), 'image/jpeg');
        if (what === 'heatmap') return e._heat ? send(res, 200, fs.readFileSync(path.join(ASSETS, e._heat)), 'image/png') : send(res, 404, '');
        const body = JSON.parse((await readBody(req)).toString() || '{}');
        if (what === 'measure') {
          const pts = body.polygon; let s = 0; for (let i = 0; i < pts.length; i++) { const [x1, y1] = pts[i], [x2, y2] = pts[(i + 1) % pts.length]; s += x1 * y2 - x2 * y1; }
          const pxmm = body.referencePixels / body.referenceMm; e.areaCm2 = Math.round(Math.abs(s) / 2 / (pxmm * pxmm) / 100 * 100) / 100; return send(res, 200, strip(e));
        }
        if (what === 'auto-outline') {
          const cx = 470, cy = 360, rx = 150, ry = 105, poly = Array.from({ length: 22 }, (_, i) => { const t = i / 22 * 2 * Math.PI; return [cx + rx * Math.cos(t) * (1 + .05 * Math.sin(3 * t)), cy + ry * Math.sin(t)]; });
          return send(res, 200, { available: true, demo: true, message: 'Demo outline (simulated). Adjust or redraw it.', polygon: poly, areaPixels: 49500 });
        }
        if (what === 'diary') { if (body.pain != null) e.painScore = body.pain; if (body.note != null) e.note = body.note; if (body.dressingChanged != null) e.dressingChanged = body.dressingChanged; return send(res, 200, strip(e)); }
        if (what === 'feedback') return send(res, 204, '');
      }
      if ((mm = p.match(/^\/api\/cases\/([^/]+)\/chat$/))) {
        const list = state.chats.get(mm[1]) ?? []; state.chats.set(mm[1], list);
        if (m === 'GET') return send(res, 200, list);
        const b = JSON.parse((await readBody(req)).toString()); await new Promise(r => setTimeout(r, 900));
        const reply = 'This looks manageable at home, but keep monitoring it.\n• Keep it clean and covered, and change the dressing daily.\n• Watch for spreading redness, pus, or fever.\nThe AI assistant isn\'t configured on this server, so I can\'t answer free-form questions yet.';
        const now = Date.now(); list.push({ role: 'user', content: b.message, createdAt: new Date(now).toISOString() }, { role: 'assistant', content: reply, createdAt: new Date(now + 1).toISOString() });
        return send(res, 200, { reply });
      }
      if ((mm = p.match(/^\/api\/cases\/([^/]+)\/report\.pdf$/))) return send(res, 200, PDF, 'application/pdf');
      return send(res, 404, { error: 'Not found' });
    }
    if (p === '/__seed') { seed(); return send(res, 200, { ok: true }); }
    if (p === '/__flags') { if (url.searchParams.has('demo')) state.health.demo = url.searchParams.get('demo') === '1'; return send(res, 200, state.health); }
    // static + SPA fallback
    let file = path.join(WWW, path.normalize(p));
    if (!file.startsWith(WWW) || !fs.existsSync(file) || fs.statSync(file).isDirectory()) file = path.join(WWW, 'index.html');
    send(res, 200, fs.readFileSync(file), mime[path.extname(file)] ?? 'application/octet-stream', { 'Cache-Control': ['index.html', 'theme-init.js', 'favicon.svg'].includes(path.basename(file)) ? 'no-cache' : 'public,max-age=31536000,immutable' });
  } catch (e) { console.error(e); send(res, 500, { error: String(e.message) }); }
});
server.listen(PORT, () => console.log(`mock API + web on http://localhost:${PORT}`));
