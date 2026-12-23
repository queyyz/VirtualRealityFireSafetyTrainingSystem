using UnityEngine;
using UnityEngine.InputSystem;

namespace FireSafetyTraining.Testing
{
    public sealed class FireSprayKeyboardTest : MonoBehaviour
    {
        [SerializeField] private SprayController sprayController;
        [SerializeField] private FireSimulation fireSimulation;
        [SerializeField] private ScoreEvaluator scoreEvaluator;
        [SerializeField] private SessionResultsWorldSpaceUI resultsUI;
        [SerializeField] private Transform xrCamera;
        [SerializeField] private Transform xrOriginForKeyboardMovement;
        [SerializeField] private FireScenarioData scenarioData;
        [SerializeField, Range(0f, 100f)] private float resetFireIntensity = 100f;
        [SerializeField] private bool simulateHeldOnStart = true;
        [SerializeField, Min(0f)] private float defaultSafeDistanceMeters = 1.5f;
        [SerializeField, Min(0f)] private float keyboardMoveSpeedMetersPerSecond = 1f;

        private bool simulatedHeld;
        private bool aimTestConfirmed;
        private bool squeezeTestObserved;
        private bool sweepTestConfirmed;
        private bool hasDistanceReading;
        private float currentFireDistance;
        private bool currentlyAtSafeDistance;
        private string lastMessage = "Ready";

        private void Start()
        {
            simulatedHeld = simulateHeldOnStart;
            if (sprayController != null)
                sprayController.SetHeld(simulatedHeld);
        }

        private void Update()
        {
            Keyboard keyboard = Keyboard.current;
            UpdateDistanceReadout();
            if (keyboard == null)
                return;

            if (keyboard.pKey.wasPressedThisFrame && sprayController != null)
            {
                sprayController.PullPin();
                lastMessage = "Safety pin pulled";
            }

            if (keyboard.hKey.wasPressedThisFrame && sprayController != null)
            {
                simulatedHeld = !simulatedHeld;
                sprayController.SetHeld(simulatedHeld);
                lastMessage = simulatedHeld ? "Simulated: holding extinguisher" : "Simulated: extinguisher released";
            }

            if (keyboard.spaceKey.wasPressedThisFrame && sprayController != null)
            {
                sprayController.SetSpraying(true);
                lastMessage = "Spray input pressed";
            }

            if (keyboard.spaceKey.wasReleasedThisFrame && sprayController != null)
            {
                sprayController.SetSpraying(false);
                lastMessage = "Spray input released";
            }

            if (keyboard.rKey.wasPressedThisFrame && sprayController != null)
            {
                sprayController.Refill();
                if (fireSimulation != null)
                    fireSimulation.SetIntensity(resetFireIntensity);
                lastMessage = "Fire and suppressant reset";
            }

            if (keyboard.f1Key.wasPressedThisFrame)
            {
                if (sprayController != null && sprayController.IsPinPulled)
                {
                    aimTestConfirmed = !aimTestConfirmed;
                    ApplyManualPassTestResult();
                    lastMessage = aimTestConfirmed ? "Manual aim test confirmed" : "Manual aim test cleared";
                }
                else
                {
                    lastMessage = "Pull the pin before confirming the aim test";
                }
            }

            if (keyboard.f2Key.wasPressedThisFrame)
            {
                if (squeezeTestObserved)
                {
                    sweepTestConfirmed = !sweepTestConfirmed;
                    ApplyManualPassTestResult();
                    lastMessage = sweepTestConfirmed ? "Manual sweep test confirmed" : "Manual sweep test cleared";
                }
                else
                {
                    lastMessage = "Spray at a fire before confirming the sweep test";
                }
            }

            if (keyboard.nKey.wasPressedThisFrame && scoreEvaluator != null)
            {
                scoreEvaluator.StartSession();
                aimTestConfirmed = false;
                squeezeTestObserved = false;
                sweepTestConfirmed = false;
                ApplyManualPassTestResult();
                if (resultsUI != null)
                    resultsUI.HideSummary();
                lastMessage = "New scoring session started";
            }

            if (keyboard.eKey.wasPressedThisFrame && scoreEvaluator != null)
            {
                SessionSummary summary = scoreEvaluator.EndSession();
                string logPath = scoreEvaluator.SaveSessionLog();
                lastMessage = $"Session ended: {summary.score}/{summary.maxScore} ({summary.grade}); JSON: {logPath}";
                Debug.Log(lastMessage, scoreEvaluator);
            }

            if (keyboard.tKey.wasPressedThisFrame && scoreEvaluator != null && resultsUI != null)
            {
                resultsUI.ShowSummary(scoreEvaluator.GetSummary());
                lastMessage = "Session summary shown";
            }

            if (keyboard.yKey.wasPressedThisFrame && resultsUI != null)
            {
                resultsUI.HideSummary();
                lastMessage = "Session summary hidden";
            }

            if (sprayController != null && sprayController.IsSpraying)
            {
                squeezeTestObserved = true;
                ApplyManualPassTestResult();
            }

            UpdateKeyboardMovement(keyboard);
        }

        private void OnDisable()
        {
            if (sprayController != null)
                sprayController.SetSpraying(false);
        }

        private void OnGUI()
        {
            return;
            string fireReadout = fireSimulation != null
                ? $"Fire intensity: {fireSimulation.Intensity:0.0}"
                : "Fire intensity: not assigned";
            string controls = "P: pull pin | H: hold/release | Hold SPACE: spray | R: reset | N: new session | E: end/save | F1: confirm aim | F2: confirm sweep | W/A/S/D: move | T: show summary | Y: hide summary";
            GUI.Label(new Rect(16f, 16f, 1500f, 28f), controls);

            string extinguisherReadout = sprayController != null
                ? $"Suppressant: {sprayController.RemainingSuppressant:0.0}/{sprayController.MaxSuppressant:0.0} | Held: {simulatedHeld} | Pin pulled: {sprayController.IsPinPulled}"
                : "SprayController: not assigned";
            GUI.Label(new Rect(16f, 44f, 1200f, 24f), $"{fireReadout} | {extinguisherReadout}");

            bool pullComplete = sprayController != null && sprayController.IsPinPulled;
            bool squeezeComplete = squeezeTestObserved;
            bool passComplete = pullComplete && aimTestConfirmed && squeezeComplete && sweepTestConfirmed;
            GUI.Label(new Rect(16f, 68f, 1200f, 24f),
                $"PASS test (F1/F2 are manual confirmations): Pull {FormatStep(pullComplete)} | Aim {FormatStep(aimTestConfirmed)} | Squeeze {FormatStep(squeezeComplete)} | Sweep {FormatStep(sweepTestConfirmed)} | Overall {FormatStep(passComplete)}");

            string distanceReadout = hasDistanceReading
                ? $"Current camera-to-fire distance: {currentFireDistance:0.00} m | Required: {GetSafeDistanceMeters():0.00} m | Current status: {(currentlyAtSafeDistance ? "PASS" : "FAIL/TOO CLOSE")}"
                : "Current camera-to-fire distance: unavailable (assign XR Camera and Fire Simulation)";
            GUI.Label(new Rect(16f, 92f, 1200f, 24f), distanceReadout);
            GUI.Label(new Rect(16f, 116f, 1200f, 24f), lastMessage);
        }

        private void UpdateDistanceReadout()
        {
            hasDistanceReading = xrCamera != null && fireSimulation != null;
            if (!hasDistanceReading)
                return;

            currentFireDistance = Vector3.Distance(xrCamera.position, fireSimulation.transform.position);
            currentlyAtSafeDistance = currentFireDistance >= GetSafeDistanceMeters();
        }

        private float GetSafeDistanceMeters()
        {
            return scenarioData != null ? scenarioData.SafeDistanceMeters : defaultSafeDistanceMeters;
        }

        private void ApplyManualPassTestResult()
        {
            if (scoreEvaluator == null)
                return;

            bool pullComplete = sprayController != null && sprayController.IsPinPulled;
            bool passComplete = pullComplete && aimTestConfirmed && squeezeTestObserved && sweepTestConfirmed;
            scoreEvaluator.SetPassProcedureComplete(passComplete);
            scoreEvaluator.SetAimAccuracy(aimTestConfirmed ? 1f : 0f);
        }

        private void UpdateKeyboardMovement(Keyboard keyboard)
        {
            if (xrOriginForKeyboardMovement == null || xrCamera == null)
                return;

            Vector3 forward = Vector3.ProjectOnPlane(xrCamera.forward, Vector3.up).normalized;
            Vector3 right = Vector3.ProjectOnPlane(xrCamera.right, Vector3.up).normalized;
            Vector3 movement = Vector3.zero;

            if (keyboard.wKey.isPressed) movement += forward;
            if (keyboard.sKey.isPressed) movement -= forward;
            if (keyboard.dKey.isPressed) movement += right;
            if (keyboard.aKey.isPressed) movement -= right;

            if (movement.sqrMagnitude > 1f)
                movement.Normalize();

            xrOriginForKeyboardMovement.position += movement * (keyboardMoveSpeedMetersPerSecond * Time.deltaTime);
        }

        private static string FormatStep(bool complete)
        {
            return complete ? "DONE" : "PENDING";
        }

        private void OnValidate()
        {
            defaultSafeDistanceMeters = Mathf.Max(0f, defaultSafeDistanceMeters);
            keyboardMoveSpeedMetersPerSecond = Mathf.Max(0f, keyboardMoveSpeedMetersPerSecond);
        }
    }
  
}
