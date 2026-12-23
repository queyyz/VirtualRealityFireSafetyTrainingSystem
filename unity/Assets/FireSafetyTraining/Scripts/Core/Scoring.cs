using System;
using System.Collections.Generic;

namespace VRFireSafety.Core
{
    /// <summary>One check item inside a score component (RULE-07).</summary>
    public sealed class ScoreItem
    {
        public string Id;
        public string Label;
        public string FailFeedback;
        public ItemResult Result = ItemResult.Pending;
        /// <summary>Later corrections are kept for feedback only; they never change Result.</summary>
        public readonly List<string> Corrections = new List<string>();
    }

    /// <summary>A weighted component such as "เลือกอุปกรณ์ 20" (section 3.7).</summary>
    public sealed class ScoreComponent
    {
        public string Id;
        public string Label;
        public double Weight;
        public readonly List<ScoreItem> Items = new List<ScoreItem>();

        public int ApplicableCount
        {
            get
            {
                int n = 0;
                foreach (var item in Items) if (item.Result != ItemResult.NotApplicable) n++;
                return n;
            }
        }

        public int PassedCount
        {
            get
            {
                int n = 0;
                foreach (var item in Items) if (item.Result == ItemResult.Passed) n++;
                return n;
            }
        }

        public bool IsApplicable { get { return ApplicableCount > 0; } }

        /// <summary>weight × passed ÷ items that must be checked on this path (FR-04.02).</summary>
        public double Earned
        {
            get
            {
                int applicable = ApplicableCount;
                if (applicable == 0) return 0;
                return Weight * PassedCount / applicable;
            }
        }
    }

    public sealed class ScoreSheet
    {
        public readonly List<ScoreComponent> Components = new List<ScoreComponent>();

        public ScoreComponent AddComponent(string id, string label, double weight)
        {
            var c = new ScoreComponent { Id = id, Label = label, Weight = weight };
            Components.Add(c);
            return c;
        }

        public ScoreItem Find(string itemId)
        {
            foreach (var c in Components)
                foreach (var item in c.Items)
                    if (item.Id == itemId) return item;
            return null;
        }

        public ScoreComponent FindComponent(string componentId)
        {
            foreach (var c in Components) if (c.Id == componentId) return c;
            return null;
        }

        /// <summary>
        /// Set an item's result once. Each item can lose points only once (RULE-07); a later
        /// different result is stored as a correction for feedback. Returns true if the result was set.
        /// </summary>
        public bool SetOnce(string itemId, ItemResult result)
        {
            var item = Find(itemId);
            if (item == null) throw new ArgumentException("Unknown score item: " + itemId);
            if (item.Result == ItemResult.Pending)
            {
                item.Result = result;
                return true;
            }
            if (item.Result != result) item.Corrections.Add(result.ToString());
            return false;
        }

        public bool IsPending(string itemId)
        {
            var item = Find(itemId);
            return item != null && item.Result == ItemResult.Pending;
        }

        /// <summary>Items not relevant on the path the trainee was allowed to take show N/A.</summary>
        public void MarkPendingNotApplicable(string componentId)
        {
            var c = FindComponent(componentId);
            if (c == null) return;
            foreach (var item in c.Items)
                if (item.Result == ItemResult.Pending) item.Result = ItemResult.NotApplicable;
        }

        /// <summary>A required item that was skipped scores zero.</summary>
        public void FailAllPending()
        {
            foreach (var c in Components)
                foreach (var item in c.Items)
                    if (item.Result == ItemResult.Pending) item.Result = ItemResult.Failed;
        }

        /// <summary>The components as they are saved (SDD table 5).</summary>
        public List<ComponentScore> ToRecord()
        {
            var list = new List<ComponentScore>();
            foreach (var c in Components)
                list.Add(new ComponentScore { component_id = c.Id, weight = c.Weight, passed = c.PassedCount, applicable = c.ApplicableCount, score = c.Earned });
            return list;
        }
    }

    /// <summary>How a stage ended, as decided by the stage logic.</summary>
    public sealed class StageEndState
    {
        public bool Aborted;            // trainee chose to stop (no score, not a failure)
        public bool SafetyTerminated;   // violated a checked critical condition
        public string SafetyReason;
        public bool CriticalError;
        public bool GoalsMet;
        public bool DataIncomplete;
    }

    public sealed class ScoreResult
    {
        public bool HasScore;
        public double RawTotal;
        public double DisplayTotal;
        public double EarnedSum;
        public double ApplicableWeight;
        public SessionOutcome Outcome;
        public string OutcomeReason;
        public readonly List<string> Feedback = new List<string>();
    }

    /// <summary>RULE-07 calculation (section 3.7).</summary>
    public static class ScoreCalculator
    {
        public const double PassThreshold = 80;

        public static ScoreResult Compute(ScoreSheet sheet, StageEndState end)
        {
            var r = new ScoreResult();
            if (end.Aborted)
            {
                r.Outcome = SessionOutcome.Aborted;
                r.OutcomeReason = "ผู้ฝึกเลือกหยุด ไม่มีคะแนนและไม่ตัดสินว่าล้มเหลว";
                return r;
            }

            sheet.FailAllPending();
            foreach (var c in sheet.Components)
            {
                if (!c.IsApplicable) continue;
                r.ApplicableWeight += c.Weight;
                r.EarnedSum += c.Earned;
                foreach (var item in c.Items)
                {
                    if (item.Result == ItemResult.Failed && !string.IsNullOrEmpty(item.FailFeedback))
                        r.Feedback.Add(item.FailFeedback);
                }
            }

            if (end.DataIncomplete || r.ApplicableWeight <= 0)
            {
                r.Outcome = SessionOutcome.Incomplete;
                r.OutcomeReason = "ไม่มีน้ำหนักให้ประเมินหรือข้อมูลไม่ครบ จึงไม่คำนวณคะแนน";
                return r;
            }

            double raw = 100.0 * r.EarnedSum / r.ApplicableWeight;
            if (raw < 0) raw = 0;
            if (raw > 100) raw = 100;
            r.HasScore = true;
            r.RawTotal = raw;
            r.DisplayTotal = Math.Round(raw, 1, MidpointRounding.AwayFromZero);

            if (end.SafetyTerminated)
            {
                r.Outcome = SessionOutcome.SafetyTermination;
                r.OutcomeReason = string.IsNullOrEmpty(end.SafetyReason) ? "ฝ่าฝืนเงื่อนไขวิกฤต" : end.SafetyReason;
            }
            else if (raw >= PassThreshold && end.GoalsMet && !end.CriticalError)
            {
                r.Outcome = SessionOutcome.Pass;
                r.OutcomeReason = "ได้ตั้งแต่ 80 บรรลุเป้าหมาย และไม่มีข้อผิดพลาดวิกฤต";
            }
            else
            {
                r.Outcome = SessionOutcome.NeedsPractice;
                if (end.CriticalError) r.OutcomeReason = "มีข้อผิดพลาดวิกฤต";
                else if (!end.GoalsMet) r.OutcomeReason = "ยังไม่บรรลุเป้าหมายของด่าน";
                else r.OutcomeReason = "คะแนนยังไม่ถึง 80";
            }
            return r;
        }

        /// <summary>The status as it is saved (SDD table 5).</summary>
        public static string StatusCode(SessionOutcome outcome)
        {
            switch (outcome)
            {
                case SessionOutcome.Pass: return "passed";
                case SessionOutcome.NeedsPractice: return "needs_practice";
                case SessionOutcome.SafetyTermination: return "safety_terminated";
                case SessionOutcome.Aborted: return "aborted";
                default: return "incomplete";
            }
        }

        public static string ThaiOutcome(SessionOutcome outcome)
        {
            switch (outcome)
            {
                case SessionOutcome.Pass: return "ผ่าน";
                case SessionOutcome.NeedsPractice: return "ควรฝึกเพิ่ม";
                case SessionOutcome.SafetyTermination: return "ยุติเพื่อความปลอดภัย";
                case SessionOutcome.Aborted: return "หยุดกลางคัน";
                case SessionOutcome.Incomplete: return "ข้อมูลไม่ครบ";
            }
            return outcome.ToString();
        }
    }
}
