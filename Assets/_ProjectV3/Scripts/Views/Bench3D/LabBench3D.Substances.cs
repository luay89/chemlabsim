// ChemLabSim v3 — the bench: colour of the liquid, coloured gases, and solids that change when heated
//
//   • colour of a liquid ← Speciation + SolutionColour: the absorbing ions really present at the student's
//                          amounts and this temperature, seen through the beaker (Beer–Lambert). A liquid
//                          the model does not cover (milk, soap, an indicator) keeps its authored colour.
//   • gas over the liquid ← coloured gases only (NO2, Cl2, Br2, I2), colour from their absorption bands
//   • heated solid       ← HeatResponse: melting, sublimation, decomposition, hot colours, red heat
//   • precipitate        ← its solubility product at this temperature, followed while the plate heats or cools

using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Controllers;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Events;
using UnityEngine;

namespace ChemLabSimV3.Views.Bench3D
{
    public partial class LabBench3D
    {
        private DissolvedMix contents;                // null = authored colour
        private float liquidLayers = 1f, targetLayers = 1f, layersFrom = 1f;   // SeenColour.Layers of the shown liquid
        private float colourAtC = float.NaN;          // temperature the colour was worked out for

        private string solidFormula;                  // null = nothing that heat changes
        private Color solidBase = PowderColor;
        private float solidFull;                      // level of the whole solid; 0 = its level is set elsewhere
        private float solidC = 25f, solidPeakC = 25f;
        private HeatLook heat;
        private PinnedCards.Card heatTag;
        private string heatTagKey;

        private string idleGas;                       // reagent A when it is a coloured gas
        private ParticleSystem colouredGas;
        private float precipitateAtC = float.NaN, crystalRain;

        /// <summary>What the heated solid is and does now, empty when nothing has changed (screenshot checks).</summary>
        public string HeatText => heatTag == null || heatTag.Hidden ? string.Empty : heatTag.Value.text + "\n" + heatTag.Caption.text;
        /// <summary>Colour the liquid is heading for, and whether it is calculated (screenshot checks).</summary>
        public string LiquidColourText => ColorUtility.ToHtmlStringRGBA(liquidTargetColor) + (contents != null ? " calculated" : " authored");

        // ── Liquids ────────────────────────────────────────────────────

        /// <summary>Screen colour of a solution through <paramref name="cm"/>: water where nothing absorbs, deeper and denser the more it does.</summary>
        public static Color LiquidLook(DissolvedMix mix, float celsius, double cm) => LiquidLook(mix, celsius, cm, out _);

        private static Color LiquidLook(DissolvedMix mix, float celsius, double cm, out float layers)
        {
            var seen = SolutionColour.Through(Speciation.Solve(mix, celsius), cm);
            float light = 0.2126f * seen.R + 0.7152f * seen.G + 0.0722f * seen.B;
            var c = Color.Lerp(WaterColor, new Color(seen.R, seen.G, seen.B), seen.Absorbed);
            layers = seen.Layers;
            c.a = Mathf.Clamp01(WaterColor.a + 0.35f * seen.Absorbed + 0.32f * (1f - light));
            c.a = 1f - (1f - c.a) / Mathf.Sqrt(layers);   // too dark to see through
            return c;
        }

        /// <summary>The beaker holds this now; false when the model does not know its colour.</summary>
        private bool SetContents(DissolvedMix mix)
        {
            contents = mix != null && mix.Known ? mix : null;
            colourAtC = float.NaN;
            targetLayers = 1f;
            if (contents == null) return false;
            liquidTargetColor = LiquidLook(contents, BeakerTemperatureC, SolutionColour.BeakerCm, out targetLayers);
            return true;
        }

        /// <summary>The amounts of the reagents that are in the beaker before (A) or after the pour (all).</summary>
        private List<ReagentAmountInput> AmountsInBeaker(bool all)
        {
            var list = new List<ReagentAmountInput>();
            if (labInput == null) labInput = FindObjectOfType<LabInputController>();
            if (labInput == null) return list;
            var input = labInput.CurrentInput;
            var formulas = new[] { input.ReagentA, input.ReagentB, input.ReagentC, input.ReagentD };
            for (int i = 0; i < (all ? formulas.Length : 1); i++)
                if (TryAmount(i, formulas[i], out var amount)) list.Add(amount);
            return list;
        }

        /// <summary>Several reactions, or reagents beside the one shown: everything that ran, when it all ran to the end.</summary>
        private MixOutcome Mixture => mixAmounts.HasValue && mixAmounts.Value.Complete && mixAmounts.Value.Mixture != null
                                      && mixAmounts.Value.Mixture.NeedsMixtureModel && mixAmounts.Value.Mixture.RanToCompletion
                                      ? mixAmounts.Value.Mixture : null;

        /// <summary>What the other steps of the mixture add to the picture of the reaction shown.</summary>
        private void AddMixtureFx(ref FxState fx)
        {
            var mixture = Mixture;
            if (mixture == null) return;
            fx.PlayPrecipitate = mixture.Solids.Count > 0;
            if (fx.PlayPrecipitate)
            {
                PrecipitateModel.OfMixture(mixture, BeakerTemperatureC, out var from);
                fx.PrecipitateColorHex = from?.visual_effects?.precipitate_color;
            }
            if (mixture.GasesFormed.Count > 0) fx.PlayGas = true;
            foreach (var step in mixture.Steps)
            {
                var v = step.Reaction.visual_effects;
                if (v == null) continue;
                fx.EffervescenceLevel = Mathf.Max(fx.EffervescenceLevel, v.effervescence == "violent" ? 3 : v.effervescence == "vigorous" ? 2 : v.effervescence == "mild" ? 1 : 0);
                fx.PlayFoam |= v.foam;
                fx.PlayVapor |= v.vapor;
                fx.PlaySmoke |= v.smoke;
            }
        }

        /// <summary>The solution a reaction leaves: products, what is left over, and reagents that took no part.</summary>
        private bool SetContentsAfter(ReactionEntry reaction)
        {
            var mixture = Mixture;
            if (mixture != null)
            {
                foreach (var step in mixture.Steps)     // a dye or starch hides the colour of the ions
                    if (step.Reaction.visual_effects != null && step.Reaction.visual_effects.color_from_indicator) return SetContents(null);
                return SetContents(Speciation.OfMixture(mixture));
            }
            if (reaction == null || reaction.visual_effects != null && reaction.visual_effects.color_from_indicator) return SetContents(null);
            var known = mixAmounts.HasValue && mixAmounts.Value.Complete ? mixAmounts.Value.Evaluation?.Stoichiometry : null;
            var others = known == null ? null
                : AmountsInBeaker(true).Where(a => !reaction.reactants.Exists(r => r.formula.Trim() == a.Formula)).ToList();
            return SetContents(Speciation.AfterReaction(reaction, known, mixVolume.Known ? mixVolume.Ml : double.NaN,
                                                        others != null && others.Count > 0 ? others : null));
        }

        /// <summary>Equilibria move with the temperature, and boiling water away concentrates what is dissolved.</summary>
        private void RefreshLiquidColour(float temperatureC)
        {
            if (contents == null || Mathf.Abs(temperatureC - colourAtC) < 1f) return;
            colourAtC = temperatureC;
            liquidTargetColor = LiquidLook(contents, temperatureC, SolutionColour.BeakerCm, out targetLayers);
        }

        // ── Indicator in an ordinary mix ───────────────────────────────

        private int mixIndicator = -1;                // index in Indicators.All, −1 = none
        private bool indicatorTinted;

        private void OnMixIndicator(MixIndicatorChangedEvent e) => mixIndicator = e.Indicator;

        /// <summary>
        /// A few drops of indicator take the colour of the pH the meter shows. Without a calculated pH,
        /// or in a liquid whose own colour is not modelled, the indicator is left out rather than guessed.
        /// </summary>
        private void TintWithIndicator(float temperatureC)
        {
            var ph = instruments != null ? instruments.ShownPh : default;
            bool on = mixIndicator >= 0 && mixIndicator < Indicators.All.Length && contents != null
                      && instruments != null && ph.IsCalculated && !titrationShown && !heatingShown;
            if (!on && !indicatorTinted) return;
            indicatorTinted = on;
            if (contents == null) return;             // its authored colour was set again
            var own = LiquidLook(contents, temperatureC, SolutionColour.BeakerCm);
            if (!on) { liquidTargetColor = own; return; }
            var indicator = Indicators.All[mixIndicator];
            var c = Indicators.ColourAt(indicator, ph.Ph);
            var tint = new Color(c[0], c[1], c[2], c[3]);
            // The colourless form leaves the liquid as it is.
            liquidTargetColor = indicator.AcidColourName != "colourless" ? tint
                : Color.Lerp(own, new Color(indicator.BaseRgba[0], indicator.BaseRgba[1], indicator.BaseRgba[2], indicator.BaseRgba[3]),
                             (float)Indicators.BaseFraction(indicator, ph.Ph));
        }

        private void ConcentrateContents(double leftMl)
        {
            if (contents == null || !(leftMl > 0)) return;
            contents.Litres = leftMl / 1000.0;
            colourAtC = float.NaN;
        }

        /// <summary>Reagent B as it looks in the narrow cylinder; false = use its authored colour.</summary>
        private bool TryCylinderLook(ReagentAmountInput amount, out Color look)
        {
            look = default;
            var mix = Speciation.Unreacted(new[] { amount });
            if (!mix.Known) return false;
            look = LiquidLook(mix, 25f, SolutionColour.CylinderCm);
            return true;
        }

        // ── Precipitate and temperature ────────────────────────────────

        private PrecipitateResult PrecipitateAt(ReactionEntry reaction, float celsius)
        {
            // Amounts are used only when the reaction ran to completion; otherwise the layer is illustrative.
            var known = mixAmounts.HasValue && mixAmounts.Value.Complete ? mixAmounts.Value.Evaluation?.Stoichiometry : null;
            precipitateAtC = celsius;
            if (Mixture != null) return PrecipitateModel.OfMixture(Mixture, celsius, out _);
            return PrecipitateModel.Of(reaction, known, mixVolume.Known ? mixVolume.Ml : double.NaN, celsius);
        }

        /// <summary>Hot water dissolves more of some salts; on cooling the crystals come back and sink (golden rain).</summary>
        private void RefreshPrecipitate(float temperatureC, float dt)
        {
            crystalRain = Mathf.Max(0f, crystalRain - dt);
            if (!precipitateOn || precipitate == null || !precipitate.Known || Mathf.Abs(temperatureC - precipitateAtC) < 1f) return;
            double before = precipitate.SolidG;
            precipitate = PrecipitateAt(lastReaction, temperatureC);
            if (precipitate.SolidG > before + 0.002 * precipitate.FormedG && settling.Settled > 0.9) crystalRain = 2.5f;
        }

        // ── Solids and heat ────────────────────────────────────────────

        /// <summary>Which solid lies in the beaker. <paramref name="level"/> &gt; 0: dry, and heat may use it up.</summary>
        private void SetSolid(string formula, Color colour, float level = 0f)
        {
            solidFormula = string.IsNullOrWhiteSpace(formula) ? null : formula.Trim();
            solidBase = solidTargetColor = colour;
            solidFull = level;
            solidC = 25f;
            solidPeakC = 25f;
            heat = null;
        }

        private static string FirstSolid(ReactionEntry r)
        {
            var p = r?.products?.Find(c => c != null && c.state == "s");
            return p?.formula;
        }

        private void UpdateHeatedSolid(float temperatureC, float dt)
        {
            heat = null;
            float glow = 0f;
            Color hot = Color.black;
            if (!heatingShown && (solidLevel > 0.002f || solidFull > 0f))
            {
                solidC = Mathf.Lerp(solidC, temperatureC, 1f - Mathf.Exp(-dt / 0.9f));   // time-lapsed warming
                if (Mathf.Abs(solidC - temperatureC) < 0.5f) solidC = temperatureC;
                solidPeakC = Mathf.Max(solidPeakC, solidC);
                if (solidFormula != null)
                {
                    heat = HeatResponse.At(solidFormula, solidBase.r, solidBase.g, solidBase.b, solidC, solidPeakC);
                    solidTargetColor = new Color(heat.R, heat.G, heat.B, 1f);
                    if (solidFull > 0f && liquidLevel < 0.02f) solidTarget = solidFull * (float)heat.Left;
                }
                if (liquidLevel < 0.02f)
                {
                    glow = (float)HeatResponse.Glow(solidC, out float r, out float g, out float b);
                    glow *= (float)HeatResponse.GlowShare(solidFormula);
                    hot = new Color(r, g, b, glow);
                }
            }
            if (liquidShaderOk)
            {
                liquidMat.SetColor("_HotColor", new Color(hot.r, hot.g, hot.b, glow));
                liquidMat.SetFloat("_SolidMelt", heat != null && liquidLevel < 0.02f ? (float)heat.Melted : 0f);
            }
            UpdateHeatTag();
        }

        private void UpdateHeatTag()
        {
            if (heatTag == null) return;
            bool show = heat != null && heat.Stage != null && precipitateTag.Hidden;
            heatTag.Hidden = !show;
            if (!show) { heatTagKey = null; return; }
            heatTag.LocalPoint = new Vector3(OuterRadius, LiquidBottom + solidLevel * MaxFill, 0f);
            bool crucible = solidC > HeatResponse.CrucibleC && liquidLevel < 0.02f;
            string key = heat.Formula + "|" + heat.Stage.Note + "|" + crucible;
            if (key == heatTagKey) return;
            heatTagKey = key;
            heatTag.Value.text = HeatTagTitle(solidFormula, heat);
            heatTag.Caption.text = heat.Stage.Note + (crucible ? "\n" + CrucibleNote : string.Empty);
        }

        public const string CrucibleNote = "use a porcelain crucible: borosilicate glass softens near 821 °C";

        public static string HeatTagTitle(string formula, HeatLook look)
            => look.Formula == formula ? ChemText.Formula(formula) : ChemText.Formula(formula) + ChemText.Arrow + ChemText.Formula(look.Formula);

        // ── Coloured gases ─────────────────────────────────────────────

        private static readonly string[] ColouredGases = { "NO2", "Cl2", "Br2", "I2" };

        private const double GasInAir = 0.6;         // share of a gas given off, mixed with the air in the beaker (illustrative)

        private void BuildColouredGas(Texture2D soft)
        {
            colouredGas = CreateEmitter("ColouredGas", new Vector3(0f, LiquidBottom, 0f), InnerRadius * 0.55f, Bench3DMeshes.Particle(soft, false, 3007));
            var main = colouredGas.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.2f, 4.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.24f, 0.34f);
            main.maxParticles = 260;
            var shape = colouredGas.shape;
            shape.angle = 0f;
            GrowAndFade(colouredGas, 1.35f);
            var noise = colouredGas.noise;
            noise.enabled = true;
            noise.strength = new ParticleSystem.MinMaxCurve(0.10f, new AnimationCurve(
                new Keyframe(0f, 0.2f), new Keyframe(0.6f, 0.3f), new Keyframe(1f, 1f)));
            noise.frequency = 0.8f;
        }

        private void UpdateColouredGas(float temperatureC, float liquidHeight)
        {
            string gas = null;
            float strength = 0f;
            void Offer(string formula, float s)
            {
                if (s <= strength || System.Array.IndexOf(ColouredGases, formula) < 0) return;
                gas = formula;
                strength = s;
            }
            if (!mixed) Offer(idleGas, 1f);
            if (reacting && lastReaction?.products != null)
                foreach (var p in lastReaction.products)
                    if (p.state == "g") Offer(p.formula.Trim(), Mathf.Clamp01(reactionTime / 1.5f) * Mathf.Clamp01(1f - (reactionTime - 14f) / 12f));
            if (heat != null && heat.Gas.Length > 0) Offer(heat.Gas, (float)heat.GasStrength);
            // Bromine evaporates freely at room temperature.
            if (boilingPoint.Known && boilingPoint.Solvent == "Br2" && liquidHeight > 0.02f && !reacting) Offer("Br2", 0.3f);

            if (gas == null || !Speciation.TryGas(gas, temperatureC, !mixed && gas == idleGas ? 1.0 : GasInAir, out var molar))
            {
                SetRate(colouredGas, 0f);
                return;
            }
            var seen = SolutionColour.Through(molar, SolutionColour.BeakerCm);
            float bottom = liquid.position.y + Mathf.Max(liquidHeight, solidLevel * MaxFill);
            var main = colouredGas.main;
            main.startSpeed = Mathf.Max(0.05f, (Height - bottom) / 4.2f);
            main.startColor = new Color(seen.R, seen.G, seen.B, (0.10f + 0.28f * seen.Absorbed) * Mathf.Clamp01(0.25f + 0.75f * strength));
            colouredGas.transform.position = new Vector3(liquid.position.x, bottom + 0.08f, liquid.position.z);
            SetRate(colouredGas, 34f * Mathf.Clamp01(0.3f + strength));
        }

        /// <summary>Colour of a gas reagent in the cylinder; false for a colourless gas.</summary>
        private static bool TryGasLook(string formula, out Color look)
        {
            look = default;
            if (!Speciation.TryGas(formula, 25, 1.0, out var molar)) return false;
            var seen = SolutionColour.Through(molar, SolutionColour.CylinderCm);
            look = new Color(seen.R, seen.G, seen.B, 0.08f + 0.5f * seen.Absorbed);
            return true;
        }
    }
}
