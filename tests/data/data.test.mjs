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
