using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR;

namespace FireSafetyTraining
{
    /// <summary>
    /// Text panels hang in the room for a headset. On a computer screen that shrinks small Thai text until it
    /// cannot be read, so there the same canvas is drawn flat, at screen resolution.
    /// </summary>
    public static class ScreenHud
    {
        /// <summary>One reference for the parts that share the screen (status, messages, hotbar), so they never overlap.</summary>
        public static readonly Vector2 Shared = new Vector2(1760f, 1080f);

        public static bool InHeadset(Camera cam) => cam != null && XRSettings.isDeviceActive && cam.stereoEnabled;

        /// <summary>Returns true when the canvas is flat on the screen; otherwise the caller places it in the room.</summary>
        public static bool Apply(GameObject target, Camera cam, Vector2 roomSize, Vector2 screenReference)
        {
            Canvas canvas = target.GetComponent<Canvas>();
            if (InHeadset(cam))
            {
                canvas.worldCamera = cam;
                Sharpen(target);
                if (canvas.renderMode == RenderMode.WorldSpace) return false;
                canvas.renderMode = RenderMode.WorldSpace;
                target.GetComponent<RectTransform>().sizeDelta = roomSize;
                return false;
            }
            // A new canvas is an overlay already, so the scaler is always set, not only on a change.
            if (canvas.renderMode != RenderMode.ScreenSpaceOverlay) canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.pixelPerfect = true;
            CanvasScaler scaler = target.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = target.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution = screenReference;
            return true;
        }

        private static Material onTop;

        /// <summary>
        /// Letters on a panel in the room are drawn at twice the size, so they stay sharp up close, and the panel is
        /// drawn over walls and doors: a trainee may stand right in front of one when a question opens.
        /// </summary>
        public static void Sharpen(GameObject canvas)
        {
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler == null) scaler = canvas.AddComponent<CanvasScaler>();
            if (scaler.dynamicPixelsPerUnit == 2f) return; // done before
            scaler.dynamicPixelsPerUnit = 2f;
            if (onTop == null)
            {
                onTop = new Material(Graphic.defaultGraphicMaterial) { name = "PanelOnTop" };
                onTop.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
            }
            foreach (Graphic part in canvas.GetComponentsInChildren<Graphic>(true)) part.material = onTop;
        }

        /// <summary>A box of fixed size in the middle of the canvas, for content placed from its top-left corner.</summary>
        public static RectTransform Content(Transform canvas, Vector2 size)
        {
            var rect = (RectTransform)new GameObject("Content", typeof(RectTransform)).transform;
            rect.SetParent(canvas, false);
            rect.sizeDelta = size;
            return rect;
        }
    }
}
