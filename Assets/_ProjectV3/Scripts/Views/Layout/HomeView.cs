// ChemLabSim v3 — home screen: one large card for each thing the lab can do
// Opens when the app starts and with the house button (or the back key of a phone). It covers the
// lab, which keeps its state behind it. The cards come from HomeModes.

using System.Collections.Generic;
using ChemLabSimV3.Core;
using ChemLabSimV3.Events;
using ChemLabSimV3.Services;
using ChemLabSimV3.Views.Bench3D;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class HomeView : MonoBehaviour
    {
        public const int SortingOrder = 90;   // over the lab, under the periodic table
        private const float HeaderHeight = 40f, Gap = 12f;
        private const float PhoneWidth = 911f, PhoneHeight = 410f;   // the page is drawn for this size and grows with the screen

        public static readonly Color Ink = new Color(0.92f, 0.96f, 0.985f), SoftInk = new Color(0.66f, 0.75f, 0.83f);
        private static readonly Color CardInk = new Color(0.10f, 0.17f, 0.23f);
        private static readonly Color CardMuted = new Color(0.27f, 0.36f, 0.43f);
        private static readonly Color Paper = new Color(0.035f, 0.065f, 0.095f);

        private LabScreenLayout lab;
        private RectTransform page;
        private HorizontalLayoutGroup header, large, small;
        private readonly List<HorizontalLayoutGroup> wide = new List<HorizontalLayoutGroup>();
        private TextMeshProUGUI roomLabel;

        public bool IsOpen => gameObject.activeSelf;
        /// <summary>The home screen covers the lab: what was going on there comes to its end.</summary>
        public static bool Shown { get; private set; }

        public static HomeView Create(RectTransform parent, LabScreenLayout lab)
        {
            var go = new GameObject("HomeScreen", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            Stretch(rect);
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = SortingOrder;
            go.AddComponent<GraphicRaycaster>();
            var view = go.AddComponent<HomeView>();
            view.lab = lab;
            view.Build(rect);
            return view;
        }

        private void Build(RectTransform root)
        {
            // Past the safe area, so that no strip of the lab shows beside a notch.
            var paper = Rect("Paper", root);
            Stretch(paper);
            paper.offsetMin = Vector2.one * -400f;
            paper.offsetMax = Vector2.one * 400f;
            paper.gameObject.AddComponent<Image>().color = Paper;

            page = Rect("Page", root);
            Stretch(page);
            var column = page.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(18, 18, 12, 14);
            column.spacing = Gap;
            Control(column, true);

            header = Line(page, "Header", 0f, HeaderHeight);
            header.childForceExpandWidth = false;
            var title = Label((RectTransform)header.transform, "Title", "Chemistry lab", 24f, Ink, FontStyles.Bold);
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            HeaderButton("StartGuide", "Show me how", 150f, () => lab.StartGuide());
            roomLabel = HeaderButton("RoomLight", RoomText(), 150f, () =>
            {
                LabLook.SetBright(!LabLook.Bright);
                roomLabel.text = RoomText();
            });
            var language = LanguageButton.Create((RectTransform)header.transform);
            Pale(language.GetComponent<Button>(), 100f);

            large = Line(page, "LargeCards", 1.12f, 0f);
            small = Line(page, "SmallCards", 1f, 0f);
            foreach (var mode in HomeModes.All) Card(mode);
            Arrange();
        }

        private static string RoomText() => LabLook.Bright ? "Light: classroom" : "Light: lab";

        private void Card(HomeMode mode)
        {
            var rect = Rect("Mode_" + mode.Id, mode.Large ? large.transform : small.transform);
            var image = rect.gameObject.AddComponent<Image>();
            LabTheme.Round(image, mode.Colour, 0.9f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colours = button.colors;
            colours.pressedColor = new Color(0.86f, 0.88f, 0.9f);
            button.colors = colours;
            button.onClick.AddListener(() =>
            {
                if (!mode.KeepsHome) Close();
                mode.Open(lab);
            });

            HorizontalOrVerticalLayoutGroup layout;
            if (mode.Large)
            {
                var row = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
                wide.Add(row);
                layout = row;
                layout.spacing = 16f;
            }
            else
            {
                layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
                layout.spacing = 4f;
            }
            layout.padding = mode.Large ? new RectOffset(20, 20, 12, 12) : new RectOffset(8, 8, 12, 10);
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = !mode.Large;
            layout.childForceExpandHeight = false;

            var frame = Rect("Picture", rect);
            var space = frame.gameObject.AddComponent<LayoutElement>();
            space.flexibleHeight = 1f;
            space.flexibleWidth = mode.Large ? 0.62f : 1f;
            space.preferredWidth = space.preferredHeight = 0f;
            var picture = Rect("Image", frame);
            Stretch(picture);
            var raw = picture.gameObject.AddComponent<RawImage>();
            raw.texture = Resources.Load<Texture2D>("Modes/" + mode.Id);
            raw.raycastTarget = false;
            if (raw.texture == null) raw.enabled = false;
            var fit = picture.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;

            if (!mode.Large)
            {
                var name = Label(rect, "Name", mode.Title, 17f, CardInk, FontStyles.Bold);
                name.alignment = TextAlignmentOptions.Center;
                name.enableAutoSizing = true;
                name.fontSizeMin = 11f;
                name.fontSizeMax = 17f;
                name.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;
                return;
            }
            var texts = Rect("Texts", rect);
            var stack = texts.gameObject.AddComponent<VerticalLayoutGroup>();
            Control(stack, false);
            stack.childAlignment = TextAnchor.MiddleLeft;
            stack.spacing = 4f;
            var wideSpace = texts.gameObject.AddComponent<LayoutElement>();
            wideSpace.flexibleWidth = 1f;
            wideSpace.preferredWidth = 0f;
            Label(texts, "Name", mode.Title, 25f, CardInk, FontStyles.Bold);
            Label(texts, "Line", mode.Line, 15f, CardMuted, FontStyles.Normal);
        }

        // ── Direction, opening ─────────────────────────────────────────

        private void OnEnable()
        {
            Shown = true;
            EventBus.Subscribe<LanguageChangedEvent>(OnLanguage);
        }

        private void OnDisable()
        {
            Shown = false;
            EventBus.Unsubscribe<LanguageChangedEvent>(OnLanguage);
        }

        private void OnLanguage(LanguageChangedEvent e) => Arrange();

        /// <summary>Arabic reads from the right: the first card and the title stand there.</summary>
        private void Arrange()
        {
            if (header == null) return;
            var service = ServiceLocator.Get<LanguageService>();
            bool arabic = service == null || service.IsArabic;
            header.reverseArrangement = large.reverseArrangement = small.reverseArrangement = arabic;
            foreach (var row in wide) row.reverseArrangement = arabic;
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Arrange();
        }

        public void Close() => gameObject.SetActive(false);

        private void LateUpdate()
        {
            Vector2 screen = ((RectTransform)transform).rect.size;
            float size = Mathf.Clamp(Mathf.Min(screen.x / PhoneWidth, screen.y / PhoneHeight), 1f, 2f);
            if (Mathf.Approximately(page.localScale.x, size) && page.sizeDelta == screen / size - screen) return;
            page.localScale = new Vector3(size, size, 1f);
            page.sizeDelta = screen / size - screen;
        }

        // ── Small builders ─────────────────────────────────────────────

        private TextMeshProUGUI HeaderButton(string name, string label, float width, UnityEngine.Events.UnityAction onClick)
        {
            var button = UiKit.AddButton((RectTransform)header.transform, name, label, Color.white, onClick);
            Pale(button, width);
            return button.GetComponentInChildren<TextMeshProUGUI>();
        }

        private static void Pale(Button button, float width)
        {
            ((Image)button.targetGraphic).color = Color.white;
            button.GetComponentInChildren<TextMeshProUGUI>().color = CardInk;
            var element = button.gameObject.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = width;
        }

        private static HorizontalLayoutGroup Line(RectTransform page, string name, float share, float height)
        {
            var rect = Rect(name, page);
            var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = Gap;
            Control(layout, true);
            var element = rect.gameObject.AddComponent<LayoutElement>();
            element.flexibleHeight = share;
            element.minHeight = height;
            element.preferredHeight = height;
            return layout;
        }

        private static void Control(HorizontalOrVerticalLayoutGroup layout, bool expandWidth)
        {
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = expandWidth || layout is VerticalLayoutGroup;
            layout.childForceExpandHeight = layout is HorizontalLayoutGroup;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string name, string text, float size, Color colour, FontStyles style)
        {
            var label = UiKit.Text(parent, name, size, colour);
            label.text = text;
            label.fontStyle = style;
            return label;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
