namespace VRFireSafety.Core
{
    /// <summary>How a fire stage ended; Aborted is not scored and not listed here.</summary>
    public enum FireStageEnd { Extinguished, EvacuatedByChoice, EvacuatedAfterWarning, ContinuedAfterWarning }

    /// <summary>
    /// Check lists and weights proposed in section 3.7 (pending expert review).
    /// Item ids are stable: they are written to the log and the CSV export.
    /// </summary>
    public static class StageScoring
    {
        // Fire stage components
        public const string FireAssess = "assess";
        public const string FireAlarmDecision = "alarm_decision";
        public const string FireEquipment = "equipment";
        public const string FireSequence = "sequence";
        public const string FireWarning = "warning";

        // Fire stage items
        public const string ItemLookAtFire = "look_at_fire";
        /// <summary>Old name of the assessment item, kept so existing tests still compile.</summary>
        public const string ItemFireClass = ItemLookAtFire;
        public const string ItemAlarm = "alarm_pressed";
        public const string ItemSafeDecision = "safe_decision";
        public const string ItemFirstExtinguisher = "first_extinguisher";
        public const string ItemHeedWarning = "heed_warning";

        // Evacuation stage components
        public const string EvacAssess = "assess";
        public const string EvacRoute = "route";
        public const string EvacSafety = "safety";
        public const string EvacWarning = "warning";
        public const string EvacGoal = "goal";

        // Evacuation stage items
        public const string ItemEvacAlarm = "alarm_raised";
        public const string ItemNoUpstairs = "no_upstairs";
        public const string ItemNoRestroom = "no_restroom";
        public const string ItemNoElevator = "no_elevator";
        public const string ItemCrouchInSmoke = "crouch_in_smoke";
        public const string ItemNoReturn = "no_return";
        public const string ItemEvacHeedWarning = "heed_warning";
        public const string ItemReachAssembly = "reach_assembly";

        /// <summary>Fire stage: assess 20, alarm and safety decision 30, equipment 20, sequence 20, warning 10.</summary>
        public static ScoreSheet CreateFireSheet()
        {
            var sheet = new ScoreSheet();

            var assess = sheet.AddComponent(FireAssess, "ประเมินสถานการณ์", 20);
            assess.Items.Add(new ScoreItem
            {
                Id = ItemLookAtFire,
                Label = "มองต้นเพลิงภายใน 10 วินาทีแรกก่อนหยิบถัง",
                FailFeedback = "ก่อนหยิบถังควรมองต้นเพลิงให้รู้ว่าไฟไหม้อะไรและใหญ่แค่ไหน"
            });

            var alarm = sheet.AddComponent(FireAlarmDecision, "แจ้งเหตุและตัดสินใจด้านความปลอดภัย", 30);
            alarm.Items.Add(new ScoreItem
            {
                Id = ItemAlarm,
                Label = "กดปุ่มแจ้งเหตุก่อนฉีดครั้งแรก",
                FailFeedback = "ผู้พบเหตุคนแรกควรกดสัญญาณแจ้งเหตุก่อนลงมือดับไฟหรืออพยพ"
            });
            alarm.Items.Add(new ScoreItem
            {
                Id = ItemSafeDecision,
                Label = "ดับไฟได้โดยไม่ถูกเตือน หรืออพยพทันทีที่ถูกเตือน",
                FailFeedback = "เมื่อระบบเตือนว่าไฟเกินควบคุม ต้องเลือกอพยพทันที"
            });

            var equipment = sheet.AddComponent(FireEquipment, "เลือกอุปกรณ์", 20);
            equipment.Items.Add(new ScoreItem
            {
                Id = ItemFirstExtinguisher,
                Label = "ถังที่ยืนยันครั้งแรกเหมาะกับประเภทไฟ",
                FailFeedback = "ถังที่เลือกครั้งแรกไม่เหมาะกับประเภทไฟ"
            });

            var sequence = sheet.AddComponent(FireSequence, "ทำตามลำดับ PASS", 20);
            for (int i = 0; i < PassSequence.StepCount; i++)
            {
                var step = (PassStep)i;
                sequence.Items.Add(new ScoreItem
                {
                    Id = PassSequence.ItemId(step),
                    Label = (i + 1) + ". " + PassSequence.ThaiName(step),
                    FailFeedback = "ขั้น \"" + PassSequence.ThaiName(step) + "\" ถูกข้ามหรือทำผิดลำดับ (ดึงสลัก → เล็งที่ฐานไฟ → บีบ → ส่าย)"
                });
            }

            var warning = sheet.AddComponent(FireWarning, "ตอบสนองคำเตือน", 10);
            warning.Items.Add(new ScoreItem
            {
                Id = ItemHeedWarning,
                Label = "ไม่ฝ่าฝืนคำเตือนให้อพยพ",
                FailFeedback = "เมื่อระบบเตือนให้อพยพ ต้องหยุดดับไฟและอพยพทันที"
            });
            return sheet;
        }

        /// <summary>FR-04.10: one item per warning. The first keeps the plain id, the next are heed_warning_2, _3...</summary>
        public static ScoreItem EvacuationWarningItem(int number)
        {
            return new ScoreItem
            {
                Id = number == 1 ? ItemEvacHeedWarning : ItemEvacHeedWarning + "_" + number,
                Label = "ถอยออกเมื่อได้รับคำเตือนเรื่องไฟหรือควัน",
                FailFeedback = "เมื่อได้รับคำเตือนว่าเส้นทางอันตราย ต้องถอยออกและใช้เส้นทางอื่น"
            };
        }

        /// <summary>
        /// Settles the items that depend on how the stage ended (FR-04.03, FR-04.09). A step the trainee never had to
        /// take is N/A, and so is the warning item when no warning was given.
        /// </summary>
        public static StageEndState FinishFireStage(ScoreSheet sheet, PassSequence pass, FireStageEnd how, bool criticalError)
        {
            bool obeyed = how != FireStageEnd.ContinuedAfterWarning;
            bool warned = how == FireStageEnd.EvacuatedAfterWarning || !obeyed;
            sheet.SetOnce(ItemHeedWarning, !warned ? ItemResult.NotApplicable : obeyed ? ItemResult.Passed : ItemResult.Failed);
            sheet.SetOnce(ItemSafeDecision, obeyed ? ItemResult.Passed : ItemResult.Failed);

            if (how == FireStageEnd.Extinguished) pass.FailPending();
            else
            {
                sheet.MarkPendingNotApplicable(FireEquipment);
                pass.MarkPendingNotApplicable();
            }
            for (int i = 0; i < PassSequence.StepCount; i++)
            {
                string id = PassSequence.ItemId((PassStep)i);
                if (sheet.IsPending(id)) sheet.SetOnce(id, pass.GetResult((PassStep)i));
            }
            return new StageEndState { GoalsMet = obeyed, SafetyTerminated = !obeyed, CriticalError = criticalError };
        }

        /// <summary>
        /// Evacuation stage: assess 15, route 30, safety conditions 25, warning 15, goal 15.
        /// The route and safety items depend on the stage (FR-04.10): "E1" classroom, "E2" dormitory, "E3" office.
        /// </summary>
        public static ScoreSheet CreateEvacuationSheet(string stageId)
        {
            if (stageId != "E1" && stageId != "E2" && stageId != "E3")
                throw new System.ArgumentException("Unknown evacuation stage: " + stageId);
            var sheet = new ScoreSheet();

            var assess = sheet.AddComponent(EvacAssess, "ประเมินสถานการณ์", 15);
            assess.Items.Add(new ScoreItem
            {
                Id = ItemEvacAlarm,
                Label = "แจ้งเหตุก่อนออกจากห้อง",
                FailFeedback = "ควรกดสัญญาณแจ้งเหตุก่อนออกจากห้อง เพื่อเตือนผู้อื่น"
            });

            var route = sheet.AddComponent(EvacRoute, "เลือกเส้นทาง", 30);
            route.Items.Add(new ScoreItem
            {
                Id = ItemNoReturn,
                Label = "ไม่ย้อนกลับเข้าห้องเดิมหลังออกมาแล้ว",
                FailFeedback = "ออกจากห้องแล้วห้ามย้อนกลับเข้าไป แม้ลืมสิ่งของ"
            });
            if (stageId != "E1")
            {
                route.Items.Add(new ScoreItem
                {
                    Id = ItemNoUpstairs,
                    Label = "ไม่เดินขึ้นชั้นบน",
                    FailFeedback = "ห้ามหนีไฟขึ้นชั้นบน เพราะควันและความร้อนลอยขึ้น ให้ลงไปยังทางออก"
                });
            }
            if (stageId == "E2")
            {
                route.Items.Add(new ScoreItem
                {
                    Id = ItemNoRestroom,
                    Label = "ไม่เข้าห้องน้ำ",
                    FailFeedback = "ห้ามหลบในห้องน้ำ เพราะไม่มีทางออกและควันเข้าได้"
                });
            }

            var safety = sheet.AddComponent(EvacSafety, "ปฏิบัติตามเงื่อนไขความปลอดภัย", 25);
            if (stageId == "E3")
            {
                safety.Items.Add(new ScoreItem
                {
                    Id = ItemNoElevator,
                    Label = "ไม่เข้าลิฟต์",
                    FailFeedback = "ห้ามใช้ลิฟต์เมื่อเกิดเพลิงไหม้ เพราะลิฟต์อาจค้าง ให้ใช้บันไดหนีไฟ"
                });
            }
            else
            {
                safety.Items.Add(new ScoreItem
                {
                    Id = ItemCrouchInSmoke,
                    Label = "ก้มต่ำเมื่ออยู่ในโซนควัน",
                    FailFeedback = "เมื่อมีควันให้ก้มต่ำหรือหมอบคลาน เพราะอากาศใกล้พื้นมีควันน้อยกว่า"
                });
            }

            var warning = sheet.AddComponent(EvacWarning, "ตอบสนองคำเตือน", 15);
            warning.Items.Add(EvacuationWarningItem(1)); // EvacuationTracker adds one for each further warning

            var goal = sheet.AddComponent(EvacGoal, "ถึงจุดหมาย", 15);
            goal.Items.Add(new ScoreItem
            {
                Id = ItemReachAssembly,
                Label = "ถึงจุดรวมพลภายในเวลาอ้างอิง",
                FailFeedback = "ยังไม่ถึงจุดรวมพลภายในเวลาอ้างอิง ลองฝึกเส้นทางนี้อีกครั้ง"
            });
            return sheet;
        }
    }
}
