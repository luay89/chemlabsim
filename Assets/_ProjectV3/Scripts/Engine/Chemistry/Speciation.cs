// ChemLabSim v3 — which coloured species a solution holds, from the substances dissolved in it
//
// Every dissolved formula is split into the ions that matter for colour; fast equilibria between them
// are then solved at the temperature of the liquid (van 't Hoff: ln K(T)/K(25 °C) = −ΔH/R·(1/T − 1/298.15)):
//   Fe³⁺ + SCN⁻ ⇌ FeSCN²⁺    K = 146, ΔH = −6.7 kJ/mol (JACS 80, 2961, 1958): the red fades on heating
//   I2 + I⁻ ⇌ I3⁻            K = 806/725/655/593 at 20/25/30/35 °C (PMC11603272) → ΔH = −15.3 kJ/mol
//   Cu²⁺ + n Cl⁻ ⇌ CuCl_n    β = 4.0, 4.7, 1.96, 0.23 at 25 °C (5 M ionic strength): green when concentrated.
//                            The steps take up heat, so it turns greener when hot; 8 kJ/mol per Cl⁻ is illustrative
//   Fe³⁺ + Cl⁻ ⇌ FeCl²⁺      K = 5 (published values run from 2 to 14)
//   Fe³⁺ + H2O ⇌ FeOH²⁺ + H⁺ and its dimer: pK 2.19 and 2.95; the yellow of iron(III) salts, less in acid
//   N2O4 ⇌ 2 NO2 (gas)       Kp = 0.148 atm, ΔH = +57.2 kJ/mol: browner when hot, paler when cold
// Solid iodine in contact with water dissolves up to 1.33 mM (25 °C).
// Not modelled: activities, precipitation of an excess ion (PrecipitateModel does the solid), Cr(VI) with pH.
//
// A formula with a coloured metal that is not in the table, or a cloudy liquid (milk, soap), is reported as
// unknown: the caller then keeps the authored colour instead of calling it colourless.

using System;
using System.Collections.Generic;
using System.Linq;
using ChemLabSimV3.Data;

namespace ChemLabSimV3.Engine.Chemistry
{
    /// <summary>What a liquid holds that decides its colour.</summary>
    public class DissolvedMix
    {
        public double Litres;
        public readonly Dictionary<string, double> Ions = new Dictionary<string, double>();   // mol
        public double SolidIodine;                       // mol of I2 in contact with the liquid
        public string UnknownFormula;                    // first substance whose colour is not known
        public bool Known => UnknownFormula == null && Litres > 0;

        internal double Molar(string ion) => Ions.TryGetValue(ion, out double n) ? n / Litres : 0;
    }

    public static class Speciation
    {
        private static readonly Dictionary<string, (string Ion, int Count)[]> Table = Build(new Dictionary<string, string>
        {
            { "CuSO4", "Cu" }, { "Cu(NO3)2", "Cu" }, { "CuCl2", "Cu Cl*2" }, { "Cu(CH3COO)2", "Cu" }, { "Cu(NH3)4SO4", "CuAmmine" },
            { "Cu(NH3)4Cl2", "CuAmmine Cl*2" }, { "Cu(NH3)4(NO3)2", "CuAmmine" }, { "Cu(NH3)4(OH)2", "CuAmmine" }, { "CuBr2", "Cu" },
            { "NiCl2", "Ni Cl*2" }, { "NiSO4", "Ni" },
            { "FeSO4", "FeII" }, { "FeCl2", "FeII Cl*2" }, { "Fe(NO3)2", "FeII" }, { "FeBr2", "FeII" }, { "Fe(CH3COO)2", "FeII" }, { "Ni(NO3)2", "Ni" },
            { "FeCl3", "FeIII Cl*3" }, { "FeBr3", "FeIII" }, { "Fe(NO3)3", "FeIII" }, { "Fe2(SO4)3", "FeIII*2" },
            { "Fe(SCN)SO4", "FeIII SCN" }, { "Fe(SCN)Cl2", "FeIII SCN Cl*2" }, { "Fe(SCN)3", "FeIII SCN*3" }, { "FeSCN2+", "FeIII SCN" },
            { "KSCN", "SCN" },
            { "KMnO4", "MnO4" }, { "K2CrO4", "CrO4" }, { "Na2CrO4", "CrO4" }, { "K2Cr2O7", "Cr2O7" },
            { "Cr2(SO4)3", "CrIII*2" }, { "CrCl3", "CrIIICl Cl" }, { "CrCl2", "CrII Cl*2" },
            { "MnSO4", "" }, { "MnCl2", "Cl*2" }, { "Mn(NO3)2", "" }, { "Mn(CH3COO)2", "" },        // Mn²⁺: no visible colour at bench concentrations
            { "I2", "I2" }, { "KI3", "I2 I" }, { "KI", "I" }, { "NaI", "I" }, { "HI", "I H" }, { "Br2", "Br2" }, { "Cl2", "Cl2" },
            { "NaClO", "ClO" }, { "KClO", "ClO" }, { "LiClO", "ClO" }, { "Ca(ClO)2", "ClO*2" }, { "HClO", "" },
            { "HCl", "Cl H" }, { "HNO3", "H" }, { "HBr", "H" }, { "H2SO4", "H" },
            { "NaCl", "Cl" }, { "KCl", "Cl" }, { "LiCl", "Cl" }, { "NH4Cl", "Cl" }, { "CaCl2", "Cl*2" }, { "BaCl2", "Cl*2" },
            { "MgCl2", "Cl*2" }, { "ZnCl2", "Cl*2" }, { "AlCl3", "Cl*3" }, { "SnCl2", "Cl*2" },
        });

        // Cloudy liquids and dyes: their colour is not that of dissolved ions.
        private static readonly HashSet<string> NotIonic = new HashSet<string>
            { "Milk", "Whey", "C18H35O2Na", "C20H14O4", "C20H12Na2O4", "C6H5NO2", "C3H5(C18H35O2)3", "C3H5(C18H35O2)3(l)" };

        private static readonly string[] ColouredMetals = { "Cu", "Ni", "Fe", "Cr", "Mn", "Co", "V", "Ti", "Au", "Pt" };

        private static Dictionary<string, (string, int)[]> Build(Dictionary<string, string> rows)
            => rows.ToDictionary(r => r.Key, r => r.Value.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => { var a = p.Split('*'); return (a[0], a.Length > 1 ? int.Parse(a[1]) : 1); }).ToArray());

        /// <summary>True when the model can say how a solution of this substance looks (colourless included).</summary>
        public static bool Covers(string formula)
        {
            if (string.IsNullOrWhiteSpace(formula) || NotIonic.Contains(formula)) return false;
            if (Table.ContainsKey(formula)) return true;
            return !ColouredMetals.Any(m => HasElement(formula, m));
        }

        private static bool HasElement(string formula, string symbol)
        {
            for (int i = formula.IndexOf(symbol, StringComparison.Ordinal); i >= 0; i = formula.IndexOf(symbol, i + 1, StringComparison.Ordinal))
                if (i + symbol.Length >= formula.Length || !char.IsLower(formula[i + symbol.Length])) return true;
            return false;
        }

        public static void Add(DissolvedMix mix, string formula, double moles)
        {
            if (!(moles > 0) || double.IsInfinity(moles)) return;
            formula = (formula ?? string.Empty).Trim();
            if (!Covers(formula)) { mix.UnknownFormula = mix.UnknownFormula ?? formula; return; }
            if (!Table.TryGetValue(formula, out var ions)) return;
            foreach (var (ion, count) in ions)
                mix.Ions[ion] = (mix.Ions.TryGetValue(ion, out double n) ? n : 0) + moles * count;
        }

        // ── From the student's amounts ─────────────────────────────────

        private const double AssumedLitres = 0.05, AssumedMolar = 0.05;

        /// <summary>The liquids (and the salts dissolved in them) before any reaction.</summary>
        public static DissolvedMix Unreacted(IEnumerable<ReagentAmountInput> amounts)
        {
            var list = amounts?.ToList() ?? new List<ReagentAmountInput>();
            var volume = VesselVolume.Total(list);
            var mix = new DissolvedMix { Litres = volume.HasLiquid ? volume.Ml / 1000.0 : AssumedLitres };
            foreach (var a in list)
            {
                var state = SubstanceSpec.ParseState(a.State);
                if (state == MatterState.Aqueous) Add(mix, a.Formula, MolesOf(a, volume.HasLiquid ? double.NaN : mix.Litres));
                else if (state == MatterState.Liquid && a.Formula != "H2O")
                {
                    double n = MolesOf(a, double.NaN);
                    // A bleach or bromine bottle without a stated concentration: about 0.7 M and, neat, 19.4 M.
                    Add(mix, a.Formula, double.IsNaN(n) ? (a.Formula == "NaClO" ? 0.7 : list.Count == 1 ? 19.4 : 0.2) * mix.Litres : n);
                }
                else if (state == MatterState.Solid && Table.ContainsKey(a.Formula ?? string.Empty))
                {
                    double n = MolesOf(a, double.NaN);
                    if (double.IsNaN(n)) n = AssumedMolar * mix.Litres;
                    if (a.Formula == "I2") mix.SolidIodine += n; else Add(mix, a.Formula, n);
                }
            }
            return mix;
        }

        private static double MolesOf(ReagentAmountInput a, double assumedLitres)
        {
            if (AmountEvaluator.TryUnit(a.Unit, out var unit) && Quantity.TryCreate(a.Value, unit, out var quantity, out _))
            {
                var converted = QuantityConverter.ToMoles(quantity, AmountEvaluator.ToSpec(a));
                if (converted.Success) return converted.Moles;
            }
            return double.IsNaN(assumedLitres) ? double.NaN : (a.StockConcentrationM > 0 ? a.StockConcentrationM : a.Formula == "FeSCN2+" ? 0.01 : AssumedMolar) * assumedLitres;
        }

        /// <summary>
        /// The liquid after the reaction: what is left of the dissolved reactants plus the dissolved products.
        /// Without usable amounts the products are taken at 0.05 M (nothing left over).
        /// </summary>
        public static DissolvedMix AfterReaction(ReactionEntry reaction, LimitingReactantResult amounts, double volumeMl,
                                                 IEnumerable<ReagentAmountInput> notReacting = null)
        {
            bool known = amounts != null && amounts.Success && volumeMl > 0 && !double.IsInfinity(volumeMl);
            var mix = new DissolvedMix { Litres = known ? volumeMl / 1000.0 : AssumedLitres };
            if (reaction?.products == null) return mix;
            if (known)
                for (int i = 0; i < amounts.Reactants.Count && i < reaction.reactants.Count; i++)
                {
                    string state = reaction.reactants[i].state, formula = amounts.Reactants[i].Formula;
                    double left = amounts.Reactants[i].LeftOverMol;
                    if (state == "aq" || (state == "l" && formula != "H2O") || (state == "s" && PrecipitateModel.SolubleByRule(formula)))
                        Add(mix, formula, left);
                    else if (state == "s" && formula == "I2") mix.SolidIodine += left;
                }
            foreach (var p in reaction.products)
            {
                double n = !known ? AssumedMolar * AssumedLitres * p.stoich
                    : amounts.Products.Where(x => x.Formula == p.formula && x.State == p.state).Select(x => x.TheoreticalMol).FirstOrDefault();
                if (p.formula == "I2" && p.state == "s") mix.SolidIodine += n;
                else if (p.state == "aq" || (p.state == "l" && p.formula != "H2O")) Add(mix, p.formula, n);
                // Water keeps some of the chlorine made in it or led into it: pale yellow-green chlorine water.
                if ((p.formula == "Cl2" && p.state == "g") || p.formula == "HClO") Add(mix, "Cl2", Math.Min(n, ChlorineWaterMolar * mix.Litres));
            }
            // A further reagent that takes no part is still in the beaker.
            if (notReacting != null)
            {
                var rest = Unreacted(notReacting);
                double scale = known && rest.Litres > 0 ? 1 : mix.Litres / rest.Litres;
                foreach (var ion in rest.Ions) mix.Ions[ion.Key] = (mix.Ions.TryGetValue(ion.Key, out double n) ? n : 0) + ion.Value * scale;
                mix.UnknownFormula = mix.UnknownFormula ?? rest.UnknownFormula;
            }
            return mix;
        }

        // Ions without a colour of their own at bench concentrations.
        private static readonly HashSet<string> ColourlessIons = new HashSet<string>
        {
            "Na+", "K+", "Li+", "NH4+", "Ag+", "Ca+2", "Ba+2", "Mg+2", "Pb+2", "Zn+2", "Sn+2", "Al+3", "Mn+2", "OH-", "Br-", "F-", "NO3-", "NO2-",
            "SO4-2", "HSO4-", "SO3-2", "S-2", "CO3-2", "HCO3-", "PO4-3", "S2O3-2", "S4O6-2", "CH3COO-", "C6H5O7-3", "AlO2-", "ZnO2-2", "SiO3-2"
        };
        private static readonly Dictionary<string, string> ColouredIons = new Dictionary<string, string>
        {
            { "Cu+2", "Cu" }, { "Ni+2", "Ni" }, { "Fe+2", "FeII" }, { "Fe+3", "FeIII" }, { "Cr+3", "CrIII" }, { "Cr+2", "CrII" }, { "MnO4-", "MnO4" },
            { "CrO4-2", "CrO4" }, { "Cr2O7-2", "Cr2O7" }, { "SCN-", "SCN" }, { "I-", "I" }, { "Cl-", "Cl" }, { "H+", "H" }, { "ClO-", "ClO" }
        };

        /// <summary>The liquid at the end of a mixture of several reactions, from everything still dissolved in it.</summary>
        public static DissolvedMix OfMixture(MixOutcome mixture)
        {
            var mix = new DissolvedMix { Litres = mixture.Litres };
            foreach (var p in mixture.Pool)
            {
                int bar = p.Key.IndexOf('|');
                if (bar < 0)
                {
                    if (ColouredIons.TryGetValue(p.Key, out string ion)) mix.Ions[ion] = (mix.Ions.TryGetValue(ion, out double n) ? n : 0) + p.Value;
                    else if (!ColourlessIons.Contains(p.Key)) mix.UnknownFormula = mix.UnknownFormula ?? p.Key;
                    continue;
                }
                string f = p.Key.Substring(0, bar), state = p.Key.Substring(bar + 1);
                if (state == "s" && f == "I2") mix.SolidIodine += p.Value;
                else if (state == "aq" || state == "l") Add(mix, f, p.Value);
                else if (state == "g" && f == "Cl2") Add(mix, "Cl2", Math.Min(p.Value, ChlorineWaterMolar * mix.Litres));
            }
            if (mixture.GasesFormed.ContainsKey("Cl2")) Add(mix, "Cl2", ChlorineWaterMolar * mix.Litres);
            return mix;
        }

        // ── Equilibria ─────────────────────────────────────────────────

        private const double R = 8.314e-3;               // kJ/(mol·K)
        private const double ChlorineWaterMolar = 0.06;  // Cl2 not turned into HCl + HClO in saturated water (0.09 M in all), 25 °C
        private const double IodineSolubility = 1.33e-3; // mol/L, 25 °C

        public static double VantHoff(double k25, double kjPerMol, double celsius)
            => k25 * Math.Exp(-kjPerMol / R * (1.0 / (celsius + 273.15) - 1.0 / 298.15));

        public static double ThiocyanateK(double celsius) => VantHoff(146, -6.7, celsius);
        public static double TriiodideK(double celsius) => VantHoff(725, -15.3, celsius);

        /// <summary>mol/L of every light-absorbing species at this temperature.</summary>
        public static Dictionary<Chromophore, double> Solve(DissolvedMix mix, double celsius)
        {
            var c = new Dictionary<Chromophore, double>();
            if (mix == null || !(mix.Litres > 0)) return c;
            if (double.IsNaN(celsius)) celsius = 25;
            celsius = Math.Max(0, Math.Min(110, celsius));   // liquid water
            void Put(Chromophore s, double molar) { if (molar > 0) c[s] = molar; }

            Put(Chromophore.CopperAmmine, mix.Molar("CuAmmine"));
            Put(Chromophore.NickelAqua, mix.Molar("Ni"));
            Put(Chromophore.IronIIAqua, mix.Molar("FeII"));
            Put(Chromophore.Permanganate, mix.Molar("MnO4"));
            Put(Chromophore.Chromate, mix.Molar("CrO4"));
            Put(Chromophore.Dichromate, mix.Molar("Cr2O7"));
            Put(Chromophore.ChromiumIII, mix.Molar("CrIII"));
            Put(Chromophore.ChromiumIIIChloro, mix.Molar("CrIIICl"));
            Put(Chromophore.ChromiumII, mix.Molar("CrII"));
            Put(Chromophore.Bromine, mix.Molar("Br2") > 5 ? mix.Molar("Br2") : Math.Min(mix.Molar("Br2"), 0.21));   // solubility in water; above 5 M it is neat bromine
            Put(Chromophore.Chlorine, Math.Min(mix.Molar("Cl2"), 0.09));
            Put(Chromophore.Hypochlorite, mix.Molar("ClO"));

            // Free chloride, shared between copper and iron: the balance rises with it, so bisection converges.
            double cu = mix.Molar("Cu"), fe = mix.Molar("FeIII"), cl = mix.Molar("Cl");
            double[] beta = { 1, VantHoff(4.0, 8, celsius), VantHoff(4.7, 16, celsius), VantHoff(1.96, 24, celsius), VantHoff(0.23, 32, celsius) };
            const double FeCl = 5.0;
            double lo = 0, hi = cl;
            for (int i = 0; i < 50 && cl > 0; i++)
            {
                double x = 0.5 * (lo + hi), sum = 0, bound = 0, p = 1;
                for (int n = 0; n <= 4; n++) { sum += beta[n] * p; bound += n * beta[n] * p; p *= x; }
                if (x + cu * bound / sum + fe * FeCl * x / (1 + FeCl * x) > cl) hi = x; else lo = x;
            }
            double free = lo;
            if (cu > 0)
            {
                double sum = 0, p = 1;
                var share = new double[5];
                for (int n = 0; n <= 4; n++) { share[n] = beta[n] * p; sum += share[n]; p *= free; }
                Put(Chromophore.CopperAqua, cu * share[0] / sum);
                Put(Chromophore.CuCl, cu * share[1] / sum);
                Put(Chromophore.CuCl2, cu * share[2] / sum);
                Put(Chromophore.CuCl3, cu * share[3] / sum);
                Put(Chromophore.CuCl4, cu * share[4] / sum);
            }

            if (fe > 0)
            {
                // Acidity: the strong acid present, plus what iron(III) itself releases (x²/(Fe − x) ≈ K_h).
                const double Kh = 6.5e-3, Dimer = 1.12e-3;
                double own = 0.5 * (-Kh + Math.Sqrt(Kh * Kh + 4 * Kh * fe)), h = mix.Molar("H") + own;
                double side = 1 + FeCl * free + Kh / h;       // Fe³⁺ held by chloride and hydroxide per free Fe³⁺
                double k = ThiocyanateK(celsius) / side, scn = mix.Molar("SCN");
                double b = fe + scn + 1 / k, complex = scn > 0 ? 0.5 * (b - Math.Sqrt(b * b - 4 * fe * scn)) : 0;
                // Dimer: 2·D·f² + side·f = the rest
                double d = Dimer / (h * h), rest = Math.Max(0, fe - complex);
                double f = d > 1e-12 ? (-side + Math.Sqrt(side * side + 8 * d * rest)) / (4 * d) : rest / side;
                Put(Chromophore.IronThiocyanate, complex);
                Put(Chromophore.IronIIIChloro, FeCl * free * f);
                Put(Chromophore.IronIIIHydroxoDimer, d * f * f);
            }

            double iodine = mix.Molar("I2"), iodide = mix.Molar("I"), solid = mix.SolidIodine / mix.Litres;
            if (iodine + solid > 0)
            {
                double k = TriiodideK(celsius), total = iodine + solid;
                double b = total + iodide + 1 / k, bound = 0.5 * (b - Math.Sqrt(b * b - 4 * total * iodide)), alone = total - bound;
                if (alone > IodineSolubility)                 // the rest stays solid, the water is saturated
                {
                    alone = IodineSolubility;
                    bound = iodide * k * alone / (1 + k * alone);
                }
                Put(Chromophore.Iodine, alone);
                Put(Chromophore.Triiodide, bound);
            }
            return c;
        }

        // ── Gases ──────────────────────────────────────────────────────

        /// <summary>
        /// Absorber and mol/L of a coloured gas at 1 atm total and <paramref name="share"/> of the air replaced by it;
        /// false for a gas without colour.
        /// </summary>
        public static bool TryGas(string formula, double celsius, double share, out Dictionary<Chromophore, double> molar)
        {
            molar = null;
            double t = Math.Max(-20, double.IsNaN(celsius) ? 25 : celsius) + 273.15, p = Math.Max(0, Math.Min(1, share));
            double perLitre = 1.0 / (0.082057 * t);
            switch ((formula ?? string.Empty).Trim())
            {
                case "Cl2": molar = new Dictionary<Chromophore, double> { { Chromophore.ChlorineGas, p * perLitre } }; return true;
                case "Br2": molar = new Dictionary<Chromophore, double> { { Chromophore.BromineGas, p * perLitre } }; return true;
                case "I2":  molar = new Dictionary<Chromophore, double> { { Chromophore.IodineGas, p * perLitre } }; return true;
                case "NO2":
                    double k = NitrogenDioxideKp(celsius);
                    double no2 = 0.5 * (-k + Math.Sqrt(k * k + 4 * k * p));   // p(NO2) + p(N2O4) = p
                    molar = new Dictionary<Chromophore, double> { { Chromophore.NitrogenDioxideGas, no2 * perLitre } };
                    return true;
            }
            return false;
        }

        /// <summary>Kp (atm) of N2O4 ⇌ 2 NO2.</summary>
        public static double NitrogenDioxideKp(double celsius) => VantHoff(0.148, 57.2, celsius);
    }
}
