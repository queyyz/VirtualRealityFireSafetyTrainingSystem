using UnityEngine;
using UnityEngine.InputSystem;

namespace FireSafetyTraining
{
    /// <summary>
    /// Buttons of the training program that the older scripts do not read. One place, so the help text, the
    /// prompts and the bindings stay in step.
    /// </summary>
    public static class TrainingInput
    {
        public const string UseLabel = "F / Trigger ซ้าย";
        public const string PauseLabel = "P / ปุ่มเมนูซ้าย";
        public const string EvacuateLabel = "X / ปุ่ม Y ซ้าย";
        public const string CrouchLabel = "Z / กดจอยขวา";

        private static InputAction click, use, pause, crouch, select, back, moveLeft, moveRight;
        private static Vector2 lastStick;
        private static int stickFrame = -1;
        private static Vector2Int stickStep;

        /// <summary>Tests press buttons through this instead of real devices.</summary>
        public static System.Func<string, bool> TestPressed;

        private static int useTakenFrame = -1;

        /// <summary>Call when a use press did something, so nothing else reacts to the same press.</summary>
        public static void TakeUse()
        {
            useTakenFrame = Time.frameCount;
        }

        private static int clickTakenFrame = -1;

        /// <summary>Call when a click did something, so nothing drawn under it reacts to the same click.</summary>
        public static void TakeClick()
        {
            clickTakenFrame = Time.frameCount;
        }

        /// <summary>True in the frame of the press, however short the click was.</summary>
        public static bool ClickPressed
        {
            get
            {
                if (click == null)
                {
                    click = Create("Training Click", InputActionType.Button, "Button", "<Mouse>/leftButton");
                    click.started += c => ClickPosition = ((Mouse)c.control.device).position.ReadValue();
                }
                return clickTakenFrame != Time.frameCount && click.WasPressedThisFrame();
            }
        }

        /// <summary>Where the pointer was at the press; it may have moved on before the frame that handles it.</summary>
        public static Vector2 ClickPosition { get; private set; }

        public static bool UsePressed => useTakenFrame != Time.frameCount && Down(ref use, "Use", "<Keyboard>/f", "<XRController>{LeftHand}/{TriggerButton}");
        public static bool PausePressed => Down(ref pause, "Pause", "<Keyboard>/p", "<Keyboard>/escape", "<XRController>{LeftHand}/{MenuButton}");
        public static bool CrouchPressed => Down(ref crouch, "Crouch", "<Keyboard>/z", "<XRController>{RightHand}/{Primary2DAxisClick}");
        public static bool SelectPressed => Down(ref select, "Select", "<Keyboard>/enter", "<Keyboard>/numpadEnter", "<XRController>{RightHand}/{PrimaryButton}", "<XRController>{RightHand}/{TriggerButton}");
        public static bool BackPressed => Down(ref back, "Back", "<Keyboard>/escape", "<XRController>{RightHand}/{SecondaryButton}");

        /// <summary>One menu step per push of an arrow key or either stick (x right, y down).</summary>
        public static Vector2Int MenuStep()
        {
            if (stickFrame == Time.frameCount) return stickStep;
            stickFrame = Time.frameCount;
            stickStep = Vector2Int.zero;

            if (moveLeft == null)
            {
                moveLeft = Create("Menu Left Stick", InputActionType.Value, "Vector2", "<XRController>{LeftHand}/{Primary2DAxis}");
                moveRight = Create("Menu Right Stick", InputActionType.Value, "Vector2", "<XRController>{RightHand}/{Primary2DAxis}");
            }
            Vector2 stick = moveLeft.ReadValue<Vector2>() + moveRight.ReadValue<Vector2>();
            if (Mathf.Abs(stick.x) > 0.6f && Mathf.Abs(lastStick.x) <= 0.6f) stickStep.x = stick.x > 0f ? 1 : -1;
            else if (Mathf.Abs(stick.y) > 0.6f && Mathf.Abs(lastStick.y) <= 0.6f) stickStep.y = stick.y > 0f ? -1 : 1;
            lastStick = stick;

            Keyboard k = Keyboard.current;
            if (k != null)
            {
                if (k.leftArrowKey.wasPressedThisFrame) stickStep.x = -1;
                if (k.rightArrowKey.wasPressedThisFrame) stickStep.x = 1;
                if (k.upArrowKey.wasPressedThisFrame) stickStep.y = -1;
                if (k.downArrowKey.wasPressedThisFrame) stickStep.y = 1;
            }
            return stickStep;
        }

        private static bool Down(ref InputAction action, string name, params string[] bindings)
        {
            if (TestPressed != null && TestPressed(name)) return true;
            if (action == null) action = Create("Training " + name, InputActionType.Button, "Button", bindings);
            return action.WasPressedThisFrame();
        }

        private static InputAction Create(string name, InputActionType type, string control, params string[] bindings)
        {
            var action = new InputAction(name, type, expectedControlType: control);
            foreach (string b in bindings) action.AddBinding(b);
            action.Enable();
            return action;
        }

        /// <summary>Editor play sessions without a domain reload must not keep actions of the last run.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            foreach (InputAction a in new[] { click, use, pause, crouch, select, back, moveLeft, moveRight }) a?.Dispose();
            click = use = pause = crouch = select = back = moveLeft = moveRight = null;
            TestPressed = null;
            stickFrame = -1;
            useTakenFrame = clickTakenFrame = -1;
            lastStick = Vector2.zero;
        }
    }
}
