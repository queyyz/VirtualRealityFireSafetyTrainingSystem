using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FireSafetyTraining
{
    /// <summary>
    /// Builds the training places from primitives, so they need no imported art. Models can replace these
    /// objects later without touching the rules.
    /// </summary>
    public static class WorldKit
    {
        private static readonly Dictionary<Color, Material> LitCache = new Dictionary<Color, Material>();
        private static Material particleMaterial;
        private static Texture2D softDot;

        /// <summary>A lit material that ships with the scene; its shader is therefore always in the build.</summary>
        public static Material BaseMaterial { get; set; }

        public static Material Mat(Color color)
        {
            Material m;
            if (LitCache.TryGetValue(color, out m) && m != null) return m;
            m = BaseMaterial != null
                ? new Material(BaseMaterial)
                : new Material(Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard"));
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            m.color = color;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.1f);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
            LitCache[color] = m;
            return m;
        }

        /// <summary>Soft round sprite for fire, smoke and spray particles.</summary>
        public static Texture2D SoftDot
        {
            get
            {
                if (softDot != null) return softDot;
                const int size = 64;
                softDot = new Texture2D(size, size, TextureFormat.RGBA32, false);
                softDot.wrapMode = TextureWrapMode.Clamp;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = (x + 0.5f) / size * 2f - 1f;
                        float dy = (y + 0.5f) / size * 2f - 1f;
                        float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                        softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                    }
                }
                softDot.Apply();
                return softDot;
            }
        }

        public static Material ParticleMaterial
        {
            get
            {
                if (particleMaterial != null) return particleMaterial;
                particleMaterial = new Material(Shader.Find("Sprites/Default"));
                particleMaterial.mainTexture = SoftDot;
                return particleMaterial;
            }
        }

        /// <summary>Disable at once (so it is never hit this frame), destroy at end of frame.</summary>
        private static void RemoveCollider(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c == null) return;
            c.enabled = false;
            Object.Destroy(c);
        }

        public static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Color color, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            if (!collider) RemoveCollider(go);
            return go;
        }

        public static GameObject Cylinder(string name, Transform parent, Vector3 center, float diameter, float height, Color color, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            go.GetComponent<Renderer>().sharedMaterial = Mat(color);
            if (!collider) RemoveCollider(go);
            return go;
        }

        /// <summary>Text on a wall, readable by someone looking in <paramref name="viewDirection"/>; hidden behind walls like any object.</summary>
        public static Text Label(string text, Transform parent, Vector3 position, Vector3 viewDirection, float height, Color color)
        {
            var go = new GameObject("Sign", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.LookRotation(viewDirection, Vector3.up);
            go.transform.localScale = Vector3.one * (height / 60f);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            go.GetComponent<RectTransform>().sizeDelta = new Vector2(1400f, 400f);
            Text label = TrainingUiKit.Label(go.transform, text, 0, 0, 1400, 400, 60, color, TextAnchor.MiddleCenter, true);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            return label;
        }

        public static Light PointLight(Transform parent, Vector3 position, Color color, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            return l;
        }

        /// <summary>A looping particle system emitting along its local +Z.</summary>
        public static ParticleSystem Particles(string name, Transform parent, Vector3 position, Quaternion rotation,
            Color colorA, Color colorB, float lifetime, float speed, float size, float rate, Vector3 boxShape)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.6f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.6f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.6f, size);
            main.startColor = new ParticleSystem.MinMaxGradient(colorA, colorB);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 800;

            var emission = ps.emission;
            emission.rateOverTime = rate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxShape;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = ParticleMaterial;
            ps.Play();
            return ps;
        }

        public static ParticleSystem Smoke(Transform parent, Vector3 position, Vector3 area, float rate)
        {
            var ps = Particles("Smoke", parent, position, Quaternion.Euler(-90f, 0f, 0f),
                new Color(0.25f, 0.25f, 0.25f, 0.55f), new Color(0.4f, 0.4f, 0.4f, 0.4f),
                6f, 0.25f, 1.8f, rate, area);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.6f));
            return ps;
        }
    }
}
