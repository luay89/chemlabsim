// ChemLabSim v3 — Molecules: a full-screen panel over the lab that shows the overall bond changes of
// a reaction with molecules (MolecularReactionScript). Opened from the "View molecules" row at the top
// of the Result tab, which appears only for a reaction in MolecularReactionCatalog whose script matches
// the equation stored in reactions.json.
//
// Everything shown comes from data: the structures (measured lengths and angles), the bonds broken and
// formed (computed by the script), ΔH° and its source (reactions.json), and whether the reaction ran
// at the student's conditions (the last ReactionEvaluatedEvent). The panel labels itself as an
// illustration of the overall change, not the mechanism.

using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Data;
using ChemLabSimV3.Domain.MolecularSimulation;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Views.Layout
{
    public class MoleculeView : MonoBehaviour
    {
        private const float Duration = 9f;          // seconds for reactants → products
        private const float StageMargin = 28f;      // px kept free around the molecules
        private const float BondWidthA = 0.09f;      // bond line width, in ångström of the drawing

        private static readonly Dictionary<string, Color> AtomColours = new Dictionary<string, Color>
        {
            // CPK convention; every atom also carries its symbol, so colour is never the only cue.
            { "H", new Color(0.93f, 0.95f, 0.98f) },
            { "O", new Color(0.90f, 0.22f, 0.20f) },
        };
        // Drawn diameters in ångström of the drawing: readable, not to scale (the note says so).
        private static readonly Dictionary<string, float> AtomSizesA = new Dictionary<string, float>
        {
            { "H", 0.62f }, { "O", 0.95f },
        };

        private static Sprite circle;

        private RectTransform stage;
        private TextMeshProUGUI titleText, equationText, phaseText, statusText, noteText;
        private TextMeshProUGUI playLabel;
        private readonly Dictionary<string, RectTransform> atoms = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, TextMeshProUGUI> atomLabels = new Dictionary<string, TextMeshProUGUI>();
        private float scale = 40f;   // px per ångström, fitted to the stage (FitScale)
        private Vec2 centre;          // middle of everything the animation draws
        private Vector2 fittedFor;    // stage size the scale was fitted to
        private LayoutElement headerElement, controlsElement;
        private float sizedForDpi = -1f, sizedForScale = -1f;

        // Design sizes in canvas units; on dense phone screens they are raised to the physical
        // minimums below (Android guidance: 48 dp touch targets, 12 sp text).
        private const float ControlsHeight = 44f, HeaderHeight = 34f;
        private const float MinTouchDp = 48f, MinTextSp = 12f;
        private static readonly (string Name, float Size)[] TextSizes =
        {
            ("Title", 20f), ("Equation", 22f), ("PhaseText", 17f), ("StatusText", 15f), ("Note", 12.5f),
        };
        private readonly Dictionary<ScriptBond, List<Image>> bonds = new Dictionary<ScriptBond, List<Image>>();

        private MolecularReactionScript script;
        private ReactionEntry reaction;
        private bool ranAtConditions = true;
        private float time;          // 0..1
        private bool playing;

        public bool IsOpen => gameObject.activeSelf;
        public MolecularPhase Phase => MolecularReactionScript.PhaseAt(time);
        public string PhaseText => phaseText != null ? phaseText.text : string.Empty;
        public string StatusText => statusText != null ? statusText.text : string.Empty;
        public float Progress => time;

        // ── Construction ───────────────────────────────────────────────

        public static MoleculeView Create(RectTransform parent)
        {
            var go = new GameObject("MoleculeScreen", typeof(RectTransform), typeof(Image));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            go.GetComponent<Image>().color = new Color(0.03f, 0.045f, 0.07f, 1f);
            var canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            go.AddComponent<GraphicRaycaster>();
            var view = go.AddComponent<MoleculeView>();
            view.Build(rect);
            go.SetActive(false);
            return view;
        }

        private void Build(RectTransform root)
        {
            var column = NewRect("Column", root);
            column.anchorMin = Vector2.zero;
            column.anchorMax = Vector2.one;
            column.offsetMin = new Vector2(24f, 16f);
            column.offsetMax = new Vector2(-24f, -16f);
            var layout = column.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var header = UiKit.Row(column, "Header");
            titleText = UiKit.Text(header, "Title", 20f, LabTheme.TitleColor);
            titleText.fontStyle = FontStyles.Bold;
            titleText.gameObject.AddComponent<LayoutElement>().flexibleWidth = 4f;
            // Rows must not stretch: a HorizontalLayoutGroup that force-expands reports a flexible
            // height, which would take space from the stage.
            headerElement = header.GetComponent<LayoutElement>();
            headerElement.flexibleHeight = 0f;
            var close = UiKit.AddButton(header, "CloseMolecules", "Close", LabTheme.ControlColor, Close);
            close.gameObject.AddComponent<LayoutElement>().preferredWidth = 110f;

            equationText = UiKit.Text(column, "Equation", 22f, LabTheme.TextColor);
            equationText.alignment = TextAlignmentOptions.Center;

            // The lab is landscape-only, so the view is split side by side: the molecules on the
            // left take the full height, the explanation and controls sit on the right. (Stacked
            // vertically, a short phone screen left the stage only a thin strip.)
            var body = NewRect("Body", column);
            body.gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;
            var bodyLayout = body.gameObject.AddComponent<HorizontalLayoutGroup>();
            bodyLayout.spacing = 16f;
            bodyLayout.childControlWidth = bodyLayout.childControlHeight = true;
            bodyLayout.childForceExpandWidth = false;
            bodyLayout.childForceExpandHeight = true;

            stage = NewRect("Stage", body);
            var stageElement = stage.gameObject.AddComponent<LayoutElement>();
            stageElement.flexibleWidth = 1.2f;
            stageElement.minWidth = 240f;
            stageElement.preferredWidth = 1f;   // widths come from the flexible ratio, not content
            var stageBg = stage.gameObject.AddComponent<Image>();
            LabTheme.Round(stageBg, new Color(0.06f, 0.09f, 0.14f, 1f));
            stageBg.raycastTarget = false;
            stage.gameObject.AddComponent<RectMask2D>();

            var side = NewRect("Side", body);
            var sideElement = side.gameObject.AddComponent<LayoutElement>();
            sideElement.flexibleWidth = 1f;
            sideElement.minWidth = 240f;
            sideElement.preferredWidth = 1f;    // long texts would otherwise claim their unwrapped width
            var sideLayout = side.gameObject.AddComponent<VerticalLayoutGroup>();
            sideLayout.spacing = 8f;
            sideLayout.childControlWidth = sideLayout.childControlHeight = true;
            sideLayout.childForceExpandWidth = true;
            sideLayout.childForceExpandHeight = false;

            phaseText = UiKit.Text(side, "PhaseText", 17f, LabTheme.TextColor);
            statusText = UiKit.Text(side, "StatusText", 15f, LabTheme.Partial);
            NewRect("Spacer", side).gameObject.AddComponent<LayoutElement>().flexibleHeight = 1f;

            var controls = UiKit.Row(side, "MoleculeControls");
            controlsElement = controls.GetComponent<LayoutElement>();
            controlsElement.flexibleHeight = 0f;
            controlsElement.preferredHeight = ControlsHeight;
            var play = UiKit.AddButton(controls, "PlayMolecules", "Play", LabTheme.Accent, TogglePlay);
            playLabel = play.GetComponentInChildren<TextMeshProUGUI>();
            UiKit.AddButton(controls, "ReplayMolecules", "Replay", LabTheme.ControlColor, Replay);
            UiKit.AddButton(controls, "StepMolecules", "Next stage", LabTheme.ControlColor, NextStage);

            noteText = UiKit.Text(side, "Note", 12.5f, LabTheme.MutedText);
            noteText.text = MolecularReactionScript.IllustrationNote + " Structures: " + MolecularGeometry.Source + ".";
        }

        // ── Opening ────────────────────────────────────────────────────

        /// <summary>Shows the script for this reaction; ranAtConditions says whether the last mix made it run.</summary>
        public void Open(MolecularReactionScript s, ReactionEntry r, bool ran)
        {
            script = s;
            reaction = r;
            ranAtConditions = ran;
            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            titleText.text = "Molecules · " + s.Title;
            BuildMolecules();
            time = 0f;
            playing = ran;   // a reaction that did not run is shown still, with the reason
            Render();
        }

        public void Close()
        {
            playing = false;
            gameObject.SetActive(false);
        }

        private void BuildMolecules()
        {
            foreach (var a in atoms.Values) if (a != null) Destroy(a.gameObject);
            foreach (var list in bonds.Values) foreach (var i in list) if (i != null) Destroy(i.gameObject);
            atoms.Clear();
            atomLabels.Clear();
            bonds.Clear();
            FitScale();

            // Bonds first so the atoms are drawn on top of them.
            foreach (var b in script.ReactantBonds.Concat(script.ProductBonds).Distinct())
            {
                var lines = new List<Image>();
                for (int k = 0; k < b.Order; k++)
                {
                    var line = NewRect($"Bond {b}#{k}", stage).gameObject.AddComponent<Image>();
                    line.color = new Color(0.85f, 0.88f, 0.93f, 1f);
                    line.raycastTarget = false;
                    lines.Add(line);
                }
                bonds[b] = lines;
            }
            foreach (var kv in script.Elements)
            {
                var rect = NewRect("Atom " + kv.Key, stage);
                float size = AtomSize(kv.Value);
                rect.sizeDelta = new Vector2(size, size);
                var image = rect.gameObject.AddComponent<Image>();
                image.sprite = Circle;
                image.color = AtomColours.TryGetValue(kv.Value, out var c) ? c : Color.gray;
                image.raycastTarget = false;
                var label = UiKit.Text(rect, "Symbol", size * 0.5f, kv.Value == "H" ? new Color(0.1f, 0.12f, 0.16f) : Color.white);
                var lr = (RectTransform)label.transform;
                lr.anchorMin = Vector2.zero;
                lr.anchorMax = Vector2.one;
                lr.offsetMin = lr.offsetMax = Vector2.zero;
                label.alignment = TextAlignmentOptions.Center;
                label.fontStyle = FontStyles.Bold;
                label.text = kv.Value;
                atoms[kv.Key] = rect;
                atomLabels[kv.Key] = label;
            }
        }

        // ── Playback ───────────────────────────────────────────────────

        private void Update()
        {
            if (script == null) return;
            // The stage gets its real size only after layout (and again on rotation): refit then.
            ApplyPhysicalSizes();
            bool resized = stage.rect.size != fittedFor;
            if (!playing && !resized) return;
            if (playing)
            {
                time = Mathf.Min(1f, time + Time.unscaledDeltaTime / Duration);
                if (time >= 1f) playing = false;
            }
            Render();
        }

        private void TogglePlay()
        {
            if (script == null) return;
            if (time >= 1f) time = 0f;
            playing = !playing;
            Render();
        }

        private void Replay()
        {
            time = 0f;
            playing = true;
            Render();
        }

        /// <summary>Jumps to the start of the next stage (and pauses), for reading at one's own pace.</summary>
        public void NextStage()
        {
            if (script == null) return;
            // One stop per stage; the products stage stops at the end, where the new bonds are complete.
            double[] starts = { MolecularReactionScript.BreakStart, MolecularReactionScript.RearrangeStart,
                                MolecularReactionScript.FormStart, 1.0 };
            playing = false;
            double next = starts.FirstOrDefault(s => s > time + 1e-4);   // 0 when already at the end
            // time is a float: (float)0.45 is just below 0.45, which PhaseAt would still call the
            // previous stage. Step a hair past the boundary so the label matches the jump.
            time = next > 0 ? Mathf.Min(1f, (float)next + 1e-4f) : 0f;
            Render();
        }

        private void Render()
        {
            if (script == null) return;
            FitScale();
            var frame = script.Evaluate(time);
            foreach (var kv in atoms)
            {
                float size = AtomSize(script.Elements[kv.Key]);
                kv.Value.sizeDelta = new Vector2(size, size);
                atomLabels[kv.Key].fontSize = size * 0.5f;
            }
            float bondWidth = Mathf.Max(3f, BondWidthA * scale);
            foreach (var kv in frame.Positions)
                if (atoms.TryGetValue(kv.Key, out var rect))
                    rect.anchoredPosition = ToStage(kv.Value);

            foreach (var (bond, alpha) in frame.Bonds)
            {
                if (!bonds.TryGetValue(bond, out var lines)) continue;
                Vector2 a = ToStage(frame.Positions[bond.A]);
                Vector2 b = ToStage(frame.Positions[bond.B]);
                Vector2 d = b - a;
                Vector2 normal = new Vector2(-d.y, d.x).normalized;
                for (int k = 0; k < lines.Count; k++)
                {
                    float shift = (k - (lines.Count - 1) / 2f) * bondWidth * 1.8f;
                    var r = lines[k].rectTransform;
                    r.sizeDelta = new Vector2(d.magnitude, bondWidth);
                    r.anchoredPosition = (a + b) / 2f + normal * shift;
                    r.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    var c = lines[k].color;
                    c.a = (float)alpha;
                    lines[k].color = c;
                    lines[k].enabled = alpha > 0.01;
                }
            }

            equationText.text = EquationText(frame.Phase);
            phaseText.text = PhaseDescription(frame.Phase);
            statusText.text = ranAtConditions ? string.Empty : NotRunText();
            if (playLabel != null) playLabel.text = playing ? "Pause" : (time >= 1f ? "Play again" : "Play");
        }

        /// <summary>
        /// Why the reaction did not run. The lab's threshold is named as the lab model's own (it has no
        /// spark or flame); how the reaction starts in reality comes from the script's ConditionsNote.
        /// </summary>
        private string NotRunText()
        {
            string text = "At your conditions this reaction did not run in the lab";
            if (reaction != null && reaction.activationTempC > 25f)
                text += $": the lab's model starts it only above its stored threshold of {reaction.activationTempC:0} °C " +
                        "and has no spark or flame";
            text += ". The molecules show what happens when it does react.";
            if (!string.IsNullOrEmpty(script.ConditionsNote)) text += " " + script.ConditionsNote;
            return text;
        }

        private Vector2 ToStage(Vec2 p) => new Vector2((float)(p.X - centre.X), (float)(p.Y - centre.Y)) * scale;

        private float AtomSize(string element) => (AtomSizesA.TryGetValue(element, out var a) ? a : 0.8f) * scale;

        /// <summary>
        /// Raises button rows and text to physical minimums on the current screen (dp/sp → canvas
        /// units through Screen.dpi and the canvas scale), so a dense phone gets real touch targets
        /// and readable text; on desktop the design sizes are already larger and stay as they are.
        /// </summary>
        private void ApplyPhysicalSizes()
        {
            var canvas = GetComponentInParent<Canvas>();
            if (canvas == null || headerElement == null) return;
            float dpi = Screen.dpi, scaleFactor = transform.lossyScale.x;   // px per unit, with the host's own scale
            if (Mathf.Approximately(dpi, sizedForDpi) && Mathf.Approximately(scaleFactor, sizedForScale)) return;
            sizedForDpi = dpi;
            sizedForScale = scaleFactor;
            float unitsPerDp = dpi > 0f && scaleFactor > 0f ? dpi / 160f / scaleFactor : 0f;

            float touch = MinTouchDp * unitsPerDp;
            headerElement.preferredHeight = Mathf.Max(HeaderHeight, touch);
            controlsElement.preferredHeight = Mathf.Max(ControlsHeight, touch);
            foreach (var label in headerElement.GetComponentsInChildren<TextMeshProUGUI>(true))
                if (label.enableAutoSizing) label.fontSizeMax = Mathf.Max(14f, 14f * unitsPerDp);
            foreach (var label in controlsElement.GetComponentsInChildren<TextMeshProUGUI>(true))
                label.fontSizeMax = Mathf.Max(14f, 14f * unitsPerDp);   // 14 sp button labels

            float minText = MinTextSp * unitsPerDp;
            foreach (var t in GetComponentsInChildren<TextMeshProUGUI>(true))
                foreach (var (name, size) in TextSizes)
                    if (t.name == name && t.transform.parent != null && !t.transform.parent.name.StartsWith("Atom"))
                        t.fontSize = Mathf.Max(size, minText);   // every text at least 12 sp
        }

        /// <summary>
        /// Scale (px per Å) so every position the animation reaches fits the stage, with the largest
        /// atom inside the margin; the drawing is centred on the middle of that range.
        /// </summary>
        private void FitScale()
        {
            if (script == null || stage == null) return;
            double minX = double.MaxValue, maxX = double.MinValue, minY = double.MaxValue, maxY = double.MinValue;
            foreach (double t in new[] { 0.0, MolecularReactionScript.RearrangeStart, MolecularReactionScript.FormStart, 1.0 })
                foreach (var p in script.Evaluate(t).Positions.Values)
                {
                    minX = System.Math.Min(minX, p.X); maxX = System.Math.Max(maxX, p.X);
                    minY = System.Math.Min(minY, p.Y); maxY = System.Math.Max(maxY, p.Y);
                }
            centre = new Vec2((minX + maxX) / 2, (minY + maxY) / 2);
            float pad = AtomSizesA.Values.Max();   // half an atom on each side
            var size = stage.rect.size;
            fittedFor = size;
            if (size.x <= 1f || size.y <= 1f) return;   // not laid out yet
            float sx = (size.x - 2f * StageMargin) / (float)(maxX - minX + pad);
            float sy = (size.y - 2f * StageMargin) / (float)(maxY - minY + pad);
            scale = Mathf.Clamp(Mathf.Min(sx, sy), 12f, 160f);
        }

        // ── Text (from the data) ───────────────────────────────────────

        private string EquationText(MolecularPhase phase)
        {
            string eq = reaction != null ? ChemText.Equation(reaction) : script.ReactionId;
            int arrow = eq.IndexOf(ChemText.Arrow, System.StringComparison.Ordinal);
            if (arrow < 0) return eq;
            string left = eq.Substring(0, arrow), right = eq.Substring(arrow + ChemText.Arrow.Length);
            const string on = "<color=#FFD166>", off = "</color>";
            bool leftOn = phase == MolecularPhase.Reactants || phase == MolecularPhase.BondsBreak;
            bool rightOn = phase == MolecularPhase.BondsForm || phase == MolecularPhase.Products;
            return (leftOn ? on + left + off : left) + ChemText.Arrow + (rightOn ? on + right + off : right);
        }

        private string PhaseDescription(MolecularPhase phase)
        {
            switch (phase)
            {
                case MolecularPhase.Reactants:
                    return $"<b>1 · Reactants.</b> {Count(script.Reactants)}: {AtomCount()}.";
                case MolecularPhase.BondsBreak:
                    return $"<b>2 · Bonds break:</b> {script.Describe(script.BrokenBonds)}. Breaking bonds takes in energy.";
                case MolecularPhase.AtomsRearrange:
                    return $"<b>3 · The same atoms rearrange.</b> {AtomCount()} before and after: no atom is made or lost.";
                case MolecularPhase.BondsForm:
                    return $"<b>4 · New bonds form:</b> {script.Describe(script.FormedBonds)}. Forming bonds gives out energy.";
                default:
                    return $"<b>5 · Products.</b> {Count(script.Products)}. " + EnthalpyText();
            }
        }

        private string EnthalpyText()
        {
            if (reaction == null || !string.IsNullOrEmpty(reaction.enthalpyMissing) || string.IsNullOrEmpty(reaction.enthalpySource))
                return "No sourced ΔH° for this reaction, so the energy balance is not stated.";
            float dh = reaction.enthalpyKJPerMol;
            string sign = dh < 0 ? "more energy is given out by the new bonds than is taken in to break the old ones: exothermic"
                                 : "more energy is taken in to break bonds than is given out: endothermic";
            return $"Overall ΔH° = {dh:0.##} kJ per mol of reaction as written, so {sign}. " +
                   $"<size=85%>(ΔH°: {reaction.enthalpySource})</size>";
        }

        private static string Count(List<ScriptMolecule> molecules) =>
            string.Join(" + ", molecules.GroupBy(m => m.Formula)
                                        .Select(g => (g.Count() > 1 ? g.Count() + " " : "") + ChemText.Formula(g.Key)));

        private string AtomCount() =>
            string.Join(", ", script.Elements.Values.GroupBy(e => e).OrderBy(g => g.Key)
                                    .Select(g => $"{g.Count()} {g.Key}")) + " atoms";

        // ── Helpers ────────────────────────────────────────────────────

        private static RectTransform NewRect(string name, RectTransform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            return rect;
        }

        private static Sprite Circle
        {
            get
            {
                if (circle != null) return circle;
                const int size = 64;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
                {
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "MoleculeAtom"
                };
                var pixels = new Color32[size * size];
                float r = size / 2f;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(r - d) * 255f));
                }
                tex.SetPixels32(pixels);
                tex.Apply(false, true);
                circle = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
                circle.name = "MoleculeAtom";
                return circle;
            }
        }
    }

    /// <summary>
    /// The "View molecules" row at the top of the Result tab: visible only after a mix of a reaction
    /// that has a molecular view whose script matches the stored equation.
    /// </summary>
    public class MoleculeLauncher : MonoBehaviour
    {
        private MoleculeView view;
        private MolecularReactionScript script;
        private ReactionEntry reaction;
        private bool ran;
        private TextMeshProUGUI caption;

        public bool Available => script != null;
        public MoleculeView View => view;

        public static MoleculeLauncher Create(RectTransform resultsContent, MoleculeView view)
        {
            var panel = UiKit.Panel(resultsContent, "MoleculePanel", "MOLECULES");
            var launcher = panel.gameObject.AddComponent<MoleculeLauncher>();
            launcher.view = view;
            launcher.caption = UiKit.Text(panel, "MoleculeCaption", 13.5f, LabTheme.TextColor);
            var row = UiKit.Row(panel, "MoleculeRow");
            UiKit.AddButton(row, "ViewMolecules", "View molecules", LabTheme.Accent, launcher.OpenView);
            panel.gameObject.SetActive(false);
            return launcher;
        }

        private void Awake()
        {
            EventBus.Subscribe<ReactionEvaluatedEvent>(OnEvaluated);
            EventBus.Subscribe<ReactionNotFoundEvent>(OnNotFound);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<ReactionEvaluatedEvent>(OnEvaluated);
            EventBus.Unsubscribe<ReactionNotFoundEvent>(OnNotFound);
        }

        private void OnEvaluated(ReactionEvaluatedEvent e)
        {
            script = null;
            reaction = e.Input.reaction;
            if (reaction != null && MolecularReactionCatalog.TryGet(reaction.id, out var s, out _))
            {
                var problems = s.Validate(reaction.reactants.Select(c => (c.formula, (double)c.stoich)),
                                          reaction.products.Select(c => (c.formula, (double)c.stoich)));
                if (problems.Count == 0) script = s;
                else Debug.LogWarning($"[MoleculeView] {reaction.id}: molecular script does not match the data: {string.Join("; ", problems)}");
            }
            ran = e.Result.Status != ReactionStatus.Fail;
            if (script != null)
                caption.text = $"See which bonds break and form in {ChemText.Equation(reaction, false)}" +
                               (ran ? "." : " (it did not run at your conditions; the view shows what happens when it does).");
            gameObject.SetActive(script != null);
        }

        private void OnNotFound(ReactionNotFoundEvent e)
        {
            script = null;
            gameObject.SetActive(false);
        }

        public void OpenView()
        {
            if (script != null && view != null) view.Open(script, reaction, ran);
        }
    }
}
