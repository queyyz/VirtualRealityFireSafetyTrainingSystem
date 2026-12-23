using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using UnityEngine.SceneManagement;
using Unity.XR.CoreUtils;

namespace FireSafetyTraining
{
    /// <summary>Switches the desktop Game view between first-person and an elevated follow camera.</summary>
    public sealed class ThirdPersonCameraToggle : MonoBehaviour
    {
        [SerializeField] private Key toggleKey = Key.C;
        [SerializeField] private Vector3 cameraOffset = new Vector3(0f, 3.2f, -5.5f);
        [SerializeField] private Vector3 lookTargetOffset = new Vector3(0f, 1.1f, 1.5f);
        [SerializeField, Min(0f)] private float followSharpness = 8f;

        private Camera firstPersonCamera;
        private Camera thirdPersonCamera;
        private Transform followTarget;
        private bool thirdPersonActive;

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void Start()
        {
            RefreshSceneReferences();
            if (firstPersonCamera == null)
                Debug.LogWarning("ThirdPersonCameraToggle: no MainCamera was found.", this);
            if (followTarget == null)
                Debug.LogWarning("ThirdPersonCameraToggle: no player or XR Origin was found to follow.", this);
        }

        private void Update()
        {
            if (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
                SetThirdPerson(!thirdPersonActive);
        }

        private void LateUpdate()
        {
            if (!thirdPersonActive || thirdPersonCamera == null || followTarget == null)
                return;

            Quaternion playerYaw = Quaternion.Euler(0f, followTarget.eulerAngles.y, 0f);
            Vector3 desiredPosition = followTarget.position + playerYaw * cameraOffset;
            Vector3 lookPosition = followTarget.position + playerYaw * lookTargetOffset;
            float blend = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
            Transform cameraTransform = thirdPersonCamera.transform;
            cameraTransform.position = Vector3.Lerp(cameraTransform.position, desiredPosition, blend);
            Quaternion desiredRotation = Quaternion.LookRotation(lookPosition - cameraTransform.position, Vector3.up);
            cameraTransform.rotation = Quaternion.Slerp(cameraTransform.rotation, desiredRotation, blend);
        }

        private void SetThirdPerson(bool enabled)
        {
            if (enabled == thirdPersonActive)
                return;

            if (firstPersonCamera == null || followTarget == null)
            {
                TrainingScoreboard.SetStatus("Third-person camera unavailable: player camera/target not found.");
                return;
            }

            if (enabled && firstPersonCamera.stereoEnabled && XRSettings.isDeviceActive)
            {
                TrainingScoreboard.SetStatus("Third-person camera toggle is for desktop view; keep the VR headset view active.");
                return;
            }

            if (enabled)
            {
                var cameraObject = new GameObject("ThirdPersonTrainingCamera");
                thirdPersonCamera = cameraObject.AddComponent<Camera>();
                thirdPersonCamera.CopyFrom(firstPersonCamera);
                thirdPersonCamera.enabled = true;
                thirdPersonCamera.tag = "MainCamera";
                firstPersonCamera.tag = "Untagged";
                firstPersonCamera.enabled = false;
                thirdPersonActive = true;
                LateUpdate();
                TrainingScoreboard.SetStatus("Third-person high view | Press C to return to first-person.");
                return;
            }

            thirdPersonActive = false;
            if (thirdPersonCamera != null)
            {
                thirdPersonCamera.enabled = false;
                Destroy(thirdPersonCamera.gameObject);
                thirdPersonCamera = null;
            }
            firstPersonCamera.tag = "MainCamera";
            firstPersonCamera.enabled = true;
            TrainingScoreboard.SetStatus("First-person view | Press C for third-person high view.");
        }

        private Transform FindFollowTarget()
        {
            FirstPersonController desktopPlayer = FindObjectOfType<FirstPersonController>();
            if (desktopPlayer != null)
                return desktopPlayer.transform;

            XROrigin xrOrigin = FindObjectOfType<XROrigin>();
            if (xrOrigin != null)
                return xrOrigin.transform;

            return firstPersonCamera != null ? firstPersonCamera.transform : null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (thirdPersonCamera != null)
                Destroy(thirdPersonCamera.gameObject);
            thirdPersonCamera = null;
            thirdPersonActive = false;
            RefreshSceneReferences();
        }

        private void RefreshSceneReferences()
        {
            firstPersonCamera = Camera.main;
            followTarget = FindFollowTarget();
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (thirdPersonActive && firstPersonCamera != null)
            {
                firstPersonCamera.tag = "MainCamera";
                firstPersonCamera.enabled = true;
            }
            if (thirdPersonCamera != null)
                Destroy(thirdPersonCamera.gameObject);
            thirdPersonCamera = null;
            thirdPersonActive = false;
        }
    }
}
