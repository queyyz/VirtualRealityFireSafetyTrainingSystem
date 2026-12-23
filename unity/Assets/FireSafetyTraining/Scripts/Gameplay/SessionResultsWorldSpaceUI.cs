using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class SessionResultsWorldSpaceUI : MonoBehaviour
    {
        private static class ResultsText
        {
            public const string HeaderFormat = "Training Results\n{0} / {1} points    Grade {2}";
            public const string CategoryHeading = "Score by category";
            public const string ExtinguisherChoice = "Extinguisher choice";
            public const string PassProcedure = "PASS procedure";
            public const string SafeDistance = "Safe distance";
            public const string AimAccuracy = "Aim accuracy";
            public const string CompletionTime = "Completion time";
            public const string PenaltyFormat = "Penalty: {0}    Time: {1:0.0} seconds    Mistakes: {2}";
            public const string EventsHeading = "Events";
            public const string NoEvents = "No events recorded.";
            public const string EventRowFormat = "{0}. {1} ({2:0.0} seconds)";
            public const string SprayDescriptionFormat = "{0} -> {1}: {2}";
            public const string SelectionDescriptionFormat = "{0} - {1}";
            public const string EventSelected = "ExtinguisherSelected";
            public const string EventReleased = "ExtinguisherReleased";
            public const string EventSprayEnded = "SpraySessionEnded";
            public const string SelectedLabel = "Extinguisher selected";
            public const string ReleasedLabel = "Extinguisher released";
            public const string SprayEndedLabel = "Spray session ended";
            public const string GenericEventLabel = "Event";
            public const string Water = "Water";
            public const string Foam = "Foam";
            public const string CarbonDioxide = "CO2";
            public const string DryChemicalAbc = "ABC dry chemical";
            public const string WetChemical = "Wet chemical";
            public const string FireClassA = "Class A fire";
            public const string FireClassB = "Class B fire";
            public const string FireClassC = "Class C fire";
            public const string FireClassF = "Class F fire";
            public const string Extinguish = "Extinguished";
            public const string Partial = "Partly effective";
            public const string Ineffective = "Ineffective";
            public const string Dangerous = "Dangerous";
        }

        [Header("References")]
        [SerializeField] private Transform xrCamera;
        [SerializeField] private ScoreSettings scoreSettings;
        [SerializeField] private TMP_FontAsset fontAsset;

        [Header("World space display")]
        [SerializeField, Min(0.5f)] private float displayDistanceMeters = 1.5f;
        [SerializeField, Min(0.5f)] private float canvasWidthMeters = 1f;
        [SerializeField, Min(0.5f)] private float canvasHeightMeters = 0.85f;

        private GameObject canvasObject;
        private TextMeshProUGUI headerText;
        private TextMeshProUGUI detailsText;

        private void Awake()
        {
            CreateCanvas();
        }

        public void ShowSummary(SessionSummary summary)
        {
            if (summary == null)
            {
                Debug.LogWarning("SessionResultsWorldSpaceUI received a null summary.", this);
                return;
            }

            if (xrCamera == null)
            {
                Debug.LogWarning("Assign the XR camera before showing session results.", this);
                return;
            }

            if (canvasObject == null)
                CreateCanvas();

            Transform canvasTransform = canvasObject.transform;
            canvasTransform.position = xrCamera.position + xrCamera.forward * displayDistanceMeters;
            canvasTransform.rotation = Quaternion.LookRotation(
                xrCamera.position - canvasTransform.position,
                Vector3.up);

            headerText.text = string.Format(ResultsText.HeaderFormat, summary.score, summary.maxScore, summary.grade);
            detailsText.text = BuildSummaryText(summary);
            canvasObject.SetActive(true);
        }

        public void HideSummary()
        {
            if (canvasObject != null)
                canvasObject.SetActive(false);
        }

        private void CreateCanvas()
        {
            if (canvasObject != null)
                return;

            canvasObject = new GameObject("Session Results World Canvas");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;

            RectTransform canvasRect = canvas.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1000f, 850f);
            canvasRect.localScale = new Vector3(canvasWidthMeters / 1000f, canvasHeightMeters / 850f, 1f);

            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 10f;
            canvasObject.AddComponent<GraphicRaycaster>();

            GameObject backgroundObject = new GameObject("Background", typeof(RectTransform), typeof(Image));
            backgroundObject.transform.SetParent(canvasObject.transform, false);
            RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
            backgroundRect.anchorMin = Vector2.zero;
            backgroundRect.anchorMax = Vector2.one;
            backgroundRect.offsetMin = Vector2.zero;
            backgroundRect.offsetMax = Vector2.zero;
            backgroundObject.GetComponent<Image>().color = new Color(0.035f, 0.055f, 0.075f, 0.96f);

            headerText = CreateText("Header", canvasObject.transform, new Vector2(0.06f, 0.77f), new Vector2(0.94f, 0.95f), 38f);
            headerText.alignment = TextAlignmentOptions.Center;
            headerText.fontStyle = FontStyles.Bold;

            detailsText = CreateText("Details", canvasObject.transform, new Vector2(0.07f, 0.06f), new Vector2(0.93f, 0.74f), 25f);
            detailsText.alignment = TextAlignmentOptions.TopLeft;
            detailsText.textWrappingMode = TextWrappingModes.Normal;
            detailsText.overflowMode = TextOverflowModes.Truncate;
            canvasObject.SetActive(false);
        }

        private TextMeshProUGUI CreateText(string objectName, Transform parent, Vector2 anchorMin, Vector2 anchorMax, float fontSize)
        {
            GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            textObject.transform.SetParent(parent, false);

            RectTransform rect = textObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
            text.font = fontAsset != null ? fontAsset : TMP_Settings.defaultFontAsset;
            text.fontSize = fontSize;
            text.color = Color.white;
            text.margin = new Vector4(8f, 8f, 8f, 8f);
            return text;
        }

        private string BuildSummaryText(SessionSummary summary)
        {
            var builder = new StringBuilder(512);
            builder.AppendLine(ResultsText.CategoryHeading);
            AppendCategory(builder, ResultsText.ExtinguisherChoice, summary.extinguisherChoicePoints,
                scoreSettings != null ? scoreSettings.extinguisherChoice : -1);
            AppendCategory(builder, ResultsText.PassProcedure, summary.passProcedurePoints,
                scoreSettings != null ? scoreSettings.passProcedure : -1);
            AppendCategory(builder, ResultsText.SafeDistance, summary.safeDistancePoints,
                scoreSettings != null ? scoreSettings.safeDistance : -1);
            AppendCategory(builder, ResultsText.AimAccuracy, summary.aimAccuracyPoints,
                scoreSettings != null ? scoreSettings.aimAccuracy : -1);
            AppendCategory(builder, ResultsText.CompletionTime, summary.completionTimePoints,
                scoreSettings != null ? scoreSettings.completionTime : -1);
            builder.AppendLine(string.Format(ResultsText.PenaltyFormat,
                summary.penaltyPoints, summary.elapsedSeconds, summary.wrongSprayCount));

            builder.AppendLine().AppendLine(ResultsText.EventsHeading);
            if (summary.events == null || summary.events.Count == 0)
            {
                builder.AppendLine(ResultsText.NoEvents);
            }
            else
            {
                for (int i = 0; i < summary.events.Count; i++)
                {
                    TrainingEventRecord record = summary.events[i];
                    if (record == null)
                        continue;

                    string eventDescription;
                    if (record.hasFireResult)
                    {
                        eventDescription = string.Format(ResultsText.SprayDescriptionFormat,
                            GetExtinguisherLabel(record.extinguisherType),
                            GetFireLabel(record.fireType),
                            GetResultLabel(record.compatibilityResult));
                    }
                    else
                    {
                        eventDescription = GetEventLabel(record.eventType);
                        if (record.eventType == ResultsText.EventSelected || record.eventType == ResultsText.EventReleased)
                            eventDescription = string.Format(ResultsText.SelectionDescriptionFormat,
                                eventDescription, GetExtinguisherLabel(record.extinguisherType));
                    }

                    builder.AppendLine(string.Format(ResultsText.EventRowFormat, i + 1, eventDescription, record.startTime));
                }
            }

            return builder.ToString();
        }

        private static void AppendCategory(StringBuilder builder, string label, int points, int maximum)
        {
            builder.Append(label).Append(": ").Append(points);
            if (maximum >= 0)
                builder.Append(" / ").Append(maximum);
            builder.AppendLine();
        }

        private static string GetEventLabel(string eventType)
        {
            switch (eventType)
            {
                case ResultsText.EventSelected: return ResultsText.SelectedLabel;
                case ResultsText.EventReleased: return ResultsText.ReleasedLabel;
                case ResultsText.EventSprayEnded: return ResultsText.SprayEndedLabel;
                default: return string.IsNullOrEmpty(eventType) ? ResultsText.GenericEventLabel : eventType;
            }
        }

        private static string GetExtinguisherLabel(ExtinguisherType type)
        {
            switch (type)
            {
                case ExtinguisherType.Water: return ResultsText.Water;
                case ExtinguisherType.Foam: return ResultsText.Foam;
                case ExtinguisherType.CarbonDioxide: return ResultsText.CarbonDioxide;
                case ExtinguisherType.DryChemicalABC: return ResultsText.DryChemicalAbc;
                case ExtinguisherType.WetChemical: return ResultsText.WetChemical;
                default: return type.ToString();
            }
        }

        private static string GetFireLabel(FireType type)
        {
            switch (type)
            {
                case FireType.ClassA: return ResultsText.FireClassA;
                case FireType.ClassB: return ResultsText.FireClassB;
                case FireType.ClassC: return ResultsText.FireClassC;
                case FireType.ClassF: return ResultsText.FireClassF;
                default: return type.ToString();
            }
        }

        private static string GetResultLabel(CompatibilityResult result)
        {
            switch (result)
            {
                case CompatibilityResult.Extinguish: return ResultsText.Extinguish;
                case CompatibilityResult.Partial: return ResultsText.Partial;
                case CompatibilityResult.Ineffective: return ResultsText.Ineffective;
                case CompatibilityResult.Dangerous: return ResultsText.Dangerous;
                default: return result.ToString();
            }
        }

        private void OnValidate()
        {
            displayDistanceMeters = Mathf.Max(0.5f, displayDistanceMeters);
            canvasWidthMeters = Mathf.Max(0.5f, canvasWidthMeters);
            canvasHeightMeters = Mathf.Max(0.5f, canvasHeightMeters);
        }
    }
}
