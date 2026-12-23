using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

/// <summary>
/// Moves an XR Origin with the left stick and turns with the right stick.
/// VR: left stick moves, right stick turns/looks, and either stick click jumps.
/// Editor fallback: WASD move, jumpKey jump,
/// hold right mouse button to look around.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public sealed class XRJoystickMovement : MonoBehaviour
{
    /// <summary>Set by the training program (FR-05.03). The defaults leave the free-play scenes as they were.</summary>
    public static bool MovementLocked
    {
        get => movementLocked || FireSafetyTraining.TrainingPause.IsPaused; // the sticks also work the menus
        set => movementLocked = value;
    }
    private static bool movementLocked;
    public static float SpeedOverride;
    public static float SnapDegrees;
    public static bool JumpAllowed = true;

    [SerializeField, Min(0f)] private float moveSpeed = 2.2f;
    [SerializeField] private float gravity = -9.81f;
    [SerializeField, Min(0f)] private float jumpHeight = 0.5f;
    [SerializeField, Min(0f)] private float turnSpeed = 120f;
    [SerializeField, Min(0f)] private float lookSpeed = 80f;
    [SerializeField] private Transform head;
    [SerializeField] private bool editorKeyboardFallback = true;
    [SerializeField] private Key jumpKey = Key.LeftShift;
    [SerializeField, Min(0f)] private float mouseSensitivity = 0.15f;

    private CharacterController characterController;
    private float verticalSpeed;
    private bool jumpButtonWasDown;
    private float pitch;
    private Vector2 rightStick;
    private bool snapReady = true;
    private Quaternion trackedRotation = Quaternion.identity;
    private Quaternion writtenRotation = new Quaternion(0f, 0f, 0f, 0f);

    // Keyboard and mouse stand in for the headset in the Editor and in a desktop build without one.
    private bool KeyboardFallback => editorKeyboardFallback && (Application.isEditor || !XRSettings.isDeviceActive);
    private InputAction leftMoveAction;
    private InputAction rightLookAction;
    private InputAction leftStickClickAction;
    private InputAction rightStickClickAction;

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
        if (head == null)
            head = GetComponentInChildren<Camera>()?.transform;

        leftMoveAction = CreateAction("XR Left Stick Move", "<XRController>{LeftHand}/{Primary2DAxis}", "Vector2");
        rightLookAction = CreateAction("XR Right Stick Look", "<XRController>{RightHand}/{Primary2DAxis}", "Vector2");
        leftStickClickAction = CreateAction("XR Left Stick Click Jump", "<XRController>{LeftHand}/{Primary2DAxisClick}", "Button");
        rightStickClickAction = CreateAction("XR Right Stick Click Jump", "<XRController>{RightHand}/{Primary2DAxisClick}", "Button");
    }

    private void OnEnable()
    {
        leftMoveAction?.Enable();
        rightLookAction?.Enable();
        leftStickClickAction?.Enable();
        rightStickClickAction?.Enable();
    }

    private void OnDisable()
    {
        leftMoveAction?.Disable();
        rightLookAction?.Disable();
        leftStickClickAction?.Disable();
        rightStickClickAction?.Disable();
    }

    private void OnDestroy()
    {
        leftMoveAction?.Dispose();
        rightLookAction?.Dispose();
        leftStickClickAction?.Dispose();
        rightStickClickAction?.Dispose();
    }

    private static InputAction CreateAction(string name, string binding, string expectedControl)
    {
        InputActionType type = expectedControl == "Button" ? InputActionType.Button : InputActionType.Value;
        var action = new InputAction(name, type, expectedControlType: expectedControl);
        action.AddBinding(binding);
        return action;
    }

    private void Update()
    {
        if (characterController == null || !characterController.enabled)
            return;

        UpdateMouseLook();

        Vector2 input = leftMoveAction != null && leftMoveAction.enabled
            ? leftMoveAction.ReadValue<Vector2>()
            : Vector2.zero;
        if (input.sqrMagnitude < 0.01f && KeyboardFallback)
            input = ReadKeyboardMove();

        input = Vector2.ClampMagnitude(input, 1f);
        if (MovementLocked) input = Vector2.zero;
        Transform directionSource = head != null ? head : transform;
        Vector3 forward = Vector3.ProjectOnPlane(directionSource.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(directionSource.right, Vector3.up).normalized;
        Vector3 velocity = (forward * input.y + right * input.x) * (SpeedOverride > 0f ? SpeedOverride : moveSpeed);

        bool grounded = characterController.isGrounded;
        if (grounded && verticalSpeed < 0f)
            verticalSpeed = -2f;

        if (grounded && ConsumeJumpPress() && JumpAllowed && !MovementLocked)
            verticalSpeed = Mathf.Sqrt(jumpHeight * -2f * gravity);

        verticalSpeed += gravity * Time.deltaTime;

        velocity.y = verticalSpeed;
        characterController.Move(velocity * Time.deltaTime);

        rightStick = rightLookAction != null && rightLookAction.enabled
            ? rightLookAction.ReadValue<Vector2>()
            : Vector2.zero;
        if (MovementLocked)
        {
            // A stick still pushed from working a menu must come back to the middle before it turns the view.
            snapReady = Mathf.Abs(rightStick.x) < 0.3f;
            rightStick = Vector2.zero;
        }
        float yaw = SnapDegrees > 0f ? SnapTurn() : rightStick.x * turnSpeed * Time.deltaTime;
        if (Mathf.Abs(yaw) > 0.001f)
        {
            Vector3 pivot = head != null ? head.position : transform.position;
            transform.RotateAround(pivot, Vector3.up, yaw);
        }
    }

    private void LateUpdate()
    {
        // Apply pitch after XR tracking updates the camera rotation this frame.
        if (head == null)
            return;

        if (SnapDegrees <= 0f && Mathf.Abs(rightStick.y) >= 0.01f)
            pitch = Mathf.Clamp(pitch - rightStick.y * lookSpeed * Time.deltaTime, -80f, 80f);

        // Without tracking nothing resets the head each frame: keep the last tracked rotation, or the pitch
        // would be added again and again and the view would keep turning.
        if (!head.localRotation.Equals(writtenRotation))
            trackedRotation = head.localRotation;
        head.localRotation = Quaternion.AngleAxis(pitch, Vector3.right) * trackedRotation;
        writtenRotation = head.localRotation;
    }

    // One turn per push of the right stick (or Q / E); the stick must come back to the middle first.
    private float SnapTurn()
    {
        float direction = 0f;
        if (MovementLocked)
            return 0f;
        if (Mathf.Abs(rightStick.x) < 0.3f)
            snapReady = true;
        else if (snapReady && Mathf.Abs(rightStick.x) > 0.7f)
        {
            snapReady = false;
            direction = Mathf.Sign(rightStick.x);
        }

        Keyboard keyboard = Keyboard.current;
        if (KeyboardFallback && !MovementLocked && keyboard != null)
        {
            if (keyboard.qKey.wasPressedThisFrame) direction = -1f;
            if (keyboard.eKey.wasPressedThisFrame) direction = 1f;
        }
        return direction * SnapDegrees;
    }

    // Editor only: hold right mouse button and move the mouse to look around.
    private void UpdateMouseLook()
    {
        if (!KeyboardFallback || MovementLocked)
            return;

        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.rightButton.isPressed)
            return;

        Vector2 delta = mouse.delta.ReadValue() * mouseSensitivity;
        transform.Rotate(0f, delta.x, 0f, Space.World);

        if (head != null)
        {
            pitch = Mathf.Clamp(pitch - delta.y, -80f, 80f); // shown by LateUpdate
        }
    }

    // True only on the frame the jump input goes down (no holding to bunny-hop).
    private bool ConsumeJumpPress()
    {
        bool down = IsJumpDown();
        bool pressed = down && !jumpButtonWasDown;
        jumpButtonWasDown = down;
        return pressed;
    }

    private bool IsJumpDown()
    {
        // Grip buttons refill the selected extinguisher; use stick clicks to jump.
        if ((rightStickClickAction != null && rightStickClickAction.enabled && rightStickClickAction.IsPressed()) ||
            (leftStickClickAction != null && leftStickClickAction.enabled && leftStickClickAction.IsPressed()))
            return true;

        Keyboard keyboard = Keyboard.current;
        return KeyboardFallback && keyboard != null && keyboard[jumpKey].isPressed;
    }

    private static Vector2 ReadKeyboardMove()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return Vector2.zero;

        float x = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);
        float y = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
    }

}
