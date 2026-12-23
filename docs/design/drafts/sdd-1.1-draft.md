# ร่างส่วนเพิ่มของ SDD ฉบับ 1.1 (D08-C)

ทีม T19 · **ร่าง 23 ธ.ค. 2569 ยังไม่ใช่ฉบับส่ง** · ผู้จัดทำ: ธนพล · อ้าง SRS ฉบับ 1.3 และ SDD ฉบับ 1.0

ฉบับ 1.1 ออกได้หลังทีมอื่นตรวจแบบในครั้งที่ 7 (5 ม.ค. 2570) และแก้ issue จากการตรวจครบแล้ว ส่วนนี้เตรียมไว้ใส่ในหัวข้อ 5.3 และบท 7 โดยเลือก 2 โมดูลที่กฎซับซ้อนที่สุด คือ `firesim` และ `record`

## 5.3 แผนภาพกิจกรรม

### 5.3.1 จบรอบและคิดผล (record.finishSession)

ใช้ใน SD-03 และ SD-04 ลำดับการตรวจกำหนดว่าเมื่อเข้าหลายเงื่อนไขพร้อมกันจะได้สถานะใด

```mermaid
flowchart TD
    A([finishSession]) --> B{ผู้ฝึกยุติ}
    B -- ใช่ --> C[หยุดกลางคัน ไม่มีคะแนน]
    B -- ไม่ --> D{เหตุการณ์อ่านได้ครบ}
    D -- ไม่ --> E[ข้อมูลไม่ครบ ไม่มีคะแนน]
    D -- ใช่ --> F[ตัดสินรายการตรวจของด่าน]
    F --> G{น้ำหนักที่ประเมินได้มากกว่า 0}
    G -- ไม่ --> E
    G -- ใช่ --> H[คิดคะแนนตามสัดส่วน ไม่ปัด]
    H --> I{ดับไฟต่อหลังเตือน หรือไม่มีทางออก}
    I -- ใช่ --> J[ยุติเพื่อความปลอดภัย]
    I -- ไม่ --> K{ตั้งแต่ 80 ครบเป้าหมาย และไม่วิกฤต}
    K -- ใช่ --> L[ผ่าน]
    K -- ไม่ --> M[ควรฝึกเพิ่ม]
    C --> N[เขียน session และ score]
    E --> N
    J --> N
    L --> N
    M --> N
    N --> O{ด่าน F จบด้วยการอพยพหรือดับไฟต่อ}
    O -- ใช่ --> P[สร้างรอบด่าน E ในชุดฝึกและ mode เดิม]
    O -- ไม่ --> Q[แสดงผลภายใน 2 วินาที]
    P --> R([จบ])
    Q --> R
```

### 5.3.2 เดินเวลาไฟ 1 ช่วง (firesim)

```mermaid
flowchart TD
    A([tick]) --> B[เพิ่มระดับไฟ 1 ต่อวินาที]
    B --> C{กำลังฉีดและสารยังเหลือ}
    C -- ใช่ --> D[ลดสารในถังที่ใช้]
    D --> E{ผลของถังกับไฟ}
    E -- ใช้ได้ --> F[ลดระดับไฟเต็มอัตรา]
    E -- ได้ครึ่งเดียว --> G[ลดครึ่งอัตรา แต่ไม่ถึง 0]
    E -- ไฟลาม --> H[เพิ่ม 15 หนึ่งครั้งต่อการฉีด]
    E -- วิกฤต --> I[หยุดฉีด และบันทึก critical_error]
    C -- ไม่ --> J{ไฟกำลังกลับมาลุก}
    J -- ใช่ --> K[เพิ่มจนถึงระดับเดิมใน 5 วินาที]
    F --> L{ระดับไฟเป็น 0}
    G --> L
    H --> L
    I --> L
    J -- ไม่ --> L
    K --> L
    L -- ใช่ --> M([จบด้วย fire_out])
    L -- ไม่ --> N{วิกฤต ถึง 60 ถังที่ใช้หมด หรือเกิน 60 วินาที}
    N -- ใช่ --> O([เตือนให้อพยพ 1 ครั้ง])
    N -- ไม่ --> P([รอช่วงถัดไป])
```

## 7. การออกแบบรายละเอียด

### 7.1 แผนภาพคลาส

กฎทั้งหมดอยู่ในคลาสที่ไม่พึ่ง Unity (ADR-01) ชั้น XR & UI ส่งค่าจากฉากเข้ามาและแสดงผลเท่านั้น

```mermaid
classDiagram
    class FireStageService {
        +beginFireStage(sessionId)
        +confirmExtinguisher(type)
        +reportPassStep(step)
        +setSpray(on, onFire, onBase)
        +chooseEvacuate()
        +chooseContinue()
    }
    class FireModel {
        -level
        -agentLeft
        +tick(dt, spraying, onFire, onBase) FireTick
    }
    class PassSequence {
        +report(step) StepResult
    }
    class ExtinguisherRules {
        +effect(fireClass, type) SprayEffect
        +isSuitable(fireClass, type) bool
    }
    class RuleSet {
        +ruleVersion
        +growthPerSecond
        +evacuateLevel
        +referenceSeconds(stage)
        +weights(stageKind)
    }
    class SessionService {
        +createSession(runId, stage, mode) SessionRecord
        +appendEvent(event)
        +finishSession(sessionId, reason) StageEnd
    }
    class StageJudge {
        <<interface>>
        +items(events) CheckItem[]
        +goalMet(events, items) bool
    }
    class FireJudge
    class EvacuationJudge
    class ScoreCalculator {
        +compute(items, weights) Score
    }
    class OutcomePolicy {
        +decide(reason, score, critical, goalMet) Status
    }
    class DataStore {
        +appendLine(path, line)
        +writeAtomic(path, text)
    }
    FireStageService --> FireModel
    FireStageService --> PassSequence
    FireStageService --> SessionService : ส่งเหตุการณ์
    FireModel --> ExtinguisherRules
    FireModel --> RuleSet
    SessionService --> StageJudge
    SessionService --> ScoreCalculator
    SessionService --> OutcomePolicy
    SessionService --> DataStore
    StageJudge <|.. FireJudge
    StageJudge <|.. EvacuationJudge
    ScoreCalculator --> RuleSet
```

| คลาส | โมดูล | หน้าที่ | ความต้องการ | ในต้นแบบ `b707c49` |
| --- | --- | --- | --- | --- |
| FireStageService | firesim | รับคำสั่งด่าน F และส่งเหตุการณ์ | FR-02.03 – 02.08 | รวมอยู่ใน ProposalTrainingSession |
| FireModel | firesim | ระดับไฟ สารในถัง และเงื่อนไขเตือน | FR-02.01, 02.02, 02.06, 02.10 – 02.13 | มี |
| PassSequence | firesim | ลำดับดึง เล็ง บีบ ส่าย | FR-02.05 | มี |
| ExtinguisherRules | firesim | ตาราง 24 คู่ | FR-02.03, 02.13 | มี |
| RuleSet | core | ค่ากฎตามรุ่น | CON-05 | ค่าอยู่ใน FireModelSettings และในโค้ด |
| SessionService | record | สร้าง บันทึก และปิดรอบ | FR-04.01, 04.06, 04.07 | SessionBook |
| FireJudge, EvacuationJudge | record | ตัดสินรายการตรวจและเป้าหมายจากเหตุการณ์ | FR-04.04, 04.09, 04.10 | กระจายอยู่ในชั้น Unity และ EvacuationTracker |
| ScoreCalculator | record | คิดคะแนนตามสัดส่วน | FR-04.02, 04.03 | มี |
| OutcomePolicy | record | กำหนดสถานะ | FR-04.04 | รวมอยู่ใน ScoreCalculator |
| DataStore | core | เขียนไฟล์ให้ไม่เสียหาย | FR-05.06, 06.05 | มีเฉพาะการเขียน CSV และ journal |

การตัดสินรายการตรวจจากเหตุการณ์อย่างเดียวทำให้คิดคะแนนซ้ำจากไฟล์ได้ และทดสอบได้โดยไม่ต้องเปิด Unity ตัวอย่างที่ทำงานแล้วคือ `itemsFromEvents` ใน [check.mjs](../../../tests/data/check.mjs)

### 7.2 อัลกอริทึม

```text
function finishSession(sessionId, reason):                   // SD-03, SD-04
    s ← sessions.load(sessionId)
    if s.status ≠ in_progress and not (s.status = paused and reason = aborted):
        raise SESSION_NOT_ACTIVE
    events ← store.readEvents(sessionId)
    if reason = aborted:            return close(s, aborted, null)          // FR-05.02
    if events เสียหาย:              return close(s, incomplete, null)       // FR-04.04
    items ← judge(s.scenario).items(events)                                 // FR-04.09, FR-04.10
    score ← compute(items, rules.weights(s.scenario))
    if score = null:                return close(s, incomplete, null)
    critical ← มีเหตุการณ์ critical_error
    status ← decide(reason, score, critical, judge(s.scenario).goalMet(events, items))
    end ← close(s, status, score)                                           // เขียนก่อนสร้างรอบใหม่
    if s.scenario เป็นด่าน F and reason ∈ {evacuate, continue_after_warning}:
        next ← config(s.scenario).next_evacuation
        nextSession ← createSession(s.trainingRunId, next, s.mode)          // FR-04.07
        end.nextSessionId ← nextSession.session_id
    return end

function compute(items, weights):                            // FR-04.02, FR-04.03
    earned ← 0;  applicable ← 0
    for each component c in weights:
        n ← จำนวนรายการของ c ที่ต้องตรวจ
        if n = 0: c.score ← N/A;  continue                                  // ตัดน้ำหนักออก
        c.score ← c.weight × จำนวนที่ผ่าน ÷ n
        earned ← earned + c.score;  applicable ← applicable + c.weight
    if applicable = 0: return null
    return 100 × earned ÷ applicable                                        // ยังไม่ปัด

function decide(reason, score, critical, goalMet):           // FR-04.04
    if reason ∈ {continue_after_warning, no_safe_exit}: return safety_terminated
    if score ≥ 80 and goalMet and not critical:         return passed
    return needs_practice

function goalMet(stage, events, items):                      // FR-04.04
    F1–F4: ไฟดับสนิท หรือเลือกอพยพ
    E1:    ถึงจุดรวมพลในเวลาอ้างอิง และไม่เคยเข้าโซนไฟหรือควัน
    E2:    ถึงจุดรวมพล และมีเหตุการณ์เข้าโซนเส้นทางสำรอง
    E3:    ถึงจุดรวมพลในเวลาอ้างอิง ไม่เข้าลิฟต์ และทำตามคำเตือนทุกครั้ง
```

กรณีทดสอบของอัลกอริทึมนี้คือ SC-01 ถึง SC-33 ใน[แผนข้อมูลทดสอบ](../../vv/test-data-plan.md)

## จุดที่ SDD ฉบับ 1.0 ยังไม่ชัด

พบระหว่างทำข้อมูลทดสอบ ต้องแก้ในฉบับ 1.1

1. ชนิดเหตุการณ์ (`event_type`) ไม่มีรายการครบ แผนภาพ SD-03 และ SD-04 ใช้ `pass_skipped`, `object_used`, `paused` และ `resumed` ส่วนตารางที่ 6 ใช้ชื่อเพียงบางส่วน เสนอให้กำหนดเป็น enum ใน `openapi.yaml` โดยใช้ 32 ชนิดใน `BehaviorLog.EventTypes` ของเกม ซึ่งตรงกับรายการใน check.mjs แล้ว
2. ไม่ได้บอกว่าเหตุการณ์ใดเป็นหลักฐานของแต่ละรายการตรวจ เช่น การมองต้นเพลิงและการทำตามคำเตือน
3. เงื่อนไข "ใช้เส้นทางสำรอง" ของ E2 ใน FR-04.04 ยังไม่มีเหตุการณ์ที่ใช้ตัดสินได้ ข้อมูลทดสอบใช้โซน `alternate_route` เป็นข้อเสนอ
4. ตารางที่ 7 และ `EndReason` ไม่มีเหตุผลสำหรับการเดินเข้าไฟในด่าน E ต้นแบบบันทึก `no_safe_exit` และแยกสาเหตุด้วยเหตุการณ์ `critical_error` เสนอให้เพิ่มค่า `entered_fire`
5. การส่งออกกำหนดไว้ 1 ไฟล์ ต้นแบบมี sessions.csv (1 แถวต่อรอบ พร้อมคะแนนรายหัวข้อ) เพิ่มจาก events.csv เสนอให้เพิ่มไฟล์นี้ในตารางที่ 6 หรือสั่งให้ตัดออก
6. `score` ของหัวข้อ N/A และ `total_score` ของรอบที่ไม่มีคะแนนกำหนดเป็น null แต่ตัวแปลง JSON ของ Unity เขียน null ไม่ได้ ต้นแบบใช้ `applicable = 0` และ `has_score = false` แทน และเก็บ 1 รอบเป็น 1 ไฟล์ ต้องเลือกว่าจะแก้ SDD หรือเปลี่ยนตัวแปลง
