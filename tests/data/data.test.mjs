// npm run test:data
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { test } from 'node:test';
import { cases, REFERENCE_SECONDS } from './cases.mjs';
import { build, faults, score, simulateFire, write } from './seed.mjs';
import { check, goalMet, itemsFromEvents, read } from './check.mjs';

const temp = fs.mkdtempSync(path.join(os.tmpdir(), 'vrfs-seed-'));
test.after(() => fs.rmSync(temp, { recursive: true, force: true }));
const files = d => fs.readdirSync(d, { recursive: true, withFileTypes: true }).filter(f => f.isFile()).map(f => path.join(f.parentPath, f.name)).sort();

test('ชุดคะแนนครบตามแผน CP2 หัวข้อ 3', () => {
  const count = Object.groupBy(cases, c => c.group);
  assert.deepEqual(Object.fromEntries(Object.entries(count).map(([k, v]) => [k, v.length])),
    { normal: 7, mistake: 6, linked: 4, duplicate: 3, aborted: 3, critical: 3, boundary: 4, goal: 3 });
  assert.equal(new Set(cases.map(c => c.id)).size, cases.length);
});

for (const c of cases.filter(x => x.items)) {
  test(`${c.id} คะแนนที่เขียนด้วยมือตรงกับรายการและเหตุการณ์`, () => {
    const r = score(c.stage, c.items);
    assert.ok(Math.abs(r.total - c.expect.total) < 5e-5, `${r.total} กับ ${c.expect.total}`);
    assert.equal(r.weight, c.expect.weight);
    const { events } = build().sessions.find(s => s.case_id === c.id);
    assert.deepEqual(itemsFromEvents(c.stage, events, REFERENCE_SECONDS), r.parts.map(p => [p.passed, p.applicable]));
    assert.equal(goalMet(c.stage, events, itemsFromEvents(c.stage, events, REFERENCE_SECONDS)), c.expect.goal);
  });
}

test('มีสถานะจบครบทุกแบบ และรอบประเมินครบ 20 คน', () => {
  const { sessions, participants } = build();
  assert.deepEqual([...new Set(sessions.map(s => s.session.status))].sort(),
    ['aborted', 'incomplete', 'lesson_completed', 'needs_practice', 'passed', 'safety_terminated']);
  for (const p of participants.filter(x => x.participant_id !== 'P07')) {
    const stages = sessions.filter(s => s.session.participant_id === p.participant_id).map(s => s.session.scenario_id);
    assert.deepEqual(stages, ['L0', 'F1', 'E1', 'F3', 'E3'], p.participant_id);
  }
});

test('เขียนแล้วอ่านกลับได้ครบและสอดคล้องกัน', () => {
  const out = path.join(temp, 'a');
  write(build(), out);
  const { db, ...options } = read(out);
  assert.deepEqual(check(db, options), []);
});

test('รันซ้ำได้ไฟล์เดิมทุกไบต์', () => {
  const [a, b] = ['b1', 'b2'].map(d => path.join(temp, d));
  write(build(), a);
  write(build(), b);
  assert.deepEqual(files(a).map(f => path.relative(a, f)), files(b).map(f => path.relative(b, f)));
  for (const f of files(a)) assert.ok(fs.readFileSync(f).equals(fs.readFileSync(path.join(b, path.relative(a, f)))), f);
});

test('ไม่ลบไฟล์ที่ script ไม่ได้สร้าง', () => {
  const other = path.join(temp, 'other');
  fs.mkdirSync(other);
  fs.writeFileSync(path.join(other, 'manifest.json'), 'ของโครงการอื่น');
  assert.throws(() => write(build(), other), /ไม่เขียนทับ/);
  assert.equal(fs.readFileSync(path.join(other, 'manifest.json'), 'utf8'), 'ของโครงการอื่น');
  const own = path.join(temp, 'own');
  write(build(), own);
  fs.writeFileSync(path.join(own, 'note.txt'), 'x');
  fs.writeFileSync(path.join(own, 'sessions', 'note.txt'), 'x');
  write(build(), own);
  assert.ok(fs.existsSync(path.join(own, 'note.txt')));
  assert.ok(fs.existsSync(path.join(own, 'sessions', 'note.txt')));
});

test('รับรอบที่ถูกต้องแต่ไม่มีในชุด: ไม่มีทางออก และยุติโดยไม่เลือกสาเหตุ', () => {
  const db = build();
  db.sessions.find(x => x.case_id === 'SC-21').session.stop_reason = null;
  const x = db.sessions.find(y => y.case_id === 'SC-31');
  x.events.at(-1).result = 'no_safe_exit';
  x.session.status = x.score.outcome = 'safety_terminated';
  assert.deepEqual(check(db, { reference: REFERENCE_SECONDS }), []);
  for (const c of db.suite.filter(y => !y.items)) assert.equal(c.expect.goal, false);
});

test('เดินเข้าเขตไฟในด่าน E เป็นข้อผิดพลาดวิกฤตและยุติเพื่อความปลอดภัย (FR-03.09)', () => {
  const enterFire = () => {
    const db = build(), x = db.sessions.find(y => y.case_id === 'SC-05'), id = x.session.session_id;
    x.events = x.events.filter(e => ['session_started', 'alarm_pressed'].includes(e.event_type));
    const start = Date.parse(x.session.start_time);
    for (const [t, type, zone, result = null] of [[8, 'zone_entered', 'corridor'], [12, 'zone_entered', 'smoke_low'], [16, 'zone_entered', 'warning'], [16, 'warning', 'warning', 'blocked_route'],
      [18, 'zone_entered', 'fire_main_stairs'], [18, 'critical_error', 'fire_main_stairs', 'entered_fire'], [18, 'session_ended', null, 'no_safe_exit']])
      x.events.push({ ...x.events[0], timestamp: t, wall_time: new Date(start + t * 1000 + 7 * 3600e3).toISOString().replace('Z', '+07:00'), event_type: type, zone_id: zone, result });
    const number = () => x.events.forEach((e, i) => { e.event_id = `${id}-${String(i + 1).padStart(4, '0')}`; });
    number();
    const r = score('E1', '15:P 30:P 25:P 15:X 15:X');
    x.session.status = 'safety_terminated';
    x.session.end_time = x.events.at(-1).wall_time;
    Object.assign(x.score, { component_scores: r.parts, applicable_weight: r.weight, total_score: r.total, critical_error: true, outcome: 'safety_terminated', feedback: [] });
    return { db, x, number };
  };
  const good = enterFire();
  assert.equal(good.x.score.total_score, 70); // เกณฑ์ยอมรับ FR-03.09
  assert.deepEqual(check(good.db, { reference: REFERENCE_SECONDS }), []);

  // ปรับคะแนนให้เข้ากับเหตุการณ์ปลอมด้วย เพื่อให้มีแต่กฎที่ทดสอบอยู่เท่านั้นที่จับได้
  const fault = (message, change, items) => {
    const f = enterFire();
    change(f.x.events, f.x);
    f.number();
    if (items) {
      const r = score('E1', items);
      Object.assign(f.x.score, { component_scores: r.parts, applicable_weight: r.weight, total_score: r.total });
    }
    const found = check(f.db, { reference: REFERENCE_SECONDS });
    assert.ok(found.length > 0 && found.every(p => p.includes(message)), `${change} -> ${found.join('\n') || 'ไม่พบอะไร'}`);
  };
  const order = 'เหตุการณ์คำเตือนและเขตไฟ', stop = 'เขตไฟแล้วด่านไม่จบทันที';
  const at = (events, type) => events.findIndex(e => e.event_type === type);
  const response = (events, result) => events.splice(at(events, 'warning') + 1, 0, { ...events[at(events, 'warning')], event_type: 'warning_response', result });
  fault(order, events => events.splice(at(events, 'critical_error'), 0, { ...events[at(events, 'critical_error')] }));
  fault(order, events => { events[at(events, 'critical_error')].result = 'water'; });
  fault(order, events => { events[at(events, 'critical_error')].zone_id = 'corridor'; });
  fault(order, events => events.splice(-1, 0, { ...events.at(-3), zone_id: 'corridor' })); // เดินต่อหลังเข้าเขตไฟ
  fault(order, events => { [events[events.length - 3], events[events.length - 2]] = [events.at(-2), events.at(-3)]; });
  fault(order, events => response(events, 'turned_back'), '15:P 30:P 25:P 15:P 15:X');
  fault(order, events => response(events, 'evacuate'), '15:P 30:P 25:P 15:P 15:X');
  fault(order, events => events.splice(at(events, 'warning'), 1), '15:P 30:P 25:P 15:N 15:X');
  fault(stop, events => { events.at(-1).timestamp += 5; });
  fault(stop, (events, x) => { events.at(-1).result = x.session.status = 'aborted'; x.score = null; });
  const empty = enterFire();
  empty.x.events[at(empty.x.events, 'zone_entered')].zone_id = null;
  assert.ok(check(empty.db, { reference: REFERENCE_SECONDS }).some(p => p.includes('ไม่มี zone_id'))); // ต้องรายงาน ไม่ใช่หยุดทำงาน
});

test('ใช้ถังอันตรายแม้ฉีดไม่โดนไฟก็เป็นข้อผิดพลาดวิกฤต (FR-02.09)', () => {
  const sim = simulateFire('F3', { spray: [{ from: 11, to: 12, type: 'water', aim: 'miss' }] });
  assert.equal(sim.cause, 'critical_error');
});

// กฎที่ต้องจับได้ของข้อมูลเสียแต่ละแบบ
const expected = {
  'orphan-run': 'CK-03', 'orphan-participant': 'CK-03', 'duplicate-session': 'CK-02', 'missing-event': 'CK-04', 'wrong-event-owner': 'CK-03',
  'time-goes-back': 'CK-04', 'ends-before-start': 'CK-04', 'unknown-event-type': 'CK-05', 'score-on-aborted': 'CK-06', 'missing-score': 'CK-06',
  'wrong-total': 'CK-07', 'score-not-from-events': 'CK-07', 'passed-below-80': 'CK-06', 'passed-with-critical': 'CK-06', 'stop-reason-on-passed': 'CK-05',
  'participant-in-training': 'CK-03', 'link-in-other-run': 'CK-03', 'real-looking-name': 'CK-08', 'extra-name-field': 'CK-01',
  'unknown-mode': 'CK-05', 'bad-start-time': 'CK-04', 'negative-time': 'CK-04', 'negative-pause': 'CK-04', 'unknown-stop-reason': 'CK-05',
  'lesson-status-on-stage': 'CK-06', 'wrong-component-score': 'CK-07', 'extra-component': 'CK-07', 'elevator-not-logged': 'CK-07',
  'no-alternate-route': 'CK-06', 'name-in-comfort': 'CK-01', 'name-in-event': 'CK-08', 'critical-hidden': 'CK-07',
  'wrong-ending': 'CK-05', 'text-total': 'CK-07', 'null-total': 'CK-07', 'null-pause': 'CK-04', 'name-in-component': 'CK-01',
};
assert.deepEqual(Object.keys(faults).sort(), Object.keys(expected).sort());
for (const [name, rule] of Object.entries(expected)) {
  test(`จับข้อมูลเสียแบบ ${name} ด้วย ${rule}`, () => {
    const db = build();
    faults[name](db);
    const found = check(db, { reference: REFERENCE_SECONDS });
    assert.ok(found.some(p => p.startsWith(rule)), found.join('\n') || 'ไม่พบอะไร');
  });
}
