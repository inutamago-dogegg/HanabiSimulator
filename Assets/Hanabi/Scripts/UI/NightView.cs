using System;
using System.Collections.Generic;
using Hanabi.Core;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

namespace Hanabi.UI
{
    public interface INightUi
    {
        event Action PhotoRequested;
        event Action<string> ReplayRequested;
        event Action<PlayerSettings, bool> SettingsChanged;
        event Action ClearRequested;
        event Action BookClosed;
        void Initialize(PlayerSettings settings, bool full, FireworkLog log, List<FireworkSpec> catalog, bool first);
        void UpdateNight(bool busy, bool launched);
        void Announce(string name);
        void NotifyPhoto(string path);
        void SetCapturing(bool capturing);
        void SetDebug(int seed, double remaining, string kind, float fps);
        void Toggle();
        void Take();
        void Wheel(float step);
    }

    public sealed class NightView : MonoBehaviour, INightUi
    {
        public UIDocument document;
        readonly UiText text = new();
        VisualElement root, edge, line, level;
        Label intro, caption, notice, debug;
        Button bookButton, settingsButton;
        SettingsView settings;
        BookView book;
        FireworkLog log;
        List<FireworkSpec> catalog;
        VisualElement open;
        bool busy, showing, forced;
        double expires, introUntil, nameUntil, noticeUntil, lineUntil, cornerUntil = double.PositiveInfinity;
        double Now => Time.unscaledTimeAsDouble;
        double nameSince;
        public event Action PhotoRequested;
        public event Action<string> ReplayRequested;
        public event Action<PlayerSettings, bool> SettingsChanged;
        public event Action ClearRequested;
        public event Action BookClosed;

        public void Initialize(PlayerSettings value, bool full, FireworkLog log, List<FireworkSpec> catalog, bool first)
        {
            this.log = log;
            this.catalog = catalog;
            // Without a scene reload this object still holds the last Play Mode's state.
            open = null;
            busy = showing = forced = false;
            expires = nameUntil = noticeUntil = lineUntil = nameSince = 0;
            cornerUntil = double.PositiveInfinity;
            root = document.rootVisualElement.Q("night");
            root.parent.style.flexGrow = 1;
            if (root.resolvedStyle.unityFont == null)
            {
                var font = Font.CreateDynamicFontFromOSFont(new[] { "Yu Mincho", "Hiragino Mincho ProN", "MS Mincho", "Noto Serif CJK JP" }, 28);
                if (font)
                    root.style.unityFontDefinition = FontDefinition.FromFont(font);
            }
            edge = root.Q("edge");
            line = root.Q("volume");
            level = root.Q("level");
            caption = root.Q<Label>("name");
            notice = root.Q<Label>("notice");
            debug = root.Q<Label>("debug");
            intro = root.Q<Label>("first");
            intro.text = text["first"];
            introUntil = first ? Now + 8 : 0;

            book = new BookView(text, Dismiss);
            book.Selected += id => ReplayRequested?.Invoke(id);
            settings = new SettingsView(text, value, full, Dismiss);
            settings.Changed += (s, f) =>
            {
                if (!s.showNames)
                    nameUntil = 0;
                SettingsChanged?.Invoke(s, f);
            };
            settings.ClearRequested += () => ClearRequested?.Invoke();
            AddSheet(book.Panel);
            AddSheet(settings.Panel);
            settings.Panel.AddToClassList("settings");
            bookButton = Bind("book", () =>
            {
                Open(book.Panel);
                book.Open(log, catalog);
            });
            Bind("photo", Take);
            settingsButton = Bind("settings", () =>
            {
                Open(settings.Panel);
                settings.Open();
            });
            root.RegisterCallback<PointerMoveEvent>(Move, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerDownEvent>(Down, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerUpEvent>(_ => cornerUntil = double.PositiveInfinity, TrickleDown.TrickleDown);
            root.RegisterCallback<PointerCancelEvent>(_ => cornerUntil = double.PositiveInfinity);
            edge.RegisterCallback<NavigationMoveEvent>(_ => expires = Now + 3, TrickleDown.TrickleDown);
            root.RegisterCallback<GeometryChangedEvent>(_ => Resize());
            Resize();
            Edge(false);
        }

        void Resize()
        {
            float scale = Mathf.Clamp(Screen.height / 1080f, 1f, Mathf.Max(1f, Screen.safeArea.width / 360f));
            document.panelSettings.scale = scale;
            Rect safe = Screen.safeArea;
            root.style.top = (Screen.height - safe.yMax) / scale;
            root.style.bottom = safe.yMin / scale;
            settings.Layout(safe.width / scale, safe.height / scale);
            root.style.left = safe.xMin / scale;
            root.style.right = (Screen.width - safe.xMax) / scale;
        }

        void AddSheet(VisualElement panel)
        {
            panel.AddToClassList("sheet");
            panel.generateVisualContent += ctx =>
            {
                var area = panel.contentRect;
                var bounds = new Rect(0, 0, panel.layout.width, panel.layout.height);
                Shade(ctx, bounds, area.xMin, area.yMin);
            };
            panel.AddToClassList("fade");
            panel.pickingMode = PickingMode.Ignore;
            panel.style.visibility = Visibility.Hidden;
            root.Add(panel);
        }

        // Interpolate the dark veil to zero at the outside edges, keeping the text area uniform.
        internal static void Shade(MeshGenerationContext ctx, Rect rect, float side, float top, bool mask = false)
        {
            const int steps = 12;
            int columns = side > 0 ? steps * 2 + 2 : 2;
            int rows = top > 0 ? steps + 2 : 2;
            var mesh = ctx.Allocate(columns * rows, (columns - 1) * (rows - 1) * 6);
            for (int y = 0; y < rows; y++)
            {
                float v = Mathf.Min(1, y / (float)steps);
                float py = y == rows - 1 ? rect.yMax : rect.yMin + top * v;
                for (int x = 0; x < columns; x++)
                {
                    bool right = x >= columns / 2;
                    float u = (right ? columns - 1 - x : x) / (float)steps;
                    float px = right ? rect.xMax - side * u : rect.xMin + side * u;
                    float alpha = side > 0 ? Mathf.SmoothStep(0, 1, u) : 1;
                    if (mask)
                        alpha = 1 - alpha;
                    if (top > 0)
                        alpha *= Mathf.SmoothStep(0, 1, v);
                    mesh.SetNextVertex(new Vertex
                    {
                        position = new Vector3(px, py, Vertex.nearZ),
                        tint = new Color32(5, 12, 24, (byte)(235 * alpha))
                    });
                    if (x == 0 || y == 0)
                        continue;
                    ushort i = (ushort)(y * columns + x);
                    mesh.SetNextIndex((ushort)(i - columns - 1));
                    mesh.SetNextIndex((ushort)(i - columns));
                    mesh.SetNextIndex(i);
                    mesh.SetNextIndex((ushort)(i - columns - 1));
                    mesh.SetNextIndex(i);
                    mesh.SetNextIndex((ushort)(i - 1));
                }
            }
        }

        Button Bind(string id, Action click)
        {
            var button = edge.Q<Button>(id);
            button.text = text[id];
            button.clicked += click;
            button.RegisterCallback<FocusInEvent>(_ => expires = Now + 3);
            return button;
        }

        void Move(PointerMoveEvent evt)
        {
            if (open == null && !busy && evt.deltaPosition.sqrMagnitude > 0)
                Edge(true);
        }

        void Down(PointerDownEvent evt)
        {
            if (open != null)
                return;
            if (!busy)
                Edge(true);
            var pos = evt.localPosition;
            var size = root.contentRect;
            if ((pos.x <= 52 || pos.x >= size.width - 52) && (pos.y <= 52 || pos.y >= size.height - 52))
                cornerUntil = Now + 1;
        }

        void Edge(bool visible)
        {
            expires = Now + 3;
            showing = visible;
            edge.EnableInClassList("visible", visible);
            edge.SetEnabled(visible);
            edge.pickingMode = visible ? PickingMode.Position : PickingMode.Ignore;
            for (int i = 0; i < edge.childCount; i++)
            {
                var child = edge[i];
                child.focusable = visible;
                child.pickingMode = edge.pickingMode;
            }
            if (!visible)
                forced = false;
        }

        void Reveal()
        {
            Edge(true);
            forced = true;
            bookButton.Focus();
        }

        public void Toggle()
        {
            if (open == settings.Panel && settings.CancelConfirmation())
                return;
            if (open != null)
                Dismiss();
            else if (showing)
                Edge(false);
            else
                Reveal();
        }

        void Open(VisualElement sheet)
        {
            Edge(false);
            open = sheet;
            sheet.style.visibility = Visibility.Visible;
            sheet.pickingMode = PickingMode.Position;
            sheet.SetEnabled(true);
            sheet.AddToClassList("visible");
        }

        void Dismiss()
        {
            bool wasBook = open == book.Panel;
            var sheet = open;
            sheet.RemoveFromClassList("visible");
            sheet.SetEnabled(false);
            sheet.pickingMode = PickingMode.Ignore;
            sheet.schedule.Execute(() =>
            {
                if (sheet != open)
                    sheet.style.visibility = Visibility.Hidden;
            }).StartingIn(910);
            open = null;
            if (wasBook)
                BookClosed?.Invoke();
            if (!busy)
            {
                Edge(true);
                (wasBook ? bookButton : settingsButton).Focus();
            }
        }

        public void UpdateNight(bool occupied, bool launched)
        {
            var pad = Gamepad.current;
            if (pad != null && (pad.startButton.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame))
                Toggle();
            double now = Now;
            if (launched)
                introUntil = 0;
            if (occupied && !busy)
            {
                if (open == book.Panel)
                {
                    busy = true;
                    Dismiss();
                }
                if (!forced)
                    Edge(false);
            }
            busy = occupied;
            if (now >= cornerUntil)
            {
                cornerUntil = double.PositiveInfinity;
                Reveal();
            }
            if (showing && now >= expires)
                Edge(false);
            intro.EnableInClassList("visible", now < introUntil && open == null);
            caption.EnableInClassList("visible", now >= nameSince && now < nameUntil && open == null);
            notice.EnableInClassList("visible", now < noticeUntil);
            line.EnableInClassList("visible", now < lineUntil && open == null);
        }

        public void Take() => PhotoRequested?.Invoke();

        public void Wheel(float step)
        {
            if (open != null)
                return;
            float before = settings.Master;
            settings.Adjust(step);
            if (before == settings.Master)
                return;
            level.style.width = Length.Percent(settings.Master * 100);
            lineUntil = Now + 1.5;
        }

        public void Announce(string name)
        {
            caption.text = name;
            nameSince = Now + 2;
            nameUntil = nameSince + 4;
        }

        public void SetCapturing(bool capturing)
        {
            if (root?.panel != null)
                root.style.display = capturing ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public void NotifyPhoto(string path)
        {
            notice.text = path == null ? text["failed"] : string.Format(text["saved"], path);
            noticeUntil = Now + 2;
        }

        public void SetDebug(int seed, double remaining, string kind, float fps)
        {
            debug.text = kind == null ? "" : string.Format(text["debug"], seed, remaining, kind, fps);
        }
    }
}
