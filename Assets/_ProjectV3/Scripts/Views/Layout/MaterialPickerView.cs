// ChemLabSim v3 — material picker: a coloured category bar above the hint line, in both languages
// A category opens a sheet of cards. A card's stripe has the colour from MaterialCatalog (strong
// acid red, weak acid orange, base purple, otherwise the substance's own colour); below the name
// are its formula, state and hazard level. Tapping a card puts the substance in reagent A or B
// (LabInputController.SelectBottle); after A the sheet moves on to B. Solutions can be taken
// diluted. The reagent lists in Lab Controls keep working and always show the same choice.
// The indicator shelf shows the colour of each indicator from pH 0 to 14; an indicator is
// chosen for a titration in the Tests tab.

using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Engine.Assistant;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Engine.Materials;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class MaterialPickerView : MonoBehaviour
    {
        public const float BarHeight = 44f;
        private const float SheetHeight = 370f, Gap = 6f;
        private const float SheetFrame = 114f;   // header and description around the cards
        private const float NextRow = 14f;       // edge of the row below, which shows that the cards scroll
        private const float ChipWidth = 92f;
        private static readonly Vector2 CardSize = new Vector2(168f, 92f);

        private LabInputController input;
        private HouseholdCatalog household;
        private RectTransform bar, sheet, cards;
        private ScrollRect barScroll, cardScroll;
        private TextMeshProUGUI info;
        private readonly Dictionary<MaterialShelf, Image> chips = new Dictionary<MaterialShelf, Image>();
        private readonly Image[] slotImages = new Image[2];
        private readonly List<(int Dilution, Image Image)> dilutionImages = new List<(int, Image)>();
        private MaterialShelf shelf;
        private int slot;                 // 0 = reagent A, 1 = reagent B
        private int dilution = 1;
        private BottleChoice lastPick;
        private int lastSlot;

        public event System.Action Opening;
        public bool IsOpen => sheet != null && sheet.gameObject.activeSelf;
        public MaterialShelf Shelf => shelf;
        public int CardCount { get; private set; }
        public string InfoText { get; private set; } = string.Empty;

        // ── Construction ───────────────────────────────────────────────

        public static MaterialPickerView Create(RectTransform parent)
        {
            var go = new GameObject("MaterialPicker", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
            var view = go.AddComponent<MaterialPickerView>();
            view.Build(rect);
            return view;
        }

        /// <summary>Bottom centre of the free space between the side columns.</summary>
        /// <param name="sheetCentre">The cards may be wider than the bar, which shares its row with other buttons.</param>
        public void Place(float centreX, float bottom, float width, float available, float sheetCentre, float sheetWidth)
        {
            var rect = (RectTransform)transform;
            rect.anchoredPosition = new Vector2(centreX, bottom);
            rect.sizeDelta = new Vector2(width, BarHeight);
            // A wide screen shares the space out; a narrow one scrolls.
            float chip = Mathf.Max(ChipWidth, (width - Gap * (chips.Count - 1)) / chips.Count);
            foreach (var image in chips.Values) image.GetComponent<LayoutElement>().minWidth = chip;
            if (Mathf.Abs(width - barWidth) > 1f)
            {
                barWidth = width;
                toFirst = 2;
            }
            sheet.anchoredPosition = new Vector2(sheetCentre - centreX, Gap);
            sheet.sizeDelta = new Vector2(sheetWidth - width, SheetHeightFor(available));
        }

        /// <summary>Whole rows of cards and the edge of the next one.</summary>
        private static float SheetHeightFor(float available)
        {
            float row = CardSize.y + Gap, room = Mathf.Min(SheetHeight, available * 0.79f) - SheetFrame - NextRow;
            return SheetFrame + NextRow + Mathf.Max(1f, Mathf.Floor(room / row)) * row;
        }

        private void Build(RectTransform root)
        {
            barScroll = Scroll(root, "CategoryBar", horizontal: true, out bar);
            Fill((RectTransform)barScroll.transform);
            barLayout = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            var layout = barLayout;
            layout.spacing = Gap;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
            foreach (var s in MaterialCatalog.Shelves)
            {
                var chosen = s;
                var button = Button(bar, "Shelf_" + s, MaterialCatalog.NameEn(s), MaterialCatalog.NameAr(s), Hex(MaterialCatalog.ColourOf(s)), 15f, () => Toggle(chosen));
                button.gameObject.AddComponent<LayoutElement>().minWidth = ChipWidth;
                chips[s] = (Image)button.targetGraphic;
            }

            sheet = Rect("MaterialSheet", root);
            sheet.anchorMin = new Vector2(0f, 1f);
            sheet.anchorMax = new Vector2(1f, 1f);
            sheet.pivot = new Vector2(0.5f, 0f);
            sheet.anchoredPosition = new Vector2(0f, Gap);
            LabTheme.Round(sheet.gameObject.AddComponent<Image>(), new Color(0.05f, 0.075f, 0.12f, 0.97f));

            // Header: where the substance goes, how strong, close (from the right in Arabic).
            var header = Rect("Header", sheet);
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = Vector2.one;
            header.offsetMin = new Vector2(10f, -50f);
            header.offsetMax = new Vector2(-10f, -8f);
            headerLayout = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            var hl = headerLayout;
            hl.spacing = Gap;
            hl.childControlWidth = hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = true;
            Sized(Button(header, "ClosePicker", "Close", "إغلاق", LabTheme.ControlColor, 14f, Close), 64f, 0f);
            for (int i = BottleChoice.Dilutions.Length - 1; i >= 0; i--)
            {
                int d = BottleChoice.Dilutions[i];
                var b = Button(header, "Dilution_" + d, d == 1 ? "Stock" : "1/" + d, d == 1 ? "مركّز" : "1/" + d, LabTheme.ControlColor, 14f, () => SetDilution(d));
                Sized(b, 52f, 0f);
                dilutionImages.Add((d, (Image)b.targetGraphic));
            }
            for (int i = 1; i >= 0; i--)
            {
                int target = i;
                var b = Button(header, i == 0 ? "ToReagentA" : "ToReagentB", i == 0 ? "A: in the beaker" : "B: poured in", i == 0 ? "A: في الكأس" : "B: تُصب عليه", LabTheme.ControlColor, 14f, () => SetSlot(target));
                Sized(b, 90f, 1f);
                slotImages[i] = (Image)b.targetGraphic;
            }

            info = UiKit.Text(sheet, "Info", 14f, LabTheme.TextColor);
            info.alignment = TextAlignmentOptions.MidlineLeft;   // BilingualText turns it round
            info.enableAutoSizing = true;
            info.fontSizeMin = 10f;
            info.fontSizeMax = 14f;
            info.rectTransform.anchorMin = Vector2.zero;
            info.rectTransform.anchorMax = new Vector2(1f, 0f);
            info.rectTransform.offsetMin = new Vector2(12f, 6f);
            info.rectTransform.offsetMax = new Vector2(-12f, 54f);

            cardScroll = Scroll(sheet, "Cards", horizontal: false, out cards);
            var area = (RectTransform)cardScroll.transform;
            Fill(area);
            area.offsetMin = new Vector2(10f, 58f);
            area.offsetMax = new Vector2(-10f, -56f);
            grid = cards.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = CardSize;
            grid.spacing = new Vector2(Gap, Gap);
            grid.childAlignment = TextAnchor.UpperCenter;

            sheet.gameObject.SetActive(false);
            SetDirection();
            Highlight();
        }

        private HorizontalLayoutGroup barLayout, headerLayout;
        private GridLayoutGroup grid;

        /// <summary>The first category, slot A and the first card stand where reading starts.</summary>
        private void SetDirection()
        {
            bool arabic = BilingualText.InArabic;
            barLayout.reverseArrangement = arabic;
            headerLayout.reverseArrangement = !arabic;   // built from the left end of the Arabic order
            grid.startCorner = arabic ? GridLayoutGroup.Corner.UpperRight : GridLayoutGroup.Corner.UpperLeft;
            toFirst = 2;
        }

        private void OnLanguageChanged(LanguageChangedEvent e) => SetDirection();

        private float barWidth;
        private int toFirst = 2;   // frames until the new width is laid out

        // The first categories (water, acids) are at the end where reading starts; a new width starts there again.
        private void LateUpdate()
        {
            if (toFirst > 0 && --toFirst == 0) barScroll.horizontalNormalizedPosition = BilingualText.InArabic ? 1f : 0f;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnMixed);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnNotFound);
            EventBus.Subscribe<LanguageChangedEvent>(OnLanguageChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnMixed);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnNotFound);
            EventBus.Unsubscribe<LanguageChangedEvent>(OnLanguageChanged);
        }

        // The sheet covers part of the bench, so it leaves when the student mixes.
        private void OnMixed(ReactionEvaluatedEvent e) => Close();
        private void OnNotFound(ReactionNotFoundEvent e) => Close();

        // ── Actions ────────────────────────────────────────────────────

        public void Toggle(MaterialShelf chosen)
        {
            if (IsOpen && shelf == chosen) Close();
            else Open(chosen);
        }

        public void Open(MaterialShelf chosen)
        {
            if (!IsOpen)
            {
                Opening?.Invoke();
                slot = 0;
                dilution = 1;
                lastPick = null;
                SetInfo("Choose the substance in the beaker (A), then the one poured into it (B), then press Mix.",
                        "اختر المادة التي في الكأس (A)، ثم المادة التي تُصب عليها (B)، ثم اضغط «اخلط» (Mix).");
            }
            shelf = chosen;
            sheet.gameObject.SetActive(true);
            Fill(chosen);
            Highlight();
        }

        public void Close()
        {
            sheet.gameObject.SetActive(false);
            Highlight();
        }

        public void SetSlot(int target)
        {
            slot = target;
            Highlight();
        }

        /// <summary>Strength of the next solution, and of the one just picked.</summary>
        public void SetDilution(int d)
        {
            dilution = d;
            Highlight();
            if (lastPick != null) Pick(new BottleChoice { Formula = lastPick.Formula, Product = lastPick.Product }, lastSlot);
        }

        private void PickNew(BottleChoice bottle)
        {
            int target = slot;
            if (Pick(bottle, target) && target == 0) SetSlot(1);
        }

        private bool Pick(BottleChoice bottle, int target)
        {
            if (!FindInput() || !input.TryGetLabMaterial(bottle.Formula, out var lab)) return false;

            // The reagents must be different substances. A new A replaces a B left over from the last
            // experiment; otherwise say where the substance already is, instead of letting Mix refuse it.
            var current = input.CurrentInput;
            if (target == 0 && current.ReagentB == bottle.Formula) input.ClearReagent(1);
            var slots = new[] { current.ReagentA, target == 0 ? string.Empty : current.ReagentB, current.ReagentC, current.ReagentD };
            for (int i = 0; i < slots.Length; i++)
                if (i != target && slots[i] == bottle.Formula)
                {
                    SetInfo($"This substance is already in slot {"ABCD"[i]}. Choose another one.",
                            $"هذه المادة موجودة في الخانة {"ABCD"[i]}. اختر مادة مختلفة.");
                    return false;
                }

            var own = bottle.AsMaterial(lab);
            bottle.Dilution = own.stockConcentrationM > 0f ? dilution : 1;
            if (!input.SelectBottle(target, bottle)) return false;
            lastPick = bottle;
            lastSlot = target;
            var chosen = bottle.AsMaterial(lab);
            SetInfo(Describe(bottle, chosen, target, false), Describe(bottle, chosen, target, true));
            return true;
        }

        private static string Describe(BottleChoice bottle, ChemicalMaterial m, int target, bool arabic)
        {
            string text = $"<b>{(target == 0 ? "A" : "B")}: {m.GetDisplayName(arabic ? 1 : 0)}</b>";
            if (m.stockConcentrationM > 0f) text += (arabic ? "، التركيز " : ", concentration ") + BottleChoice.Molar(m.stockConcentrationM);
            if (bottle.Product == null) return text;
            string note = arabic ? bottle.Product.noteAr : bottle.Product.noteEn, warning = arabic ? bottle.Product.warningAr : bottle.Product.warningEn;
            if (note.Length > 0) text += ". " + note;
            if (warning.Length > 0) text += $" <color=#FF8A7A>{warning}</color>";
            return text;
        }

        private void SetInfo(string english, string arabic)
        {
            InfoText = BilingualText.InArabic ? arabic : english;
            BilingualText.Set(info, english, arabic);
        }

        private void Highlight()
        {
            foreach (var pair in chips)
            {
                var c = Hex(MaterialCatalog.ColourOf(pair.Key));
                pair.Value.color = !IsOpen || pair.Key == shelf ? c : Color.Lerp(c, LabTheme.PanelColor, 0.55f);
            }
            for (int i = 0; i < slotImages.Length; i++) slotImages[i].color = i == slot ? LabTheme.Accent : LabTheme.ControlColor;
            foreach (var (d, image) in dilutionImages) image.color = d == dilution ? LabTheme.Accent : LabTheme.ControlColor;
        }

        // ── Cards ──────────────────────────────────────────────────────

        private void Fill(MaterialShelf chosen)
        {
            foreach (Transform child in cards)
            {
                child.gameObject.SetActive(false);   // Destroy waits for the end of the frame
                Destroy(child.gameObject);
            }
            CardCount = 0;
            if (chosen == MaterialShelf.Indicators)
                foreach (var indicator in Indicators.All) IndicatorCard(indicator);
            else if (FindInput() && chosen == MaterialShelf.Household)
                foreach (var item in Household().items)
                {
                    if (!input.AvailableReagents.Contains(item.formula) || !input.TryGetLabMaterial(item.formula, out var lab)) continue;
                    MaterialCard(item.id, new BottleChoice { Formula = item.formula, Product = item }, lab);
                }
            else if (input != null)
                foreach (string formula in input.AvailableReagents.OrderBy(f => f, System.StringComparer.OrdinalIgnoreCase))
                    if (input.TryGetLabMaterial(formula, out var lab) && MaterialCatalog.ShelfOf(lab) == chosen)
                        MaterialCard(formula, new BottleChoice { Formula = formula }, lab);
            cardScroll.verticalNormalizedPosition = 1f;
        }

        private void MaterialCard(string id, BottleChoice bottle, ChemicalMaterial lab)
        {
            var m = bottle.AsMaterial(lab);
            var card = Card("Card_" + id, Hex(MaterialCatalog.CardColour(m)), m.GetDisplayName(0), m.GetDisplayName(1));
            card.gameObject.AddComponent<Button>().onClick.AddListener(
                () => PickNew(new BottleChoice { Formula = bottle.Formula, Product = bottle.Product }));

            var formula = Line(card, "Formula", 0.24f, 0.46f, 14f, LabTheme.TitleColor);
            formula.text = bottle.Formula == "Milk" ? string.Empty : Data.ChemText.Formula(bottle.Formula);
            var foot = Line(card, "State", 0.03f, 0.26f, 12f, LabTheme.MutedText);
            string strength = m.stockConcentrationM > 0f ? " " + BottleChoice.Molar(m.stockConcentrationM) : string.Empty;
            BilingualText.Set(foot, MaterialCatalog.StateEn(m.GetState()) + strength + Hazard(", ", MaterialCatalog.HazardEn(m.hazardLevel), m.hazardLevel),
                                    MaterialCatalog.StateAr(m.GetState()) + strength + Hazard("، ", MaterialCatalog.HazardAr(m.hazardLevel), m.hazardLevel));
        }

        private static string Hazard(string comma, string text, string level)
            => text.Length > 0 ? $"{comma}<color={HazardColour(level)}>{text}</color>" : string.Empty;

        private void IndicatorCard(IndicatorEntry indicator)
        {
            var card = Card("Card_" + indicator.Name, Hex(MaterialCatalog.ColourOf(MaterialShelf.Indicators)),
                            ContentsPanelView.IndicatorNameEn(indicator.Name), ContentsPanelView.IndicatorNameAr(indicator.Name));
            const int steps = 15;   // pH 0, 1 … 14
            for (int ph = 0; ph < steps; ph++)
            {
                var cell = Rect("pH" + ph, card);
                cell.anchorMin = new Vector2(Mathf.Lerp(0.05f, 0.95f, ph / (float)steps), 0.28f);
                cell.anchorMax = new Vector2(Mathf.Lerp(0.05f, 0.95f, (ph + 1) / (float)steps), 0.46f);
                cell.offsetMin = cell.offsetMax = Vector2.zero;
                var rgba = Indicators.ColourAt(indicator, ph);
                var image = cell.gameObject.AddComponent<Image>();
                image.color = new Color(rgba[0], rgba[1], rgba[2], 1f);
                image.raycastTarget = false;
            }
            var foot = Line(card, "Range", 0.03f, 0.24f, 11f, LabTheme.MutedText);
            BilingualText.Set(foot, $"changes from pH {indicator.LowPh:0.0} to {indicator.HighPh:0.0}", $"يتغير بين pH {indicator.LowPh:0.0} و {indicator.HighPh:0.0}");
            card.gameObject.AddComponent<Button>().onClick.AddListener(
                () => SetInfo("The strip runs from pH 0 on the left to pH 14 on the right. Choose the indicator for a titration in the Tests tab.",
                              "الشريط من pH 0 في اليسار إلى pH 14 في اليمين. اختر الكاشف للمعايرة من تبويب «تجارب» (Tests)."));
        }

        private RectTransform Card(string name, Color stripe, string english, string arabic)
        {
            var card = Rect(name, cards);
            LabTheme.Round(card.gameObject.AddComponent<Image>(), LabTheme.ControlColor, 2f);
            var band = Rect("Stripe", card);
            band.anchorMin = new Vector2(0f, 1f);
            band.anchorMax = Vector2.one;
            band.offsetMin = new Vector2(8f, -9f);
            band.offsetMax = new Vector2(-8f, -4f);
            var image = band.gameObject.AddComponent<Image>();
            image.color = stripe;
            image.raycastTarget = false;
            var label = Line(card, "Name", 0.46f, 0.88f, 15f, LabTheme.TextColor);
            label.fontStyle = FontStyles.Bold;
            BilingualText.Set(label, english, arabic);
            CardCount++;
            return card;
        }

        private static string HazardColour(string level) => level == "high" ? "#FF8A7A" : level == "medium" ? "#FFBD47" : "#9FB3C8";

        private bool FindInput()
        {
            if (input == null) input = FindObjectOfType<LabInputController>();
            return input != null;
        }

        private HouseholdCatalog Household() => household ?? (household = HouseholdCatalog.Load());

        // ── Small builders ─────────────────────────────────────────────

        private static TextMeshProUGUI Line(RectTransform card, string name, float bottom, float top, float size, Color colour)
        {
            var t = UiKit.Text(card, name, size, colour);
            t.rectTransform.anchorMin = new Vector2(0f, bottom);
            t.rectTransform.anchorMax = new Vector2(1f, top);
            t.rectTransform.offsetMin = new Vector2(6f, 0f);
            t.rectTransform.offsetMax = new Vector2(-6f, 0f);
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMin = 9f;
            t.fontSizeMax = size;
            return t;
        }

        private static Button Button(RectTransform row, string name, string english, string arabic, Color colour, float size, UnityEngine.Events.UnityAction onClick)
        {
            var button = UiKit.AddButton(row, name, string.Empty, colour, onClick);
            var text = button.GetComponentInChildren<TextMeshProUGUI>();
            text.fontSizeMax = size;
            BilingualText.Set(text, english, arabic);
            return button;
        }

        private static void Sized(Button button, float minWidth, float flexible)
        {
            var element = button.gameObject.AddComponent<LayoutElement>();
            element.minWidth = element.preferredWidth = minWidth;
            element.flexibleWidth = flexible;
        }

        private static ScrollRect Scroll(RectTransform parent, string name, bool horizontal, out RectTransform content)
        {
            var root = Rect(name, parent);
            root.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);   // catches drags between the items
            root.gameObject.AddComponent<RectMask2D>();
            content = Rect("Content", root);
            content.anchorMin = horizontal ? Vector2.zero : new Vector2(0f, 1f);
            content.anchorMax = horizontal ? new Vector2(0f, 1f) : Vector2.one;
            content.pivot = horizontal ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
            if (horizontal) fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            else fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = root;
            scroll.content = content;
            scroll.horizontal = horizontal;
            scroll.vertical = !horizontal;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            return scroll;
        }

        private static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static void Fill(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.gray;
    }
}
