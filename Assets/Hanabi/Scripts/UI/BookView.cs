using System;
using System.Collections.Generic;
using Hanabi.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Hanabi.UI
{
    public sealed class BookView
    {
        readonly UiText text;
        readonly ScrollView strip = new(ScrollViewMode.Horizontal);
        readonly VisualElement details = new(), row = new();
        readonly VisualElement edges = new() { pickingMode = PickingMode.Ignore };
        readonly Label title = new(), note = new(), date = new();
        readonly Button close;
        Button current;
        IVisualElementScheduledItem swap;
        public readonly VisualElement Panel = new();
        public event Action<string> Selected;

        public BookView(UiText text, Action dismiss)
        {
            this.text = text;
            Panel.AddToClassList("book");
            details.AddToClassList("details");
            title.AddToClassList("title");
            date.AddToClassList("small");
            note.AddToClassList("wrap");
            details.Add(title);
            details.Add(note);
            details.Add(date);
            Panel.Add(details);

            strip.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            strip.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            strip.contentContainer.style.alignItems = Align.Center;
            strip.contentContainer.style.flexShrink = 0;
            strip.contentContainer.style.flexGrow = 1;
            strip.contentContainer.style.justifyContent = Justify.Center;
            row.AddToClassList("entries");
            strip.Add(row);
            row.RegisterCallback<GeometryChangedEvent>(_ => Center());
            strip.contentViewport.RegisterCallback<GeometryChangedEvent>(_ => Center());
            strip.RegisterCallback<NavigationMoveEvent>(Move, TrickleDown.TrickleDown);
            var ribbon = new VisualElement();
            ribbon.AddToClassList("ribbon");
            ribbon.Add(strip);
            edges.AddToClassList("ink");
            edges.generateVisualContent += ctx =>
                NightView.Shade(ctx, edges.contentRect, Mathf.Min(64, edges.contentRect.width * .14f), 0, mask: true);
            ribbon.Add(edges);
            Panel.Add(ribbon);
            close = new Button(dismiss) { text = text["close"] };
            close.RegisterCallback<NavigationMoveEvent>(evt =>
            {
                if (current != null && evt.direction == NavigationMoveEvent.Direction.Up)
                {
                    current.Focus();
                    evt.StopPropagation();
                }
            });
            Panel.Add(close);
        }

        public void Open(FireworkLog log, List<FireworkSpec> catalog)
        {
            swap?.Pause();
            details.RemoveFromClassList("changing");
            row.Clear();
            current = null;
            foreach (var entry in log.entries)
            {
                var spec = catalog.Find(item => item.id == entry.id);
                if (spec == null)
                    continue;
                var button = new Button();
                button.AddToClassList("entry");
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.AddToClassList("burst");
                var paint = Miniature(spec);
                icon.generateVisualContent += ctx => paint(ctx.painter2D);
                button.Add(icon);
                button.Add(new Label(spec.displayName) { pickingMode = PickingMode.Ignore });
                button.RegisterCallback<FocusInEvent>(_ => Preview(button, spec, entry));
                button.clicked += () =>
                {
                    Preview(button, spec, entry);
                    Selected?.Invoke(spec.id);
                };
                row.Add(button);
            }
            title.text = row.childCount == 0 ? text["empty"] : text["book"];
            note.text = date.text = "";
            strip.parent.style.display = row.childCount == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            strip.scrollOffset = default;
            // The sheet or ribbon may still be hidden until the next layout pass.
            Panel.schedule.Execute(() =>
            {
                if (Panel.enabledInHierarchy && Panel.visible)
                    (row.childCount == 0 ? close : row[0]).Focus();
            });
        }

        void Move(NavigationMoveEvent evt)
        {
            if (evt.target is not Button button || button.parent != row)
                return;
            int index = row.IndexOf(button);
            switch (evt.direction)
            {
                case NavigationMoveEvent.Direction.Left:
                    row[Mathf.Max(0, index - 1)].Focus();
                    break;
                case NavigationMoveEvent.Direction.Right:
                    row[Mathf.Min(row.childCount - 1, index + 1)].Focus();
                    break;
                case NavigationMoveEvent.Direction.Down:
                    close.Focus();
                    break;
                default:
                    return;
            }
            evt.StopPropagation();
        }

        void Center()
        {
            float width = strip.contentViewport.layout.width;
            if (current == null || !(width > 0) || !(row.layout.width > 0))
                return;
            // Only an overflowing row needs room to center its first and last buttons.
            bool overflow = row.layout.width > width;
            edges.style.display = overflow ? DisplayStyle.Flex : DisplayStyle.None;
            float left = overflow ? Mathf.Max(0, (width - row[0].layout.width) / 2) : 0;
            float right = overflow ? Mathf.Max(0, (width - row[row.childCount - 1].layout.width) / 2) : 0;
            bool resized = strip.contentContainer.style.paddingLeft.value.value != left ||
                strip.contentContainer.style.paddingRight.value.value != right;
            strip.contentContainer.style.paddingLeft = left;
            strip.contentContainer.style.paddingRight = right;
            if (resized)
            {
                // Scroll bounds include the end padding only after layout.
                strip.schedule.Execute(Center);
                return;
            }
            float x = overflow ? left + current.layout.center.x - width / 2 : 0;
            strip.scrollOffset = new Vector2(Mathf.Max(0, x), 0);
        }

        void Preview(Button button, FireworkSpec spec, FireworkLog.Entry entry)
        {
            if (current == button)
            {
                strip.schedule.Execute(Center);
                return;
            }
            current?.RemoveFromClassList("chosen");
            current = button;
            current.AddToClassList("chosen");
            strip.schedule.Execute(Center);
            swap?.Pause();
            details.AddToClassList("changing");
            swap = details.schedule.Execute(() =>
            {
                title.text = spec.displayName;
                note.text = spec.note;
                date.text = string.Format(text["firstDay"], entry.FirstSeenUtc.ToLocalTime(), entry.count);
                details.RemoveFromClassList("changing");
            }).StartingIn(125);
        }

        // The planner already samples the internal Shapes and applies layer offsets and palettes.
        static Action<Painter2D> Miniature(FireworkSpec spec)
        {
            var plan = FireworkPlanner.Plan(spec, new PlanRequest { seed = 7, density = .28f });
            var marks = new List<(Vector2 start, Vector2 bend, Vector2 tip, Color color, bool trail)>();
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var batch in plan.batches)
            {
                if (batch.isLaunch || batch.stars.Length == 0)
                    continue;
                var stars = batch.stars;
                int count = Mathf.Min(stars.Length, stars[0].trail > 0 ? 32 : 96);
                for (int i = 0; i < count; i++)
                {
                    var star = stars[i * stars.Length / count];
                    // Keep the silhouette of a shell of dots legible at 48px.
                    if (star.trail == 0 && Mathf.Abs(star.depth) > .55f)
                        continue;
                    bool droops = star.motion == Hanabi.Core.Motion.Droop;
                    float age = droops ? star.life * .82f :
                        Mathf.Min(star.life * .65f, star.gravity > 5 ? 2.7f : 1.6f);
                    Vector2 Point(float t)
                    {
                        var p = star.PositionAt(t);
                        return new Vector2(p.x, -p.y);
                    }
                    float tail = droops ? age : star.trail;
                    var start = Point(Mathf.Max(0, age - tail));
                    var bend = Point(Mathf.Max(0, age - tail * .65f));
                    var tip = Point(age);
                    var rgb = star.color0;
                    var color = new Color(rgb.r, rgb.g, rgb.b).gamma;
                    bool trail = star.trail > 0 && (start - tip).sqrMagnitude > .01f;
                    marks.Add((start, bend, tip, color, trail));
                    min = Vector2.Min(min, Vector2.Min(start, Vector2.Min(bend, tip)));
                    max = Vector2.Max(max, Vector2.Max(start, Vector2.Max(bend, tip)));
                }
            }

            return pen =>
            {
                if (marks.Count == 0)
                {
                    // Some launches never burst. Trace the rising spark or the smoke ring.
                    if (spec.effect == ShowEffect.SmokeRing)
                    {
                        pen.strokeColor = new Color(.78f, .81f, .86f, .72f);
                        pen.lineWidth = 2;
                        pen.BeginPath();
                        pen.Arc(new Vector2(24, 24), 14, 0, 360);
                        pen.Stroke();
                        return;
                    }
                    pen.strokeColor = new Color(1, .76f, .4f, .75f);
                    pen.lineWidth = 1.2f;
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(18, 42));
                    pen.BezierCurveTo(new Vector2(39, 31), new Vector2(8, 18), new Vector2(24, 8));
                    pen.Stroke();
                    pen.fillColor = new Color(1, .76f, .4f);
                    pen.BeginPath();
                    pen.Arc(new Vector2(24, 8), 1.8f, 0, 360);
                    pen.Fill();
                    return;
                }
                float scale = 42 / Mathf.Max(10, Mathf.Max(max.x - min.x, max.y - min.y));
                Vector2 Map(Vector2 p) => new Vector2(24, 24) + (p - (min + max) * .5f) * scale;
                foreach (var mark in marks)
                {
                    var end = Map(mark.tip);
                    if (mark.trail)
                    {
                        pen.strokeColor = mark.color * new Color(1, 1, 1, .72f);
                        pen.lineWidth = .85f;
                        pen.BeginPath();
                        pen.MoveTo(Map(mark.start));
                        pen.QuadraticCurveTo(Map(mark.bend), end);
                        pen.Stroke();
                    }
                    pen.fillColor = mark.color;
                    pen.BeginPath();
                    pen.Arc(end, mark.trail ? .95f : 1.15f, 0, 360);
                    pen.Fill();
                }
            };
        }
    }
}
