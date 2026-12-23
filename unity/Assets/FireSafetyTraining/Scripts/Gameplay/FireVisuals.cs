using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireSafetyTraining
{
    [DisallowMultipleComponent]
    public sealed class FireVisuals : MonoBehaviour
    {
        [Serializable]
        private sealed class ParticleIntensityBinding
        {
            public ParticleSystem particleSystem;
            public AnimationCurve intensityToSize = AnimationCurve.Linear(0f, 0f, 100f, 1f);
            public AnimationCurve intensityToEmissionRate = AnimationCurve.Linear(0f, 0f, 100f, 20f);
            public AnimationCurve intensityToOpacity = AnimationCurve.Linear(0f, 0f, 100f, 1f);

            [NonSerialized] public bool stoppedAtZero;
            [NonSerialized] public ParticleSystemRenderer particleRenderer;
            [NonSerialized] public ParticleSystem.MinMaxGradient originalStartColor;
            [NonSerialized] public bool hasOriginalStartColor;
            [NonSerialized] public GradientAlphaState gradientMin;
            [NonSerialized] public GradientAlphaState gradientMax;
            [NonSerialized] public GradientAlphaState randomGradient;
        }

        private sealed class GradientAlphaState
        {
            public Gradient gradient;
            public GradientColorKey[] colorKeys;
            public GradientAlphaKey[] originalAlphaKeys;
            public GradientAlphaKey[] workingAlphaKeys;

            public Gradient Build(float opacity)
            {
                for (int i = 0; i < originalAlphaKeys.Length; i++)
                {
                    GradientAlphaKey original = originalAlphaKeys[i];
                    workingAlphaKeys[i] = new GradientAlphaKey(original.alpha * opacity, original.time);
                }

                gradient.SetKeys(colorKeys, workingAlphaKeys);
                return gradient;
            }
        }

        [SerializeField] private FireSimulation fireSimulation;
        [SerializeField] private List<ParticleIntensityBinding> particleSystems = new List<ParticleIntensityBinding>();

        private float emissionSurgeMultiplier = 1f;
        private float emissionSurgeEndTime;

        private void Awake()
        {
            if (fireSimulation == null)
                fireSimulation = GetComponent<FireSimulation>();

            if (particleSystems == null)
                return;

            foreach (ParticleIntensityBinding binding in particleSystems)
            {
                if (binding == null || binding.particleSystem == null)
                    continue;

                binding.particleRenderer = binding.particleSystem.GetComponent<ParticleSystemRenderer>();
                binding.originalStartColor = binding.particleSystem.main.startColor;
                binding.hasOriginalStartColor = true;
                CacheOriginalGradients(binding, binding.originalStartColor);
            }
        }

        private void OnEnable()
        {
            UpdateVisuals();
        }

        private void Update()
        {
            UpdateVisuals();
        }

        /// <summary>Temporarily multiplies emission without stacking repeated calls.</summary>
        public void PlayEmissionSurge(float multiplier, float duration)
        {
            if (multiplier <= 1f || duration <= 0f)
                return;

            float now = Time.timeSinceLevelLoad;
            emissionSurgeMultiplier = Mathf.Max(emissionSurgeMultiplier, multiplier);
            emissionSurgeEndTime = Mathf.Max(emissionSurgeEndTime, now + duration);
        }

        private void UpdateVisuals()
        {
            if (fireSimulation == null || particleSystems == null)
                return;

            float now = Time.timeSinceLevelLoad;
            if (emissionSurgeMultiplier > 1f && now >= emissionSurgeEndTime)
                emissionSurgeMultiplier = 1f;

            float intensity = Mathf.Clamp(fireSimulation.Intensity, 0f, 100f);
            bool fireIsOut = intensity <= 0f;

            foreach (ParticleIntensityBinding binding in particleSystems)
            {
                if (binding == null || binding.particleSystem == null)
                    continue;

                ParticleSystem system = binding.particleSystem;
                if (fireIsOut)
                {
                    StopAndDisableWhenEmpty(binding, system);
                    continue;
                }

                binding.stoppedAtZero = false;
                if (binding.particleRenderer != null && !binding.particleRenderer.enabled)
                    binding.particleRenderer.enabled = true;

                ParticleSystem.MainModule main = system.main;
                main.startSizeMultiplier = Mathf.Max(0f, Evaluate(binding.intensityToSize, intensity, 1f));

                float baseEmission = Mathf.Max(0f, Evaluate(binding.intensityToEmissionRate, intensity, 0f));
                ParticleSystem.EmissionModule emission = system.emission;
                emission.rateOverTime = baseEmission * emissionSurgeMultiplier;

                float opacity = Mathf.Clamp01(Evaluate(binding.intensityToOpacity, intensity, 1f));
                ApplyOpacity(binding, main, opacity);

                if (!system.isPlaying)
                    system.Play(false);
            }
        }

        private void OnDisable()
        {
            emissionSurgeMultiplier = 1f;
            emissionSurgeEndTime = 0f;

            if (particleSystems == null)
                return;

            float intensity = fireSimulation != null ? Mathf.Clamp(fireSimulation.Intensity, 0f, 100f) : 100f;
            foreach (ParticleIntensityBinding binding in particleSystems)
            {
                if (binding == null || binding.particleSystem == null)
                    continue;

                if (binding.hasOriginalStartColor)
                {
                    ParticleSystem.MainModule main = binding.particleSystem.main;
                    main.startColor = binding.originalStartColor;
                }

                ParticleSystem.EmissionModule emission = binding.particleSystem.emission;
                emission.rateOverTime = Mathf.Max(0f, Evaluate(binding.intensityToEmissionRate, intensity, 0f));
            }
        }

        private static void CacheOriginalGradients(ParticleIntensityBinding binding, ParticleSystem.MinMaxGradient original)
        {
            switch (original.mode)
            {
                case ParticleSystemGradientMode.Gradient:
                    binding.gradientMin = CreateGradientState(original.gradient);
                    break;
                case ParticleSystemGradientMode.TwoGradients:
                    binding.gradientMin = CreateGradientState(original.gradientMin);
                    binding.gradientMax = CreateGradientState(original.gradientMax);
                    break;
                case ParticleSystemGradientMode.RandomColor:
                    binding.randomGradient = CreateGradientState(original.gradient);
                    break;
            }
        }

        private static GradientAlphaState CreateGradientState(Gradient source)
        {
            if (source == null)
                return null;

            GradientAlphaKey[] alphaKeys = source.alphaKeys;
            Gradient clone = new Gradient
            {
                mode = source.mode
            };
            var state = new GradientAlphaState
            {
                gradient = clone,
                colorKeys = source.colorKeys,
                originalAlphaKeys = alphaKeys,
                workingAlphaKeys = new GradientAlphaKey[alphaKeys.Length]
            };
            Array.Copy(alphaKeys, state.workingAlphaKeys, alphaKeys.Length);
            clone.SetKeys(state.colorKeys, state.workingAlphaKeys);
            return state;
        }

        private static void ApplyOpacity(ParticleIntensityBinding binding, ParticleSystem.MainModule main, float opacity)
        {
            ParticleSystem.MinMaxGradient original = binding.originalStartColor;
            switch (original.mode)
            {
                case ParticleSystemGradientMode.TwoColors:
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        WithScaledAlpha(original.colorMin, opacity),
                        WithScaledAlpha(original.colorMax, opacity));
                    break;
                case ParticleSystemGradientMode.Gradient:
                    if (binding.gradientMin != null)
                        main.startColor = new ParticleSystem.MinMaxGradient(binding.gradientMin.Build(opacity));
                    break;
                case ParticleSystemGradientMode.TwoGradients:
                    if (binding.gradientMin != null && binding.gradientMax != null)
                        main.startColor = new ParticleSystem.MinMaxGradient(
                            binding.gradientMin.Build(opacity),
                            binding.gradientMax.Build(opacity));
                    break;
                case ParticleSystemGradientMode.RandomColor:
                    if (binding.randomGradient != null)
                    {
                        ParticleSystem.MinMaxGradient randomColor =
                            new ParticleSystem.MinMaxGradient(binding.randomGradient.Build(opacity));
                        randomColor.mode = ParticleSystemGradientMode.RandomColor;
                        main.startColor = randomColor;
                    }
                    break;
                default:
                    main.startColor = new ParticleSystem.MinMaxGradient(
                        WithScaledAlpha(original.color, opacity));
                    break;
            }
        }

        private static Color WithScaledAlpha(Color color, float opacity)
        {
            color.a *= opacity;
            return color;
        }

        private static float Evaluate(AnimationCurve curve, float intensity, float fallback)
        {
            return curve != null && curve.length > 0 ? curve.Evaluate(intensity) : fallback;
        }

        private static void StopAndDisableWhenEmpty(ParticleIntensityBinding binding, ParticleSystem system)
        {
            if (!binding.stoppedAtZero)
            {
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                binding.stoppedAtZero = true;
            }

            if (!system.IsAlive(false) && binding.particleRenderer != null)
                binding.particleRenderer.enabled = false;
        }
    }
}
