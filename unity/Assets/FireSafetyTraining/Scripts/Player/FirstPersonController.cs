using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public sealed class FirstPersonController : MonoBehaviour
{
    [SerializeField] private float walkSpeed = 6f;
    [SerializeField] private float runSpeed = 10f;
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -24f;
    [SerializeField] private float mouseSensitivity = 2f;

    private CharacterController controller;
    private Transform playerCamera;
    private float verticalVelocity;
    private float pitch;
    private float yaw;
    private bool cameraIsPlayer;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        if (controller == null)
            controller = gameObject.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.35f;

        var existingCamera = GetComponentInChildren<Camera>();
        if (existingCamera != null)
        {
            playerCamera = existingCamera.transform;
            cameraIsPlayer = playerCamera == transform;
            yaw = transform.eulerAngles.y;
            pitch = NormalizeAngle(transform.eulerAngles.x);
        }
        else
        {
            var cameraObject = new GameObject("First Person Camera");
            cameraObject.tag = "MainCamera";
            playerCamera = cameraObject.transform;
            playerCamera.SetParent(transform, false);
            playerCamera.localPosition = new Vector3(0f, 1.6f, 0f);
            cameraObject.AddComponent<Camera>();
            cameraObject.AddComponent<AudioListener>();
        }

        // When this component is placed directly on a camera, its transform is
        // the player's eye level rather than the character's feet.
        controller.center = cameraIsPlayer ? new Vector3(0f, -0.7f, 0f) : new Vector3(0f, 0.9f, 0f);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        Look();
        Move();

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
        else if (Input.GetMouseButtonDown(0))
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Look()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;

        float mouseX = Input.GetAxisRaw("Mouse X") * mouseSensitivity;
        pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * mouseSensitivity, -85f, 85f);
        if (cameraIsPlayer)
        {
            yaw += mouseX;
            transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
        }
        else
        {
            transform.Rotate(Vector3.up * mouseX);
            playerCamera.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }
    }

    private void Move()
    {
        if (controller.isGrounded)
        {
            verticalVelocity = -2f;
            if (Input.GetButtonDown("Jump"))
                verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        var movement = (transform.right * Input.GetAxisRaw("Horizontal") + forward * Input.GetAxisRaw("Vertical")).normalized;
        float speed = Input.GetKey(KeyCode.LeftShift) ? runSpeed : walkSpeed;
        controller.Move((movement * speed + Vector3.up * verticalVelocity) * Time.deltaTime);
    }

    private static float NormalizeAngle(float angle) => angle > 180f ? angle - 360f : angle;
}
