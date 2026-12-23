using System;
using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class FireSimulation : MonoBehaviour
    {
        [SerializeField, Range(0f, 100f)] private float intensity = 100f;

        private float startingIntensity = 100f;
        private bool extinguished = false;
        private Renderer[] fallbackRenderers = Array.Empty<Renderer>();
        private bool[] fallbackRendererEnabledStates = Array.Empty<bool>();
        private ParticleSystem[] fallbackParticleSystems = Array.Empty<ParticleSystem>();
        private bool[] fallbackParticlePlayingStates = Array.Empty<bool>();

        public float Intensity => intensity;
        public bool IsExtinguished => intensity <= 0f;

        public event Action<FireSimulation> Extinguished;

        private void Awake()
        {
            startingIntensity = intensity;
            CacheFallbackVisuals();
            extinguished = intensity <= 0f;
            FireTarget fireTarget = GetComponent<FireTarget>();
            if (extinguished && (fireTarget == null || !fireTarget.HasVisual))
                SetFallbackVisualsActive(false);
        }

        private void Start()
        {
            // A copy of the project without the bought fire effect still has to show the fire.
            if (!HasOwnEffect()) gameObject.AddComponent<PlainFire>();
        }

        // Particles of a fire nested below this one are not its own. While the fire burns, a switched-off effect does not show it.
        private bool HasOwnEffect()
        {
            if (GetComponentInChildren<Camera>(true) != null) return true; // the sandbox scene has a FireSimulation on the player: no flames there
            foreach (ParticleSystem particles in GetComponentsInChildren<ParticleSystem>(true))
            {
                if (particles.GetComponentInParent<FireSimulation>(true) != this) continue;
                if (IsExtinguished || particles.gameObject.activeInHierarchy) return true;
            }
            return false;
        }

        public void SetIntensity(float value)
        {
            float previousIntensity = intensity;
            intensity = Mathf.Clamp(value, 0f, 100f);
            UpdateExtinguishedState(previousIntensity);
        }

        public void IncreaseIntensity(float amount)
        {
            if (amount <= 0f) return;
            SetIntensity(intensity + amount);
        }

        public void DecreaseIntensity(float amount)
        {
            if (amount <= 0f) return;
            SetIntensity(intensity - amount);
        }

        private void UpdateExtinguishedState(float previousIntensity)
        {
            bool isNowExtinguished = intensity <= 0f;
            bool justRelit = !isNowExtinguished && extinguished;
            bool justExtinguished = isNowExtinguished && previousIntensity > 0f && !extinguished;
            if (justExtinguished)
            {
                Extinguished?.Invoke(this);
                ExtinguishNestedFires();
            }
            else if (justRelit)
            {
                FireTarget fireTarget = GetComponent<FireTarget>();
                if (fireTarget != null)
                    fireTarget.RestoreAfterRelight();
                else
                    SetFallbackVisualsActive(true);

                RestoreNestedFires();
            }

            // Legacy fires in SampleScene have FireSimulation and FireTypeTag but no
            // FireTarget component to hide their renderers/particles when intensity
            // reaches zero. Keep those visuals in sync with the simulation as well.
            FireTarget target = GetComponent<FireTarget>();
            if ((target == null || !target.HasVisual) && isNowExtinguished != extinguished)
                SetFallbackVisualsActive(!isNowExtinguished);

            extinguished = isNowExtinguished;
        }

        private void ExtinguishNestedFires()
        {
            FireSimulation[] nestedFires = GetComponentsInChildren<FireSimulation>(true);
            foreach (FireSimulation nestedFire in nestedFires)
            {
                if (nestedFire == null || nestedFire == this || nestedFire.IsExtinguished)
                    continue;

                nestedFire.SetIntensity(0f);
            }
        }

        private void RestoreNestedFires()
        {
            FireSimulation[] nestedFires = GetComponentsInChildren<FireSimulation>(true);
            foreach (FireSimulation nestedFire in nestedFires)
            {
                if (nestedFire == null || nestedFire == this)
                    continue;

                nestedFire.SetIntensity(nestedFire.startingIntensity);
            }
        }

        private void CacheFallbackVisuals()
        {
            fallbackRenderers = GetComponentsInChildren<Renderer>(true);
            fallbackRendererEnabledStates = new bool[fallbackRenderers.Length];
            for (int i = 0; i < fallbackRenderers.Length; i++)
                fallbackRendererEnabledStates[i] = fallbackRenderers[i] != null && fallbackRenderers[i].enabled;

            fallbackParticleSystems = GetComponentsInChildren<ParticleSystem>(true);
            fallbackParticlePlayingStates = new bool[fallbackParticleSystems.Length];
            for (int i = 0; i < fallbackParticleSystems.Length; i++)
                fallbackParticlePlayingStates[i] = fallbackParticleSystems[i] != null && fallbackParticleSystems[i].isPlaying;
        }

        private void SetFallbackVisualsActive(bool active)
        {
            for (int i = 0; i < fallbackRenderers.Length; i++)
            {
                Renderer visual = fallbackRenderers[i];
                if (visual != null)
                    visual.enabled = active && fallbackRendererEnabledStates[i];
            }

            for (int i = 0; i < fallbackParticleSystems.Length; i++)
            {
                ParticleSystem particles = fallbackParticleSystems[i];
                if (particles == null)
                    continue;

                if (!active)
                    particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                else if (fallbackParticlePlayingStates[i] && !particles.isPlaying)
                    particles.Play(true);
            }
        }

        private void OnValidate()
        {
            intensity = Mathf.Clamp(intensity, 0f, 100f);
            extinguished = intensity <= 0f;
        }
    }
}
