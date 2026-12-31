// ChemLabSim v3 — small UI cards pinned to points of the 3D bench
// One overlay canvas (drawn under the main UI) holding cards that follow world positions:
// instrument readings next to the probes, reagent labels under the beaker and the flask.
// A card shows its number only; a tap unfolds how it was worked out (one card at a time). Cards grow
// with their text, so long captions never spill out.

using ChemLabSimV3.Views.Layout;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Bench3D
{
    public class PinnedCards : MonoBehaviour
    {
        public class Card
        {
            public RectTransform Rect;
            public TextMeshProUGUI Title, Value, Caption;
            public Transform Anchor;
            public Vector3 LocalPoint;     // point on the anchor that the card is pinned to
            public Vector2 Offset;         // in canvas units
            public bool Hidden;
            public bool Covered;           // keeps its place but is not drawn
            public CanvasGroup Group;
            public string Beside;          // name of a card this one moves to the right of instead of covering it
            public string Under;           // name of a card this one moves below instead of covering it
            public bool AlwaysOpen;        // its explanation is what it is for (electrolysis, flame height)
            public bool TitleStays;        // the number needs its name (pH)
            public float Width;            // when unfolded
            internal bool Unfolded = true; // as laid out now
        }

        /// <summary>Off while another bench is in front; the cards keep their texts.</summary>
        public bool Shown { set => canvas.enabled = value; }

        /// <summary>Name of the card that is unfolded, or null.</summary>
        public static string OpenedCard { get; private set; }

        private Canvas canvas;
        private RectTransform canvasRect;
        private CanvasScaler scaler;
        // The same units as the panels; a little smaller on a phone, where the cards share the bench with the beaker.
        private const float PhoneShare = 0.72f;
        private readonly System.Collections.Generic.List<Card> cards = new System.Collections.Generic.List<Card>();

        public static PinnedCards Create(Transform parent)
        {
            var go = new GameObject("PinnedCards", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -1;   // under the lab panels
            go.AddComponent<GraphicRaycaster>();
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            var cards = go.AddComponent<PinnedCards>();
            cards.canvas = canvas;
            cards.canvasRect = (RectTransform)go.transform;
            cards.scaler = scaler;
            return cards;
        }

        /// <param name="pivot">(0, 0.5) grows to the right of the point, (1, 0.5) to the left, (0.5, 1) below.</param>
        public Card Add(string name, string title, Color tint, Transform anchor, Vector3 localPoint, Vector2 pivot, Vector2 offset,
                        float width, float valueSize)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(canvasRect, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = pivot;
            rect.sizeDelta = new Vector2(width, 40f);
            var back = go.AddComponent<Image>();
            LabTheme.Round(back, tint, 1.5f);
            var button = go.AddComponent<Button>();
            button.targetGraphic = back;
            button.onClick.AddListener(() => OpenedCard = OpenedCard == name ? null : name);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(12, 12, 6, 7);
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            go.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var card = new Card
            {
                Rect = rect,
                Group = go.AddComponent<CanvasGroup>(),
                Anchor = anchor,
                LocalPoint = localPoint,
                Offset = offset,
                Width = width,
                Title = Label(rect, title, 12f, new Color(0.55f, 0.85f, 0.7f), FontStyles.Bold),
                Value = Label(rect, "--", valueSize, new Color(0.65f, 1f, 0.82f), FontStyles.Bold),
                Caption = Label(rect, string.Empty, 13f, new Color(0.6f, 0.82f, 0.72f), FontStyles.Normal)
            };
            card.Title.characterSpacing = 4;
            card.Title.gameObject.SetActive(!string.IsNullOrEmpty(title));
            card.Caption.enableWordWrapping = true;
            cards.Add(card);
            return card;
        }

        private static TextMeshProUGUI Label(RectTransform parent, string text, float size, Color colour, FontStyles style)
        {
            var go = new GameObject("Text", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = colour;
            tmp.fontStyle = style;
            tmp.richText = true;
            tmp.enableWordWrapping = false;
            tmp.raycastTarget = false;
            return tmp;
        }

        /// <summary>Keeps a card between the open panels, over the hint and the materials, and off the card it belongs under.</summary>
        private Vector2 Inside(Card card, Vector2 at)
        {
            const float gap = 6f;
            Vector2 canvas = canvasRect.rect.size, size = card.Rect.rect.size, pivot = card.Rect.pivot;
            float left = LabScreenLayout.FreeLeft * canvas.x + gap + pivot.x * size.x;
            float right = LabScreenLayout.FreeRight * canvas.x - gap - (1f - pivot.x) * size.x;
            float bottom = LabScreenLayout.FreeBottom * canvas.y + gap + pivot.y * size.y;
            float top = LabScreenLayout.FreeTop * canvas.y - gap - (1f - pivot.y) * size.y;
            if (left < right) at.x = Mathf.Clamp(at.x, left, right);
            foreach (var other in cards)
                if (other.Rect.name == card.Under && other.Rect.gameObject.activeSelf
                    && At(other.Rect.anchoredPosition, other.Rect).xMax > at.x - pivot.x * size.x
                    && At(other.Rect.anchoredPosition, other.Rect).xMin < at.x + (1f - pivot.x) * size.x)
                    at.y = Mathf.Min(at.y, other.Rect.anchoredPosition.y - other.Rect.pivot.y * other.Rect.rect.height - gap - (1f - pivot.y) * size.y);
            if (bottom < top) at.y = Mathf.Clamp(at.y, bottom, top);
            foreach (var other in cards)
            {
                if (other.Rect.name != card.Beside || !other.Rect.gameObject.activeSelf) continue;
                Rect a = At(other.Rect.anchoredPosition, other.Rect), b = At(at, card.Rect);
                if (!a.Overlaps(b)) continue;
                at.x += a.xMax + gap - b.xMin;
                float over = at.x - right;
                if (over <= 0f || left >= right) continue;
                // No room at the right: the other card makes way to the left, as far as it can.
                at.x = right;
                float otherLeft = LabScreenLayout.FreeLeft * canvas.x + gap + other.Rect.pivot.x * other.Rect.rect.width;
                Vector2 moved = other.Rect.anchoredPosition;
                moved.x = Mathf.Max(Mathf.Min(otherLeft, moved.x), moved.x - over);
                other.Rect.anchoredPosition = moved;
            }
            return at;
        }

        private static Rect At(Vector2 position, RectTransform rect)
            => new Rect(position - Vector2.Scale(rect.pivot, rect.rect.size), rect.rect.size);

        /// <summary>Height of a card as a share of the screen.</summary>
        public float ShareOfHeight(Card card)
            => card.Rect.gameObject.activeSelf ? card.Rect.rect.height / Mathf.Max(1f, canvasRect.rect.height) : 0f;

        private void OnEnable() => OpenedCard = null;   // static: a new scene starts folded

        /// <summary>Folded: as wide as the number. Unfolded: the full width with name and explanation.</summary>
        private void Fold(Card card)
        {
            bool open = card.AlwaysOpen || OpenedCard == card.Rect.name;
            if (open != card.Unfolded)
            {
                card.Unfolded = open;
                card.Caption.gameObject.SetActive(open);
                card.Title.gameObject.SetActive((open || card.TitleStays) && !string.IsNullOrEmpty(card.Title.text));
            }
            const float padding = 30f;   // 24 of the card and a little, or the line would just wrap
            float width = open ? card.Width : Mathf.Min(card.Width, card.Value.preferredWidth + padding);
            if (card.Value.enableWordWrapping && !open)   // its preferred width is that of the line it would like
                width = Mathf.Min(card.Width, card.Value.GetPreferredValues(card.Value.text, 2000f, 100f).x + padding);
            if (Mathf.Abs(card.Rect.sizeDelta.x - width) > 0.5f) card.Rect.sizeDelta = new Vector2(width, card.Rect.sizeDelta.y);
        }

        private void LateUpdate()
        {
            var metrics = LabScreenLayout.Metrics;
            float scale = metrics.ScaleFactor * (metrics.Phone ? PhoneShare : 1f);
            if (!Mathf.Approximately(scaler.scaleFactor, scale)) scaler.scaleFactor = scale;
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var card in cards)
            {
                bool show = !card.Hidden && card.Anchor != null && card.Anchor.gameObject.activeInHierarchy;
                Vector3 screen = show ? cam.WorldToScreenPoint(card.Anchor.TransformPoint(card.LocalPoint)) : Vector3.zero;
                show &= screen.z > 0f;
                if (card.Rect.gameObject.activeSelf != show) card.Rect.gameObject.SetActive(show);
                card.Group.alpha = card.Covered ? 0f : 1f;
                card.Group.blocksRaycasts = !card.Covered;
                if (show) Fold(card);
                else if (OpenedCard == card.Rect.name) OpenedCard = null;
                if (show && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local))
                    card.Rect.anchoredPosition = Inside(card, local + canvasRect.rect.size * 0.5f + card.Offset);
            }
        }
    }
}
