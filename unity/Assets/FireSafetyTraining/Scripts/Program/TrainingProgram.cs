using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// What the training program does next. The scene is loaded afresh for every stage, so each one starts with
    /// clean extinguishers; this class carries the choice, the run id and the alarm across the reload.
    /// </summary>
    public static class TrainingProgram
    {
        public const string SceneName = "TrainingProgram";
        private const string DraftKey = "vrfs.allowdraft";

        /// <summary>The stage to run, or null for the main menu.</summary>
        public static RuleCore.ScenarioInfo Current { get; private set; }
        public static string RunId { get; private set; }
        public static string ParticipantId { get; private set; } = "";
        public static bool AlarmRaised { get; private set; }

        /// <summary>Result of the fire stage that led to this evacuation, shown when the evacuation is over (FR-04.05); else null.</summary>
        public static string FireResult { get; private set; }
        public static string FireResultId { get; private set; }

        /// <summary>Position in the evaluation plan, or -1 in ordinary training.</summary>
        public static int PlanIndex { get; private set; } = -1;

        /// <summary>A line for the main menu, e.g. how many cut-off sessions were recovered.</summary>
        public static string Notice;

        /// <summary>
        /// The expert has not signed off the answer table yet, so every stage would be locked (FR-01.05). Draft
        /// mode opens them for development and is shown on screen; the evaluator can switch it off.
        /// </summary>
        public static bool AllowDraft
        {
            get => PlayerPrefs.GetInt(DraftKey, 1) != 0;
            set
            {
                PlayerPrefs.SetInt(DraftKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

        public static bool IsEvaluation => PlanIndex >= 0;

        public static bool IsProgramScene(Scene scene)
        {
            return scene.name == SceneName;
        }

        public static SessionTicket Ticket()
        {
            return new SessionTicket { ScenarioId = Current.Id, RunId = RunId, ParticipantId = ParticipantId };
        }

        /// <summary>Starts a stage chosen in the menu, as a new training run.</summary>
        public static bool StartTraining(string scenarioId)
        {
            RuleCore.ScenarioInfo scenario = RuleCore.ScenarioCatalog.Find(scenarioId);
            if (!CanStart(scenario)) return false;
            ParticipantId = "";
            PlanIndex = -1;
            RunId = RuleCore.Ids.NewRunId();
            Load(scenario, false);
            return true;
        }

        /// <summary>Starts the evaluation plan for a confirmed participant (FR-06.03).</summary>
        public static bool StartEvaluation(string participantId)
        {
            foreach (string id in RuleCore.ScenarioCatalog.EvaluationPlan)
                if (!CanStart(RuleCore.ScenarioCatalog.Find(id))) return false;
            ParticipantId = participantId;
            PlanIndex = 0;
            RunId = RuleCore.Ids.NewRunId();
            Load(RuleCore.ScenarioCatalog.Find(RuleCore.ScenarioCatalog.EvaluationPlan[0]), false);
            return true;
        }

        /// <summary>L0 has no judged answers of its own, but it shows the same table, so it follows the same rule.</summary>
        public static bool CanStart(RuleCore.ScenarioInfo scenario)
        {
            if (!RuleCore.ScenarioCatalog.CanSelect(scenario, AllowDraft)) return false;
            // A fire stage leads to an evacuation stage, so that one must be open too.
            return !scenario.IsFire || RuleCore.ScenarioCatalog.CanSelect(RuleCore.ScenarioCatalog.Find(scenario.EvacuationId), AllowDraft);
        }

        /// <summary>From a fire stage straight to the evacuation of the same place, under the same run (FR-04.05, FR-04.07).</summary>
        public static void GoToEvacuation(bool alarmRaised, string fireResult)
        {
            string fireId = Current.Id;
            RuleCore.ScenarioInfo next = RuleCore.ScenarioCatalog.Find(Current.EvacuationId);
            if (IsEvaluation) PlanIndex = System.Array.IndexOf(RuleCore.ScenarioCatalog.EvaluationPlan, next.Id);
            Load(next, alarmRaised, fireResult, fireId);
        }

        public static RuleCore.ScenarioInfo NextInPlan()
        {
            if (!IsEvaluation || PlanIndex + 1 >= RuleCore.ScenarioCatalog.EvaluationPlan.Length) return null;
            return RuleCore.ScenarioCatalog.Find(RuleCore.ScenarioCatalog.EvaluationPlan[PlanIndex + 1]);
        }

        public static void GoToNextInPlan()
        {
            RuleCore.ScenarioInfo next = NextInPlan();
            if (next == null)
            {
                GoToMenu();
                return;
            }
            PlanIndex++;
            Load(next, false);
        }

        /// <summary>The same stage again as a new run; nothing saved is overwritten (FR-04.06).</summary>
        public static void Repeat()
        {
            RunId = RuleCore.Ids.NewRunId();
            Load(Current, false);
        }

        public static void GoToMenu()
        {
            Load(null, false);
            RunId = null;
            ParticipantId = "";
            PlanIndex = -1;
        }

        private static void Load(RuleCore.ScenarioInfo scenario, bool alarmRaised, string fireResult = null, string fireId = null)
        {
            FireResult = fireResult;
            FireResultId = fireId;
            Current = scenario;
            AlarmRaised = alarmRaised;
            SceneManager.LoadScene(SceneName);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            Current = null;
            RunId = null;
            ParticipantId = "";
            AlarmRaised = false;
            PlanIndex = -1;
            Notice = null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void CloseUnfinishedSessions()
        {
            int recovered = SessionJournal.RecoverUnfinished();
            if (recovered > 0) Notice = "พบรอบฝึกที่ปิดกลางคัน " + recovered + " รอบ บันทึกเป็น \"ข้อมูลไม่ครบ\" แล้ว";
        }
    }
}
