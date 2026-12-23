using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace FireSafetyTraining
{
    /// <summary>
    /// Gives the plain cylinders of the training scenes the model of a real extinguisher. The object itself (its
    /// scripts, tag and nozzle) stays the same. The model is centred on the object and 0.62 m high.
    /// </summary>
    public sealed class ExtinguisherLook : MonoBehaviour
    {
        public const float Height = 0.62f;

        /// <summary>Where the agent leaves: just in front of the handle.</summary>
        private static readonly Vector3 NozzlePoint = new Vector3(0f, 0.24f, 0.14f);

        /// <summary>Height of the handle above the middle of the object: where a hand holds it.</summary>
        public const float GripHeight = 0.26f;

        /// <summary>Distance from the middle of the object down to the bottom it stands on.</summary>
        public static float HalfHeight(GameObject extinguisher)
        {
            return extinguisher.GetComponent<ExtinguisherLook>() != null ? Height * 0.5f : extinguisher.transform.localScale.y;
        }

        /// <summary>A simple extinguisher in the colour of its kind, for a copy of the project without the bought models.</summary>
        private static GameObject Plain(Material paint)
        {
            Transform root = new GameObject("PlainExtinguisher").transform;
            var metal = new Color(0.12f, 0.12f, 0.13f);
            WorldKit.Cylinder("Body", root, new Vector3(0f, 0.23f, 0f), 0.16f, 0.46f, metal, false).GetComponent<Renderer>().sharedMaterial = paint;
            WorldKit.Cylinder("Shoulder", root, new Vector3(0f, 0.475f, 0f), 0.11f, 0.03f, metal, false).GetComponent<Renderer>().sharedMaterial = paint;
            WorldKit.Cylinder("Neck", root, new Vector3(0f, 0.51f, 0f), 0.05f, 0.05f, new Color(0.7f, 0.72f, 0.75f), false);
            WorldKit.Box("Handle", root, new Vector3(0f, 0.54f, -0.03f), new Vector3(0.03f, 0.02f, 0.17f), metal, false);
            WorldKit.Box("Lever", root, new Vector3(0f, 0.59f, -0.03f), new Vector3(0.03f, 0.02f, 0.17f), metal, false).transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            WorldKit.Cylinder("Spout", root, new Vector3(0f, 0.55f, 0.09f), 0.035f, 0.1f, metal, false).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            WorldKit.Box("Label", root, new Vector3(0f, 0.25f, 0.078f), new Vector3(0.09f, 0.14f, 0.008f), new Color(0.95f, 0.95f, 0.93f), false);
            return root.gameObject;
        }

        public static bool Apply(SprayController extinguisher)
        {
            if (extinguisher.GetComponent<ExtinguisherLook>() != null) return true;
            var tag = extinguisher.GetComponent<ExtinguisherTypeTag>();
            var filter = extinguisher.GetComponent<MeshFilter>();
            // Scenes that already have a real model keep it.
            if (tag == null || filter == null || filter.sharedMesh == null || filter.sharedMesh.name != "Cylinder") return false;

            Transform t = extinguisher.transform;
            GameObject model = TrainingModels.Place("extinguisher_" + tag.Type, null, Vector3.zero, 0f, new Vector3(0f, Height, 0f), false);
            if (model == null) model = Plain(extinguisher.GetComponent<Renderer>().sharedMaterial);
            model.transform.SetParent(t, false);
            Vector3 s = t.localScale;
            var inverse = new Vector3(1f / s.x, 1f / s.y, 1f / s.z); // the cylinder is a stretched object; the model must not be
            model.transform.localScale = inverse;
            model.transform.localPosition = new Vector3(0f, -Height * 0.5f * inverse.y, 0f);
            filter.sharedMesh = null;
            if (extinguisher.Nozzle != null) extinguisher.Nozzle.localPosition = Vector3.Scale(NozzlePoint, inverse);
            var grab = extinguisher.GetComponent<XRGrabInteractable>();
            if (grab != null && grab.attachTransform == null)
            {
                // Grabbed by hand it sits exactly as when chosen from the hotbar.
                Transform grip = new GameObject("Grip").transform;
                grip.SetParent(t, false);
                grip.localPosition = new Vector3(0f, GripHeight * inverse.y, 0f);
                grab.attachTransform = grip;
            }
            var capsule = extinguisher.GetComponent<CapsuleCollider>();
            if (capsule != null) capsule.height = Height * inverse.y;
            extinguisher.gameObject.AddComponent<ExtinguisherLook>();
            return true;
        }
    }
}
