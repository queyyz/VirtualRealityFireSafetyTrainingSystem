using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class FireHazardEffect : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private FireTypeTag fireTypeTag;
        [SerializeField] private FireVisuals fireVisuals;
        [SerializeField] private SprayController sprayController;
        [SerializeField] private XRGrabInteractable extinguisherInteractable;
        [SerializeField] private AudioSource audioSource;

        [Header("Dangerous feedback")]
        [SerializeField] private AudioClip dangerousAudioClip;
        [SerializeField, Range(0f, 1f)] private float dangerousAudioVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float dangerousHapticAmplitude = 0.65f;
        [SerializeField, Min(0f)] private float dangerousHapticDuration = 0.25f;
        [SerializeField, Min(1f)] private float dangerousEmissionMultiplier = 2.5f;
        [SerializeField, Min(0f)] private float dangerousEmissionDuration = 0.4f;

        [Header("Ineffective feedback")]
        [SerializeField] private AudioClip ineffectiveAudioClip;
        [SerializeField, Range(0f, 1f)] private float ineffectiveAudioVolume = 0.25f;
        [SerializeField, Range(0f, 1f)] private float ineffectiveHapticAmplitude = 0.15f;
        [SerializeField, Min(0f)] private float ineffectiveHapticDuration = 0.1f;

        private bool dangerousFeedbackPlayedForCurrentSpray;

        private void Awake()
        {
            if (fireTypeTag == null)
                fireTypeTag = GetComponent<FireTypeTag>();
            if (fireVisuals == null)
                fireVisuals = GetComponent<FireVisuals>();
        }

        private void OnEnable()
        {
            if (sprayController == null)
                return;

            sprayController.DangerousUseDetected += OnDangerousUseDetected;
            sprayController.SpraySessionEnded += OnSpraySessionEnded;
            sprayController.SprayActivityChanged += OnSprayActivityChanged;
        }

        private void OnDisable()
        {
            if (sprayController == null)
                return;

            sprayController.DangerousUseDetected -= OnDangerousUseDetected;
            sprayController.SpraySessionEnded -= OnSpraySessionEnded;
            sprayController.SprayActivityChanged -= OnSprayActivityChanged;
        }

        private void OnDangerousUseDetected(FireType fireType, ExtinguisherType extinguisherType, float time)
        {
            if (fireTypeTag == null || fireTypeTag.Type != fireType || dangerousFeedbackPlayedForCurrentSpray)
                return;

            dangerousFeedbackPlayedForCurrentSpray = true;
            if (fireVisuals != null)
                fireVisuals.PlayEmissionSurge(dangerousEmissionMultiplier, dangerousEmissionDuration);

            PlaySound(dangerousAudioClip, dangerousAudioVolume);
            PlayHaptic(dangerousHapticAmplitude, dangerousHapticDuration);
        }

        private void OnSpraySessionEnded(SprayController.SpraySessionSummary summary)
        {
            if (summary == null || !summary.hasCompatibilityResult ||
                summary.compatibilityResult != CompatibilityResult.Ineffective ||
                fireTypeTag == null || fireTypeTag.Type != summary.fireType)
                return;

            PlaySound(ineffectiveAudioClip, ineffectiveAudioVolume);
            PlayHaptic(ineffectiveHapticAmplitude, ineffectiveHapticDuration);
        }

        private void OnSprayActivityChanged(SprayController controller, bool spraying, float time)
        {
            if (!spraying)
                dangerousFeedbackPlayedForCurrentSpray = false;
        }

        private void PlaySound(AudioClip clip, float volume)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private void PlayHaptic(float amplitude, float duration)
        {
            if (extinguisherInteractable == null || duration <= 0f)
                return;

            XRBaseInputInteractor holdingInteractor =
                extinguisherInteractable.firstInteractorSelecting as XRBaseInputInteractor;
            if (holdingInteractor != null)
                holdingInteractor.SendHapticImpulse(Mathf.Clamp01(amplitude), duration);
        }
    }
}
