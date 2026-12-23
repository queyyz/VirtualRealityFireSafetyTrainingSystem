using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace FireSafetyTraining
{
    /// <summary>One line of a <see cref="MenuPanel"/>.</summary>
    public sealed class MenuEntry
    {
        public string Label;
        /// <summary>Set when the line cannot be chosen; choosing it shows this text instead.</summary>
        public string LockedReason;
        public bool Marked;
        public Action Choose;

        public MenuEntry(string label, Action choose, string lockedReason = null, bool marked = false)
        {
            Label = label;
            Choose = choose;
            LockedReason = lockedReason;
            Marked = marked;
        }
    }

    /// <summary>
    /// Menu (in the room for a headset, flat on a computer screen) worked with the sticks and A/B, the arrow keys and Enter/Esc, or the mouse. Only one
    /// is open at a time. While it is open the simulation is paused (see <see cref="TrainingPause"/>).
    /// </summary>
    public sealed class MenuPanel : MonoBehaviour
    {
        private const float Width = 1160f;

        public static MenuPanel Current { get; private set; }
        public static bool IsOpen => Current != null;

        /// <summary>The frame a menu was last open, so the button that closed it does nothing else.</summary>
        public static int LastOpenFrame { get; private set; } = -1;

        public string Title { get; private set; }
        public string Body { get; private set; }
        public IList<MenuEntry> Items => items;
        public int Selected { get; private set; }

        /// <summary>Receives letters typed on a keyboard ('\b' = backspace).</summary>
        public Action<char> Typed;

        /// <summary>This panel replaced one the user was typing in: take letters from the first frame, or fast typing loses some.</summary>
        public bool TypingContinues;

        private List<MenuEntry> items;
        private int columns;
        private Action back;
        private int openedFrame;
        private readonly List<Image> rows = new List<Image>();
        private readonly List<Text> rowTexts = new List<Text>();
        private Text message;
        private Keyboard keyboard;
        private Camera cam;
        private bool inRoom;

        public static MenuPanel Open(string title, string body, List<MenuEntry> items, Action back = null, int columns = 1, int selected = 0)
        {
            CloseCurrent();
            var go = new GameObject("TrainingMenu", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            var panel = go.AddComponent<MenuPanel>();
            panel.Title = title;
            panel.Body = body ?? "";
            panel.items = items;
            panel.back = back;
            panel.columns = Mathf.Max(1, columns);
            panel.openedFrame = Time.frameCount;
            Current = panel;
            LastOpenFrame = Time.frameCount;
            panel.Build();
            panel.Select(Mathf.Clamp(selected, 0, Mathf.Max(0, items.Count - 1)));
            panel.Place();
            return panel;
        }

        public static void CloseCurrent()
        {
            if (Current == null) return;
            LastOpenFrame = Time.frameCount;
            GameObject go = Current.gameObject;
            Current = null;
            go.SetActive(false);
            Destroy(go);
        }

        public void ShowMessage(string text)
        {
            message.text = text;
        }

        public void ChooseItem(int index)
        {
            if (Current != this || index < 0 || index >= items.Count) return;
            Select(index);
            MenuEntry item = items[index];
            if (item.LockedReason != null) ShowMessage(item.LockedReason);
            else item.Choose?.Invoke();
        }

        private void OnEnable()
        {
            keyboard = Keyboard.current;
            if (keyboard != null) keyboard.onTextInput += OnText;
        }

        private void OnDisable()
        {
            if (keyboard != null) keyboard.onTextInput -= OnText;
            if (Current == this)
            {
                Current = null;
                LastOpenFrame = Time.frameCount;
            }
        }

        private void OnText(char c)
        {
            if (Typed == null || Current != this || (Time.frameCount == openedFrame && !TypingContinues)) return;
            if (c == '\b' || c > ' ') Typed(c);
        }

        private void Update()
        {
            if (Current != this) return;
            LastOpenFrame = Time.frameCount;
            Camera now = FindCamera();
            if (now != null && (now != cam || ScreenHud.InHeadset(now) != inRoom)) Place(); // e.g. third-person view switched, headset started
            // On a screen the menu lies over everything, so it makes room for the help.
            GetComponent<Canvas>().enabled = inRoom || !TrainingInstructionSign.IsOpen;
            // The button that opened this menu must not also choose something in it.
            if (Time.frameCount <= openedFrame + 1 || TrainingInstructionSign.IsOpen) return;

            Vector2Int step = TrainingInput.MenuStep();
            if (step != Vector2Int.zero && items.Count > 0)
            {
                int next = Selected + step.x + step.y * columns;
                if (next >= 0 && next < items.Count) Select(next);
                else if (step.y > 0 && Selected / columns < (items.Count - 1) / columns) Select(items.Count - 1);
            }
            if (TrainingInput.SelectPressed) ChooseItem(Selected);
            else if (TrainingInput.BackPressed && back != null) back();
        }

        private void Select(int index)
        {
            Selected = index;
            for (int i = 0; i < rows.Count; i++)
            {
                rows[i].color = RowColor(i);
                rowTexts[i].color = i == Selected ? TrainingUiKit.TextDark : items[i].LockedReason != null ? TrainingUiKit.TextSoft : TrainingUiKit.TextMain;
            }
        }

        private Color RowColor(int i)
        {
            if (i == Selected) return TrainingUiKit.Accent;
            if (items[i].LockedReason != null) return TrainingUiKit.Hex("#121A26");
            return items[i].Marked ? TrainingUiKit.Hex("#2E5B3C") : TrainingUiKit.ChipColor;
        }

        private void Build()
        {
            Canvas canvas = GetComponent<Canvas>();
            canvas.sortingOrder = 250;
            var panel = (RectTransform)new GameObject("Panel", typeof(RectTransform)).transform;
            panel.SetParent(transform, false);

            const float gap = 10f;
            float rowHeight = 50f;
            int rowCount = (items.Count + columns - 1) / columns;
            float listHeight = rowCount * (rowHeight + gap);

            // Measure the body first; long results shrink instead of running off the panel.
            Text body = TrainingUiKit.Label(panel, Body, 48, 94, Width - 96, 100, 26, TrainingUiKit.TextMain, TextAnchor.UpperLeft);
            float room = 860f - 160f - listHeight;
            float bodyHeight = 0f;
            if (Body.Length > 0)
            {
                for (int size = 26; size >= 18; size -= 2)
                {
                    body.fontSize = size;
                    bodyHeight = body.preferredHeight;
                    if (bodyHeight <= room) break;
                }
                bodyHeight += 20f;
            }

            float height = 94f + bodyHeight + listHeight + 54f;
            panel.sizeDelta = new Vector2(Width, height);
            RectTransform bg = TrainingUiKit.Box(panel, "Background", 0, 0, Width, height, TrainingUiKit.PanelColor);
            bg.SetAsFirstSibling();
            TrainingUiKit.Box(panel, "AccentBar", 0, 0, Width, 6, TrainingUiKit.Accent, false);
            TrainingUiKit.Label(panel, Title, 48, 20, Width - 96, 60, 38, TrainingUiKit.TextMain, TextAnchor.MiddleLeft, true);

            float columnWidth = (Width - 96f - gap * (columns - 1)) / columns;
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                float x = 48f + (i % columns) * (columnWidth + gap);
                float y = 94f + bodyHeight + (i / columns) * (rowHeight + gap);
                RectTransform row = TrainingUiKit.Box(panel, "Item" + i, x, y, columnWidth, rowHeight, TrainingUiKit.ChipColor);
                Image image = row.GetComponent<Image>();
                rows.Add(image);
                ScreenButton.Add(row.gameObject, () => ChooseItem(index), () => Current == this && !TrainingInstructionSign.IsOpen);
                Color color = items[i].LockedReason != null ? TrainingUiKit.TextSoft : TrainingUiKit.TextMain;
                bool centred = columns > 4;
                rowTexts.Add(TrainingUiKit.Label(row, items[i].Label, centred ? 0 : 20, 0, columnWidth - (centred ? 0 : 28), rowHeight, 26, color,
                    centred ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft));
            }
            bool headset = ScreenHud.InHeadset(FindCamera());
            string hint = headset ? "จอย เลือก   ·   A ตกลง" : "คลิกเมาส์ หรือ ลูกศร + Enter";
            if (back != null) hint += headset ? "   ·   B กลับ" : "   ·   Esc กลับ";
            message = TrainingUiKit.Label(panel, hint,
                48, height - 50, Width - 96, 40, 22, TrainingUiKit.TextSoft, TextAnchor.MiddleCenter);
        }

        /// <summary>Headset: fixed in the room in front of the trainee. Screen: drawn at screen resolution, so the text is sharp.</summary>
        private void Place()
        {
            cam = FindCamera();
            if (cam == null) return;
            inRoom = !ScreenHud.Apply(gameObject, cam, new Vector2(Width, 860f), new Vector2(1840f, 1110f));
            if (!inRoom) return;
            Vector3 forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            forward = forward.sqrMagnitude < 0.001f ? Vector3.forward : forward.normalized;
            transform.position = cam.transform.position + forward * 1.4f + Vector3.down * 0.1f;
            transform.rotation = Quaternion.LookRotation(forward, Vector3.up);
            transform.localScale = Vector3.one * 0.001f;
        }

        private static Camera FindCamera()
        {
            Camera c = Camera.main;
            return c != null ? c : FireExtinguisherInventory.ActiveHudCamera;
        }
    }

    /// <summary>True while the trainee is reading the help or a menu: the simulation stands still and no time is counted.</summary>
    public static class TrainingPause
    {
        public static bool IsPaused => TrainingInstructionSign.IsOpen || MenuPanel.IsOpen || MenuPanel.LastOpenFrame == Time.frameCount;
    }
}
