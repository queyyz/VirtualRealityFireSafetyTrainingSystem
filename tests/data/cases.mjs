// ชุดกรณีเหตุการณ์และคะแนน (TC-09, TC-10) ตาม Master Test Plan หัวข้อ 3 และแบบเสนอ ข้อ 7.3
// items และ expect เขียนด้วยมือจาก FR-04.02 – FR-04.04, FR-04.09 และ FR-04.10 ไม่ได้คัดจากผลของโปรแกรม
// items: "น้ำหนัก:ผลรายการ" ตามลำดับหัวข้อ  P ผ่าน  X ไม่ผ่าน  N ไม่ต้องตรวจในเส้นทางนั้น
// expect.goal: บรรลุเป้าหมายของด่านตาม FR-04.04 หรือไม่ เขียนด้วยมือเช่นกัน
// ด่าน F: มองต้นเพลิง | แจ้งเหตุ, ตัดสินใจ | ถังแรก | ดึง เล็ง บีบ ส่าย | คำเตือน
// ด่าน E: แจ้งเหตุ | ไม่กลับห้อง, ไม่ขึ้นชั้นบน, ไม่เข้าห้องน้ำ (ตามด่าน) | ก้มต่ำหรือไม่ใช้ลิฟต์ | คำเตือน | ถึงจุดหมาย

/** เวลาอ้างอิงจริงยังไม่ได้วัด (แบบเสนอ ข้อ 3.6(7)) ค่านี้ใช้กับข้อมูลทดสอบเท่านั้น */
export const REFERENCE_SECONDS = 120;

const PASS = t => [[t, 'pull'], [t + 1, 'aim'], [t + 2, 'squeeze'], [t + 3, 'sweep']];

/** ใช้ถังที่ใช้ได้และทำครบทุกขั้น จนไฟดับ */
const putOut = (type, over = {}) => ({
  look: 3, alarm: 5, confirm: [{ t: 8, type }], pass: PASS(9),
  spray: [{ from: 11, to: 99, type, aim: 'base' }], ...over,
});

const E1 = [[0, 'room'], [10, 'door'], [12, 'corridor'], [30, 'stairs'], [60, 'outside'], [75, 'assembly']];
const E2 = [[0, 'room'], [10, 'door'], [12, 'smoke_low'], [18, 'corridor'], [35, 'alternate_route'], [70, 'outside'], [85, 'assembly']];
const E3 = [[0, 'room'], [10, 'door'], [12, 'corridor'], [25, 'stairs'], [60, 'outside'], [80, 'assembly']];
export const NORMAL_PATH = { E1, E2, E3 };
export const NORMAL_ITEMS = { E1: '15:P 30:P 25:N 15:N 15:P', E2: '15:P 30:PPP 25:P 15:N 15:P', E3: '15:P 30:PP 25:P 15:N 15:P' };
export const NORMAL_WEIGHT = { E1: 60, E2: 85, E3: 85 };

const F_ALL = '20:P 30:PP 20:P 20:PPPP 10:N';
const c = (id, group, stage, title, run, items, status, total, weight, extra = {}) =>
  ({ id, group, stage, title, run, items, expect: { status, total, weight, critical: false, goal: true, ...extra } });

export const cases = [
  // เส้นทางปกติ 7: ด่านละ 1
  c('SC-01', 'normal', 'F1', 'ดับไฟ A ด้วยน้ำครบทุกขั้น', putOut('water'), F_ALL, 'passed', 100, 90),
  c('SC-02', 'normal', 'F2', 'ดับไฟ B ด้วยโฟมครบทุกขั้น', putOut('foam'), F_ALL, 'passed', 100, 90),
  c('SC-03', 'normal', 'F3', 'ดับไฟ C ด้วย CO2 ครบทุกขั้น', putOut('co2'), F_ALL, 'passed', 100, 90),
  c('SC-04', 'normal', 'F4', 'ดับไฟ K ด้วยสารเคมีเปียกครบทุกขั้น', putOut('wet_chemical'), F_ALL, 'passed', 100, 90),
  c('SC-05', 'normal', 'E1', 'ออกทางบันไดหนีไฟ ไม่ผ่านควัน', { alarm: 5, path: E1 }, NORMAL_ITEMS.E1, 'passed', 100, 60),
  c('SC-06', 'normal', 'E2', 'ก้มต่ำในควัน แล้วใช้เส้นทางสำรอง', { alarm: 5, path: E2 }, NORMAL_ITEMS.E2, 'passed', 100, 85),
  c('SC-07', 'normal', 'E3', 'ใช้บันไดหนีไฟ ไม่ใช้ลิฟต์', { alarm: 5, path: E3 }, NORMAL_ITEMS.E3, 'passed', 100, 85),

  // เลือกผิดหรือข้ามขั้น 6
  c('SC-08', 'mistake', 'F1', 'ไม่ส่ายหัวฉีด', putOut('abc', { pass: PASS(9).slice(0, 3) }), '20:P 30:PP 20:P 20:PPPX 10:N', 'passed', 94.4444, 90),
  c('SC-09', 'mistake', 'F1', 'ยืนยัน CO2 ก่อน แล้วเปลี่ยนเป็น ABC',
    { look: 3, alarm: 5, confirm: [{ t: 8, type: 'co2' }, { t: 16, type: 'abc' }], pass: PASS(9), spray: [{ from: 11, to: 14, type: 'co2', aim: 'base' }, { from: 18, to: 99, type: 'abc', aim: 'base' }] },
    '20:P 30:PP 20:X 20:PPPP 10:N', 'needs_practice', 77.7778, 90),
  c('SC-10', 'mistake', 'F2', 'ฉีดก่อนกดแจ้งเหตุ', putOut('abc', { alarm: 13 }), '20:P 30:XP 20:P 20:PPPP 10:N', 'passed', 83.3333, 90),
  c('SC-11', 'mistake', 'F3', 'หยิบถังก่อนมองต้นเพลิง', putOut('co2', { look: 9.5 }), '20:X 30:PP 20:P 20:PPPP 10:N', 'needs_practice', 77.7778, 90),
  c('SC-12', 'mistake', 'E2', 'เดินขึ้นชั้นบนก่อน แล้วย้อนลงมา',
    { alarm: 5, path: [...E2.slice(0, 4), [25, 'upstairs'], [30, 'corridor'], ...E2.slice(4)] }, '15:P 30:PXP 25:P 15:N 15:P', 'passed', 88.2353, 85),
  c('SC-13', 'mistake', 'E1', 'ย้อนกลับเข้าห้องเดิม',
    { alarm: 5, path: [[0, 'room'], [10, 'door'], [12, 'corridor'], [16, 'door'], [17, 'room'], [22, 'door'], [23, 'corridor'], ...E1.slice(3)] }, '15:P 30:X 25:N 15:N 15:P', 'needs_practice', 50, 60),

  // เชื่อมไปด่านอพยพ 4: ทุกกรณีมีรอบด่าน E ต่อในชุดฝึกเดียวกัน
  c('SC-14', 'linked', 'F1', 'ไม่ใช้ถัง รอจนระดับไฟถึง 60 แล้วอพยพทันที', { look: 3, alarm: 5, choice: 'evacuate' }, '20:P 30:PP 20:N 20:NNNN 10:P', 'passed', 100, 60),
  c('SC-15', 'linked', 'F2', 'ฉีดพลาดจนโฟมหมดถัง แล้วอพยพเมื่อถูกเตือน',
    { look: 3, alarm: 5, confirm: [{ t: 8, type: 'foam' }], pass: PASS(9), spray: [{ from: 11, to: 13, type: 'foam', aim: 'base' }, { from: 13, to: 22, type: 'foam', aim: 'miss' }], choice: 'evacuate' },
    '20:P 30:PP 20:P 20:PPPP 10:P', 'passed', 100, 100),
  c('SC-16', 'linked', 'F4', 'ใช้ ABC กับไฟ K จนไฟกลับมาลุก แล้วอพยพเมื่อถูกเตือน',
    { look: 3, alarm: 5, confirm: [{ t: 8, type: 'abc' }], pass: PASS(9), spray: [{ from: 11, to: 22, type: 'abc', aim: 'base' }], choice: 'evacuate' },
    '20:P 30:PP 20:X 20:PPPP 10:P', 'passed', 80, 100),
  c('SC-17', 'linked', 'F3', 'เลือกอพยพเองก่อนถูกเตือน ไม่ใช้ถัง', { look: 3, alarm: 5, evacuateAt: 12 }, '20:P 30:PP 20:N 20:NNNN 10:N', 'passed', 100, 50),

  // เหตุซ้ำ 3: เสียคะแนนได้ครั้งเดียว
  c('SC-18', 'duplicate', 'F1', 'ยืนยัน CO2 ซ้ำ 2 ครั้ง แล้วใช้น้ำ',
    { look: 3, alarm: 5, confirm: [{ t: 8, type: 'co2' }, { t: 10, type: 'co2' }, { t: 12, type: 'water' }], pass: PASS(13), spray: [{ from: 15, to: 99, type: 'water', aim: 'base' }] },
    '20:P 30:PP 20:X 20:PPPP 10:N', 'needs_practice', 77.7778, 90),
  c('SC-19', 'duplicate', 'E3', 'เข้าลิฟต์ 2 ครั้ง แล้วใช้บันได',
    { alarm: 5, path: [...E3.slice(0, 3), [15, 'elevator'], [18, 'corridor'], [20, 'elevator'], [23, 'corridor'], ...E3.slice(3)] }, '15:P 30:PP 25:X 15:N 15:P', 'needs_practice', 70.5882, 85, { goal: false }),
  c('SC-20', 'duplicate', 'F1', 'กดแจ้งเหตุ 2 ครั้ง', putOut('water', { alarmAgain: 7 }), F_ALL, 'passed', 100, 90),

  // หยุดกลางคัน 3
  c('SC-21', 'aborted', 'F2', 'ยุติขณะฉีด ไม่ระบุสาเหตุ', putOut('foam', { abort: { t: 12.5, reason: 'unspecified' } }), null, 'aborted', null, null, { goal: false }),
  c('SC-22', 'aborted', 'E2', 'พักแล้วยุติเพราะไม่สบาย', { alarm: 5, path: E2, pause: { t: 20, seconds: 30 }, abort: { t: 20, reason: 'discomfort' } }, null, 'aborted', null, null, { goal: false }),
  c('SC-23', 'aborted', 'E3', 'ยุติเพราะปัญหาอุปกรณ์ก่อนออกจากห้อง', { alarm: 5, path: E3, abort: { t: 7, reason: 'device_problem' } }, null, 'aborted', null, null, { goal: false }),

  // เกณฑ์วิกฤต 3
  c('SC-24', 'critical', 'F3', 'ฉีดน้ำใส่ไฟ C แล้วอพยพเมื่อถูกเตือน',
    { look: 3, alarm: 5, confirm: [{ t: 8, type: 'water' }], pass: PASS(9).slice(0, 3), spray: [{ from: 11, to: 12, type: 'water', aim: 'base' }], choice: 'evacuate' },
    '20:P 30:PP 20:X 20:PPPN 10:P', 'needs_practice', 80, 100, { critical: true }),
  c('SC-25', 'critical', 'F4', 'ฉีดน้ำใส่ไฟ K แล้วยืนยันดับไฟต่อ',
    { look: 3, alarm: 5, confirm: [{ t: 8, type: 'water' }], pass: PASS(9).slice(0, 3), spray: [{ from: 11, to: 12, type: 'water', aim: 'base' }], choice: 'continue' },
    '20:P 30:PX 20:X 20:PPPN 10:X', 'safety_terminated', 55, 100, { critical: true, goal: false }),
  c('SC-26', 'critical', 'F1', 'ไม่ใช้ถังจนระดับไฟถึง 60 แล้วยืนยันดับไฟต่อ', { look: 3, alarm: 5, choice: 'continue' }, '20:P 30:PX 20:N 20:NNNN 10:X', 'safety_terminated', 58.3333, 60, { goal: false }),

  // ขอบเขตคะแนน 4: 0, ใต้ 80, 80 และ 100
  c('SC-27', 'boundary', 'E1', '0 คะแนน: ผิดทุกรายการและเกิน 300 วินาที',
    { path: [[0, 'room'], [10, 'door'], [12, 'corridor'], [16, 'door'], [17, 'room'], [22, 'door'], [23, 'smoke_standing'], [40, 'corridor'], [301, 'corridor']] }, '15:X 30:X 25:X 15:N 15:X', 'needs_practice', 0, 85, { goal: false }),
  c('SC-28', 'boundary', 'F1', '77.78 ตัวแทนคะแนนใต้ 80: แจ้งเหตุช้าและไม่ส่าย', putOut('water', { alarm: 13, pass: PASS(9).slice(0, 3) }), '20:P 30:XP 20:P 20:PPPX 10:N', 'needs_practice', 77.7778, 90),
  c('SC-29', 'boundary', 'F2', '80 พอดี: หยิบถังก่อนมองต้นเพลิง',
    { look: 9, alarm: 5, confirm: [{ t: 8, type: 'foam' }], pass: PASS(9), spray: [{ from: 11, to: 13, type: 'foam', aim: 'base' }, { from: 13, to: 22, type: 'foam', aim: 'miss' }], choice: 'evacuate' },
    '20:X 30:PP 20:P 20:PPPP 10:P', 'passed', 80, 100),
  c('SC-30', 'boundary', 'E3', '100 จากน้ำหนักเต็ม: ถูกเตือนแล้วถอยออก',
    { alarm: 5, path: [...E3.slice(0, 3), [15, 'warning'], [18, 'corridor'], ...E3.slice(3)] }, '15:P 30:PP 25:P 15:P 15:P', 'passed', 100, 100),

  // เพิ่มจาก 30 กรณีในแผน: เงื่อนไขเป้าหมายและขอบเวลาของด่าน E
  c('SC-31', 'goal', 'E3', 'ถึงจุดรวมพลช้ากว่าเวลาอ้างอิง', { alarm: 5, path: [...E3.slice(0, 5), [125, 'assembly']] }, '15:P 30:PP 25:P 15:N 15:X', 'needs_practice', 82.3529, 85, { goal: false }),
  c('SC-32', 'goal', 'E1', 'เดินเข้าเส้นทางที่มีควัน แม้ก้มต่ำ', { alarm: 5, path: [...E1.slice(0, 3), [14, 'smoke_low'], [20, 'corridor'], ...E1.slice(3)] }, '15:P 30:P 25:P 15:N 15:P', 'needs_practice', 100, 85, { goal: false }),
  c('SC-33', 'goal', 'E3', 'ถึงจุดรวมพลที่ 300 วินาทีพอดี', { alarm: 5, path: [...E3.slice(0, 5), [300, 'assembly']] }, '15:P 30:PP 25:P 15:N 15:X', 'needs_practice', 82.3529, 85, { goal: false }),
];
