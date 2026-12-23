using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace FireSafetyTraining
{
    /// <summary>
    /// Finishes that make the rooms look lived in: patterned floors, wall panels, windows, curtains, posters and
    /// soft shadows. Only looks: nothing here has a collider, so walking, spraying and scoring do not change.
    /// </summary>
    public static class Decor
    {
        public enum Pattern { Wood, Tile, Concrete }

        private static readonly Dictionary<Pattern, Texture2D> Patterns = new Dictionary<Pattern, Texture2D>();
        private static readonly Color Rail = new Color(0.96f, 0.95f, 0.92f);
        private static Mesh quad;
        private static Material shadow, sky;

        /// <summary>Daylight from above and a warm bounce from the floor, so walls, ceiling and floor differ in tone.</summary>
        public static void DayLight()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.72f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.67f, 0.65f);
            RenderSettings.ambientGroundColor = new Color(0.66f, 0.62f, 0.56f);
        }

        // ---------------------------------------------------------------- floors and walls

        /// <summary>A thin patterned covering; <paramref name="top"/> is the centre of its upper face.</summary>
        public static void Floor(Transform parent, Vector3 top, float width, float depth, Pattern pattern, Color color, float repeat = 2f)
        {
            GameObject floor = WorldKit.Box("FloorCover", parent, top - new Vector3(0f, 0.005f, 0f), new Vector3(width, 0.01f, depth), color, false);
            var material = new Material(WorldKit.Mat(color));
            var tiling = new Vector2(width / repeat, depth / repeat);
            string slot = material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            material.SetTexture(slot, Texture(pattern));
            material.SetTextureScale(slot, tiling);
            floor.GetComponent<Renderer>().sharedMaterial = material;
        }

        /// <summary>Painted lower half, white rail and skirting along a wall from a to b; <paramref name="inward"/> points into the room.</summary>
        public static void Panel(Transform parent, Vector3 a, Vector3 b, Vector3 inward, Color paint, float height = 0.95f)
        {
            Vector3 along = b - a;
            if (along.magnitude < 0.05f) return;
            Vector3 middle = (a + b) / 2f;
            bool alongX = Mathf.Abs(along.x) > Mathf.Abs(along.z);
            Vector3 Size(float h, float thick) => alongX ? new Vector3(along.magnitude, h, thick) : new Vector3(thick, h, along.magnitude);
            WorldKit.Box("WallPanel", parent, middle + inward * 0.008f + Vector3.up * height / 2f, Size(height, 0.016f), paint, false);
            WorldKit.Box("WallRail", parent, middle + inward * 0.014f + Vector3.up * height, Size(0.05f, 0.028f), Rail, false);
            WorldKit.Box("Skirting", parent, middle + inward * 0.014f + Vector3.up * 0.05f, Size(0.1f, 0.028f), paint * 0.6f + new Color(0f, 0f, 0f, 1f), false);
        }

        /// <summary>Panels on the four walls of a room; the wall at z0 has a doorway from doorFrom to doorTo (equal = none).</summary>
        public static void Room(Transform parent, float y, float x0, float x1, float z0, float z1, float doorFrom, float doorTo, Color paint)
        {
            Panel(parent, new Vector3(x0, y, z1), new Vector3(x1, y, z1), Vector3.back, paint);
            Panel(parent, new Vector3(x0, y, z0), new Vector3(x0, y, z1), Vector3.right, paint);
            Panel(parent, new Vector3(x1, y, z0), new Vector3(x1, y, z1), Vector3.left, paint);
            Panel(parent, new Vector3(x0, y, z0), new Vector3(doorFrom, y, z0), Vector3.forward, paint);
            Panel(parent, new Vector3(doorTo, y, z0), new Vector3(x1, y, z0), Vector3.forward, paint);
        }

        // ---------------------------------------------------------------- things on walls

        /// <summary>A holder on a wall: +Z points into the room, +X to the right for someone facing the wall is -X here.</summary>
        private static Transform OnWall(string name, Transform parent, Vector3 at, Vector3 inward)
        {
            Transform t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.LookRotation(inward, Vector3.up);
            return t;
        }

        public static void Window(Transform parent, Vector3 center, Vector3 inward, float width, float height, Color curtain, bool curtains = true)
        {
            Transform t = OnWall("Window", parent, center, inward);
            var white = new Color(0.97f, 0.97f, 0.95f);
            // One flat face: the sky shader draws both sides of a box, and the far side shows the view upside down.
            GameObject glass = GameObject.CreatePrimitive(PrimitiveType.Quad);
            glass.name = "Glass";
            Object.Destroy(glass.GetComponent<Collider>());
            glass.transform.SetParent(t, false);
            glass.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            glass.transform.localScale = new Vector3(width, height, 1f);
            glass.GetComponent<Renderer>().sharedMaterial = Sky();
            foreach (int side in new[] { -1, 1 })
            {
                WorldKit.Box("Frame", t, new Vector3(side * width / 2f, 0f, 0.03f), new Vector3(0.07f, height + 0.07f, 0.06f), white, false);
                WorldKit.Box("Frame", t, new Vector3(0f, side * height / 2f, 0.03f), new Vector3(width, 0.07f, 0.06f), white, false);
            }
            WorldKit.Box("Bar", t, new Vector3(0f, 0f, 0.025f), new Vector3(0.04f, height, 0.03f), white, false);
            WorldKit.Box("Bar", t, new Vector3(0f, height * 0.12f, 0.025f), new Vector3(width, 0.04f, 0.03f), white, false);
            WorldKit.Box("Sill", t, new Vector3(0f, -height / 2f - 0.05f, 0.07f), new Vector3(width + 0.2f, 0.04f, 0.14f), white, false);
            if (!curtains) return;
            WorldKit.Box("CurtainRail", t, new Vector3(0f, height / 2f + 0.16f, 0.1f), new Vector3(width + 0.9f, 0.035f, 0.035f), new Color(0.3f, 0.24f, 0.2f), false);
            Color shade = curtain * 0.86f;
            shade.a = 1f;
            const float fold = 0.075f;
            foreach (int side in new[] { -1, 1 })
                for (int i = 0; i < 6; i++)
                    WorldKit.Box("Curtain", t, new Vector3(side * (width / 2f - 0.05f + i * fold), -0.13f, 0.09f + (i % 2) * 0.025f),
                        new Vector3(fold, height + 0.55f, 0.03f), i % 2 == 0 ? curtain : shade, false);
        }

        public static void Clock(Transform parent, Vector3 center, Vector3 inward)
        {
            Transform t = OnWall("Clock", parent, center, inward);
            var dark = new Color(0.13f, 0.14f, 0.17f);
            Disc(t, 0.4f, 0.03f, 0.015f, dark);
            Disc(t, 0.35f, 0.03f, 0.022f, Color.white);
            for (int i = 0; i < 12; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, i * 30f);
                WorldKit.Box("Mark", t, turn * new Vector3(0f, 0.145f, 0f) + Vector3.forward * 0.039f, new Vector3(0.012f, 0.03f, 0.004f), dark, false).transform.localRotation = turn;
            }
            foreach (Vector3 hand in new[] { new Vector3(52f, 0.09f, 0.018f), new Vector3(-60f, 0.13f, 0.012f) })
            {
                Quaternion turn = Quaternion.Euler(0f, 0f, hand.x);
                WorldKit.Box("Hand", t, turn * new Vector3(0f, hand.y / 2f, 0f) + Vector3.forward * 0.041f, new Vector3(hand.z, hand.y, 0.004f), dark, false).transform.localRotation = turn;
            }
        }

        private static void Disc(Transform t, float diameter, float thick, float z, Color color)
        {
            WorldKit.Cylinder("Disc", t, new Vector3(0f, 0f, z), diameter, thick, color, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        public static void AirConditioner(Transform parent, Vector3 center, Vector3 inward)
        {
            Transform t = OnWall("AirConditioner", parent, center, inward);
            WorldKit.Box("Body", t, new Vector3(0f, 0f, 0.1f), new Vector3(0.95f, 0.3f, 0.2f), new Color(0.97f, 0.98f, 0.98f), false);
            WorldKit.Box("Outlet", t, new Vector3(0f, -0.1f, 0.2f), new Vector3(0.82f, 0.05f, 0.012f), new Color(0.25f, 0.28f, 0.32f), false);
            WorldKit.Box("Light", t, new Vector3(-0.38f, 0.04f, 0.202f), new Vector3(0.05f, 0.012f, 0.006f), new Color(0.2f, 0.8f, 0.4f), false);
        }

        /// <summary>Cork board with coloured notes.</summary>
        public static void NoticeBoard(Transform parent, Vector3 center, Vector3 inward, float width = 1.5f, float height = 0.95f)
        {
            Transform t = OnWall("NoticeBoard", parent, center, inward);
            WorldKit.Box("Frame", t, new Vector3(0f, 0f, 0.012f), new Vector3(width + 0.08f, height + 0.08f, 0.024f), new Color(0.42f, 0.28f, 0.16f), false);
            WorldKit.Box("Cork", t, new Vector3(0f, 0f, 0.02f), new Vector3(width, height, 0.02f), new Color(0.78f, 0.6f, 0.4f), false);
            var colors = new[] { new Color(1f, 0.93f, 0.55f), Color.white, new Color(0.65f, 0.85f, 1f), new Color(1f, 0.72f, 0.68f), new Color(0.74f, 0.93f, 0.7f) };
            for (int i = 0; i < 8; i++)
            {
                float x = -width / 2f + width * (0.14f + 0.24f * (i % 4)), y = (i < 4 ? 0.22f : -0.2f) * height + (i * 37 % 5 - 2) * 0.012f;
                GameObject note = WorldKit.Box("Note", t, new Vector3(x, y, 0.033f), new Vector3(0.2f, i % 3 == 0 ? 0.28f : 0.2f, 0.004f), colors[i * 3 % colors.Length], false);
                note.transform.localRotation = Quaternion.Euler(0f, 0f, (i * 53 % 9) - 4f);
            }
        }

        /// <summary>A printed card, 0.62 m wide: coloured header and big lines that read from a few metres.</summary>
        public static void Poster(Transform parent, Vector3 center, Vector3 inward, string title, string body, Color color, float height = 0.8f)
        {
            Transform t = OnWall("Poster", parent, center, inward);
            const float width = 0.62f;
            WorldKit.Box("Paper", t, new Vector3(0f, 0f, 0.006f), new Vector3(width, height, 0.012f), new Color(0.98f, 0.98f, 0.96f), false);
            WorldKit.Box("Header", t, new Vector3(0f, height / 2f - 0.09f, 0.008f), new Vector3(width, 0.18f, 0.014f), color, false);
            var print = new GameObject("Print", typeof(RectTransform), typeof(Canvas));
            print.transform.SetParent(t, false);
            print.transform.localPosition = new Vector3(0f, 0f, 0.018f);
            print.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            print.transform.localScale = Vector3.one * 0.001f;
            print.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            print.GetComponent<RectTransform>().sizeDelta = new Vector2(width * 1000f, height * 1000f);
            TrainingUiKit.Label(print.transform, title, 20, 0, width * 1000f - 40f, 180, 62, Color.white, TextAnchor.MiddleCenter);
            Text lines = TrainingUiKit.Label(print.transform, body, 36, 200, width * 1000f - 60f, height * 1000f - 220f, 54, new Color(0.12f, 0.14f, 0.18f), TextAnchor.MiddleLeft);
            lines.lineSpacing = 1.15f;
        }

        public static void ThaiFlag(Transform parent, Vector3 center, Vector3 inward, float width = 0.75f)
        {
            Transform t = OnWall("Flag", parent, center, inward);
            float unit = width * 2f / 3f / 6f;
            var red = new Color(0.78f, 0.1f, 0.16f);
            var blue = new Color(0.14f, 0.16f, 0.4f);
            float y = 2.5f * unit;
            foreach (Color c in new[] { red, Color.white, blue, blue, Color.white, red })
            {
                WorldKit.Box("Stripe", t, new Vector3(0f, y, 0.01f), new Vector3(width, unit, 0.015f), c, false);
                y -= unit;
            }
        }

        /// <summary>Steel lockers in a row along +X (local), standing on the floor against a wall.</summary>
        public static void Lockers(Transform parent, Vector3 floor, Vector3 inward, int count, Color color)
        {
            Transform t = OnWall("Lockers", parent, floor, inward);
            const float w = 0.42f, h = 1.75f, d = 0.42f;
            GameObject body = WorldKit.Box("Body", t, new Vector3(0f, h / 2f, d / 2f), new Vector3(w * count, h, d), color * 0.75f + new Color(0f, 0f, 0f, 1f));
            Color second = Color.Lerp(color, Color.white, 0.35f);
            for (int i = 0; i < count; i++)
            {
                float x = (i - (count - 1) / 2f) * w;
                WorldKit.Box("Door", t, new Vector3(x, h / 2f, d + 0.006f), new Vector3(w - 0.03f, h - 0.08f, 0.015f), i % 2 == 0 ? color : second, false);
                WorldKit.Box("Vent", t, new Vector3(x, h - 0.25f, d + 0.015f), new Vector3(w * 0.5f, 0.09f, 0.006f), color * 0.55f + new Color(0f, 0f, 0f, 1f), false);
                WorldKit.Box("Handle", t, new Vector3(x + w * 0.32f, h * 0.52f, d + 0.022f), new Vector3(0.025f, 0.12f, 0.02f), new Color(0.85f, 0.86f, 0.88f), false);
            }
            Shadow(t, new Vector3(0f, 0f, d / 2f), w * count, d);
        }

        public static void Tyres(Transform parent, Vector3 floor, int count)
        {
            var rubber = new Color(0.09f, 0.09f, 0.1f);
            for (int i = 0; i < count; i++)
            {
                WorldKit.Cylinder("Tyre", parent, floor + Vector3.up * (0.1f + i * 0.21f), 0.62f, 0.2f, rubber);
                WorldKit.Cylinder("Rim", parent, floor + Vector3.up * (0.1f + i * 0.21f), 0.34f, 0.204f, new Color(0.45f, 0.46f, 0.5f), false);
            }
            Shadow(parent, floor, 0.62f, 0.62f);
        }

        // ---------------------------------------------------------------- shadows and textures

        /// <summary>A soft dark patch on the floor under a piece of furniture. Real shadows cost far more on a headset.</summary>
        public static void Shadow(Transform parent, Vector3 floor, float width, float depth)
        {
            if (quad == null)
            {
                quad = new Mesh { name = "FloorShadow" };
                quad.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f) };
                quad.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
                quad.colors = new[] { Color.white, Color.white, Color.white, Color.white };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                quad.RecalculateBounds();
            }
            if (shadow == null)
                shadow = new Material(Shader.Find("Sprites/Default")) { mainTexture = ShadowTexture(), color = new Color(0.05f, 0.05f, 0.09f, 0.5f), renderQueue = 2950 };
            var go = new GameObject("FloorShadow", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = floor + Vector3.up * 0.022f;
            go.transform.localScale = new Vector3(width + 0.36f, 1f, depth + 0.36f);
            go.GetComponent<MeshFilter>().sharedMesh = quad;
            go.GetComponent<MeshRenderer>().sharedMaterial = shadow;
        }

        private static Texture2D ShadowTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "FloorShadow" };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / size * 2f - 1f), dy = Mathf.Abs((y + 0.5f) / size * 2f - 1f);
                    float a = Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1f, dx)) * Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.45f, 1f, dy));
                    texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            texture.Apply();
            return texture;
        }

        /// <summary>Unlit, so a window is as bright as daylight in any room.</summary>
        private static Material Sky()
        {
            if (sky != null) return sky;
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "WindowSky" };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float v = (y + 0.5f) / size, u = (x + 0.5f) / size;
                    Color c = Color.Lerp(new Color(0.86f, 0.94f, 1f), new Color(0.47f, 0.73f, 0.97f), Mathf.InverseLerp(0.3f, 1f, v));
                    float cloud = Mathf.PerlinNoise(u * 3.1f + 4f, v * 5.3f + 2f);
                    c = Color.Lerp(c, Color.white, Mathf.SmoothStep(0f, 0.85f, Mathf.InverseLerp(0.5f, 0.75f, cloud)));
                    float hill = 0.2f + 0.07f * Mathf.Sin(u * 7f) + 0.04f * Mathf.Sin(u * 17f + 1f);
                    if (v < hill) c = Color.Lerp(new Color(0.42f, 0.66f, 0.36f), new Color(0.55f, 0.76f, 0.46f), v / hill);
                    texture.SetPixel(x, y, c);
                }
            texture.Apply();
            sky = new Material(Shader.Find("Sprites/Default")) { mainTexture = texture};
            return sky;
        }

        /// <summary>Light grey patterns; the material's colour tints them.</summary>
        private static Texture2D Texture(Pattern pattern)
        {
            if (Patterns.TryGetValue(pattern, out Texture2D known) && known != null) return known;
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat, anisoLevel = 4, filterMode = FilterMode.Trilinear, name = "Floor " + pattern };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float g;
                    if (pattern == Pattern.Wood)
                    {
                        int plank = y / 32; // eight planks, joints staggered
                        int joint = (plank * 97) % size;
                        int along = (x - joint + size) % size;
                        float tone = ((plank * 53 + (along < 128 ? 0 : 29)) % 17) / 17f;
                        float grain = Mathf.PerlinNoise(x * 0.02f + plank * 9f, y * 0.45f);
                        g = 0.8f + 0.13f * tone + 0.09f * (grain - 0.5f);
                        if (y % 32 == 0 || along % 128 == 0) g *= 0.72f;
                    }
                    else if (pattern == Pattern.Tile)
                    {
                        int tx = x / 64, ty = y / 64;
                        g = 0.93f + 0.05f * (((tx * 7 + ty * 13) % 5) / 5f);
                        if (x % 64 < 2 || y % 64 < 2) g = 0.74f;
                    }
                    else
                    {
                        // Two noises that meet at the edges, so the pattern repeats without a seam.
                        float a = x / (float)size * Mathf.PI * 2f, b = y / (float)size * Mathf.PI * 2f;
                        g = 0.88f + 0.12f * (Mathf.PerlinNoise(3f + Mathf.Cos(a) * 1.4f + Mathf.Sin(b), 3f + Mathf.Sin(a) * 1.4f + Mathf.Cos(b)) - 0.5f)
                              + 0.05f * (((x * 73 + y * 151 + x * y) % 23) / 23f - 0.5f);
                        if (x < 2 || y < 2) g *= 0.78f;
                    }
                    pixels[y * size + x] = new Color(g, g, g, 1f);
                }
            texture.SetPixels(pixels);
            texture.Apply();
            Patterns[pattern] = texture;
            return texture;
        }
    }
}
