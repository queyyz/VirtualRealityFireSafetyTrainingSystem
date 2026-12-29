using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;
using RuleCore = VRFireSafety.Core;

namespace FireSafetyTraining
{
    /// <summary>
    /// The trainee in the training program: puts the XR rig in place, applies the comfort settings, knows where
    /// the head is (crouching), finds what is being looked at, and shows short messages.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class TrainingPlayer : MonoBehaviour
    {
        private const float ReachMeters = 2.2f;
        private const float DesktopCrouchDrop = 0.6f;

        private Transform rig;
        private CharacterController body;
        private Transform cameraOffset;
        private float standingOffset;
        private float standingEye;
        private bool crouching;
        private Text prompt;
        private Text toast;
        private GameObject toastBox;
        private GameObject promptBox;
        private GameObject hud;
        private Transform hudContent;
        private float toastUntil;
        private Image vignette;
        private Vector3 lastPosition;
        private float lastYaw;
        private bool wasPaused;
        private Vector3 pausedAt;

        public Camera Head { get; private set; }

        /// <summary>What the trainee looks at from close by, or null.</summary>
        public StageInteractable Target { get; private set; }

        /// <summary>Where the trainee stands (under the head, on the floor).</summary>
        public Vector3 Feet
        {
            get
            {
                Vector3 p = Head != null ? Head.transform.position : rig.position;
                p.y = rig.position.y;
                return p;
            }
        }

        public float EyeHeight => Head != null ? Head.transform.position.y - rig.position.y : 0f;

        /// <summary>Crouching for real, or with the crouch button: the head is below 3/4 of standing height.</summary>
        public bool IsLow => EyeHeight < standingEye * 0.75f;

        public float Heading => Head != null ? Head.transform.eulerAngles.y : 0f;

        public static TrainingPlayer Create(Vector3 position, float yaw)
        {
            XROrigin origin = FindFirstObjectByType<XROrigin>();
            if (origin == null)
            {
                Debug.LogError("Training program: the scene has no XR Origin, so there is no player.");
                return null;
            }

            var player = origin.gameObject.AddComponent<TrainingPlayer>();
            player.rig = origin.transform;
            player.Head = origin.Camera;
            player.body = origin.GetComponent<CharacterController>();
            player.cameraOffset = origin.CameraFloorOffsetObject != null ? origin.CameraFloorOffsetObject.transform : null;

            // Teleporting, climbing and the sample's own jump would let the trainee pass walls.
            Transform locomotion = origin.transform.Find("Locomotion");
            if (locomotion != null) locomotion.gameObject.SetActive(false);

            if (player.body != null) player.body.enabled = false;
            player.rig.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            if (player.body != null) player.body.enabled = true;
            player.lastPosition = position;
            player.lastYaw = yaw;
            player.BuildHud();
            return player;
        }

        private void Start()
        {
            standingOffset = cameraOffset != null ? cameraOffset.localPosition.y : 0f;
            standingEye = Mathf.Clamp(EyeHeight, 1.1f, 2f);
            ApplyComfort();
        }

        private void OnDestroy()
        {
            XRJoystickMovement.MovementLocked = false;
            XRJoystickMovement.SpeedOverride = 0f;
            XRJoystickMovement.SnapDegrees = 0f;
            XRJoystickMovement.JumpAllowed = true;
        }

        public void ApplyComfort()
        {
            XRJoystickMovement.SpeedOverride = TrainingComfort.Speed;
            XRJoystickMovement.SnapDegrees = TrainingComfort.TurnDegrees;
            XRJoystickMovement.JumpAllowed = false;
            TrainingComfort.ApplyVolume();
        }

        /// <summary>Shows a warning together with its sound (UI-01).</summary>
        public void Warn(string code, float seconds = 4f)
        {
            Toast(RuleCore.WarningCatalog.Text(code), seconds);
            WarningSound.Play(code);
        }

        public void Toast(string message, float seconds = 4f)
        {
            if (toast == null) return;
            toast.text = message;
            toastUntil = Time.unscaledTime + seconds;
        }

        private void Update()
        {
            bool paused = TrainingPause.IsPaused;
            XRJoystickMovement.MovementLocked = paused;
            if (paused && !wasPaused) pausedAt = Feet;
            if (!paused && wasPaused) ReturnTo(pausedAt);
            wasPaused = paused;

            bool vr = XRSettings.isDeviceActive && Head != null && Head.stereoEnabled;
            // The headset reports the real height a moment after the start; the highest value is standing.
            if (vr && !crouching) standingEye = Mathf.Clamp(Mathf.Max(standingEye, EyeHeight), 1.1f, 2f);

            if (!paused && TrainingInput.CrouchPressed) SetCrouch(!crouching);

            // Follow real steps inside the play area, so walls stop the head and not an empty spot beside it.
            if (body != null && vr)
            {
                Vector3 local = rig.InverseTransformPoint(Head.transform.position);
                body.center = new Vector3(local.x, body.center.y, local.z);
            }

            Target = paused ? null : FindTarget();
            if (hud == null) BuildHud();
            if (hud == null) return;
            bool onScreen = ScreenHud.Apply(hud, Head, HudSize, ScreenHud.Shared);
            if (!onScreen)
            {
                hud.transform.localPosition = new Vector3(0f, 0f, 1.3f);
                hud.transform.localRotation = Quaternion.identity;
                hud.transform.localScale = Vector3.one * 0.001f;
            }
            string wanted = Target != null ? Target.Prompt : "";
            if (wanted != shownPrompt)
            {
                shownPrompt = wanted;
                prompt.text = wanted.Length > 0 ? "[" + TrainingInput.UseLabel + "]  " + wanted : "";
            }
            if (Time.unscaledTime > toastUntil) toast.text = "";
            if (prompt.text != fittedPrompt) FitLine(prompt, promptBox, 565f);
            fittedPrompt = prompt.text;
            if (toast.text != fittedToast || onScreen != fittedOnScreen) FitLine(toast, toastBox, onScreen ? 60f : 205f); // clear of the view's middle
            fittedToast = toast.text;
            fittedOnScreen = onScreen;
            promptBox.SetActive(prompt.text.Length > 0);
            toastBox.SetActive(toast.text.Length > 0);
            hud.SetActive(!paused);
            UpdateVignette(paused);
        }

        /// <summary>Steps taken in the real room during a pause must not carry the trainee past a wall or a hazard.</summary>
        private void ReturnTo(Vector3 feet)
        {
            Vector3 moved = Vector3.ProjectOnPlane(feet - Feet, Vector3.up);
            if (moved.magnitude < 0.05f) return;
            if (body != null) body.enabled = false;
            rig.position += moved;
            if (body != null) body.enabled = true;
        }

        public void SetCrouch(bool low)
        {
            if (crouching == low || cameraOffset == null) return;
            crouching = low;
            Vector3 p = cameraOffset.localPosition;
            p.y = standingOffset - (low ? DesktopCrouchDrop : 0f);
            cameraOffset.localPosition = p;
        }

        private readonly RaycastHit[] hits = new RaycastHit[16];

        private StageInteractable FindTarget()
        {
            if (Head == null) return null;
            int count = Physics.RaycastNonAlloc(Head.transform.position, Head.transform.forward, hits, ReachMeters,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            StageInteractable best = null;
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                if (hits[i].distance >= nearest || hits[i].collider.transform.IsChildOf(rig)) continue;
                nearest = hits[i].distance;
                best = hits[i].collider.GetComponentInParent<StageInteractable>(); // null = something solid is in front
            }
            return best;
        }

        // ---------------------------------------------------------------- display

        private static readonly Vector2 HudSize = new Vector2(1200f, 900f);

        private void BuildHud()
        {
            if (Head == null) return;
            shownPrompt = "";
            fittedPrompt = fittedToast = null;
            hud = new GameObject("TrainingHud", typeof(RectTransform), typeof(Canvas));
            hud.transform.SetParent(Head.transform, false);
            Canvas canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 120;
            hud.GetComponent<RectTransform>().sizeDelta = HudSize;
            hudContent = ScreenHud.Content(hud.transform, HudSize);
            prompt = HudLine(565f, 28, out promptBox);
            toast = HudLine(205f, 30, out toastBox);

            var edge = new GameObject("ComfortVignette", typeof(RectTransform), typeof(Canvas));
            edge.transform.SetParent(Head.transform, false);
            edge.transform.localPosition = new Vector3(0f, 0f, 0.35f);
            edge.transform.localScale = Vector3.one * 0.001f;
            Canvas edgeCanvas = edge.GetComponent<Canvas>();
            edgeCanvas.renderMode = RenderMode.WorldSpace;
            edgeCanvas.sortingOrder = 90;
            edge.GetComponent<RectTransform>().sizeDelta = new Vector2(1400f, 1400f);
            RectTransform box = TrainingUiKit.Box(edge.transform, "Edge", 0, 0, 1400, 1400, new Color(0f, 0f, 0f, 0f), false);
            vignette = box.GetComponent<Image>();
            vignette.sprite = VignetteSprite();
        }

        private const float LineHeight = 62f, LineMargin = 28f, LongestLine = 1060f;

        private string shownPrompt = "", fittedPrompt, fittedToast;
        private bool fittedOnScreen;

        /// <summary>The box is only as big as its message, so it covers little of the room.</summary>
        private static void FitLine(Text line, GameObject box, float y)
        {
            float needed = Mathf.Ceil(line.preferredWidth) + 2f * LineMargin;
            float width = Mathf.Min(LongestLine, needed);
            bool wraps = needed > LongestLine;
            var size = new Vector2(width, wraps ? LineHeight * 1.7f : LineHeight);
            var rect = (RectTransform)box.transform;
            rect.sizeDelta = size;
            rect.anchoredPosition = new Vector2((HudSize.x - width) / 2f, -y);
            line.rectTransform.anchoredPosition = new Vector2(LineMargin - 4f, 0f);
            line.rectTransform.sizeDelta = new Vector2(width - 2f * LineMargin + 8f, size.y);
        }

        private Text HudLine(float y, int size, out GameObject box)
        {
            RectTransform strip = TrainingUiKit.Box(hudContent, "Line", 130, y, 940, LineHeight, TrainingUiKit.PanelColor);
            box = strip.gameObject;
            box.SetActive(false);
            return TrainingUiKit.Label(strip, "", 0, 0, 940, LineHeight, size, TrainingUiKit.TextMain, TextAnchor.MiddleCenter, true);
        }

        /// <summary>Darkens the edge of the view while the trainee is being moved or turned by the sticks (FR-05.03).</summary>
        private void UpdateVignette(bool paused)
        {
            if (vignette == null) return;
            float yaw = rig.eulerAngles.y;
            float dt = Mathf.Max(Time.deltaTime, 0.0001f);
            bool moving = Vector3.ProjectOnPlane(rig.position - lastPosition, Vector3.up).magnitude / dt > 0.2f ||
                          Mathf.Abs(Mathf.DeltaAngle(yaw, lastYaw)) > 1f;
            lastPosition = rig.position;
            lastYaw = yaw;
            float target = TrainingComfort.Vignette && moving && !paused ? 0.85f : 0f;
            Color c = vignette.color;
            c.a = Mathf.MoveTowards(c.a, target, dt * (target > c.a ? 8f : 3f));
            vignette.color = c;
            vignette.enabled = c.a > 0.01f;
        }

        private static Sprite vignetteSprite;

        private static Sprite VignetteSprite()
        {
            if (vignetteSprite != null) return vignetteSprite;
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "ComfortVignette" };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.28f, 0.55f, Mathf.Sqrt(dx * dx + dy * dy)));
                    pixels[y * size + x] = new Color32(0, 0, 0, (byte)(a * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            vignetteSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            return vignetteSprite;
        }
    }
}
