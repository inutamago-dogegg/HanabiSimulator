using System;
using Hanabi.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hanabi.UI
{
    public sealed class SettingsView
    {
        public readonly VisualElement Panel = new();
        readonly ScrollView scroll = new();
        public event Action<PlayerSettings, bool> Changed;
        public event Action ClearRequested;
        readonly VisualElement confirm = new();
        readonly Button reset, cancel;
        readonly Slider master;
        readonly PlayerSettings settings;
        bool full;

        public SettingsView(UiText text, PlayerSettings settings, bool fullscreen, Action dismiss)
        {
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            scroll.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            Panel.Add(scroll);
            this.settings = settings;
            full = fullscreen;
            master = Volume(text["master"], settings.master, v => settings.master = v);
            Volume(text["fireworks"], settings.fireworks, v => settings.fireworks = v);
            Volume(text["ambience"], settings.ambience, v => settings.ambience = v);
            Spacer();
            Check(text["reduce"], settings.reduceFlashing, v => settings.reduceFlashing = v);
            Check(text["quiet"], settings.noStartle, v => settings.noStartle = v);
            Check(text["shake"], settings.shake, v => settings.shake = v);
            Check(text["names"], settings.showNames, v => settings.showNames = v);
            Check(text["full"], full, v => full = v);
            Spacer();
            reset = new Button(() => Confirmation(true)) { text = text["clear"] };
            scroll.Add(reset);
            var question = new Label(text["confirm"]);
            question.AddToClassList("wrap");
            confirm.Add(question);
            cancel = new Button(() => Confirmation(false)) { text = text["cancel"] };
            confirm.Add(cancel);
            confirm.Add(new Button(() =>
            {
                Confirmation(false);
                ClearRequested?.Invoke();
            }) { text = text["erase"] });
            scroll.Add(confirm);
            scroll.Add(new Button(dismiss) { text = text["close"] });
            confirm.style.display = DisplayStyle.None;
            scroll.RegisterCallback<NavigationMoveEvent>(Navigate, TrickleDown.TrickleDown);
            scroll.RegisterCallback<FocusInEvent>(evt =>
            {
                if (evt.target is VisualElement element)
                    scroll.schedule.Execute(() =>
                    {
                        if (element.panel != null && element.resolvedStyle.display != DisplayStyle.None)
                            scroll.ScrollTo(element);
                    });
            });
        }

        void Navigate(NavigationMoveEvent evt)
        {
            if (evt.target is not VisualElement field)
                return;
            if (field is Slider slider && (evt.direction == NavigationMoveEvent.Direction.Left ||
                evt.direction == NavigationMoveEvent.Direction.Right))
            {
                float step = evt.direction == NavigationMoveEvent.Direction.Left ? -.05f : .05f;
                slider.value = Mathf.Clamp01(slider.value + step);
                evt.StopImmediatePropagation();
                return;
            }
            if (evt.direction != NavigationMoveEvent.Direction.Up && evt.direction != NavigationMoveEvent.Direction.Down)
                return;

            // Directional focus search can skip rows clipped by the viewport.
            int stepY = evt.direction == NavigationMoveEvent.Direction.Up ? -1 : 1;
            var rows = scroll.contentContainer;
            var item = field.parent == confirm ? confirm : field;
            int index = rows.IndexOf(item);
            if (index < 0)
                return;
            if (item == confirm)
            {
                int next = confirm.IndexOf(field) + stepY;
                if (next > 0 && next < confirm.childCount)
                {
                    confirm[next].Focus();
                    evt.StopPropagation();
                    return;
                }
            }
            for (int i = index + stepY; i >= 0 && i < rows.childCount; i += stepY)
            {
                var candidate = rows[i];
                if (candidate.style.display.value == DisplayStyle.None)
                    continue;
                if (candidate == confirm)
                    candidate = stepY > 0 ? cancel : confirm[confirm.childCount - 1];
                if (candidate.focusable)
                {
                    candidate.Focus();
                    break;
                }
            }
            evt.StopPropagation();
        }

        public void Layout(float width, float height)
        {
            bool portrait = height >= width;
            float panelWidth = portrait ? width : Mathf.Min(500, width * .52f);
            float inset = Mathf.Clamp((panelWidth - 336) / 2, 18, 76);
            Panel.style.width = panelWidth;
            Panel.style.right = portrait ? 0 : Mathf.Max(0, width * .08f - inset);
            Panel.style.paddingLeft = Panel.style.paddingRight = inset;
            Panel.style.maxHeight = Length.Percent(portrait ? 60 : 96);
        }

        void Spacer()
        {
            var space = new VisualElement();
            space.AddToClassList("gap");
            scroll.Add(space);
        }

        // Keep the native field's hit testing, drag capture and submit handling.
        static void DrawInput<T>(BaseField<T> field, Action<Painter2D, Rect> draw)
        {
            var input = field.Q(className: BaseField<T>.inputUssClassName);
            foreach (var child in input.Children())
                child.style.opacity = 0;
            var ink = new VisualElement { pickingMode = PickingMode.Ignore };
            ink.AddToClassList("ink");
            input.Add(ink);
            ink.generateVisualContent += ctx => draw(ctx.painter2D, ink.contentRect);
            field.RegisterValueChangedCallback(_ => ink.MarkDirtyRepaint());
        }

        static void Circle(Painter2D pen, Vector2 center, float radius, Color color, bool fill = true)
        {
            pen.BeginPath();
            pen.Arc(center, radius, 0, 360);
            if (fill)
            {
                pen.fillColor = color;
                pen.Fill();
            }
            else
            {
                pen.lineWidth = 1.25f;
                pen.strokeColor = color;
                pen.Stroke();
            }
        }

        static void Spark(Painter2D pen, Vector2 center)
        {
            Circle(pen, center, 10, new Color(1, .53f, .12f, .10f));
            Circle(pen, center, 7, new Color(1, .62f, .17f, .23f));
            Circle(pen, center, 4.5f, new Color(1, .74f, .32f));
            Circle(pen, center, 2.5f, new Color(1, .92f, .68f));
        }

        Slider Volume(string label, float value, Action<float> set)
        {
            var slider = new Slider(label, 0, 1) { value = value, pageSize = .05f };
            DrawInput(slider, (pen, rect) =>
            {
                var left = new Vector2(8, rect.center.y);
                var right = new Vector2(rect.width - 8, rect.center.y);
                var knob = Vector2.Lerp(left, right, slider.value);
                pen.lineWidth = 1.5f;
                pen.strokeColor = new Color(.91f, .88f, .81f, .42f);
                pen.BeginPath();
                pen.MoveTo(left);
                pen.LineTo(right);
                pen.Stroke();
                pen.strokeColor = new Color(1, .80f, .49f, .8f);
                pen.BeginPath();
                pen.MoveTo(left);
                pen.LineTo(knob);
                pen.Stroke();
                Spark(pen, knob);
            });
            slider.RegisterValueChangedCallback(evt =>
            {
                set(evt.newValue);
                Changed?.Invoke(settings, full);
            });
            scroll.Add(slider);
            return slider;
        }

        void Check(string label, bool value, Action<bool> set)
        {
            var toggle = new Toggle(label) { value = value };
            DrawInput(toggle, (pen, rect) =>
            {
                var center = new Vector2(rect.xMax - 10, rect.center.y);
                Circle(pen, center, 9, new Color(.91f, .88f, .81f, .85f), false);
                if (toggle.value)
                    Spark(pen, center);
            });
            toggle.RegisterValueChangedCallback(evt =>
            {
                set(evt.newValue);
                Changed?.Invoke(settings, full);
            });
            scroll.Add(toggle);
        }

        void Confirmation(bool open)
        {
            confirm.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            reset.style.display = open ? DisplayStyle.None : DisplayStyle.Flex;
            // Wait for display and the new scroll bounds before focusing the replacement.
            FocusAfterLayout(open ? cancel : reset);
        }

        void FocusAfterLayout(VisualElement target)
        {
            Panel.schedule.Execute(() =>
            {
                if (Panel.enabledInHierarchy && Panel.visible)
                    target.Focus();
            });
        }

        public bool CancelConfirmation()
        {
            if (confirm.style.display.value == DisplayStyle.None)
                return false;
            Confirmation(false);
            return true;
        }

        public void Open()
        {
            confirm.style.display = DisplayStyle.None;
            reset.style.display = DisplayStyle.Flex;
            scroll.scrollOffset = default;
            FocusAfterLayout(master);
        }

        public float Master => master.value;

        public void Adjust(float amount) => master.value = UnityEngine.Mathf.Clamp01(master.value + amount);
    }
}
