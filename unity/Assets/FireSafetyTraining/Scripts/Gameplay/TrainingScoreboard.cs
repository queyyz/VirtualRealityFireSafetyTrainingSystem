using UnityEngine;
using UnityEngine.UI;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class TrainingScoreboard : MonoBehaviour
    {
        private static TrainingScoreboard instance;
        public static int TotalScore { get; private set; }
        private string lastResult = "ดับไฟด้วยการฉีดสารดับเพลิงให้โดนเป้าหมาย";
        /// <summary>First line in the training program (the stage name); "" hides the board, null = free play.</summary>
        public static string Header { get; set; }

        private Text dashboardText;
        private Transform dashboardCanvasTransform;
        private RectTransform scorePanel;
        private Camera playerCamera;

        private void Awake()
        {
            if (instance != null && instance != this) { Destroy(gameObject); return; }
            instance = this;
            DontDestroyOnLoad(gameObject);
            CreateDashboard();
        }

        /// <summary>Records a FireTarget result, creating the dashboard if a scene has none.</summary>
        public static void RecordTargetScore(FireTarget target, int points, ExtinguisherType extinguisher, FireType fire)
        {
            RecordFireScore(target != null ? target.name : "Fire", points, extinguisher, fire);
        }

        /// <summary>Records a extinguished legacy fire that has no FireTarget component.</summary>
        public static void RecordFireScore(string targetName, int points, ExtinguisherType extinguisher, FireType fire)
        {
            if (instance == null)
            {
                var dashboard = new GameObject("FireTrainingDashboard");
                instance = dashboard.AddComponent<TrainingScoreboard>();
            }

            instance.OnTargetScored(targetName, points, extinguisher, fire);
        }

        public static void ResetScore()
        {
            TotalScore = 0;
            if (instance != null)
            {
                instance.lastResult = "Ready — spray a fire target with an extinguisher";
                instance.RefreshDashboard();
            }
        }

        public static void SetStatus(string message)
        {
            if (instance == null) return;
            instance.lastResult = message;
            instance.RefreshDashboard();
        }

        private void OnTargetScored(string targetName, int points, ExtinguisherType extinguisher, FireType fire)
        {
            TotalScore += points;
            lastResult = $"{targetName}: {GetColorName(extinguisher)} {extinguisher} / {fire}  +{points}";
            RefreshDashboard();
        }

        private string measuredText;

        private void CreateDashboard()
        {
            var canvasObject = new GameObject("DashboardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            dashboardCanvasTransform = canvasObject.transform;
            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            canvasObject.transform.localScale = Vector3.one * .001f;
            RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
            canvasRect.sizeDelta = new Vector2(1920f, 1080f);
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var panel = new GameObject("ScorePanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(canvasObject.transform, false);
            RectTransform panelRect = panel.GetComponent<RectTransform>();
            scorePanel = panelRect;
            panelRect.anchorMin = new Vector2(.5f, 1f);
            panelRect.anchorMax = new Vector2(.5f, 1f);
            panelRect.pivot = new Vector2(.5f, 1f);
            panelRect.anchoredPosition = new Vector2(0f, -24f);
            panelRect.sizeDelta = new Vector2(610f, 110f);
            Image back = panel.GetComponent<Image>();
            back.sprite = TrainingUiKit.RoundedSprite();
            back.type = Image.Type.Sliced;
            back.pixelsPerUnitMultiplier = 1.6f;
            back.color = TrainingUiKit.Hex("#0E1621", 0.88f);

            var textObject = new GameObject("DashboardText", typeof(RectTransform), typeof(ThaiText));
            textObject.transform.SetParent(panel.transform, false);
            RectTransform textRect = textObject.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(20f, 6f);
            textRect.offsetMax = new Vector2(-20f, -6f);
            dashboardText = textObject.GetComponent<Text>();
            // Status lines are Thai: use the shipped Thai font so they also read on Quest.
            dashboardText.font = TrainingUiKit.ThaiFont();
            dashboardText.fontSize = 26;
            dashboardText.color = Color.white;
            dashboardText.alignment = TextAnchor.MiddleLeft;
            dashboardText.horizontalOverflow = HorizontalWrapMode.Wrap;
            dashboardText.verticalOverflow = VerticalWrapMode.Overflow;
            measuredText = null;
            RefreshDashboard();
        }

        private void LateUpdate()
        {
            if (playerCamera == null || !playerCamera.isActiveAndEnabled)
            {
                playerCamera = FireExtinguisherInventory.ActiveHudCamera;
                if (playerCamera == null || !playerCamera.isActiveAndEnabled)
                    playerCamera = Camera.main;
                if (playerCamera == null)
                    playerCamera = FindObjectOfType<Camera>();
            }

            if (playerCamera == null)
                return;

            if (dashboardCanvasTransform == null)
                CreateDashboard();
            // On a screen a menu or a result lies in the same place; the status line would cover its title.
            bool visible = Header != "" && (!MenuPanel.IsOpen || ScreenHud.InHeadset(playerCamera));
            if (dashboardCanvasTransform.gameObject.activeSelf != visible)
                dashboardCanvasTransform.gameObject.SetActive(visible);
            // As wide as what it says. On a screen it sits in the corner, in a headset at the top of the view.
            bool onScreen = ScreenHud.Apply(dashboardCanvasTransform.gameObject, playerCamera, new Vector2(1920f, 1080f), ScreenHud.Shared);
            var corner = new Vector2(onScreen ? 0f : .5f, 1f);
            if (scorePanel.pivot != corner)
            {
                scorePanel.anchorMin = scorePanel.anchorMax = scorePanel.pivot = corner;
                scorePanel.anchoredPosition = new Vector2(onScreen ? 24f : 0f, -24f);
            }
            if (measuredText != dashboardText.text)
            {
                measuredText = dashboardText.text;
                float width = Mathf.Clamp(Mathf.Ceil(dashboardText.preferredWidth / 20f) * 20f + 44f, 320f, 1060f);
                scorePanel.sizeDelta = new Vector2(width, 88f);
                // Long lines wrap; the panel grows with them so no instruction is cut off.
                scorePanel.sizeDelta = new Vector2(width, Mathf.Max(88f, Mathf.Ceil(dashboardText.preferredHeight) + 14f));
            }
            if (onScreen)
                return;
            Transform cameraTransform = playerCamera.transform;
            // Parent the score canvas to the exact camera used by the hotbar.
            // Matching its local pose keeps both HUD elements together while looking.
            if (dashboardCanvasTransform.parent != cameraTransform)
                dashboardCanvasTransform.SetParent(cameraTransform, false);
            dashboardCanvasTransform.localPosition = new Vector3(0f, 0f, 1.35f);
            dashboardCanvasTransform.localRotation = Quaternion.identity;
            dashboardCanvasTransform.localScale = Vector3.one * .001f;
        }

        private void RefreshDashboard()
        {
            if (dashboardText == null)
                return;
            // The proposal's training stage scores with RULE-07 at the end, so the old running
            // points would only confuse the trainee there.
            dashboardText.text = !string.IsNullOrEmpty(Header)
                ? Header + "\n" + lastResult
                : ProposalTrainingSession.IsRunning
                ? $"ฝึกอิสระ\n{lastResult}"
                : $"ฝึกอิสระ  |  คะแนน: {TotalScore}\n{lastResult}";
        }

        private static string GetColorName(ExtinguisherType type)
        {
            switch (type)
            {
                case ExtinguisherType.DryChemicalABC: return "Red";
                case ExtinguisherType.CarbonDioxide: return "Green";
                case ExtinguisherType.Foam: return "Yellow";
                case ExtinguisherType.CleanAgent: return "White";
                case ExtinguisherType.Water: return "Black";
                case ExtinguisherType.WetChemical: return "Blue";
                default: return "Unknown";
            }
        }
    }
}
