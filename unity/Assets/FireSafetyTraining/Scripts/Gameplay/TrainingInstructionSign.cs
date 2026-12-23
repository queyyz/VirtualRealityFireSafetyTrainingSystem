using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// "How to play" panel that can be opened and closed at any time:
    /// keyboard Tab, the on-screen "วิธีเล่น" button (desktop), or the left controller's X button (VR).
    /// Opens by itself once per run in free-play scenes; the proposal training levels show their own intro.
    /// The extinguisher table is generated from the rule core, so it can never disagree with the scoring.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TrainingInstructionSign : MonoBehaviour
    {
        public static bool IsOpen { get; private set; }

        private const float Width = 1600f;
        private const float Height = 1010f;
        private const float VrDistance = 1.5f;

        private static bool autoShown;

        private InputAction toggleAction;
        private GameObject panelRoot;
        private GameObject desktopButtonCanvas;
        private Text desktopButtonLabel;
        private GameObject vrHint;

        // ---------------------------------------------------------------- lifecycle

        private void Awake()
        {
            toggleAction = new InputAction("Toggle How To Play", InputActionType.Button, expectedControlType: "Button");
            toggleAction.AddBinding("<Keyboard>/tab");
            toggleAction.AddBinding("<XRController>{LeftHand}/{PrimaryButton}"); // X on the left Quest controller
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            toggleAction?.Enable();
            if (desktopButtonCanvas != null)
                desktopButtonCanvas.SetActive(true);
        }

        private void Start()
        {
            StartCoroutine(SetupAfterSceneLoad());
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            toggleAction?.Disable();
            StopAllCoroutines();
            Close(); // a disabled sign can no longer be toggled, so never leave the training paused behind it
            if (vrHint != null)
                Destroy(vrHint);
            if (desktopButtonCanvas != null)
                desktopButtonCanvas.SetActive(false);
        }

        private void OnDestroy()
        {
            toggleAction?.Dispose();
            IsOpen = false;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            StopAllCoroutines();
            StartCoroutine(SetupAfterSceneLoad());
        }

        private IEnumerator SetupAfterSceneLoad()
        {
            yield return null; // let the scene's camera, XR rig and training session start first
            Close();
            BuildDesktopButton();
            BuildVrHint();
            if (!autoShown && !ProposalTrainingSession.IsRunning && !TrainingProgram.IsProgramScene(SceneManager.GetActiveScene()))
            {
                Open();
                autoShown = IsOpen; // try again next scene if no camera was ready yet
            }
        }

        private void Update()
        {
            if (toggleAction != null && toggleAction.WasPressedThisFrame())
                Toggle();
        }

        private void LateUpdate()
        {
            // The panel (desktop) or hint (VR) hangs on a camera that can be destroyed, e.g. when the
            // third-person view (C) is switched off. Rebuild on the current camera instead of staying
            // "open" with nothing on screen, which would keep the training paused.
            if (IsOpen)
            {
                Camera cam = FindPlayerCamera();
                if (cam == null || !cam.isActiveAndEnabled)
                {
                    Close(); // nothing to show it on: never stay "open" (and the training paused) invisibly
                    return;
                }
                bool lost = panelRoot == null;
                bool wrongPlace = !lost && IsVr() == (panelRoot.GetComponent<Canvas>().renderMode == RenderMode.ScreenSpaceOverlay);
                if (lost || wrongPlace)
                {
                    Open();
                    if (!IsOpen || panelRoot == null)
                        IsOpen = false;
                }
            }
            if (vrHint == null && IsVr())
                BuildVrHint();

            if (desktopButtonCanvas != null)
                desktopButtonCanvas.SetActive(!IsVr());
            if (desktopButtonLabel != null)
                desktopButtonLabel.text = IsOpen ? "ปิด  [Tab]" : "วิธีเล่น  [Tab]";
        }

        // ---------------------------------------------------------------- open / close

        public void Toggle()
        {
            if (!isActiveAndEnabled)
                return;
            if (IsOpen) Close();
            else Open();
        }

        public void Open()
        {
            Camera cam = FindPlayerCamera();
            if (cam == null)
            {
                IsOpen = false;
                return;
            }
            if (panelRoot != null)
                Destroy(panelRoot);

            panelRoot = BuildPanel();
            Transform t = panelRoot.transform;
            if (IsVr())
            {
                // World-locked in front of the player: comfortable to read and does not swim with the head.
                Vector3 forward = cam.transform.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;
                forward.Normalize();
                t.position = cam.transform.position + forward * VrDistance + Vector3.down * 0.1f;
                t.rotation = Quaternion.LookRotation(forward, Vector3.up);
                t.localScale = Vector3.one * 0.001f;
                ScreenHud.Sharpen(panelRoot);
            }
            else
            {
                // Desktop: drawn at screen resolution, so the small text stays sharp.
                var screen = new GameObject("HowToPlayScreen", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
                Canvas canvas = screen.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 300;
                CanvasScaler scaler = screen.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
                canvas.pixelPerfect = true;
                scaler.referenceResolution = new Vector2(Width + 260f, Height + 160f);
                t.SetParent(screen.transform, false);
                panelRoot = screen;
            }
            IsOpen = true;
        }

        public void Close()
        {
            if (panelRoot != null)
                Destroy(panelRoot);
            panelRoot = null;
            IsOpen = false;
        }

        private static bool IsVr()
        {
            Camera cam = Camera.main;
            return XRSettings.isDeviceActive && cam != null && cam.stereoEnabled;
        }

        private static Camera FindPlayerCamera()
        {
            Camera cam = FireExtinguisherInventory.ActiveHudCamera;
            if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            if (cam == null) cam = FindFirstObjectByType<Camera>();
            return cam;
        }

        // ---------------------------------------------------------------- the panel

        private GameObject BuildPanel()
        {
            var root = new GameObject("HowToPlayPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            Canvas canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 300;
            root.GetComponent<RectTransform>().sizeDelta = new Vector2(Width, Height);
            Transform p = root.transform;

            bool program = TrainingProgram.IsProgramScene(SceneManager.GetActiveScene());
            bool proposal = program || ProposalTrainingSession.IsRunning;

            // Frame and header
            RectTransform bg = TrainingUiKit.Box(p, "Background", 0, 0, Width, Height, TrainingUiKit.PanelColor);
            Transform b = bg;
            TrainingUiKit.Box(b, "AccentBar", 0, 0, Width, 12, TrainingUiKit.Accent, false);
            TrainingUiKit.Label(b, "วิธีเล่น", 60, 34, 600, 76, 60, TrainingUiKit.TextMain, TextAnchor.MiddleLeft, true);
            TrainingUiKit.Label(b, "ฝึกดับเพลิงเบื้องต้น  ·  อ่านหน้านี้หน้าเดียวก็เล่นได้", 62, 108, 1000, 40, 28, TrainingUiKit.TextSoft);
            RectTransform close = TrainingUiKit.Box(b, "CloseChip", Width - 400, 44, 340, 60, TrainingUiKit.ChipColor);
            TrainingUiKit.Label(close, "ปิด:  Tab  /  ปุ่ม X มือซ้าย", 0, 0, 340, 60, 26, TrainingUiKit.TextMain, TextAnchor.MiddleCenter);

            // Goal
            RectTransform goal = TrainingUiKit.Box(b, "GoalCard", 60, 168, Width - 120, 92, TrainingUiKit.CardColor);
            TrainingUiKit.Label(goal,
                "<color=#FF8A3D>เป้าหมาย</color>   ดูว่าไฟไหม้อะไร  →  เลือกถังให้ถูก  →  ดับตาม 4 ขั้นด้านล่าง\n" +
                "ถ้าไฟใหญ่จนระบบเตือน ให้หยุดดับแล้วอพยพทันที (ปลอดภัยไว้ก่อนเสมอ)",
                30, 0, Width - 180, 92, 28, TrainingUiKit.TextMain);

            // Left column: PASS
            TrainingUiKit.Label(b, "ใช้ถังดับเพลิง 4 ขั้น (PASS)", 60, 282, 700, 44, 34, TrainingUiKit.Accent, TextAnchor.MiddleLeft, true);
            string pullKeys = proposal ? "กด R  ·  VR: Grip มือซ้าย" : "ระบบดึงให้อัตโนมัติเมื่อหยิบถัง";
            StepTile(b, 0, "1", "ดึงสลัก", "ต้องดึงก่อน ไม่งั้นฉีดไม่ออก  ·  " + pullKeys);
            StepTile(b, 1, "2", "เล็งที่ฐานไฟ", "เล็งหัวฉีดที่โคนไฟ ไม่ใช่ปลายเปลว");
            StepTile(b, 2, "3", "บีบคันฉีด", "กด Space ค้าง  ·  VR: Trigger มือขวา");
            StepTile(b, 3, "4", "ส่ายซ้าย-ขวา", "กวาดหัวฉีดไปมาที่ฐานไฟจนไฟดับ");

            // Right column: which extinguisher for which fire (generated from the rule core)
            TrainingUiKit.Label(b, "เลือกถังให้ตรงกับไฟ", 800, 282, 740, 44, 34, TrainingUiKit.Accent, TextAnchor.MiddleLeft, true);
            FireRow(b, 0, RuleCore.FireClass.A, "A", TrainingUiKit.Hex("#3FA34D"));
            FireRow(b, 1, RuleCore.FireClass.B, "B", TrainingUiKit.Hex("#D9473F"));
            FireRow(b, 2, RuleCore.FireClass.C, "C", TrainingUiKit.Hex("#2F6FD6"));
            FireRow(b, 3, RuleCore.FireClass.K, "K", TrainingUiKit.Hex("#8E5AC8"));

            // Controls
            TrainingUiKit.Label(b, "ปุ่มควบคุม", 60, 790, 700, 40, 30, TrainingUiKit.Accent, TextAnchor.MiddleLeft, true);
            RectTransform keys = TrainingUiKit.Box(b, "KeyboardCard", 60, 836, 720, 140, TrainingUiKit.CardColor);
            TrainingUiKit.Label(keys,
                "คีย์บอร์ด + เมาส์\n" +
                "WASD เดิน · คลิกขวาค้าง + เมาส์ มอง · 1–6 เลือกถัง · Space ฉีด\n" +
                (proposal ? (program ? "F ใช้/ยืนยันถัง · R ดึงสลัก · X อพยพ · Z ก้ม · P พัก · Q/E หมุน" : "R ดึงสลัก · X อพยพ · Y/N ตอบ · P เมนู · Enter ฉากถัดไป") : "R เติมสาร · Shift กระโดด · C มุมมองบุคคลที่สาม"),
                26, 8, 680, 124, 25, TrainingUiKit.TextMain, TextAnchor.UpperLeft);
            RectTransform vr = TrainingUiKit.Box(b, "VrCard", 800, 836, 740, 140, TrainingUiKit.CardColor);
            TrainingUiKit.Label(vr,
                "แว่น VR (Quest)\n" +
                "จอยซ้าย เดิน · A / B (ขวา) เปลี่ยนถัง · Trigger ขวา ฉีด" + (program ? " · เมนู พัก" : "") + "\n" +
                (proposal ? (program ? "Trigger ซ้าย ใช้/ยืนยันถัง · Grip ซ้าย สลัก · Y อพยพ · กดจอยขวา ก้ม" : "Grip ซ้าย ดึงสลัก · Y ซ้าย อพยพ · A/B ตอบ · ปุ่มเมนูซ้าย เมนู") : "Grip เติมสาร · กดจอยขวา กระโดด"),
                26, 8, 700, 124, 25, TrainingUiKit.TextMain, TextAnchor.UpperLeft);

            if (proposal)
                TrainingUiKit.Label(b, "ฉากฝึกนี้: สารในถังมี 10 วินาที เติมไม่ได้  ·  เวลาหยุดเดินระหว่างเปิดหน้านี้",
                    60, 978, Width - 120, 30, 22, TrainingUiKit.TextSoft, TextAnchor.MiddleCenter);
            return root;
        }

        private static void StepTile(Transform parent, int index, string number, string title, string detail)
        {
            float y = 334 + index * 112;
            RectTransform tile = TrainingUiKit.Box(parent, "Step" + number, 60, y, 700, 100, TrainingUiKit.CardColor);
            RectTransform badge = TrainingUiKit.Box(tile, "Number", 20, 20, 60, 60, TrainingUiKit.Accent);
            TrainingUiKit.Label(badge, number, 0, 0, 60, 60, 34, TrainingUiKit.TextDark, TextAnchor.MiddleCenter, true);
            TrainingUiKit.Label(tile, title, 100, 8, 580, 46, 32, TrainingUiKit.TextMain, TextAnchor.MiddleLeft, true);
            TrainingUiKit.Label(tile, detail, 100, 52, 590, 40, 23, TrainingUiKit.TextSoft);
        }

        private static void FireRow(Transform parent, int index, RuleCore.FireClass fire, string letter, Color color)
        {
            float y = 334 + index * 112;
            RectTransform row = TrainingUiKit.Box(parent, "Fire" + letter, 800, y, 740, 100, TrainingUiKit.CardColor);
            RectTransform badge = TrainingUiKit.Box(row, "Class", 20, 20, 60, 60, color);
            TrainingUiKit.Label(badge, letter, 0, 0, 60, 60, 34, Color.white, TextAnchor.MiddleCenter, true);
            string what = RuleCore.ExtinguisherRules.Examples(fire);
            if (fire == RuleCore.FireClass.K) what += "  (ในเกมเขียนว่า F)";
            TrainingUiKit.Label(row, what, 100, 6, 620, 44, 29, TrainingUiKit.TextMain, TextAnchor.MiddleLeft, true);
            string forbidden = RuleCore.ExtinguisherRules.ForbiddenText(fire);
            int bracket = forbidden.IndexOf('(');
            if (bracket > 0) forbidden = forbidden.Substring(0, bracket).Trim();
            TrainingUiKit.Label(row,
                "<color=#7CE38B>ใช้: " + RuleCore.ExtinguisherRules.SuitableText(fire) + "</color>    " +
                "<color=#FF7B7B>ห้าม: " + forbidden + "</color>",
                100, 52, 630, 40, 23, TrainingUiKit.TextMain);
        }

        // ---------------------------------------------------------------- always-visible openers

        /// <summary>Desktop: a clickable "วิธีเล่น" button in the top-right corner of the screen.</summary>
        private void BuildDesktopButton()
        {
            if (desktopButtonCanvas != null)
                return; // lives on this persistent object, built once

            desktopButtonCanvas = new GameObject("HowToPlayButtonCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            desktopButtonCanvas.transform.SetParent(transform, false);
            Canvas canvas = desktopButtonCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            CanvasScaler scaler = desktopButtonCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = ScreenHud.Shared;
            canvas.pixelPerfect = true;

            var buttonObject = new GameObject("HowToPlayButton", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonObject.transform.SetParent(desktopButtonCanvas.transform, false);
            RectTransform rect = buttonObject.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -24f);
            rect.sizeDelta = new Vector2(196f, 46f);
            Image image = buttonObject.GetComponent<Image>();
            image.sprite = TrainingUiKit.RoundedSprite();
            image.type = Image.Type.Sliced;
            image.color = TrainingUiKit.Accent;
            Button button = buttonObject.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1f, 0.92f, 0.85f);
            colors.pressedColor = new Color(0.85f, 0.75f, 0.68f);
            colors.selectedColor = Color.white;
            button.colors = colors;
            // Pointer only: Space/Enter are mapped to UI "Submit", so a selected button would reopen the help
            // when the trainee presses Space to spray.
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ScreenButton.Add(buttonObject, Toggle);
            desktopButtonLabel = TrainingUiKit.Label(buttonObject.transform, "วิธีเล่น  [Tab]", 0, 0, 196, 46, 24,
                TrainingUiKit.TextDark, TextAnchor.MiddleCenter, true);

            // Clicks need an EventSystem; the hotbar normally creates one, this is a fallback.
            if (FindFirstObjectByType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("HowToPlayEventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                DontDestroyOnLoad(eventSystem);
            }
        }

        /// <summary>VR: a small reminder near the bottom-left of the view, since screen buttons are not visible in the headset.</summary>
        private void BuildVrHint()
        {
            if (vrHint != null)
                Destroy(vrHint);
            if (!IsVr())
                return;
            Camera cam = FindPlayerCamera();
            if (cam == null)
                return;

            vrHint = new GameObject("HowToPlayVrHint", typeof(RectTransform), typeof(Canvas));
            Canvas canvas = vrHint.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 150;
            vrHint.GetComponent<RectTransform>().sizeDelta = new Vector2(300f, 56f);
            vrHint.transform.SetParent(cam.transform, false);
            vrHint.transform.localPosition = new Vector3(-0.42f, -0.34f, 1.1f);
            vrHint.transform.localRotation = Quaternion.identity;
            vrHint.transform.localScale = Vector3.one * 0.001f;
            RectTransform chip = TrainingUiKit.Box(vrHint.transform, "Chip", 0, 0, 300, 56, TrainingUiKit.Hex("#0E1621", 0.85f));
            TrainingUiKit.Label(chip, "ปุ่ม X ซ้าย = วิธีเล่น", 0, 0, 300, 56, 26, TrainingUiKit.TextMain, TextAnchor.MiddleCenter);
        }
    }
}
