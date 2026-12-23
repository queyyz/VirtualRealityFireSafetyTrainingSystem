using System.Collections.Generic;

namespace VRFireSafety.Core
{
    public enum Venue { LessonRoom, Classroom, Dormitory, Office }

    /// <summary>One training unit the trainee can choose (FR-01.03).</summary>
    public sealed class ScenarioInfo
    {
        public string Id;
        public string Title;
        public Venue Venue;
        public bool IsFire;
        public bool IsEvacuation;
        public FireClass FireClass;
        /// <summary>Evacuation stage of the same place, started after a fire stage (FR-02.07, FR-02.08).</summary>
        public string EvacuationId;
        /// <summary>RULE-10: set to true only after the fire expert has signed off this stage.</summary>
        public bool ExpertReviewed;
    }

    /// <summary>The lesson and the seven stages: F1-F4 and E1-E3 in three places.</summary>
    public static class ScenarioCatalog
    {
        private static readonly ScenarioInfo[] Items =
        {
            new ScenarioInfo { Id = "L0", Title = "บทเรียน: ประเภทไฟและถังดับเพลิง", Venue = Venue.LessonRoom },
            Fire("F1", "ห้องเรียน: กระดาษและโต๊ะไม้ไหม้ (A)", Venue.Classroom, FireClass.A, "E1"),
            Fire("F2", "สำนักงาน: ทินเนอร์หกไหม้ (B)", Venue.Office, FireClass.B, "E3"),
            Fire("F3", "สำนักงาน: ปลั๊กพ่วงไหม้ (C)", Venue.Office, FireClass.C, "E3"),
            Fire("F4", "หอพัก: น้ำมันในกระทะไหม้ (K)", Venue.Dormitory, FireClass.K, "E2"),
            Evacuation("E1", "ห้องเรียน: อพยพ", Venue.Classroom),
            Evacuation("E2", "หอพัก: อพยพ", Venue.Dormitory),
            Evacuation("E3", "สำนักงาน: อพยพ", Venue.Office)
        };

        /// <summary>Training set of an evaluation round (proposal appendix A.1).</summary>
        public static readonly string[] EvaluationPlan = { "L0", "F1", "E1", "F3", "E3" };

        public static IList<ScenarioInfo> All { get { return Items; } }

        public static ScenarioInfo Find(string id)
        {
            foreach (var s in Items) if (s.Id == id) return s;
            return null;
        }

        /// <summary>FR-01.05: a stage the expert has not reviewed is locked, unless the draft mode is on.</summary>
        public static bool CanSelect(ScenarioInfo scenario, bool allowDraft)
        {
            return scenario != null && (scenario.ExpertReviewed || allowDraft);
        }

        private static ScenarioInfo Fire(string id, string title, Venue venue, FireClass fireClass, string evacuation)
        {
            return new ScenarioInfo { Id = id, Title = title, Venue = venue, IsFire = true, FireClass = fireClass, EvacuationId = evacuation };
        }

        private static ScenarioInfo Evacuation(string id, string title, Venue venue)
        {
            return new ScenarioInfo { Id = id, Title = title, Venue = venue, IsEvacuation = true };
        }
    }
}
