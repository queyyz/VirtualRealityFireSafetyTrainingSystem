using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>
    /// The furniture and extinguisher models the training places use, by short name. Filled by
    /// Tools > Fire Safety Training > Collect Models. A model that is missing is simply not placed, and the
    /// places fall back to plain boxes, so the rules never depend on imported art.
    /// </summary>
    public sealed class TrainingModels : ScriptableObject
    {
        public const string ResourcePath = "FireSafetyTraining/TrainingModels";

        [Serializable]
        public struct Entry
        {
            public string name;
            public GameObject model;
        }

        public Entry[] entries = Array.Empty<Entry>();

        private static Dictionary<string, GameObject> byName;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            byName = null;
        }

        public static GameObject Find(string name)
        {
            if (byName == null)
            {
                byName = new Dictionary<string, GameObject>();
                var all = Resources.Load<TrainingModels>(ResourcePath);
                if (all == null) Debug.LogWarning("Training models are not collected; using plain boxes.");
                else foreach (Entry e in all.entries) if (e.model != null) byName[e.name] = e.model;
            }
            return byName.TryGetValue(name, out GameObject model) ? model : null;
        }

        /// <summary>
        /// Copies the looks of a model (meshes and materials only, no scripts or physics) and stands it on
        /// <paramref name="floor"/>, centred. Returns null when the model is not there.
        /// </summary>
        /// <param name="size">Stretch to this size in metres, measured before turning; an axis of 0 keeps the model's own proportions.</param>
        /// <param name="solid">Adds one box collider around it.</param>
        public static GameObject Place(string name, Transform parent, Vector3 floor, float yaw = 0f, Vector3 size = default, bool solid = true)
        {
            GameObject model = Find(name);
            if (model == null) return null;
            var root = new GameObject("Model " + name);
            var look = new GameObject("Look").transform;
            look.SetParent(root.transform, false);
            Matrix4x4 toModel = model.transform.worldToLocalMatrix;
            HashSet<Renderer> lowDetail = LowDetailParts(model);
            foreach (MeshRenderer part in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var filter = part.GetComponent<MeshFilter>();
                if (filter == null || filter.sharedMesh == null || !part.enabled || !IsOn(part.transform, model.transform) || lowDetail.Contains(part)) continue;
                var copy = new GameObject(part.name, typeof(MeshFilter), typeof(MeshRenderer)).transform;
                copy.SetParent(look, false);
                copy.localPosition = toModel.MultiplyPoint3x4(part.transform.position);
                copy.localRotation = Quaternion.Inverse(model.transform.rotation) * part.transform.rotation;
                copy.localScale = part.transform.lossyScale;
                copy.GetComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                copy.GetComponent<MeshRenderer>().sharedMaterials = part.sharedMaterials;
            }

            Bounds b = Measure(look);
            Vector3 own = b.size;
            float same = size.x > 0f && own.x > 0f ? size.x / own.x : size.y > 0f && own.y > 0f ? size.y / own.y : size.z > 0f && own.z > 0f ? size.z / own.z : 1f;
            var scale = new Vector3(size.x > 0f && own.x > 0f ? size.x / own.x : same, size.y > 0f && own.y > 0f ? size.y / own.y : same, size.z > 0f && own.z > 0f ? size.z / own.z : same);
            look.localScale = scale;
            look.localPosition = Vector3.Scale(new Vector3(-b.center.x, -b.min.y, -b.center.z), scale);
            Vector3 full = Vector3.Scale(own, scale);
            if (solid)
            {
                var box = root.AddComponent<BoxCollider>();
                box.size = full;
                box.center = new Vector3(0f, full.y * 0.5f, 0f);
            }
            if (solid && full.x * full.z > 0.03f) Decor.Shadow(root.transform, Vector3.zero, full.x, full.z);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = floor;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return root;
        }

        private static bool IsOn(Transform part, Transform top)
        {
            for (Transform t = part; t != null && t != top; t = t.parent)
                if (!t.gameObject.activeSelf) return false;
            return true;
        }

        /// <summary>Every level of detail but the first; copying them all would draw the model several times.</summary>
        private static HashSet<Renderer> LowDetailParts(GameObject model)
        {
            var parts = new HashSet<Renderer>();
            foreach (LODGroup group in model.GetComponentsInChildren<LODGroup>(true))
            {
                LOD[] levels = group.GetLODs();
                for (int i = 1; i < levels.Length; i++)
                    foreach (Renderer r in levels[i].renderers) if (r != null) parts.Add(r);
                if (levels.Length > 0)
                    foreach (Renderer r in levels[0].renderers) parts.Remove(r);
            }
            return parts;
        }

        private static Bounds Measure(Transform look)
        {
            var all = new Bounds();
            bool first = true;
            foreach (Renderer r in look.GetComponentsInChildren<Renderer>())
            {
                if (first) all = r.bounds;
                else all.Encapsulate(r.bounds);
                first = false;
            }
            return all;
        }
    }
}
