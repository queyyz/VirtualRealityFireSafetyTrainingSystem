// ตรวจว่าข้อมูลทดสอบครบ สอดคล้องกัน และไม่มีข้อมูลบุคคล: npm run seed:check
// คิดผลรายการและคะแนนใหม่จากเหตุการณ์ โดยไม่ใช้ฟังก์ชันคิดคะแนนของ seed.mjs
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const EVENT_TYPES = new Set(['session_started', 'session_paused', 'session_resumed', 'session_aborted', 'session_ended', 'topic_viewed', 'zone_entered', 'zone_exited', 'fire_looked_at', 'alarm_pressed', 'ext_picked', 'ext_confirmed', 'pass_step', 'spray_started', 'spray_stopped', 'fire_reignited', 'fire_out', 'evacuate_chosen', 'critical_error', 'warning', 'warning_response', 'violation', 'path_point', 'assembly_reached',
  'turned', 'door_opened', 'door_closed', 'object_used', 'fire_door_after_exit', 'hint', 'ext_corrected', 'fire_spread']); // ชุดเดียวกับ BehaviorLog.EventTypes ในเกม
const FINAL = ['lesson_completed', 'passed', 'needs_practice', 'safety_terminated', 'aborted', 'incomplete'];
const SCORED = ['passed', 'needs_practice', 'safety_terminated'];
const COMPONENTS = { F: ['assess', 'alarm_decision', 'equipment', 'sequence', 'warning'], E: ['assess', 'route', 'safety', 'warning', 'goal'] };
const STOP_REASONS = ['discomfort', 'not_willing', 'device_problem', 'unspecified'];
const COMFORT = { move_speed: [1, 1.5, 2], snap_turn: [30, 45], vignette: [true, false] };
/** เหตุผลการจบที่ใช้ได้ในแต่ละชนิดด่าน กับสถานะที่เป็นไปได้ (SDD ตารางที่ 7) */
const JUDGED = ['passed', 'needs_practice'];
const ENDING = {
  L: { lesson_done: ['lesson_completed'], aborted: ['aborted'] },
  F: { fire_out: JUDGED, evacuate: JUDGED, continue_after_warning: ['safety_terminated'], aborted: ['aborted'] },
  E: { assembly: JUDGED, time_over: ['needs_practice'], no_safe_exit: ['safety_terminated'], aborted: ['aborted'] },
};
const DANGEROUS = { F3: ['water', 'foam'], F4: ['water'] }; // FR-02.09
const ZONE_VIOLATION = { elevator: 'entered_elevator', upstairs: 'went_upstairs', restroom: 'entered_restroom', smoke_standing: 'standing_in_smoke' };
const NEXT = { F1: 'E1', F2: 'E3', F3: 'E3', F4: 'E2' };
const FIELDS = {
  participant: ['participant_id', 'user_group', 'vr_experience'],
  run: ['training_run_id', 'participant_id', 'created_at'],
  session: ['session_id', 'training_run_id', 'participant_id', 'scenario_id', 'mode', 'start_time', 'end_time', 'paused_duration', 'status', 'stop_reason', 'comfort_settings', 'rule_version'],
  component: ['component_id', 'weight', 'passed', 'applicable', 'score'],
  event: ['event_id', 'session_id', 'timestamp', 'wall_time', 'event_type', 'zone_id', 'object_id', 'step_id', 'result'],
  score: ['session_id', 'component_scores', 'applicable_weight', 'total_score', 'critical_error', 'outcome', 'feedback', 'rule_version'],
};
const WEIGHTS = { F: [20, 30, 20, 20, 10], E: [15, 30, 25, 15, 15] };
const SUITABLE = { F1: 'water foam abc', F2: 'foam abc co2', F3: 'co2 abc clean_agent', F4: 'wet_chemical' };

/** ผลรายการตาม FR-04.09 และ FR-04.10 จากเหตุการณ์ล้วน: [ผ่าน, ต้องตรวจ] ต่อหัวข้อ */
export function itemsFromEvents(stage, events, reference) {
  const all = (type, f = () => true) => events.filter(e => e.event_type === type && f(e));
  const at = type => all(type)[0]?.timestamp ?? Infinity;
  const warned = all('warning').length, obeyed = all('warning_response', e => ['evacuate', 'turned_back'].includes(e.result)).length;
  if (stage[0] === 'F') {
    const sprayed = at('spray_started'), left = Math.min(at('evacuate_chosen'), ...all('warning_response').map(e => e.timestamp));
    const out = at('fire_out') < Infinity, first = all('ext_confirmed')[0];
    const look = at('fire_looked_at') <= 10 && at('fire_looked_at') < at('ext_picked');
    const alarm = at('alarm_pressed') < Math.min(sprayed, left);
    const decision = (out && !warned) || at('evacuate_chosen') < Infinity || obeyed > 0;
    const done = [];
    let passed = 0, judged = 0;
    for (const step of ['pull', 'aim', 'squeeze', 'sweep']) {
      const e = all('pass_step', x => x.step_id === step)[0];
      if (e) { judged++; if (done.every(d => d < events.indexOf(e))) passed++; } // ลำดับในไฟล์ เพราะ timestamp อาจเท่ากัน
      else if (out) judged++; // ดับไฟแล้วแต่ข้ามขั้นนี้
      done.push(e ? events.indexOf(e) : Infinity);
    }
    return [[+look, 1], [+alarm + +decision, 2], first ? [+SUITABLE[stage].split(' ').includes(first.object_id), 1] : [0, 0], first ? [passed, judged] : [0, 0], [obeyed, warned]];
  }
  const bad = result => all('violation', e => e.result === result).length > 0;
  const zones = all('zone_entered'), leftAt = zones.find(e => !['room', 'door'].includes(e.zone_id))?.timestamp ?? Infinity;
  const route = { E1: ['returned_to_room'], E2: ['returned_to_room', 'went_upstairs', 'entered_restroom'], E3: ['returned_to_room', 'went_upstairs'] }[stage];
  const smoke = zones.some(e => e.zone_id?.startsWith('smoke'));
  const safety = stage === 'E3' ? [+!bad('entered_elevator'), 1] : smoke ? [+!bad('standing_in_smoke'), 1] : [0, 0];
  return [[+(at('alarm_pressed') < leftAt), 1], [route.filter(r => !bad(r)).length, route.length], safety, [obeyed, warned], [+(at('assembly_reached') <= reference), 1]];
}

/** ข้อผิดพลาดที่ต้องมีตามโซนที่เดินผ่าน (FR-03.03) ไม่เชื่อเหตุการณ์ violation ที่บันทึกมา */
function violationsFromZones(events) {
  const found = [];
  let left = false;
  for (const e of events.filter(x => x.event_type === 'zone_entered')) {
    if (ZONE_VIOLATION[e.zone_id]) found.push(ZONE_VIOLATION[e.zone_id]);
    if (e.zone_id === 'room' && left) found.push('returned_to_room');
    if (!['room', 'door'].includes(e.zone_id)) left = true;
  }
  return found;
}

const ZONE_EVENTS = ['zone_entered', 'warning', 'warning_response', 'critical_error'];
const zoneEvent = e => e.event_type === 'warning_response' ? `warning_response:${e.result}` : `${e.event_type}:${e.zone_id}:${e.result}`;

/** ลำดับเหตุการณ์ของด่าน E ที่ต้องมีตามโซนที่เดินผ่าน: เตือนหน้าเขตไฟ ถอยออก หรือเข้าเขตไฟแล้วจบ (FR-03.09, FR-04.10) */
function zoneEventsFor(events) {
  const wanted = [];
  let before = null;
  for (const { zone_id: zone } of events.filter(e => e.event_type === 'zone_entered')) {
    wanted.push(`zone_entered:${zone}:null`);
    if (zone?.startsWith('fire')) return [...wanted, `critical_error:${zone}:entered_fire`];
    if (zone === 'warning' && before !== 'warning') wanted.push('warning:warning:blocked_route');
    if (zone !== 'warning' && before === 'warning') wanted.push('warning_response:turned_back');
    before = zone;
  }
  return wanted;
}

/** บรรลุเป้าหมายตาม FR-04.04 */
export function goalMet(stage, events, items) {
  const has = type => events.some(e => e.event_type === type);
  if (stage[0] === 'F') return has('fire_out') || has('evacuate_chosen') || events.some(e => e.event_type === 'warning_response' && e.result === 'evacuate');
  if (stage === 'E1') return items[4][0] === 1 && !events.some(e => e.event_type === 'zone_entered' && /^(smoke|fire)/.test(e.zone_id));
  if (stage === 'E2') return has('assembly_reached') && events.some(e => e.event_type === 'zone_entered' && e.zone_id === 'alternate_route');
  return items[4][0] === 1 && items[2][0] === 1 && items[3][0] === items[3][1];
}

export function check(db, { reference, manifest } = {}) {
  const problems = [], bad = (rule, where, what) => problems.push(`${rule} ${where}: ${what}`);
  const iso = t => typeof t === 'string' && /^\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d(\.\d+)?[+-]\d\d:\d\d$/.test(t) && !Number.isNaN(Date.parse(t));
  const code = v => v === null || /^[A-Za-z0-9_.;-]+$/.test(v); // รหัสหรือพิกัดเท่านั้น ไม่มีข้อความอิสระ
  const near = (a, b) => Number.isFinite(a) && Number.isFinite(b) && Math.abs(a - b) < 1e-6;
  const fields = (kind, row, where) => {
    const extra = Object.keys(row).filter(k => !FIELDS[kind].includes(k)), missing = FIELDS[kind].filter(k => !(k in row));
    if (extra.length || missing.length) bad('CK-01', where, `ช่องเกิน [${extra}] ช่องขาด [${missing}]`);
  };
  const participants = new Set(), runs = new Map(), ids = new Set();
  for (const p of db.participants) {
    fields('participant', p, p.participant_id);
    if (participants.has(p.participant_id)) bad('CK-02', p.participant_id, 'รหัสผู้ทดลองซ้ำ');
    if (!/^(SYN-\d{2}|P07)$/.test(p.participant_id)) bad('CK-08', p.participant_id, 'ไม่ใช่รหัสสังเคราะห์');
    participants.add(p.participant_id);
  }
  for (const r of db.runs) {
    fields('run', r, r.training_run_id);
    if (runs.has(r.training_run_id)) bad('CK-02', r.training_run_id, 'รหัสชุดฝึกซ้ำ');
    if (r.participant_id !== null && !participants.has(r.participant_id)) bad('CK-03', r.training_run_id, `ไม่มีผู้ทดลอง ${r.participant_id}`);
    runs.set(r.training_run_id, r);
  }
  db.sessions.forEach(({ session: s, events, score }, i) => {
    const id = s.session_id, isL0 = s.scenario_id === 'L0';
    fields('session', s, id);
    if (ids.has(id)) bad('CK-02', id, 'รหัสรอบซ้ำ');
    ids.add(id);
    const run = runs.get(s.training_run_id);
    if (!run) bad('CK-03', id, `ไม่มีชุดฝึก ${s.training_run_id}`);
    else if (run.participant_id !== s.participant_id) bad('CK-03', id, 'ผู้ทดลองไม่ตรงกับชุดฝึก');
    if (!['training', 'evaluation'].includes(s.mode)) bad('CK-05', id, `mode ${s.mode}`);
    if (!iso(s.start_time) || !iso(s.end_time)) bad('CK-04', id, 'รูปแบบเวลาผิด');
    if (!Number.isFinite(s.paused_duration) || s.paused_duration < 0) bad('CK-04', id, 'เวลาพักติดลบ');
    const comfort = s.comfort_settings;
    if (Object.keys(comfort).sort().join() !== 'move_speed,snap_turn,vignette,volume' || !(comfort.volume >= 0 && comfort.volume <= 100) || Object.entries(COMFORT).some(([k, v]) => !v.includes(comfort[k]))) bad('CK-01', id, 'comfort_settings ผิด');
    if (isL0 ? SCORED.includes(s.status) : s.status === 'lesson_completed') bad('CK-06', id, `${s.scenario_id} มีสถานะ ${s.status} ไม่ได้`);
    if (s.status === 'aborted' && s.stop_reason !== null && !STOP_REASONS.includes(s.stop_reason)) bad('CK-05', id, `stop_reason ${s.stop_reason}`);
    if ((s.mode === 'evaluation') !== (s.participant_id !== null)) bad('CK-05', id, 'mode ไม่ตรงกับรหัสผู้ทดลอง');
    if (Date.parse(s.end_time) < Date.parse(s.start_time)) bad('CK-04', id, 'จบก่อนเริ่ม');
    if (!FINAL.includes(s.status)) bad('CK-05', id, `สถานะ ${s.status}`);
    if (s.stop_reason !== null && s.status !== 'aborted') bad('CK-05', id, 'มี stop_reason ทั้งที่ไม่ได้ยุติ');

    events.forEach((e, k) => {
      fields('event', e, e.event_id);
      if (e.session_id !== id) bad('CK-03', e.event_id, 'อยู่ผิดรอบ');
      if (e.event_id !== `${id}-${String(k + 1).padStart(4, '0')}`) bad('CK-04', e.event_id, `ลำดับควรเป็น ${k + 1}`);
      if (k && (e.timestamp < events[k - 1].timestamp || Date.parse(e.wall_time) < Date.parse(events[k - 1].wall_time))) bad('CK-04', e.event_id, 'เวลาย้อน');
      if (!Number.isFinite(e.timestamp) || e.timestamp < 0 || !iso(e.wall_time)) bad('CK-04', e.event_id, 'เวลาผิด');
      if (![e.zone_id, e.object_id, e.step_id, e.result].every(code)) bad('CK-08', e.event_id, 'มีข้อความอิสระ');
      if (e.event_type === 'zone_entered' && !e.zone_id) bad('CK-01', e.event_id, 'เข้าโซนแต่ไม่มี zone_id');
      if (!EVENT_TYPES.has(e.event_type)) bad('CK-05', e.event_id, `ชนิด ${e.event_type}`);
    });
    if (events[0]?.event_type !== 'session_started') bad('CK-04', id, 'เหตุการณ์แรกไม่ใช่เริ่มรอบ');
    if ((events.at(-1)?.event_type === 'session_ended') === (s.status === 'incomplete')) bad('CK-04', id, 'เหตุการณ์จบไม่ตรงกับสถานะ');

    const ending = events.at(-1)?.event_type === 'session_ended' ? events.at(-1).result : null;
    if (s.status !== 'incomplete' && !ENDING[s.scenario_id[0]]?.[ending]?.includes(s.status)) bad('CK-05', id, `จบด้วย ${ending} แต่สถานะ ${s.status}`);
    // FR-03.09: เข้าเขตไฟแล้วด่านจบทันที
    const enteredFire = s.scenario_id[0] === 'E' ? events.findIndex(e => e.event_type === 'zone_entered' && e.zone_id?.startsWith('fire')) : -1;
    if (enteredFire >= 0 && (ending !== 'no_safe_exit' || events.slice(enteredFire).some(e => e.timestamp !== events[enteredFire].timestamp))) bad('CK-05', id, 'เดินเข้าเขตไฟแล้วด่านไม่จบทันทีด้วยการยุติเพื่อความปลอดภัย');
    if (s.scenario_id[0] === 'E') {
      const zones = events.filter(e => ZONE_EVENTS.includes(e.event_type)).map(zoneEvent).join(' '), wanted = zoneEventsFor(events).join(' ');
      if (zones !== wanted) bad('CK-07', id, `เหตุการณ์คำเตือนและเขตไฟ [${zones}] แต่โซนที่เดินให้ [${wanted}]`);
      const logged = events.filter(e => e.event_type === 'violation').map(e => e.result).join(), expected = violationsFromZones(events).join();
      if (logged !== expected) bad('CK-07', id, `บันทึกข้อผิดพลาด [${logged}] แต่โซนที่เดินให้ [${expected}]`);
    }

    if (!!score !== (!isL0 && SCORED.includes(s.status))) return bad('CK-06', id, `สถานะ ${s.status} ${score ? 'ต้องไม่มี' : 'ต้องมี'}คะแนน`);
    if (score) {
      fields('score', score, id);
      if (score.session_id !== id || score.rule_version !== s.rule_version) bad('CK-03', id, 'คะแนนไม่ตรงกับรอบ');
      const items = itemsFromEvents(s.scenario_id, events, reference), weights = WEIGHTS[s.scenario_id[0]];
      if (score.component_scores.map(c => c.component_id).join() !== COMPONENTS[s.scenario_id[0]].join()) bad('CK-07', id, 'หัวข้อคะแนนไม่ครบหรือเกิน');
      if (!score.feedback.every(f => /^ควรปรับ, หัวข้อ "[a-z_]+"$/.test(f))) bad('CK-08', id, 'คำแนะนำมีข้อความอิสระ');
      score.component_scores.forEach(c => fields('component', c, id));
      let earned = 0, weight = 0;
      items.forEach(([passed, applicable], n) => {
        const c = score.component_scores[n];
        if (c?.weight !== weights[n] || c.passed !== passed || c.applicable !== applicable) bad('CK-07', id, `${c?.component_id} เก็บ ${c?.passed}/${c?.applicable} แต่เหตุการณ์ให้ ${passed}/${applicable}`);
        const part = applicable ? weights[n] * passed / applicable : null;
        if (part === null ? c?.score !== null : !near(part, c?.score)) bad('CK-07', id, `${c?.component_id} ได้ ${c?.score} ควรเป็น ${part}`);
        if (applicable) { earned += weights[n] * passed / applicable; weight += weights[n]; }
      });
      const total = 100 * earned / weight, critical = enteredFire >= 0 || events.some(e => e.event_type === 'spray_started' && DANGEROUS[s.scenario_id]?.includes(e.object_id));
      if (critical !== events.some(e => e.event_type === 'critical_error')) bad('CK-07', id, 'เหตุการณ์ critical_error ไม่ตรงกับถังที่ฉีดหรือโซนที่เข้า');
      if (!near(total, score.total_score) || weight !== score.applicable_weight) bad('CK-07', id, `คะแนน ${score.total_score}/${score.applicable_weight} ควรเป็น ${total}/${weight}`);
      if (critical !== score.critical_error) bad('CK-07', id, 'critical_error ไม่ตรงกับเหตุการณ์');
      const stopped = ending === 'no_safe_exit' || events.some(e => e.event_type === 'warning_response' && e.result === 'continue');
      const expected = stopped ? 'safety_terminated' : total >= 80 - 1e-9 && !critical && goalMet(s.scenario_id, events, items) ? 'passed' : 'needs_practice';
      if (s.status !== expected || score.outcome !== expected) bad('CK-06', id, `สถานะ ${s.status}/${score.outcome} ควรเป็น ${expected}`);
    }
    // FR-02.07, FR-02.08 และ FR-04.07: ออกจากด่าน F ด้วยการอพยพหรือดับไฟต่อ ต้องมีด่าน E ในชุดเดียวกัน
    if (s.scenario_id[0] === 'F' && events.some(e => e.event_type === 'evacuate_chosen' || e.event_type === 'warning_response')) {
      const next = db.sessions[i + 1]?.session;
      if (next?.scenario_id !== NEXT[s.scenario_id] || next.training_run_id !== s.training_run_id) bad('CK-03', id, `ไม่มีรอบ ${NEXT[s.scenario_id]} ต่อในชุดเดียวกัน`);
    }
  });
  const text = JSON.stringify([db.participants, db.runs, db.sessions]);
  for (const [name, re] of [['อีเมล', /[\w.+-]+@[\w-]+\.\w+/], ['เลข 13 หลัก', /(?<![\d.-])\d{13}(?!\d)/], ['เบอร์โทร', /(?<![\d.-])0[689]\d{8}(?!\d)/]])
    if (re.test(text)) bad('CK-08', 'ทั้งชุด', `พบ${name}`);
  if (manifest) {
    const real = { participants: db.participants.length, training_runs: db.runs.length, sessions: db.sessions.length, events: db.sessions.reduce((n, x) => n + x.events.length, 0), scores: db.sessions.filter(x => x.score).length };
    for (const k in real) if (real[k] !== manifest[k]) bad('CK-09', k, `มี ${real[k]} แต่ manifest บอก ${manifest[k]}`);
  }
  return problems;
}

/** อ่านไฟล์จริงกลับมา ไม่ใช้ข้อมูลในหน่วยความจำของ seed */
export function read(out) {
  const load = f => JSON.parse(fs.readFileSync(path.join(out, f), 'utf8'));
  const list = d => fs.readdirSync(path.join(out, d)).sort();
  const db = { participants: list('participants').map(f => load(`participants/${f}`)), runs: list('training_runs').map(f => load(`training_runs/${f}`)), sessions: [] };
  for (const d of list('sessions')) {
    const session = load(`sessions/${d}/session.json`);
    if (session.session_id !== d) throw new Error(`${d} เก็บรอบ ${session.session_id}`);
    const events = fs.readFileSync(path.join(out, 'sessions', d, 'events.jsonl'), 'utf8').trimEnd().split('\n').map(x => JSON.parse(x));
    db.sessions.push({ session, events, score: fs.existsSync(path.join(out, 'sessions', d, 'score.json')) ? load(`sessions/${d}/score.json`) : null });
  }
  return { db, reference: load('cases.json').reference_seconds, manifest: load('manifest.json') };
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const out = path.resolve(process.argv[2] ?? path.join(path.dirname(fileURLToPath(import.meta.url)), 'out'));
  const { db, ...options } = read(out);
  const problems = check(db, options);
  problems.forEach(p => console.error(p));
  console.log(problems.length ? `พบ ${problems.length} จุด` : `ข้อมูลครบและสอดคล้องกัน ${db.sessions.length} รอบ`);
  process.exitCode = problems.length ? 1 : 0;
}
