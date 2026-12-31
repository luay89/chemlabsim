// ChemLabSim v3 — the element card at the top of the periodic table's detail panel
//   sample     a glass cube with the element in its real state (ElementSample.shader); an element of
//              which no visible sample was ever made shows an empty cube and says so
//   facts      name, origin of the name, state, position, mass, temperatures in three units
//   orbitals   point cloud of the whole atom or of any orbital (OrbitalModel)
//   spectrum   visible emission lines (ElementCardData); noble gases, mercury and hydrogen can also be
//              lit as a discharge lamp, in the colour such a lamp is described to have
// Its texts are in both languages (BilingualText). The sourced English texts stay below the card, unchanged (PeriodicTableView.Describe).

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ChemLabSimV3.Engine.Chemistry;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class ElementCardView : MonoBehaviour
    {
        public const string MaterialResource = "RuntimeShaders/ElementSample";
        private const int CloudPoints = 2200;
        private const float SpinPerSecond = 0.35f, GlowPerSecond = 2.5f;

        private static readonly int TintId = Shader.PropertyToID("_Tint"), GlowId = Shader.PropertyToID("_Glow"),
                                    FinishId = Shader.PropertyToID("_Finish"), YawId = Shader.PropertyToID("_Yaw"),
                                    ClockId = Shader.PropertyToID("_Clock");

        private RawImage sample;
        private Material sampleMaterial;
        private DragToTurn sampleDrag, cloudDrag;
        private TextMeshProUGUI symbolText, nameText, badgesText, lookText, originText, factsText;
        private TextMeshProUGUI orbitalText, scaleText, spectrumText, sourceText, lampLabel;
        private MiniTableGraphic miniTable;
        private OrbitalCloudGraphic cloud;
        private SpectrumGraphic spectrum;
        private RectTransform subshellGrid;
        private Button nextOrbital, lamp;
        private readonly List<(Button Button, Image Image, Subshell Shell)> subshellButtons = new List<(Button, Image, Subshell)>();
        private Image wholeAtomButton;

        private ElementRecord element;
        private ElementCardRecord card;
        private List<Subshell> shells = new List<Subshell>();
        private Subshell shown;
        private int orbital;
        private Color glow;
        private float glowTarget, glowNow, yaw = 0.6f;

        public string OrbitalShown { get; private set; } = string.Empty;   // "3dz²", or "atom"
        public bool LampOn => glowTarget > 0f;
        public bool LampAvailable => lamp != null && lamp.gameObject.activeSelf;
        public int LineCount => spectrum != null ? spectrum.LineCount : 0;
        public int CloudCount => cloud != null ? cloud.PointCount : 0;
        /// <summary>The text in the current language as written in the data, before shaping (for checks).</summary>
        public string CardText => BilingualText.InArabic ? arabicText : englishText;
        private string englishText = string.Empty, arabicText = string.Empty;

        // ── Construction ───────────────────────────────────────────────

        public static ElementCardView Create(RectTransform parent)
        {
            var root = Column("ElementCard", parent, 8f);
            var view = root.gameObject.AddComponent<ElementCardView>();
            view.Build(root);
            return view;
        }

        private void Build(RectTransform root)
        {
            // Sample on the left, heading on the right.
            var top = Row("CardTop", root, 210f, 12f);
            var sampleBox = Box("SampleBox", top, new Color(0.035f, 0.055f, 0.09f, 1f));
            Size(sampleBox, 210f, 210f);
            var sampleRect = Fill("Sample", sampleBox, 4f);
            sample = sampleRect.gameObject.AddComponent<RawImage>();
            sampleDrag = sampleRect.gameObject.AddComponent<DragToTurn>();
            sampleDrag.Turned = d => yaw -= d;

            var heading = Column("Heading", top, 5f);
            Flexible(heading);
            symbolText = Text(heading, "Symbol", 30f, Color.white);
            symbolText.fontStyle = FontStyles.Bold;
            nameText = Text(heading, "Name", 25f, LabTheme.TitleColor);
            nameText.fontStyle = FontStyles.Bold;
            badgesText = Text(heading, "Badges", 15f, LabTheme.TextColor);
            lookText = Text(heading, "Look", 15f, LabTheme.TextColor);
            originText = Text(heading, "Origin", 14f, LabTheme.MutedText);
            // Fixed heights, so the lines stay in place from one element to the next.
            OneLine(nameText, 34f);
            OneLine(badgesText, 22f);
            OneLine(lookText, 22f);
            originText.gameObject.AddComponent<LayoutElement>().preferredHeight = 40f;   // may wrap once
            var spacer = new GameObject("Spacer", typeof(RectTransform));
            spacer.transform.SetParent(heading, false);
            spacer.AddComponent<LayoutElement>().flexibleHeight = 1f;
            lamp = AddButton(heading, "DischargeLamp", LabTheme.Accent, ToggleLamp, out lampLabel);
            lamp.gameObject.AddComponent<LayoutElement>().preferredHeight = 36f;

            // Position in the table and the main facts.
            var middle = Row("CardFacts", root, -1f, 12f);
            var tableBox = Box("MiniTableBox", middle, new Color(0.035f, 0.055f, 0.09f, 1f));
            Size(tableBox, 210f, 122f);
            miniTable = Fill("MiniTable", tableBox, 8f).gameObject.AddComponent<MiniTableGraphic>();
            miniTable.raycastTarget = false;
            factsText = Text(middle, "Facts", 14f, LabTheme.TextColor);
            Flexible(factsText.rectTransform);

            // Orbitals.
            Heading(root, "OrbitalsTitle", "Orbitals and electron cloud", "المدارات والسحابة الإلكترونية");
            subshellGrid = NewRect("Subshells", root);
            var grid = subshellGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(58f, 36f);
            grid.spacing = new Vector2(5f, 5f);
            var stage = Box("CloudStage", root, new Color(0.02f, 0.03f, 0.055f, 1f));
            stage.gameObject.AddComponent<LayoutElement>().preferredHeight = 270f;
            cloud = Fill("Cloud", stage, 4f).gameObject.AddComponent<OrbitalCloudGraphic>();
            cloudDrag = cloud.gameObject.AddComponent<DragToTurn>();
            cloudDrag.Turned = d => cloud.Yaw += d;
            scaleText = Text(stage, "ScaleBar", 12f, LabTheme.TextColor);
            var sr = scaleText.rectTransform;
            sr.anchorMin = sr.anchorMax = sr.pivot = Vector2.zero;
            sr.anchoredPosition = new Vector2(18f, 20f);
            sr.sizeDelta = new Vector2(120f, 18f);
            nextOrbital = AddButton(stage, "NextOrbital", LabTheme.ControlColor, NextOrbital, out var nextLabel);
            BilingualText.Set(nextLabel, "Next orbital", "المدار التالي");
            var nr = (RectTransform)nextOrbital.transform;
            nr.anchorMin = nr.anchorMax = nr.pivot = new Vector2(1f, 0f);
            nr.anchoredPosition = new Vector2(-8f, 8f);
            nr.sizeDelta = new Vector2(120f, 36f);
            orbitalText = Text(root, "OrbitalText", 14f, LabTheme.TextColor);

            // Emission spectrum.
            Heading(root, "SpectrumTitle", "Visible emission spectrum", "طيف الانبعاث المرئي");
            var strip = Box("SpectrumBox", root, Color.black);
            strip.gameObject.AddComponent<LayoutElement>().preferredHeight = 84f;
            var lines = Fill("Spectrum", strip, 0f);
            lines.offsetMin = new Vector2(12f, 20f);
            lines.offsetMax = new Vector2(-12f, -6f);
            spectrum = lines.gameObject.AddComponent<SpectrumGraphic>();
            spectrum.raycastTarget = false;
            foreach (int nm in new[] { 400, 450, 500, 550, 600, 650, 700 })
            {
                var tick = Text(lines, "Tick" + nm, 11f, LabTheme.MutedText);
                tick.alignment = TextAlignmentOptions.Top;
                tick.text = nm == 700 ? "700 nm" : nm.ToString(CultureInfo.InvariantCulture);
                var r = tick.rectTransform;
                r.anchorMin = r.anchorMax = new Vector2(SpectrumGraphic.Position(nm), 0f);
                r.pivot = new Vector2(0.5f, 1f);
                r.anchoredPosition = new Vector2(0f, -2f);
                r.sizeDelta = new Vector2(60f, 16f);
            }
            spectrumText = Text(root, "SpectrumText", 14f, LabTheme.TextColor);
            sourceText = Text(root, "SpectrumSource", 12f, LabTheme.MutedText);
            Heading(root, "DetailsTitle", "Full data and sources", "البيانات الكاملة ومصادرها (بالإنجليزية)");
        }

        // ── Showing an element ─────────────────────────────────────────

        /// <summary>Fills the card; hides it when the element has no card data.</summary>
        public void Show(ElementRecord e, ElementTable table, ElementCardData data, IReadOnlyDictionary<string, Color> categoryColours)
        {
            bool found = data.TryGet(e.z, out card);
            gameObject.SetActive(found);
            englishText = arabicText = string.Empty;
            if (!found) return;
            element = e;

            symbolText.text = $"{e.symbol}  <size=55%><color=#9FB3C8>{e.z}</color></size>";
            Put(nameText, e.name, $"{card.nameAr}  <size=65%><color=#9FB3C8>{e.name}</color></size>");
            Put(badgesText, ElementCardText.CategoryEn(e.category) + "  ·  " + ElementCardText.State(e.stateAtRoomConditions, false),
                            ElementCardText.Category(e.category) + "  ·  " + ElementCardText.State(e.stateAtRoomConditions));
            Put(lookText, card.lookEn, card.lookAr);
            Put(originText, "Name: " + card.originEn, "أصل الاسم: " + card.originAr);
            miniTable.Set(table.All, categoryColours, e.z);

            if (!ElectronShells.TryParse(e.electronConfiguration.text, e.z, out shells)) shells.Clear();
            Put(factsText, ElementCardText.Facts(e, shells, false), ElementCardText.Facts(e, shells));

            ShowSample();
            BuildSubshellButtons();
            if (shells.Count > 0) ShowOrbital(ElectronShells.Characteristic(shells), 0);
            else ClearCloud();

            spectrum.SetLines(card.lines);
            bool any = card.lines.Count > 0;
            string Note(string text) => any ? "\n<color=#9FB3C8>" + text + "</color>" : string.Empty;
            Put(spectrumText, ElementCardText.Spectrum(card, false) + Note(ElementCardText.SpectrumNoteEn),
                              ElementCardText.Spectrum(card) + Note(ElementCardText.SpectrumNote));
            sourceText.gameObject.SetActive(any);
            sourceText.text = any ? $"Source: {data.LinesSource} — {data.LinesUrl}" : string.Empty;
        }

        private void Put(TextMeshProUGUI label, string english, string arabic)
        {
            englishText += english + "\n";
            arabicText += arabic + "\n";
            BilingualText.Set(label, english, arabic);
        }

        // ── Sample ─────────────────────────────────────────────────────

        private void ShowSample()
        {
            EnsureMaterial();
            if (sampleMaterial != null)
            {
                var tint = Color.black;
                if (!string.IsNullOrEmpty(card.colour)) ColorUtility.TryParseHtmlString("#" + card.colour, out tint);
                sampleMaterial.SetColor(TintId, tint);
                sampleMaterial.SetFloat(FinishId, card.FinishCode);
            }
            glowTarget = glowNow = 0f;
            if (card.HasLamp && ColorUtility.TryParseHtmlString("#" + card.lampColour, out var lit)) glow = lit.linear;
            lamp.gameObject.SetActive(card.HasLamp);
            LabelLamp();
        }

        private void EnsureMaterial()
        {
            if (sampleMaterial != null) return;
            // The material in Resources keeps the shader in player builds.
            var source = Resources.Load<Material>(MaterialResource);
            sample.enabled = source != null;
            if (source == null)
            {
                Debug.LogWarning("[ElementCardView] Resources/" + MaterialResource + ".mat is missing; the sample is not drawn.");
                return;
            }
            sampleMaterial = new Material(source) { name = "ElementSample (card)" };
            sample.material = sampleMaterial;
        }

        public void ToggleLamp()
        {
            glowTarget = glowTarget > 0f ? 0f : 1f;
            LabelLamp();
        }

        private void LabelLamp() => BilingualText.Set(lampLabel,
            glowTarget > 0f ? $"Lamp off ({card.lampEn})" : "Light the discharge lamp",
            glowTarget > 0f ? $"إطفاء المصباح ({card.lampAr})" : "تشغيل مصباح التفريغ");

        // ── Orbitals ───────────────────────────────────────────────────

        private void BuildSubshellButtons()
        {
            foreach (var b in subshellButtons) Discard(b.Button.gameObject);
            subshellButtons.Clear();
            if (wholeAtomButton != null) Discard(wholeAtomButton.gameObject);
            wholeAtomButton = null;
            subshellGrid.gameObject.SetActive(shells.Count > 0);
            if (shells.Count == 0) return;
            var whole = AddButton(subshellGrid, "Subshell_atom", LabTheme.ControlColor, ShowWholeAtom, out var label);
            BilingualText.Set(label, "Atom", "الذرة");
            wholeAtomButton = whole.GetComponent<Image>();
            foreach (var s in shells)
            {
                var shell = s;
                var button = AddButton(subshellGrid, "Subshell_" + s.Name, LabTheme.ControlColor, () => ShowOrbital(shell, 0), out var t);
                t.text = $"{s.Name}<voffset=0.4em><size=85%>{s.Electrons}</size></voffset>";
                t.fontSizeMax = 18f;
                subshellButtons.Add((button, button.GetComponent<Image>(), s));
            }
        }

        public void ShowOrbital(Subshell shell, int index)
        {
            shown = shell;
            orbital = index;
            string name = OrbitalModel.Name(shell.N, shell.L, index);
            cloud.SetPoints(OrbitalModel.SampleOrbital(element.z, shells, shell.N, shell.L, index, CloudPoints));
            bool hydrogen = element.z == 1;
            double radius = OrbitalModel.MeanRadiusPm(element.z, shells, shell.N, shell.L);
            string Text(bool arabic) => ElementCardText.Orbital(name, shell.Electrons, shell.Capacity, radius, hydrogen, arabic) + "\n<color=#9FB3C8>"
                                      + (arabic ? ElementCardText.OrbitalNote(hydrogen) : ElementCardText.OrbitalNoteEn(hydrogen)) + "</color>";
            Describe(name, Text(false), Text(true));
            nextOrbital.gameObject.SetActive(shell.OrbitalCount > 1);
        }

        public void ShowWholeAtom()
        {
            cloud.SetPoints(OrbitalModel.SampleAtom(element.z, shells, CloudPoints));
            Describe("atom", ElementCardText.WholeAtomEn, ElementCardText.WholeAtom);
            nextOrbital.gameObject.SetActive(false);
        }

        public void NextOrbital() => ShowOrbital(shown, (orbital + 1) % shown.OrbitalCount);

        private void Describe(string name, string english, string arabic)
        {
            OrbitalShown = name;
            BilingualText.Set(orbitalText, english, arabic);
            scaleText.text = cloud.ScaleBarPm.ToString("0.##", CultureInfo.InvariantCulture) + " pm";
            wholeAtomButton.color = name == "atom" ? LabTheme.Accent : LabTheme.ControlColor;
            foreach (var b in subshellButtons)
                b.Image.color = name != "atom" && b.Shell.Name == shown.Name ? LabTheme.Accent : LabTheme.ControlColor;
        }

        private void ClearCloud()
        {
            cloud.SetPoints(null);
            OrbitalShown = string.Empty;
            scaleText.text = string.Empty;
            nextOrbital.gameObject.SetActive(false);
            BilingualText.Set(orbitalText, "The electron configuration of this element is not available.", "التوزيع الإلكتروني غير متاح لهذا العنصر.");
        }

        // ── Animation ──────────────────────────────────────────────────

        private void Update()
        {
            if (card == null) return;
            float dt = Time.unscaledDeltaTime;
            if (!cloudDrag.Turning) cloud.Yaw += SpinPerSecond * dt;
            if (!sampleDrag.Turning) yaw += SpinPerSecond * dt;
            if (sampleMaterial == null) return;
            glowNow = Mathf.MoveTowards(glowNow, glowTarget, GlowPerSecond * dt);
            // A masked graphic is drawn with a copy of its material, so write to the one in use.
            var live = sample.materialForRendering;
            Apply(sampleMaterial);
            if (live != null && live != sampleMaterial) Apply(live);
        }

        private void Apply(Material m)
        {
            m.SetFloat(YawId, yaw);
            m.SetFloat(ClockId, Time.unscaledTime % 1000f);
            m.SetVector(GlowId, new Vector4(glow.r, glow.g, glow.b, glowNow));   // already linear
        }

        private void OnDestroy()
        {
            if (sampleMaterial != null) Discard(sampleMaterial);
        }

        // ── Building blocks ────────────────────────────────────────────

        private static void Discard(Object o)
        {
            if (UnityEngine.Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        private static RectTransform NewRect(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Column(string name, RectTransform parent, float spacing)
        {
            var r = NewRect(name, parent);
            var layout = r.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return r;
        }

        private static RectTransform Row(string name, RectTransform parent, float height, float spacing)
        {
            var r = NewRect(name, parent);
            var layout = r.gameObject.AddComponent<HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            if (height > 0f) r.gameObject.AddComponent<LayoutElement>().minHeight = height;
            return r;
        }

        private static RectTransform Box(string name, RectTransform parent, Color colour)
        {
            var r = NewRect(name, parent);
            LabTheme.Round(r.gameObject.AddComponent<Image>(), colour, 2f);
            r.GetComponent<Image>().raycastTarget = false;
            return r;
        }

        private static RectTransform Fill(string name, RectTransform parent, float margin)
        {
            var r = NewRect(name, parent);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            r.offsetMin = Vector2.one * margin;
            r.offsetMax = -Vector2.one * margin;
            return r;
        }

        private static void Size(RectTransform r, float width, float height)
        {
            var e = r.gameObject.AddComponent<LayoutElement>();
            e.minWidth = e.preferredWidth = width;
            e.minHeight = e.preferredHeight = height;
        }

        /// <summary>Takes the width left in its row (a text would otherwise claim its unwrapped width).</summary>
        private static void Flexible(RectTransform r)
        {
            var e = r.gameObject.AddComponent<LayoutElement>();
            e.minWidth = 0f;
            e.preferredWidth = 1f;
            e.flexibleWidth = 1f;
        }

        private static TextMeshProUGUI Text(RectTransform parent, string name, float size, Color colour)
        {
            var t = UiKit.Text(parent, name, size, colour);
            t.alignment = TextAlignmentOptions.TopLeft;   // BilingualText moves it to the right in Arabic
            return t;
        }

        /// <summary>One line of a fixed height; a text too long for it shrinks to fit.</summary>
        private static void OneLine(TextMeshProUGUI t, float height)
        {
            t.enableWordWrapping = false;
            t.enableAutoSizing = true;
            t.fontSizeMax = t.fontSize;
            t.fontSizeMin = 9f;
            t.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        }

        private static void Heading(RectTransform parent, string name, string english, string arabic)
        {
            var t = Text(parent, name, 17f, LabTheme.TitleColor);
            t.fontStyle = FontStyles.Bold;
            t.margin = new Vector4(0f, 8f, 0f, 0f);
            BilingualText.Set(t, english, arabic);
        }

        private static Button AddButton(RectTransform parent, string name, Color colour, UnityEngine.Events.UnityAction onClick, out TextMeshProUGUI label)
        {
            var button = UiKit.AddButton(parent, name, string.Empty, colour, onClick);
            label = button.GetComponentInChildren<TextMeshProUGUI>();
            return button;
        }
    }
}
