// สร้างฐานข้อมูลทดสอบในคำสั่งเดียว: npm run seed
// ข้อมูลทุกค่าสังเคราะห์ขึ้นและได้ผลเหมือนเดิมทุกครั้ง ไม่มีข้อมูลของบุคคลจริง
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { cases, NORMAL_PATH, NORMAL_ITEMS, NORMAL_WEIGHT, REFERENCE_SECONDS } from './cases.mjs';

export const DEFAULT_OUT = path.join(path.dirname(fileURLToPath(import.meta.url)), 'out');
export const RULE_VERSION = 'test-1.3'; // ไม่ใช่รุ่นกฎจริง กันปนกับข้อมูลที่ได้จากการฝึก
export const COMPONENTS = {
  F: ['assess', 'alarm_decision', 'equipment', 'sequence', 'warning'],
  E: ['assess', 'route', 'safety', 'warning', 'goal'],
};
const FIRE = { F1: 'A', F2: 'B', F3: 'C', F4: 'K' };
const NEXT = { F1: 'E1', F2: 'E3', F3: 'E3', F4: 'E2' };
/** ถังที่ใช้ได้ตามแบบเสนอ ข้อ 3.6(1) */
export const SUITABLE = { A: ['water', 'foam', 'abc'], B: ['foam', 'abc', 'co2'], C: ['co2', 'abc', 'clean_agent'], K: ['wet_chemical'] };
const HALF = { A: ['co2', 'clean_agent'], K: ['abc', 'co2', 'clean_agent', 'foam'] };
const CRITICAL = { C: ['water', 'foam'], K: ['water'] };
const OK_ORDER = ['pull', 'aim', 'squeeze', 'sweep'];
const r3 = x => Math.round(x * 1000) / 1000;

/** ตัวสุ่มที่ให้ลำดับเดิมทุกครั้ง (mulberry32) */
function random(seed) {
  let a = seed;
  return () => {
    a = (a + 0x6D2B79F5) | 0;
    let t = Math.imul(a ^ (a >>> 15), 1 | a);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

/** จำลองระดับไฟตาม FR-02.01, 02.02, 02.06, 02.10 – 02.13 ทีละ 0.1 วินาที คืนเวลาที่เตือน ดับ และเหตุการณ์ไฟ */
export function simulateFire(stage, run) {
  const fire = FIRE[stage], agent = {}, out = { events: [] };
  let level = 20, held = null, burst = null, back = null, critical = false, spread = false;
  const stop = run.evacuateAt ?? run.abort?.t ?? Infinity;
  for (let i = 0; i < 1200; i++) {
    const t = i / 10, end = r3(t + 0.1);
    if (t >= stop) break;
    const s = (run.spray ?? []).find(x => t >= x.from - 1e-9 && t < x.to - 1e-9);
    level += 0.1;
    let half = false;
    if (s) {
      held = s.type;
      agent[held] ??= 10;
      if (agent[held] > 1e-9) {
        agent[held] = r3(agent[held] - 0.1);
        out.sprayEnd = end;
        const rate = 0.8 * (s.aim === 'base' ? 1 : s.aim === 'off' ? 0.5 : 0);
        if (rate && SUITABLE[fire].includes(held)) level -= rate;
        else if (rate && HALF[fire]?.includes(held)) {
          burst ??= level - 0.1;
          back = null;
          half = true;
          level = Math.max(1, level - rate / 2);
        } else if (CRITICAL[fire]?.includes(held)) critical = true; // เริ่มฉีดก็นับ ไม่ต้องโดนไฟ (FR-02.09)
        else if (rate && fire === 'B' && held === 'water' && !spread) { level += 15; spread = true; }
      }
    } else spread = false;
    if (burst !== null && (!half || agent[held] <= 1e-9)) { // หยุดฉีด ไฟกลับถึงระดับเดิมใน 5 วินาที
      if (burst > level) { back = { rate: Math.max(0.1, (burst - level) / 50), left: 50 }; out.events.push([end, 'fire_reignited']); }
      burst = null;
    } else if (back) {
      level += back.rate - 0.1;
      if (--back.left === 0) back = null;
    }
    if (level <= 1e-9) return { ...out, end, kind: 'fire_out' };
    const cause = critical ? 'critical_error' : level >= 60 - 1e-9 ? 'level_60'
      : held && agent[held] <= 1e-9 ? 'agent_empty' : end > 60 + 1e-9 ? 'over_60_seconds' : null;
    if (cause) return { ...out, end, kind: 'warning', cause };
  }
  return { ...out, end: stop, kind: run.abort ? 'aborted' : 'evacuate' };
}

function fireEvents(stage, run) {
  const sim = simulateFire(stage, run), ev = [[0, 'session_started'], [0, 'zone_entered', 'room']];
  const cut = sim.end;
  if (run.look != null) ev.push([run.look, 'fire_looked_at', 'room', 'fire']);
  if (run.alarm != null) ev.push([run.alarm, 'alarm_pressed', 'room', 'alarm_button']);
  if (run.alarmAgain) ev.push([run.alarmAgain, 'alarm_pressed', 'room', 'alarm_button', null, 'already_raised']);
  for (const x of run.confirm ?? []) {
    ev.push([x.t - 0.5, 'ext_picked', 'room', x.type]);
    ev.push([x.t, 'ext_confirmed', 'room', x.type, null, SUITABLE[FIRE[stage]].includes(x.type) ? 'suitable' : 'unsuitable']);
  }
  for (const [t, step] of run.pass ?? []) ev.push([t, 'pass_step', 'room', null, step]);
  for (const s of run.spray ?? []) {
    if (s.from >= cut) continue;
    ev.push([s.from, 'spray_started', 'room', s.type], [Math.min(s.to, cut), 'spray_stopped', 'room', s.type]);
  }
  for (const [t, type] of sim.events) ev.push([t, type, 'room', 'fire']);
  let end = cut, reason = sim.kind;
  if (sim.kind === 'fire_out') ev.push([cut, 'fire_out', 'room', 'fire']);
  if (sim.kind === 'evacuate') ev.push([cut, 'evacuate_chosen', 'room']);
  if (sim.kind === 'warning') {
    if (sim.cause === 'critical_error') ev.push([cut, 'critical_error', 'room', run.spray[0].type]);
    ev.push([cut, 'warning', 'room', null, null, sim.cause]);
    end = r3(cut + 2);
    ev.push([end, 'warning_response', 'room', null, null, run.choice]);
    reason = run.choice === 'continue' ? 'continue_after_warning' : 'evacuate';
  }
  return { ev, end, reason, sim };
}

const XYZ = { room: [0, 0, 4], door: [0, 0, 0], corridor: [6, 0, -2], smoke_low: [10, 0, -2], smoke_standing: [10, 0, -2], warning: [14, 0, -2], elevator: [4, 0, -4], upstairs: [16, 3, -2], stairs: [16, 0, -2], alternate_route: [-10, 0, -2], outside: [20, -3, -8], assembly: [30, -3, -12] };
const VIOLATION = { elevator: 'entered_elevator', upstairs: 'went_upstairs', restroom: 'entered_restroom', smoke_standing: 'standing_in_smoke' };

function evacuationEvents(stage, run) {
  const ev = [[0, 'session_started']], last = run.path.at(-1);
  const end = Math.min(run.abort?.t ?? Infinity, last[0] > 300 ? r3(300.1) : last[0]);
  if (run.alarm != null) ev.push([run.alarm, 'alarm_pressed', 'room', 'alarm_button']);
  let left = false;
  run.path.forEach(([t, zone], i) => {
    if (t > end) return;
    const before = run.path[i - 1]?.[1];
    if (before) ev.push([t, 'zone_exited', before]);
    ev.push([t, 'zone_entered', zone]);
    if (zone === 'warning') ev.push([t, 'warning', zone, null, null, 'blocked_route']);
    if (before === 'warning') ev.push([t, 'warning_response', before, null, null, 'turned_back']);
    if (VIOLATION[zone]) ev.push([t, 'violation', zone, null, null, VIOLATION[zone]]);
    if (zone === 'room' && left) ev.push([t, 'violation', zone, null, null, 'returned_to_room']);
    if (!['room', 'door'].includes(zone)) left = true;
    if (zone === 'assembly') ev.push([t, 'assembly_reached', zone]);
  });
  for (let t = 0; t < end; t++) {
    const zone = run.path.filter(p => p[0] <= t).at(-1)[1];
    ev.push([t, 'path_point', zone, null, null, XYZ[zone].map(v => v.toFixed(1)).join(';')]);
  }
  return { ev, end, reason: last[0] > 300 ? 'time_over' : 'assembly' };
}

/** คะแนนตาม FR-04.02 และ FR-04.03 จากผลรายการที่เขียนไว้ใน cases.mjs */
export function score(stage, items) {
  const parts = items.split(' ').map((p, i) => {
    const [w, marks] = p.split(':'), applicable = marks.replaceAll('N', '').length, passed = marks.replaceAll(/[^P]/g, '').length;
    return { component_id: COMPONENTS[stage[0]][i], weight: +w, passed, applicable, score: applicable ? +w * passed / applicable : null };
  });
  const weight = parts.reduce((s, p) => s + (p.applicable ? p.weight : 0), 0);
  return { parts, weight, total: 100 * parts.reduce((s, p) => s + (p.score ?? 0), 0) / weight };
}

const iso = ms => new Date(ms + 7 * 3600e3).toISOString().replace('Z', '+07:00');
const comforts = [
  { move_speed: 1.5, snap_turn: 30, vignette: true, volume: 80 },
  { move_speed: 1, snap_turn: 45, vignette: true, volume: 100 },
  { move_speed: 2, snap_turn: 30, vignette: false, volume: 0 },
];

export function build() {
  const rnd = random(1903), db = { participants: [], runs: [], sessions: [] };
  let clock = Date.parse('2027-01-04T09:00:00+07:00');
  const stamp = p => {
    const d = new Date(clock + 7 * 3600e3).toISOString().replaceAll(/\D/g, '').slice(2, 14);
    return `${p}-${d}-${Math.floor(rnd() * 0x1000000).toString(16).padStart(6, '0')}`;
  };
  const newRun = participant => {
    const run = { training_run_id: stamp('R'), participant_id: participant, created_at: iso(clock) };
    db.runs.push(run);
    return run;
  };
  const add = (run, stage, body, meta) => {
    const id = stamp('S'), start = clock, pauseAt = body.pause?.t ?? Infinity, pause = body.pause?.seconds ?? 0;
    let rows = body.ev.filter(e => e[0] <= body.end);
    if (pause) rows.push([pauseAt, 'session_paused']);
    rows = rows.map((e, i) => [e, i]).sort((a, b) => a[0][0] - b[0][0] || a[1] - b[1]).map(x => x[0]);
    if (meta.status === 'aborted') rows.push([body.end, 'session_aborted']);
    if (meta.status !== 'incomplete') rows.push([body.end, 'session_ended', null, null, null, body.reason]);
    let paused = false;
    const events = rows.map(([t, type, zone = null, object = null, step = null, result = null], i) => {
      const e = { event_id: `${id}-${String(i + 1).padStart(4, '0')}`, session_id: id, timestamp: r3(t), wall_time: iso(start + (t + (paused ? pause : 0)) * 1000), event_type: type, zone_id: zone, object_id: object, step_id: step, result };
      if (type === 'session_paused') paused = true;
      return e;
    });
    const s = {
      session_id: id, training_run_id: run.training_run_id, participant_id: run.participant_id, scenario_id: stage,
      mode: run.participant_id ? 'evaluation' : 'training', start_time: iso(start), end_time: events.at(-1).wall_time, paused_duration: pause,
      status: meta.status, stop_reason: body.abort?.reason ?? null, comfort_settings: comforts[db.sessions.length % comforts.length], rule_version: RULE_VERSION,
    };
    let sc = null;
    if (meta.items) {
      const r = score(stage, meta.items);
      sc = { session_id: id, component_scores: r.parts, applicable_weight: r.weight, total_score: r.total, critical_error: !!meta.critical, outcome: meta.status, feedback: r.parts.filter(p => p.applicable > p.passed).map(p => `ควรปรับ, หัวข้อ "${p.component_id}"`), rule_version: RULE_VERSION };
    }
    db.sessions.push({ session: s, events, score: sc, case_id: meta.case_id ?? null });
    clock = Date.parse(events.at(-1).wall_time) + 5000;
    return id;
  };
  const evacuate = (run, stage) => add(run, stage, evacuationEvents(stage, { alarm: 5, path: NORMAL_PATH[stage] }), { status: 'passed', items: NORMAL_ITEMS[stage] });
  const play = (run, c) => {
    const fire = c.stage[0] === 'F', body = { ...(fire ? fireEvents(c.stage, c.run) : evacuationEvents(c.stage, c.run)), abort: c.run.abort, pause: c.run.pause };
    if (c.run.abort) body.reason = 'aborted';
    c.session_id = add(run, c.stage, body, { status: c.expect.status, items: c.items, critical: c.expect.critical, case_id: c.id });
    if (fire) c.sim = { kind: body.sim.kind, cause: body.sim.cause ?? null, at: body.sim.end };
    if (fire && ['evacuate', 'continue_after_warning'].includes(body.reason)) c.linked_session_id = evacuate(run, NEXT[c.stage]);
    return c;
  };
  const lesson = (run, partial) => add(run, 'L0', {
    ev: [[0, 'session_started'], ...['A', 'B', 'C', 'K'].slice(0, partial ? 2 : 4).map((x, i) => [20 + 25 * i, 'topic_viewed', 'lesson_room', `fire_${x}`])], end: 130, reason: 'lesson_done',
  }, { status: 'lesson_completed' });

  // DS-01 กรณีเหตุการณ์และคะแนน: การฝึกทั่วไป ไม่มีรหัสผู้ทดลอง (FR-06.06)
  const suite = cases.map(x => play(newRun(null), structuredClone(x)));

  // DS-02 รอบประเมินจำลอง 20 คน ตามชุด L0, F1, E1, F3, E3 ของแบบเสนอ ภาคผนวก ก.1
  const pick = list => list[Math.floor(rnd() * list.length)];
  const by = (stage, ...ids) => cases.filter(x => x.stage === stage && ids.includes(x.id));
  const f1 = by('F1', 'SC-01', 'SC-08', 'SC-09', 'SC-14', 'SC-18', 'SC-28'), f3 = by('F3', 'SC-03', 'SC-11', 'SC-17', 'SC-24');
  const e1 = by('E1', 'SC-05', 'SC-13', 'SC-32'), e3 = by('E3', 'SC-07', 'SC-19', 'SC-30', 'SC-31');
  for (let i = 1; i <= 20; i++) {
    const id = `SYN-${String(i).padStart(2, '0')}`;
    db.participants.push({ participant_id: id, user_group: 'synthetic', vr_experience: ['0', '1-5', '6+'][i % 3] });
    clock = Date.parse('2027-01-05T09:00:00+07:00') + (i - 1) * 45 * 60e3;
    const run = newRun(id);
    lesson(run, i === 4);
    for (const [fire, evac] of [[f1, e1], [f3, e3]]) {
      const cut = evac === e3 && [7, 11].includes(i); // สองคนนี้หยุดกลาง E3 จึงให้จบ F3 ตามปกติก่อน
      const c = play(run, structuredClone(cut ? cases.find(x => x.id === 'SC-03') : pick(fire)));
      if (c.linked_session_id) continue;
      if (cut && i === 7) { play(run, structuredClone(cases.find(x => x.id === 'SC-23'))); break; } // ยุติ
      if (cut) { // แอปปิดขณะอพยพ (FR-05.06)
        const body = evacuationEvents('E3', { alarm: 5, path: NORMAL_PATH.E3 });
        add(run, 'E3', { ...body, ev: body.ev.filter(e => e[0] <= 31), end: 31 }, { status: 'incomplete' });
        break;
      }
      play(run, structuredClone(pick(evac)));
    }
  }

  // DS-03 รหัสที่มีข้อมูลอยู่แล้ว และใช้ซ้ำด้วยชุดฝึกใหม่ (FR-06.02, TC-22-09 และ TC-22-10)
  db.participants.push({ participant_id: 'P07', user_group: 'synthetic', vr_experience: '0' });
  for (const day of ['2027-01-06', '2027-01-07']) { clock = Date.parse(`${day}T09:00:00+07:00`); lesson(newRun('P07'), false); }

  return { ...db, suite };
}

/** ข้อมูลเสียทีละ 1 จุด ใช้พิสูจน์ว่าตัวตรวจจับได้ (DS-04) */
export const faults = {
  'orphan-run': db => { db.sessions[0].session.training_run_id = 'R-000000000000-000000'; },
  'orphan-participant': db => { db.runs.find(r => r.participant_id).participant_id = 'SYN-99'; },
  'duplicate-session': db => { db.sessions[1].session.session_id = db.sessions[0].session.session_id; },
  'missing-event': db => { db.sessions[0].events.splice(3, 1); },
  'wrong-event-owner': db => { db.sessions[0].events[2].session_id = db.sessions[1].session.session_id; },
  'time-goes-back': db => { db.sessions[0].events[4].timestamp = 0; },
  'ends-before-start': db => { db.sessions[0].session.end_time = '2027-01-01T00:00:00.000+07:00'; },
  'unknown-event-type': db => { db.sessions[0].events[2].event_type = 'mystery'; },
  'score-on-aborted': db => { const a = db.sessions.find(x => x.session.status === 'aborted'); a.score = { ...db.sessions[0].score, session_id: a.session.session_id }; },
  'missing-score': db => { db.sessions[0].score = null; },
  'wrong-total': db => { db.sessions[0].score.total_score = 79; },
  'score-not-from-events': db => { const x = db.sessions[0]; x.events = x.events.filter(e => e.event_type !== 'alarm_pressed').map((e, i) => ({ ...e, event_id: `${e.session_id}-${String(i + 1).padStart(4, '0')}` })); },
  'passed-below-80': db => { const x = db.sessions.find(y => y.case_id === 'SC-09'); x.session.status = x.score.outcome = 'passed'; },
  'passed-with-critical': db => { const x = db.sessions.find(y => y.case_id === 'SC-24'); x.session.status = x.score.outcome = 'passed'; },
  'stop-reason-on-passed': db => { db.sessions[0].session.stop_reason = 'discomfort'; },
  'participant-in-training': db => { db.sessions[0].session.participant_id = 'P07'; },
  'link-in-other-run': db => { const x = db.sessions.find(y => y.session.session_id === db.suite.find(c => c.id === 'SC-14').linked_session_id); x.session.training_run_id = db.runs[0].training_run_id; },
  'real-looking-name': db => { db.participants[0].participant_id = 'ชื่อสมมติ'; },
  'unknown-mode': db => { db.sessions[0].session.mode = 'vr'; },
  'bad-start-time': db => { db.sessions[0].session.start_time = 'yesterday'; },
  'negative-time': db => { db.sessions[0].events[0].timestamp = -1; },
  'negative-pause': db => { db.sessions[0].session.paused_duration = -100; },
  'unknown-stop-reason': db => { db.sessions.find(y => y.case_id === 'SC-21').session.stop_reason = 'tired'; },
  'lesson-status-on-stage': db => { const x = db.sessions[0]; x.session.status = 'lesson_completed'; x.score = null; },
  'wrong-component-score': db => { db.sessions[0].score.component_scores[0].score = -777; },
  'extra-component': db => { const s = db.sessions[0].score.component_scores; s.push(s[0]); },
  'elevator-not-logged': db => { for (const e of db.sessions.find(y => y.case_id === 'SC-07').events) if (e.zone_id === 'stairs') e.zone_id = 'elevator'; },
  'no-alternate-route': db => { for (const e of db.sessions.find(y => y.case_id === 'SC-06').events) if (e.zone_id === 'alternate_route') e.zone_id = 'stairs'; },
  'name-in-comfort': db => { db.sessions[0].session.comfort_settings.full_name = 'ชื่อสมมติ'; },
  'name-in-event': db => { db.sessions[0].events[2].result = 'ชื่อสมมติ'; },
  'critical-hidden': db => { const x = db.sessions.find(y => y.case_id === 'SC-24'); const e = x.events.find(y => y.event_type === 'critical_error'); e.event_type = 'violation'; x.score.critical_error = false; x.session.status = x.score.outcome = 'passed'; },
  'wrong-ending': db => { db.sessions[0].events.at(-1).result = 'assembly'; },
  'text-total': db => { db.sessions[0].score.total_score = '100'; },
  'null-total': db => { db.sessions.find(y => y.case_id === 'SC-27').score.total_score = null; },
  'null-pause': db => { db.sessions[0].session.paused_duration = null; },
  'name-in-component': db => { db.sessions[0].score.component_scores[0].full_name = 'ชื่อสมมติ'; },
  'extra-name-field': db => { db.participants[0].full_name = 'ชื่อสมมติ'; },
};

const MARKER = '.vrfs-seed';
const json = x => JSON.stringify(x, null, 2) + '\n';

/** เขียนตามโครงไฟล์ใน SDD ฉบับ 1.0 ตารางที่ 6 */
export function write(db, out) {
  // กันลบโฟลเดอร์อื่นเมื่อใส่ path ผิด: เขียนทับได้เฉพาะโฟลเดอร์ว่างหรือที่ script นี้สร้าง และลบเฉพาะไฟล์ที่จดไว้ใน marker
  if (fs.existsSync(out) && fs.readdirSync(out).length && !fs.existsSync(path.join(out, MARKER))) throw new Error(`${out} มีไฟล์อื่นอยู่ ไม่เขียนทับ`);
  const marker = path.join(out, MARKER), made = [];
  if (fs.existsSync(marker)) {
    for (const p of JSON.parse(fs.readFileSync(marker, 'utf8'))) {
      const file = path.resolve(out, p);
      if (!file.startsWith(path.resolve(out) + path.sep)) throw new Error(`${p} อยู่นอก ${out}`);
      fs.rmSync(file, { force: true });
      for (let d = path.dirname(file); d !== path.resolve(out) && fs.existsSync(d) && !fs.readdirSync(d).length; d = path.dirname(d)) fs.rmdirSync(d);
    }
  }
  const put = (p, text) => { made.push(p); const f = path.join(out, p); fs.mkdirSync(path.dirname(f), { recursive: true }); fs.writeFileSync(f, text); };
  for (const p of db.participants) put(`participants/${p.participant_id}.json`, json(p));
  for (const r of db.runs) put(`training_runs/${r.training_run_id}.json`, json(r));
  for (const x of db.sessions) {
    const dir = `sessions/${x.session.session_id}`;
    put(`${dir}/session.json`, json(x.session));
    put(`${dir}/events.jsonl`, x.events.map(e => JSON.stringify(e)).join('\n') + '\n');
    if (x.score) put(`${dir}/score.json`, json(x.score));
  }
  put('cases.json', json({ reference_seconds: REFERENCE_SECONDS, normal_weight: NORMAL_WEIGHT, cases: db.suite }));
  put('manifest.json', json({
    rule_version: RULE_VERSION, participants: db.participants.length, training_runs: db.runs.length, sessions: db.sessions.length,
    events: db.sessions.reduce((n, x) => n + x.events.length, 0), scores: db.sessions.filter(x => x.score).length, cases: db.suite.length,
  }));
  fs.writeFileSync(marker, json(made));
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  const out = path.resolve(process.argv[2] ?? DEFAULT_OUT);
  try { write(build(), out); } catch (e) { console.error(e.message); process.exit(1); }
  console.log(`สร้างข้อมูลทดสอบที่ ${out}`);
  console.log(fs.readFileSync(path.join(out, 'manifest.json'), 'utf8'));
}
