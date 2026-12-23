using System;
using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>Something the trainee can use by looking at it from close by: doors, alarm, lift button, lesson stands.</summary>
    public sealed class StageInteractable : MonoBehaviour
    {
        public string ObjectId;
        public string Prompt;
        public Action Used;

        public static StageInteractable Add(GameObject target, string id, string prompt)
        {
            var item = target.AddComponent<StageInteractable>();
            item.ObjectId = id;
            item.Prompt = prompt;
            return item;
        }
    }

    /// <summary>A box-shaped area with a name for the log.</summary>
    public struct StageZone
    {
        public string Id;
        private Bounds bounds;

        public StageZone(string id, Vector3 min, Vector3 max)
        {
            Id = id;
            bounds = new Bounds();
            bounds.SetMinMax(min, max);
        }

        public bool Exists => !string.IsNullOrEmpty(Id);
        public Vector3 Center => bounds.center;
        public bool Contains(Vector3 point) => Exists && bounds.Contains(point);
    }

    /// <summary>A hinged door.</summary>
    public sealed class StageDoor : MonoBehaviour
    {
        private const float OpenAngle = 95f;
        private float current;
        private Quaternion closedRotation;

        public bool IsOpen { get; private set; }
        public StageInteractable Interactable { get; private set; }

        public static StageDoor Create(string id, string prompt, Transform parent, Vector3 hinge, Vector3 along, float width, float height, Color color, string model = null)
        {
            var pivot = new GameObject("Door " + id);
            pivot.transform.SetParent(parent, false);
            pivot.transform.localPosition = hinge;
            pivot.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(along, Vector3.up), Vector3.up);
            var door = pivot.AddComponent<StageDoor>();
            door.closedRotation = pivot.transform.localRotation;
            GameObject panel = WorldKit.Box("Panel", pivot.transform, new Vector3(width * 0.5f, height * 0.5f, 0f), new Vector3(width, height, 0.06f), color);
            if (model != null)
            {
                GameObject look = TrainingModels.Place(model, pivot.transform, new Vector3(width * 0.5f, 0f, 0f), 0f, new Vector3(width, height, 0f), false);
                if (look != null)
                {
                    panel.GetComponent<Renderer>().enabled = false; // still what the trainee touches
                    door.Interactable = StageInteractable.Add(panel, id, prompt);
                    return door;
                }
            }
            WorldKit.Box("Handle", pivot.transform, new Vector3(width - 0.12f, 1.0f, 0f), new Vector3(0.04f, 0.04f, 0.14f), new Color(0.8f, 0.8f, 0.8f), false);
            door.Interactable = StageInteractable.Add(panel, id, prompt);
            return door;
        }

        public void SetOpen(bool open, bool instant = false)
        {
            IsOpen = open;
            if (!instant) return;
            current = open ? OpenAngle : 0f;
            transform.localRotation = closedRotation * Quaternion.Euler(0f, current, 0f);
        }

        private void Update()
        {
            float target = IsOpen ? OpenAngle : 0f;
            if (Mathf.Approximately(current, target)) return;
            current = Mathf.MoveTowards(current, target, 240f * Time.deltaTime);
            transform.localRotation = closedRotation * Quaternion.Euler(0f, current, 0f);
        }
    }

    /// <summary>Scenery fire: flames, smoke and a flickering light for a level of 0-100. It has no rules of its own.</summary>
    public sealed class SceneryFire : MonoBehaviour
    {
        private ParticleSystem flames;
        private ParticleSystem smoke;
        private Light glow;
        private Vector3 footprint;
        private float level = -1f;

        public static SceneryFire Create(string name, Transform parent, Vector3 position, Vector3 footprint, float level)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var fire = go.AddComponent<SceneryFire>();
            fire.footprint = footprint;
            fire.flames = WorldKit.Particles("Flames", go.transform, new Vector3(0f, 0.05f, 0f), Quaternion.Euler(-90f, 0f, 0f),
                new Color(1f, 0.75f, 0.2f, 1f), new Color(1f, 0.3f, 0.05f, 1f), 1.0f, 1.4f, 0.6f, 60f,
                new Vector3(footprint.x, footprint.z, 0.05f));
            ParticleSystem.SizeOverLifetimeModule size = fire.flames.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            fire.smoke = WorldKit.Smoke(go.transform, new Vector3(0f, 1.2f, 0f), new Vector3(footprint.x, footprint.z, 0.1f), 6f);
            fire.glow = WorldKit.PointLight(go.transform, new Vector3(0f, 0.8f, 0f), new Color(1f, 0.55f, 0.2f), 6f, 2f);
            fire.SetLevel(level);
            return fire;
        }

        public void SetLevel(float value)
        {
            value = Mathf.Clamp(value, 0f, 100f);
            if (value == level) return;
            level = value;
            float t = level / 100f;
            bool on = level > 0f; // the same limit as FireSimulation.IsExtinguished
            // Flames go out at once; the last smoke drifts away.
            if (!on) flames.Clear();

            ParticleSystem.EmissionModule emission = flames.emission;
            emission.enabled = on;
            emission.rateOverTime = Mathf.Lerp(15f, 110f, t);
            ParticleSystem.MainModule main = flames.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.5f, 1.4f, t), Mathf.Lerp(1.0f, 3.2f, t));
            main.startSize = new ParticleSystem.MinMaxCurve(Mathf.Lerp(0.25f, 0.6f, t), Mathf.Lerp(0.5f, 1.3f, t));
            ParticleSystem.ShapeModule shape = flames.shape;
            float grow = Mathf.Lerp(0.6f, 1.6f, t);
            shape.scale = new Vector3(footprint.x * grow, footprint.z * grow, 0.05f);

            ParticleSystem.EmissionModule smokeEmission = smoke.emission;
            smokeEmission.enabled = on;
            smokeEmission.rateOverTime = Mathf.Lerp(2f, 12f, t);
            glow.enabled = on;
            glow.range = Mathf.Lerp(3f, 9f, t);
        }

        private void Update()
        {
            if (glow.enabled)
                glow.intensity = Mathf.Lerp(1.2f, 3.2f, level / 100f) * (0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 6f, 0.3f));
        }
    }

    /// <summary>Shows a fire that has no imported effect of its own, as large as the simulated fire.</summary>
    public sealed class PlainFire : MonoBehaviour
    {
        private FireSimulation simulation;
        private SceneryFire flames;

        private void Awake()
        {
            simulation = GetComponent<FireSimulation>();
            flames = SceneryFire.Create("PlainFlames", transform, new Vector3(0f, 0.05f, 0f), new Vector3(0.5f, 0f, 0.35f), simulation.Intensity);
        }

        private void Update() => flames.SetLevel(simulation.Intensity);
    }

    /// <summary>The fire alarm bell. Generated in code; never quieter than half volume (FR-05.04).</summary>
    public sealed class AlarmSound : MonoBehaviour
    {
        private AudioSource source;

        public static AlarmSound Create(Transform parent, Vector3 position)
        {
            var go = new GameObject("AlarmSound");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var alarm = go.AddComponent<AlarmSound>();
            alarm.source = go.AddComponent<AudioSource>();
            alarm.source.playOnAwake = false;
            alarm.source.loop = true;
            alarm.source.ignoreListenerVolume = true;
            alarm.source.clip = Tone();
            return alarm;
        }

        public void Ring()
        {
            if (!source.isPlaying) source.Play();
        }

        private void Update()
        {
            if (!source.isPlaying) return;
            // Quieter while a menu is open so it can be read, but still a warning.
            source.volume = TrainingComfort.WarningVolume * (TrainingPause.IsPaused ? 0.5f / TrainingComfort.WarningVolume : 1f);
        }

        private static AudioClip Tone()
        {
            const int rate = 22050;
            var samples = new float[rate];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float frequency = t < 0.5f ? 880f : 660f;
                float edge = Mathf.Clamp01(Mathf.Min(t % 0.5f, 0.5f - t % 0.5f) * 100f); // no clicks between tones
                samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * t) * 0.35f * edge;
            }
            AudioClip clip = AudioClip.Create("FireAlarm", samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
