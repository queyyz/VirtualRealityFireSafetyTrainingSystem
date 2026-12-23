using System;
using System.Collections.Generic;
using UnityEngine;

namespace FireSafetyTraining
{
    /// <summary>
    /// Mouse clicks on a UI box. The XR input module only looks at whether the button is down once per frame,
    /// so a normal quick click is lost when the frame rate drops; this one reacts to the press itself.
    /// </summary>
    public sealed class ScreenButton : MonoBehaviour
    {
        private static readonly List<ScreenButton> all = new List<ScreenButton>();

        private Action clicked;
        private Func<bool> enabledNow;
        private Canvas canvas;

        public static void Add(GameObject target, Action clicked, Func<bool> enabledNow = null)
        {
            ScreenButton button = target.AddComponent<ScreenButton>();
            button.clicked = clicked;
            button.enabledNow = enabledNow;
        }

        private void Update()
        {
            if (!TrainingInput.ClickPressed || Cursor.lockState == CursorLockMode.Locked) return;
            if (!IsHit()) return;
            foreach (ScreenButton other in all) // what is drawn on top gets the click
                if (other != this && other.IsHit() && other.canvas.sortingOrder > canvas.sortingOrder) return;
            TrainingInput.TakeClick();
            clicked();
        }

        private void OnEnable() => all.Add(this);
        private void OnDisable() => all.Remove(this);

        private bool IsHit()
        {
            if (canvas == null) canvas = GetComponentInParent<Canvas>().rootCanvas;
            if (!canvas.enabled || (enabledNow != null && !enabledNow())) return false;
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera != null ? canvas.worldCamera : Camera.main;
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, TrainingInput.ClickPosition, cam);
        }
    }
}
