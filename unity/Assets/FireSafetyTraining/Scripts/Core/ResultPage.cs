using System.Globalization;
using System.Text;

namespace VRFireSafety.Core
{
    /// <summary>The result as the trainee reads it (FR-04.05, UI-03).</summary>
    public static class ResultPage
    {
        public static string Text(ScoreSheet sheet, ScoreResult result, string note, bool stored, string storeMessage)
        {
            string score = result.HasScore ? "คะแนน " + result.DisplayTotal.ToString("0.0", CultureInfo.InvariantCulture) + " / 100" : null;
            string reason = result.OutcomeReason + (string.IsNullOrEmpty(note) ? "" : " · " + note);

            var text = new StringBuilder();
            text.Append("ผล: ").Append(ScoreCalculator.ThaiOutcome(result.Outcome));
            if (result.Outcome == SessionOutcome.SafetyTermination)
            {
                // A safety stop says why before it shows any score (UI-03).
                text.Append("\nเหตุผล: ").Append(reason);
                if (score != null) text.Append('\n').Append(score);
            }
            else
            {
                if (score != null) text.Append("   ").Append(score);
                text.Append('\n').Append(reason);
            }
            text.Append("\n\n");
            foreach (ScoreComponent c in sheet.Components)
            {
                text.Append("• ").Append(c.Label).Append(": ");
                text.Append(c.IsApplicable
                    ? c.Earned.ToString("0.#", CultureInfo.InvariantCulture) + "/" + c.Weight.ToString("0", CultureInfo.InvariantCulture)
                    : "N/A").Append('\n');
            }
            if (result.Feedback.Count > 0)
            {
                text.Append("\nสิ่งที่ควรปรับ:\n");
                foreach (string f in result.Feedback) text.Append("- ").Append(f).Append('\n');
            }
            text.Append('\n').Append(stored ? "บันทึกผลแล้ว" : storeMessage);
            return text.ToString();
        }
    }
}
