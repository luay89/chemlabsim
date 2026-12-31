// ChemLabSim v3 — first-run guide: shows how the lab is used, on the lab itself
// Lights up one real button at a time (everything around it is dimmed and cannot be pressed) and
// goes on when the lab has done what the step asks. The steps are in GuideScript. It starts by
// itself once per device, can be skipped at any time and started again from the home screen.
// Should a button not be on the screen, "Next" appears, so nobody gets stuck.

using System;
using System.Linq;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Engine.Materials;
using ChemLabSimV3.Events;
using ChemLabSimV3.Views.Bench3D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    [DefaultExecutionOrder(500)]   // after the layout has placed the buttons
    public class FirstRunGuide : MonoBehaviour
    {
        private const string DoneKey = "chemlab.guide.done";
        private const int SortingOrder = 96;   // over the home screen
        private const float BubbleWidth = 320f, PhoneHeight = 410f, Pad = 6f, LostSeconds = 3f, SearchSeconds = 0.2f;

        private LabScreenLayout lab;
        private RectTransform root, bubble, ring;
        private readonly RectTransform[] shades = new RectTransform[4];
        private readonly Image[] shadeImages = new Image[4];
        private CanvasGroup bubbleGroup;
        private TextMeshProUGUI part, title, text, nextLabel;
        private Button next;
        private TextMeshProUGUI skip;

        private int index = -1;                // −1 = the welcome card
        private float stepStart, nextSearch, lastSeen;
        private RectTransform target;
        private bool mixed;
        private LabInputController input;
        private BurnLabController burn;

        public bool Running => gameObject.activeSelf;
        public int StepIndex => index;
        /// <summary>The button lit up now (screenshot checks press it).</summary>
        public RectTransform Target => target;
        public string ShownText => Running ? string.Join("\n", part.text, title.text, text.text) : string.Empty;

        /// <summary>The guide has been finished or skipped on this device.</summary>
        public static bool Done
        {
            get { try { return PlayerPrefs.GetInt(DoneKey, 0) == 1; } catch (Exception) { return true; } }
            private set { try { PlayerPrefs.SetInt(DoneKey, value ? 1 : 0); PlayerPrefs.Save(); } catch (Exception) { /* it will be offered again */ } }
        }

        // ── Construction ───────────────────────────────────────────────

        public static FirstRunGuide Create(RectTransform parent, LabScreenLayout lab)
        {
            var go = new GameObject("FirstRunGuide", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
            go.AddComponent<GraphicRaycaster>();
            var guide = go.AddComponent<FirstRunGuide>();
            guide.lab = lab;
            guide.root = rect;
            guide.Build();
            go.SetActive(false);
            return guide;
        }

        private void Build()
        {
            for (int i = 0; i < shades.Length; i++)
            {
                shades[i] = NewRect("Shade" + i, root);
                shadeImages[i] = shades[i].gameObject.AddComponent<Image>();
                shadeImages[i].color = new Color(0.03f, 0.07f, 0.11f, 0.62f);
            }
            ring = NewRect("Ring", root);
            for (int i = 0; i < 4; i++)   // a frame of four bars, so the button inside stays clear and can be pressed
            {
                var bar = NewRect("Bar" + i, ring);
                bool upright = i < 2, far = i % 2 == 1;
                bar.anchorMin = upright ? new Vector2(far ? 1f : 0f, 0f) : new Vector2(0f, far ? 1f : 0f);
                bar.anchorMax = upright ? new Vector2(far ? 1f : 0f, 1f) : new Vector2(1f, far ? 1f : 0f);
                bar.sizeDelta = upright ? new Vector2(4f, 4f) : new Vector2(4f, 4f);
                var image = bar.gameObject.AddComponent<Image>();
                image.color = new Color(1f, 0.80f, 0.30f);
                image.raycastTarget = false;
            }

            bubble = NewRect("GuideBubble", root);
            bubble.sizeDelta = new Vector2(BubbleWidth, 120f);
            LabTheme.Round(bubble.gameObject.AddComponent<Image>(), Color.white);
            bubbleGroup = bubble.gameObject.AddComponent<CanvasGroup>();
            var layout = bubble.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(16, 16, 12, 12);
            layout.spacing = 5f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            bubble.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            part = UiKit.Text(bubble, "Part", 13f, new Color(0.10f, 0.42f, 0.85f));
            title = UiKit.Text(bubble, "Title", 21f, HomeView.Ink);
            title.fontStyle = FontStyles.Bold;
            text = UiKit.Text(bubble, "Text", 15f, HomeView.SoftInk);

            var row = UiKit.Row(bubble, "GuideButtons");
            var skipButton = UiKit.AddButton(row, "GuideSkip", "Skip the guide", new Color(0.90f, 0.93f, 0.95f), Finish);
            skip = skipButton.GetComponentInChildren<TextMeshProUGUI>();
            skip.color = HomeView.SoftInk;
            next = UiKit.AddButton(row, "GuideNext", "Next", LabTheme.Accent, Next);
            nextLabel = next.GetComponentInChildren<TextMeshProUGUI>();
        }

        private void Awake()
        {
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnMixed);
        }

        private void OnDestroy() => EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnMixed);

        private void OnMixed(ReactionEvaluatedEvent e) => mixed = true;

        // ── Running ────────────────────────────────────────────────────

        public void Begin()
        {
            lab.OpenHome();
            gameObject.SetActive(true);
            index = -1;
            Show(GuideScript.Welcome);
            part.text = string.Empty;
            part.gameObject.SetActive(false);
        }

        /// <summary>A clean start for the first step: water in the beaker, nothing else, room temperature.</summary>
        private void PrepareBench()
        {
            if (input == null) input = FindObjectOfType<LabInputController>();
            if (burn == null) burn = FindObjectOfType<BurnLabController>(true);
            if (burn != null)
            {
                burn.SetOpen(false);
                burn.ChooseFuel(BurnModel.Fuels[0]);   // methanol is then the student's own choice
            }
            lab.OpenBench();
            if (input == null) return;
            for (int slot = 1; slot < 4; slot++) input.ClearReagent(slot);
            input.SelectBottle(0, new BottleChoice { Formula = "H2O" });
            var temperature = FindObjectOfType<TemperatureSliderView>(true)?.GetComponentInChildren<Slider>(true);
            if (temperature != null) temperature.value = 25f;
        }

        private void Next()
        {
            if (index < 0)
            {
                PrepareBench();
                lab.CloseHome();
                part.gameObject.SetActive(true);
            }
            else if (index + 1 >= GuideScript.Steps.Count) { Finish(); return; }
            GoTo(index + 1);
        }

        private void GoTo(int step)
        {
            index = step;
            mixed = false;
            Show(GuideScript.Steps[index]);
            part.text = GuideScript.Progress(index);
        }

        private void Finish()
        {
            Done = true;
            gameObject.SetActive(false);
        }

        private void Show(GuideStep step)
        {
            title.text = step.Title;
            text.text = step.Text;
            stepStart = lastSeen = Time.unscaledTime;
            nextSearch = 0f;
            target = null;
            nextLabel.text = step.Button.Length > 0 ? step.Button : "Next";
            next.gameObject.SetActive(step.Goal == GuideGoal.Read);
            skip.transform.parent.gameObject.SetActive(index + 1 < GuideScript.Steps.Count);
        }

        private void LateUpdate()
        {
            var step = index < 0 ? GuideScript.Welcome : GuideScript.Steps[index];
            if (step.Goal != GuideGoal.Read && Reached(step)) { GoTo(index + 1); return; }
            if (step.Target.Length > 0) Find(step);
            Place(step);
        }

        private bool Reached(GuideStep step)
        {
            var reagents = input != null ? input.CurrentInput : default;
            var session = burn != null ? burn.Session : null;
            switch (step.Goal)
            {
                case GuideGoal.ShelfOpen:   return lab.Picker != null && lab.Picker.IsOpen && lab.Picker.Shelf.ToString() == step.Value;
                case GuideGoal.ReagentA:    return reagents.ReagentA == step.Value;
                case GuideGoal.ReagentB:    return reagents.ReagentB == step.Value;
                case GuideGoal.Mixed:       return mixed;
                case GuideGoal.ReadingOpen: return PinnedCards.OpenedCard == step.Value;
                case GuideGoal.HomeOpen:    return lab.HomeOpen;
                case GuideGoal.BurnOpen:    return burn != null && burn.IsOpen;
                case GuideGoal.Fuel:        return session != null && session.Fuel.Formula == step.Value;
                case GuideGoal.FuelAdded:   return session != null && session.State.Amount > 0;
                case GuideGoal.SaltAdded:   return session != null && session.Pinches.ContainsKey(step.Value);
                case GuideGoal.Lit:         return session != null && session.Phase == BurnPhase.Burning;
                default:                    return false;
            }
        }

        // ── The lit button ─────────────────────────────────────────────

        private void Find(GuideStep step)
        {
            if (Time.unscaledTime >= nextSearch)
            {
                nextSearch = Time.unscaledTime + SearchSeconds;
                if (target == null || !target.gameObject.activeInHierarchy || target.name != step.Target)
                    target = FindObjectsOfType<RectTransform>().FirstOrDefault(r => r.name == step.Target && !r.IsChildOf(root));
                if (target != null) ScrollTo(target);
            }
            if (target != null) lastSeen = Time.unscaledTime;
            else if (Time.unscaledTime - lastSeen > LostSeconds && !next.gameObject.activeSelf) next.gameObject.SetActive(true);
        }

        /// <summary>Moves the list a button lies in until the whole button is in view.</summary>
        private static void ScrollTo(RectTransform item)
        {
            var scroll = item.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.viewport == null || scroll.content == null) return;
            Rect view = ScreenRect(scroll.viewport), at = ScreenRect(item);
            Vector2 move = Vector2.zero;
            if (scroll.vertical) move.y = Shift(at.yMin, at.yMax, view.yMin, view.yMax);
            if (scroll.horizontal) move.x = Shift(at.xMin, at.xMax, view.xMin, view.xMax);
            if (move.sqrMagnitude < 1f) return;
            scroll.StopMovement();
            float scale = Mathf.Max(0.01f, scroll.content.lossyScale.x);
            scroll.content.anchoredPosition += move / scale;
        }

        private static float Shift(float from, float to, float low, float high)
            => from < low ? low - from : to > high ? high - to : 0f;

        private static Rect ScreenRect(RectTransform rect)   // overlay canvases: world units are screen pixels
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        private Rect Local(Rect screen)
        {
            Vector2 a = root.InverseTransformPoint(screen.min), b = root.InverseTransformPoint(screen.max);
            return Rect.MinMaxRect(a.x, a.y, b.x, b.y);
        }

        // ── Placing ────────────────────────────────────────────────────

        private void Place(GuideStep step)
        {
            Rect page = root.rect;
            const float over = 500f;   // past the safe area
            bool lit = target != null && step.Target.Length > 0;
            bool watching = step.Goal == GuideGoal.Read && index >= 0;
            float dim = watching ? 0f : 0.62f;
            foreach (var image in shadeImages)
            {
                var colour = image.color;
                colour.a = dim;
                image.color = colour;
                // While watching, the bench is free again.
                image.raycastTarget = !watching;
            }

            Rect hole = lit ? Local(ScreenRect(target)) : new Rect(page.center, Vector2.zero);
            if (lit) hole = Rect.MinMaxRect(hole.xMin - Pad, hole.yMin - Pad, hole.xMax + Pad, hole.yMax + Pad);
            float left = page.xMin - over, right = page.xMax + over, bottom = page.yMin - over, top = page.yMax + over;
            Set(shades[0], left, bottom, hole.xMin, top);
            Set(shades[1], hole.xMax, bottom, right, top);
            Set(shades[2], hole.xMin, bottom, hole.xMax, hole.yMin);
            Set(shades[3], hole.xMin, hole.yMax, hole.xMax, top);
            ring.gameObject.SetActive(lit);
            if (lit)
            {
                float beat = 1.5f + 1.5f * Mathf.Sin(Time.unscaledTime * 5f);
                Set(ring, hole.xMin - beat, hole.yMin - beat, hole.xMax + beat, hole.yMax + beat);
            }

            bubbleGroup.alpha = Mathf.MoveTowards(bubbleGroup.alpha, Time.unscaledTime - stepStart >= step.Delay ? 1f : 0f, Time.unscaledDeltaTime * 5f);
            bubbleGroup.blocksRaycasts = bubbleGroup.alpha > 0.5f;
            float size = Mathf.Clamp(page.height / PhoneHeight, 1f, 1.5f);   // a large screen is seen from further away
            bubble.localScale = new Vector3(size, size, 1f);
            bubble.sizeDelta = new Vector2(Mathf.Min(BubbleWidth, page.width - 24f), bubble.sizeDelta.y);
            bubble.anchoredPosition = BubbleAt(step, page, hole, lit, watching) - page.center;
        }

        private Vector2 BubbleAt(GuideStep step, Rect page, Rect hole, bool lit, bool watching)
        {
            Vector2 half = bubble.rect.size * (0.5f * bubble.localScale.x);
            const float gap = 14f, edge = 12f;
            Vector2 Inside(Vector2 p) => new Vector2(Mathf.Clamp(p.x, page.xMin + half.x + edge, Mathf.Max(page.xMin + half.x + edge, page.xMax - half.x - edge)),
                                                     Mathf.Clamp(p.y, page.yMin + half.y + edge, Mathf.Max(page.yMin + half.y + edge, page.yMax - half.y - edge)));
            if (watching) return Inside(new Vector2(step.OnRight ? page.xMax : page.xMin, page.center.y));
            if (!lit) return page.center;
            // The first side of the button with room for the whole bubble.
            var places = new[]
            {
                new Vector2(hole.center.x, hole.yMax + gap + half.y), new Vector2(hole.center.x, hole.yMin - gap - half.y),
                new Vector2(hole.xMin - gap - half.x, hole.center.y), new Vector2(hole.xMax + gap + half.x, hole.center.y),
            };
            foreach (var place in places)
            {
                Vector2 p = Inside(place);
                var area = new Rect(p - half, half * 2f);
                if (!area.Overlaps(hole)) return p;
            }
            return Inside(new Vector2(hole.center.x > page.center.x ? page.xMin : page.xMax, page.center.y));
        }

        private void Set(RectTransform rect, float xMin, float yMin, float xMax, float yMax)
        {
            rect.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f) - root.rect.center;
            rect.sizeDelta = new Vector2(Mathf.Max(0f, xMax - xMin), Mathf.Max(0f, yMax - yMin));
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            return rect;
        }
    }
}
