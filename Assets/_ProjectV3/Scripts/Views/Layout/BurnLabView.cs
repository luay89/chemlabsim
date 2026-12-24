// ChemLabSim v3 — "Burning" panel of the Tests tab (combustion on a watch glass)
// Closed: a title, one line and a button. Open: choose a fuel, add it, add salts that colour the
// flame, light it, cover it. Display/presenter only — the chemistry is in BurnModel and
// FlameColourMixer, the experiment in BurnLabController, the 3D view in BurnBench3D.

using System.Globalization;
using System.Linq;
using System.Text;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static ChemLabSimV3.Views.Layout.UiKit;

namespace ChemLabSimV3.Views.Layout
{
    public class BurnLabView : MonoBehaviour
    {
        private static readonly double[] LiquidSteps = { BurnSession.DropMl, 1.0, 5.0 };   // mL
        private static readonly double[] SolidSteps = { 0.1, 0.25, 0.5 };                   // g

        private BurnLabController burn;
        private GameObject body;
        private TextMeshProUGUI intro, openLabel, readout, colour, message;
        private readonly TextMeshProUGUI[] amountLabels = new TextMeshProUGUI[3];
        private TextMeshProUGUI speedLabel, cobaltLabel, lightLabel;
        private Image[] fuelImages;
        private GameObject saltTitle;
        private GameObject[] saltRows;

        /// <summary>Everything the student reads here (screenshot checks).</summary>
        public string ShownText => body.activeSelf ? readout.text + "\n" + colour.text + "\n" + message.text : "closed";

        public static BurnLabView Create(RectTransform parent)
        {
            var panel = Panel(parent, "BurnPanel", "BURNING");
            var view = panel.gameObject.AddComponent<BurnLabView>();
            view.Build(panel);
            return view;
        }

        /// <summary>Opens or closes the burn bench (home screen).</summary>
        public void SetOpen(bool open) => burn.SetOpen(open);

        private void Build(RectTransform panel)
        {
            burn = gameObject.AddComponent<BurnLabController>();
            intro = Text(panel, "Intro", 13f, LabTheme.MutedText);
            intro.text =
                "Burn a liquid or an element, see how the flame follows the amount of fuel, and colour it with salts.";
            openLabel = Label(AddButton(Row(panel, "OpenRow"), "BurnOpen", "Open the burn bench", LabTheme.Accent, () => burn.SetOpen(!burn.IsOpen)));

            body = new GameObject("BurnBody", typeof(RectTransform));
            body.layer = panel.gameObject.layer;
            body.transform.SetParent(panel, false);
            var layout = body.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 8f;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var b = (RectTransform)body.transform;

            fuelImages = new Image[BurnModel.Fuels.Length];
            Heading(b, "1. Fuel");
            FuelRow(b, "LiquidFuels", true);
            FuelRow(b, "ElementFuels", false);

            Heading(b, "2. Amount");
            var amounts = Row(b, "BurnAmounts");
            for (int i = 0; i < amountLabels.Length; i++)
            {
                int k = i;
                amountLabels[i] = Label(AddButton(amounts, "BurnAdd" + i, string.Empty, LabTheme.ControlColor,
                    () => burn.AddFuel((burn.Session.Fuel.IsLiquid ? LiquidSteps : SolidSteps)[k])));
            }

            saltTitle = Heading(b, "3. Colour it: add a pinch (50 mg) of a salt").gameObject;
            saltRows = new GameObject[2];
            int half = FlameColourMixer.Additives.Length / 2;
            for (int r = 0; r < 2; r++)
            {
                var row = Row(b, "BurnSalts" + r);
                saltRows[r] = row.gameObject;
                foreach (var a in FlameColourMixer.Additives.Skip(r * half).Take(half))
                {
                    string f = a.Formula;
                    AddButton(row, "Salt_" + f, ChemText.Formula(f), LabTheme.ControlColor, () => burn.AddSalt(f));
                }
            }

            var actions = Row(b, "BurnActions");
            lightLabel = Label(AddButton(actions, "BurnLight", "Light", new Color(0.85f, 0.38f, 0.10f), () => burn.Light()));
            AddButton(actions, "BurnCover", "Cover", LabTheme.ControlColor, () => burn.Cover());
            AddButton(actions, "BurnClean", "Clean", LabTheme.ControlColor, () => burn.Clean());
            var options = Row(b, "BurnOptions");
            cobaltLabel = Label(AddButton(options, "BurnCobalt", string.Empty, LabTheme.ControlColor, () => burn.ToggleCobaltGlass()));
            speedLabel = Label(AddButton(options, "BurnSpeed", string.Empty, LabTheme.ControlColor, () => burn.NextAcceleration()));

            message = Text(b, "Message", 14f, LabTheme.Partial);
            readout = Text(b, "Readout", 15f, LabTheme.TextColor);
            colour = Text(b, "Colour", 14f, LabTheme.TextColor);
            UiKit.Note(b, "Note").text =
                BurnModel.Fidelity + " Flame colours are illustrative; heats are for complete combustion. Data: " + BurnModel.Source +
                ". Real burning is done by a teacher, with eye protection, in a fume hood.";

            EventBus.Subscribe<BurnUpdatedEvent>(OnBurn);   // here, not in OnEnable: the tab is often hidden
            Show(new BurnUpdatedEvent { State = burn.Session.State, Look = burn.Session.Look(false), Message = string.Empty });
        }

        private void OnDestroy() => EventBus.Unsubscribe<BurnUpdatedEvent>(OnBurn);

        private void OnBurn(BurnUpdatedEvent e) => Show(e);

        private void Show(BurnUpdatedEvent e)
        {
            var fuel = e.State.Fuel;
            openLabel.text = e.Open ? "Back to the beaker" : "Open the burn bench";
            if (body.activeSelf != e.Open) body.SetActive(e.Open);
            intro.gameObject.SetActive(!e.Open);   // leaves its room to the buttons
            for (int i = 0; i < fuelImages.Length; i++)
                fuelImages[i].color = BurnModel.Fuels[i] == fuel ? LabTheme.Accent : LabTheme.ControlColor;
            for (int i = 0; i < amountLabels.Length; i++)
                amountLabels[i].text = fuel.IsLiquid
                    ? (i == 0 ? "+1 drop" : "+" + N(LiquidSteps[i]) + " mL")
                    : "+" + N(SolidSteps[i]) + " g";
            saltTitle.SetActive(fuel.IsLiquid);
            foreach (var row in saltRows) row.SetActive(fuel.IsLiquid);
            lightLabel.text = e.State.Phase == BurnPhase.Covered ? "Light again" : "Light";
            cobaltLabel.text = "Cobalt-blue glass: " + (e.CobaltGlass ? "on" : "off");
            speedLabel.text = fuel.IsLiquid ? "Time ×" + burn.Acceleration : "Time ×1 (elements)";
            message.text = e.Message ?? string.Empty;
            message.gameObject.SetActive(message.text.Length > 0);
            readout.text = Readout(e.State);
            colour.text = ColourText(e, burn.Session);
        }

        public static string Readout(BurnState s)
        {
            var f = s.Fuel;
            var sb = new StringBuilder();
            sb.Append($"<b>{f.Name}</b>  {ChemText.Formula(f.Equation)}\n");
            sb.Append($"ΔH = <b>{N(f.CombustionKjPerMol)} kJ</b> per mol of {ChemText.Formula(f.Formula)}\n");
            string amount = f.IsLiquid
                ? $"{s.Amount.ToString("0.00", CultureInfo.InvariantCulture)} mL ({N(s.Amount * f.DensityGPerMl / f.MolarMass)} mol)"
                : $"{s.Amount.ToString("0.00", CultureInfo.InvariantCulture)} g ({N(s.Amount / f.MolarMass)} mol)";
            sb.Append(f.IsLiquid ? $"On the glass: <b>{amount}</b>" : $"On the tile: <b>{amount}</b>");
            if (f.IsLiquid && s.Amount > 0) sb.Append($", pool {F1(s.PoolDiameterM * 100)} cm wide");

            switch (s.Phase)
            {
                case BurnPhase.Burning:
                    if (f.IsLiquid)
                        sb.Append($"\nFlame about <b>{F1(s.FlameHeightM * 100)} cm</b> high, giving about <b>{N2(s.HeatRateKw)} kW</b>" +
                                  $"\nBurning for {Clock(s.TimeS)}, about {Clock(s.RemainingS)} left");
                    else sb.Append("\nBurning (time and flame size are only illustrated)");
                    break;
                case BurnPhase.Covered: sb.Append("\n<color=#FFBD47>Covered: no oxygen reaches the fuel, so the flame went out.</color>"); break;
                case BurnPhase.BurntOut: sb.Append("\n<color=#7BD88F>All the fuel has burnt.</color>"); break;
            }
            if (s.BurntMol > 0)
            {
                sb.Append($"\nBurnt so far: {N(s.BurntMol)} mol, <b>{N(s.HeatKj)} kJ</b> given out, {N(s.O2Mol)} mol O<sub>2</sub> used");
                if (f.IsLiquid) sb.Append($"\nMade: {N2(s.Co2G)} g CO<sub>2</sub> and {N2(s.H2oG)} g H<sub>2</sub>O vapour (heat is counted for water vapour)");
            }
            return sb.ToString();
        }

        private static string ColourText(BurnUpdatedEvent e, BurnSession session)
        {
            var sb = new StringBuilder();
            if (session.Pinches.Count > 0)
                sb.Append("Salts: " + string.Join(", ", session.Pinches.Select(p => ChemText.Formula(p.Key) + " " + N(p.Value * BurnSession.PinchMg) + " mg")) + "\n");
            if (e.State.Phase == BurnPhase.Burning)
                sb.Append($"Flame colour{(e.CobaltGlass ? " through the glass" : string.Empty)}: <b>{e.Look.Description}</b>\n{ChemText.Formula(e.Look.Explanation)}\n");
            sb.Append(ChemText.Formula(e.State.Fuel.Note));
            return sb.ToString();
        }

        // ── Building blocks ────────────────────────────────────────────

        private void FuelRow(RectTransform parent, string name, bool liquids)
        {
            var row = Row(parent, name);
            for (int i = 0; i < BurnModel.Fuels.Length; i++)
            {
                var fuel = BurnModel.Fuels[i];
                if (fuel.IsLiquid != liquids) continue;
                fuelImages[i] = (Image)AddButton(row, "Fuel_" + fuel.Name.Replace(' ', '_'), liquids ? fuel.Name : fuel.Formula,
                                                 LabTheme.ControlColor, () => burn.ChooseFuel(fuel)).targetGraphic;
            }
        }

        private static TextMeshProUGUI Heading(RectTransform parent, string text)
        {
            var t = Text(parent, "Heading", 13f, LabTheme.TitleColor);
            t.text = text;
            return t;
        }

        private static TextMeshProUGUI Label(Button b) => b.GetComponentInChildren<TextMeshProUGUI>(true);

        private static string N(double v) => v.ToString(System.Math.Abs(v) < 0.1 ? "0.####" : "0.###", CultureInfo.InvariantCulture);
        private static string N2(double v) => v.ToString("0.00", CultureInfo.InvariantCulture);
        private static string F1(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        private static string Clock(double s) => $"{(int)s / 60}:{(int)s % 60:00}";
    }
}
