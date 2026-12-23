using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FireSafetyTraining
{
    [RequireComponent(typeof(XRGrabInteractable))]
    [DisallowMultipleComponent]
    public sealed class SprayControllerXRIAdapter : MonoBehaviour
    {
        [SerializeField] private SprayController sprayController;

        private XRGrabInteractable grabInteractable;

        private void Awake()
        {
            grabInteractable = GetComponent<XRGrabInteractable>();
            if (sprayController == null)
                sprayController = GetComponent<SprayController>();
        }

        private void OnEnable()
        {
            if (grabInteractable == null)
                grabInteractable = GetComponent<XRGrabInteractable>();

            grabInteractable.selectEntered.AddListener(OnSelectEntered);
            grabInteractable.selectExited.AddListener(OnSelectExited);
            grabInteractable.activated.AddListener(OnActivated);
            grabInteractable.deactivated.AddListener(OnDeactivated);
        }

        private void OnDisable()
        {
            if (grabInteractable != null)
            {
                grabInteractable.selectEntered.RemoveListener(OnSelectEntered);
                grabInteractable.selectExited.RemoveListener(OnSelectExited);
                grabInteractable.activated.RemoveListener(OnActivated);
                grabInteractable.deactivated.RemoveListener(OnDeactivated);
            }

            if (sprayController != null)
            {
                sprayController.SetSpraying(false);
                sprayController.SetHeld(false);
            }
        }

        private void OnSelectEntered(SelectEnterEventArgs args)
        {
            if (sprayController != null)
            {
                // In the proposal's training stage pulling the pin is PASS step 1, done by the trainee.
                if (!ProposalTrainingSession.IsRunning)
                    sprayController.PullPin();
                sprayController.SetHeld(true);
            }
        }

        private void OnSelectExited(SelectExitEventArgs args)
        {
            if (sprayController != null)
                sprayController.SetHeld(false);
        }

        private void OnActivated(ActivateEventArgs args)
        {
            if (sprayController != null)
                sprayController.SetSpraying(true);
        }

        private void OnDeactivated(DeactivateEventArgs args)
        {
            if (sprayController != null)
                sprayController.SetSpraying(false);
        }
    }
}
