// ChemLabSim v3 — burning a substance on a watch glass (combustion lab)
//
// Liquids (methanol, ethanol, 2-propanol, acetone, hexane) burn as a small pool:
//   pool       the liquid fills a 100 mm watch glass (a spherical cap), so its diameter D follows
//              from its volume: a² = 2Rh − h², V = πh²(3R − h)/3
//   burning    mass flux m" = (h/cp)·ln(1 + B), B = [Y_O2·ΔH_O2 − cp,air(Tb − T0)] / [L + cp,l(Tb − T0)]
//              (Spalding's transfer number; Drysdale, An Introduction to Fire Dynamics, ch. 5).
//              h/cp is set so that ethanol gives 0.015 kg/(m²·s) (Babrauskas, Fire Technol. 1983).
//              A constant flux makes the level fall at a constant speed, because dV/dh = π·a².
//   heat       Q = m"·(πD²/4)·ΔHc,net  (complete combustion, water leaves as vapour)
//   flame      L = 0.235·Q^(2/5) − 1.02·D  (Heskestad; Q in kW, metres)
// so the flame grows with the amount of fuel (wider pool) and shrinks as the fuel burns away.
// These are ESTIMATES for still air (small pools can differ by about half) and are shown as such.
//
// Elements (Mg, S, Fe, Na, Li, K, Ca) burn on a ceramic tile. The equation and the heat are
// calculated; their burning time and flame size are not modelled (only illustrated).
//
// Sources: ΔcH°, ΔvapH(Tb), Cp(l), Tb: NIST Chemistry WebBook / CRC Handbook; density at 20 °C: CRC;
// ΔfH° of the oxides: NBS Tables of Chemical Thermodynamic Properties (1982).

using System;
using System.Collections.Generic;
using System.Globalization;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum BurnPhase { Setup, Burning, Covered, BurntOut }

    public sealed class BurnFuel
    {
        public string Formula, Name, Equation, Note;
        public bool IsLiquid;
        public double MolarMass;               // g/mol
        public double CombustionKjPerMol;      // ΔcH° at 25 °C (negative; water as a liquid)
        public double NetKjPerMol;             // heat given out per mol with water as vapour (positive)
        public double O2PerMol, Co2PerMol, H2oPerMol;

        // Liquids only
        public double DensityGPerMl, BoilingC, VaporisationKjPerMol, CpJPerMolK;
        public double MassFlux;                // kg/(m²·s), estimated

        // Look (illustrative)
        public double Soot;                    // 0 = clean blue flame, 1 = bright yellow, smoky
        public string ColourElement;           // element whose colour the flame has (null for the liquids)
        public string ColourName;
        public float R, G, B;                  // colour of a burning element
        public bool WhiteSmoke, Sparks;
        public double Glare;                   // 1 = normal flame, more = dazzling
    }

    public struct BurnState
    {
        public BurnPhase Phase;
        public BurnFuel Fuel;
        public double Amount;                  // mL (liquid) or g (element) still unburnt
        public double PoolDiameterM, LiquidDepthM;
        public double HeatRateKw, FlameHeightM;   // NaN for elements: not modelled
        public double RemainingFraction;       // of the amount present when it was lit
        public double TimeS;                   // burning time so far
        public double RemainingS;              // to the end at this rate; NaN for elements
        public double BurntMol, HeatKj, O2Mol, Co2G, H2oG;
    }

    public sealed class BurnSession
    {
        public const double MaxLiquidMl = 10.0, MaxSolidG = 1.0;
        public const double DropMl = 0.05;
        public const double PinchMg = 50.0;
        public const int MaxPinches = 10;

        private readonly Dictionary<string, int> pinches = new Dictionary<string, int>();
        private double levelM, solidG, startAmount, startMol, timeS;

        public BurnFuel Fuel { get; private set; }
        public BurnPhase Phase { get; private set; } = BurnPhase.Setup;
        public IReadOnlyDictionary<string, int> Pinches => pinches;

        public BurnSession(BurnFuel fuel) { Fuel = fuel ?? throw new ArgumentNullException(nameof(fuel)); }

        public double Amount => Fuel.IsLiquid ? WatchGlass.VolumeMl(levelM) : solidG;

        /// <summary>Adds fuel (mL or g). Refused while it burns: pouring fuel on a flame causes flashback.</summary>
        public bool TryAddFuel(double amount, out string why)
        {
            if (!(amount > 0) || double.IsInfinity(amount)) { why = "Enter a positive amount."; return false; }
            if (Phase == BurnPhase.Burning)
            {
                why = "Never add fuel to a burning dish: the flame can jump back to the bottle. Cover it first.";
                return false;
            }
            double max = Fuel.IsLiquid ? MaxLiquidMl : MaxSolidG;
            double total = Amount + amount;
            if (total > max + 1e-9)
            {
                why = "The limit here is " + max.ToString("0.#", CultureInfo.InvariantCulture) + (Fuel.IsLiquid ? " mL." : " g.");
                return false;
            }
            if (Fuel.IsLiquid) levelM = WatchGlass.DepthForMl(total); else solidG = total;
            // More fuel is a new burn: the totals start again.
            Phase = BurnPhase.Setup;
            startMol = startAmount = timeS = 0;
            why = string.Empty;
            return true;
        }

        public bool TryAddSalt(string formula, out string why)
        {
            if (!Fuel.IsLiquid) { why = "Salts are dissolved in a liquid fuel. Choose one of the liquids."; return false; }
            if (!FlameColourMixer.IsAdditive(formula)) { why = formula + " is not one of the salts here."; return false; }
            pinches.TryGetValue(formula, out int n);
            if (n >= MaxPinches) { why = "There is already plenty of " + formula + "."; return false; }
            pinches[formula] = n + 1;
            why = string.Empty;
            return true;
        }

        public bool TryLight(out string why)
        {
            if (Phase == BurnPhase.Burning) { why = "It is already burning."; return false; }
            if (Amount <= 1e-9) { why = "Add some fuel first."; return false; }
            if (Phase == BurnPhase.Setup)
            {
                startAmount = Amount;
                startMol = Moles(startAmount);
                timeS = 0;
            }
            Phase = BurnPhase.Burning;
            why = string.Empty;
            return true;
        }

        /// <summary>A lid cuts off the oxygen: the flame goes out and the rest of the fuel stays.</summary>
        public bool Cover()
        {
            if (Phase != BurnPhase.Burning) return false;
            Phase = BurnPhase.Covered;
            return true;
        }

        public void Step(double dt)
        {
            if (Phase != BurnPhase.Burning || !(dt > 0)) return;
            double left;   // seconds of burning that remain at this rate
            if (Fuel.IsLiquid)
            {
                double speed = RegressionMPerS(Fuel);
                left = levelM / speed;
                levelM = Math.Max(0, levelM - speed * dt);
            }
            else
            {
                double rate = startAmount / IllustrativeSolidSeconds(startAmount);
                left = solidG / rate;
                solidG = Math.Max(0, solidG - rate * dt);
            }
            timeS += Math.Min(dt, left);
            if (dt >= left - 1e-9)
            {
                levelM = solidG = 0;
                Phase = BurnPhase.BurntOut;
            }
        }

        public BurnState State
        {
            get
            {
                double amount = Amount;
                double burnt = startMol > 0 ? Math.Max(0, startMol - Moles(amount)) : 0;
                var s = new BurnState
                {
                    Phase = Phase, Fuel = Fuel, Amount = amount, TimeS = timeS,
                    RemainingFraction = startAmount > 0 ? amount / startAmount : 1,
                    BurntMol = burnt,
                    HeatKj = burnt * Fuel.NetKjPerMol,
                    O2Mol = burnt * Fuel.O2PerMol,
                    Co2G = burnt * Fuel.Co2PerMol * 44.009,
                    H2oG = burnt * Fuel.H2oPerMol * 18.015,
                    HeatRateKw = double.NaN, FlameHeightM = double.NaN, RemainingS = double.NaN
                };
                if (!Fuel.IsLiquid) return s;
                s.LiquidDepthM = levelM;
                s.PoolDiameterM = 2 * WatchGlass.RadiusAt(levelM);
                bool lit = Phase == BurnPhase.Burning;
                s.HeatRateKw = lit ? BurnModel.HeatRateKw(Fuel, s.PoolDiameterM) : 0;
                s.FlameHeightM = lit ? BurnModel.FlameHeightM(s.HeatRateKw, s.PoolDiameterM) : 0;
                s.RemainingS = levelM / RegressionMPerS(Fuel);
                return s;
            }
        }

        /// <summary>Colour of the flame with the salts that were added.</summary>
        public FlameLook Look(bool throughCobaltGlass) => FlameColourMixer.Mix(Fuel, pinches, throughCobaltGlass);

        private double Moles(double amount) => amount * (Fuel.IsLiquid ? Fuel.DensityGPerMl : 1.0) / Fuel.MolarMass;
        private static double RegressionMPerS(BurnFuel f) => f.MassFlux / (f.DensityGPerMl * 1000.0);

        /// <summary>How long an element burns on screen. Illustrative: it depends on grain size and air supply.</summary>
        public static double IllustrativeSolidSeconds(double grams) => 14.0 * Math.Pow(Math.Max(1e-6, grams) / 0.5, 1.0 / 3.0);
    }

    /// <summary>100 mm watch glass, 12 mm deep: a spherical cap. Lengths in metres.</summary>
    public static class WatchGlass
    {
        public const double RimRadius = 0.050, Depth = 0.012;
        public const double SphereRadius = (RimRadius * RimRadius + Depth * Depth) / (2 * Depth);

        public static double RadiusAt(double h) => Math.Sqrt(Math.Max(0, 2 * SphereRadius * h - h * h));
        public static double VolumeMl(double h) => Math.PI * h * h * (3 * SphereRadius - h) / 3 * 1e6;

        public static double DepthForMl(double ml)
        {
            if (!(ml > 0)) return 0;
            double lo = 0, hi = Depth;
            if (ml >= VolumeMl(hi)) return hi;
            for (int i = 0; i < 60; i++)
            {
                double mid = (lo + hi) / 2;
                if (VolumeMl(mid) < ml) lo = mid; else hi = mid;
            }
            return (lo + hi) / 2;
        }
    }

    public static class BurnModel
    {
        public const string Fidelity =
            "Flame height, heat rate and burning time of the liquids are estimates (Spalding burning rate, Heskestad flame height, still air).";
        public const string Source = "NIST Chemistry WebBook, CRC Handbook, NBS Tables 1982";

        private const double RoomC = 25.0;
        private const double CpAir = 1.0;                 // kJ/(kg·K)
        private const double HeatPerKgAir = 0.232 * 13100.0;  // O2 mass fraction × heat per kg of O2 used (Huggett), kJ/kg
        private const double EthanolFlux = 0.015;         // kg/(m²·s), Babrauskas
        private const double VaporisationH2oKjPerMol = 44.0;  // at 25 °C

        public static readonly BurnFuel[] Fuels = Build();

        public static BurnFuel Find(string formula) => Array.Find(Fuels, f => f.Formula == formula);

        public static double HeatRateKw(BurnFuel f, double diameterM)
            => f.MassFlux * Math.PI * diameterM * diameterM / 4 * (f.NetKjPerMol / f.MolarMass * 1000.0);

        public static double FlameHeightM(double kw, double diameterM)
            => kw > 0 ? Math.Max(0, 0.235 * Math.Pow(kw, 0.4) - 1.02 * diameterM) : 0;

        /// <summary>Spalding's mass-transfer number of a liquid burning in air.</summary>
        public static double TransferNumber(BurnFuel f)
        {
            double heatToVaporise = (f.VaporisationKjPerMol + f.CpJPerMolK * (f.BoilingC - RoomC) / 1000.0) / f.MolarMass * 1000.0;  // kJ/kg
            return (HeatPerKgAir - CpAir * (f.BoilingC - RoomC)) / heatToVaporise;
        }

        private static BurnFuel[] Build()
        {
            var list = new List<BurnFuel>
            {
                Liquid("C2H5OH", "Ethanol", -1366.8, 0.789, 78.3, 38.56, 112.3, 0.12,
                       "A nearly clean blue flame with a little yellow at the tip."),
                Liquid("CH3OH", "Methanol", -726.1, 0.791, 64.6, 35.21, 81.1, 0.0,
                       "Pale blue and almost invisible in daylight, which makes a methanol fire dangerous. Toxic."),
                Liquid("(CH3)2CHOH", "2-Propanol", -2005.8, 0.785, 82.3, 39.85, 154.6, 0.45,
                       "More carbon per molecule than ethanol, so more glowing soot: a yellower flame."),
                Liquid("CH3COCH3", "Acetone", -1789.9, 0.785, 56.1, 29.10, 125.5, 0.55,
                       "Evaporates easily and burns fast, with a bright yellow flame."),
                Liquid("C6H14", "Hexane", -4163.2, 0.661, 68.7, 28.85, 195.6, 1.0,
                       "No oxygen in the molecule: soot glows bright yellow and some escapes as smoke."),
            };
            double k = EthanolFlux / Math.Log(1 + TransferNumber(list[0]));
            foreach (var f in list) f.MassFlux = k * Math.Log(1 + TransferNumber(f));

            list.Add(Element("Mg", "Magnesium", "MgO", "2Mg + O2 → 2MgO", -601.6, 0.5, "dazzling white", 1f, 1f, 1f, 6, true, true,
                             "Never look straight at it: the light is dazzling and contains UV. Water and CO2 do not put it out."));
            list.Add(Element("S", "Sulfur", "SO2", "S + O2 → SO2", -296.8, 1.0, "blue", 0.25f, 0.35f, 1f, 0.8, false, false,
                             "Makes sulfur dioxide, a toxic gas: only in a fume hood."));
            list.Add(Element("Fe", "Iron wool", "Fe3O4", "3Fe + 2O2 → Fe3O4", -1118.4 / 3, 2.0 / 3, "orange sparks", 1f, 0.5f, 0.12f, 1.2, false, true,
                             "Thin wire burns because its surface is large; an iron nail does not."));
            list.Add(Element("Na", "Sodium", "Na2O2", "2Na + O2 → Na2O2", -510.9 / 2, 0.5, null, 0, 0, 0, 2, true, false,
                             "Burns mainly to the peroxide. Reacts violently with water."));
            list.Add(Element("Li", "Lithium", "Li2O", "4Li + O2 → 2Li2O", -597.9 / 2, 0.25, null, 0, 0, 0, 2, true, false,
                             "Crimson at first; it turns white as it gets hotter. Reacts with water."));
            list.Add(Element("K", "Potassium", "KO2", "K + O2 → KO2", -284.9, 1.0, null, 0, 0, 0, 1.5, true, false,
                             "Burns mainly to the superoxide. Reacts explosively with water."));
            list.Add(Element("Ca", "Calcium", "CaO", "2Ca + O2 → 2CaO", -634.9, 0.5, null, 0, 0, 0, 2, true, false,
                             "Burns brightly once it is hot enough to break its oxide layer."));
            return list.ToArray();
        }

        private static BurnFuel Liquid(string formula, string name, double dHc, double density, double tb, double dHvap, double cp,
                                       double soot, string note)
        {
            var atoms = ConservationValidator.ParseFormula(formula);
            atoms.TryGetValue("O", out var o);
            double c = atoms["C"], h = atoms["H"], o2 = c + h / 4 - o / 2.0;
            int n = Math.Abs(o2 - Math.Round(o2)) < 1e-9 ? 1 : 2;
            return new BurnFuel
            {
                Formula = formula, Name = name, IsLiquid = true, MolarMass = Chemistry.MolarMass.Of(formula).GramsPerMole,
                CombustionKjPerMol = dHc, NetKjPerMol = -dHc - h / 2 * VaporisationH2oKjPerMol,
                O2PerMol = o2, Co2PerMol = c, H2oPerMol = h / 2,
                DensityGPerMl = density, BoilingC = tb, VaporisationKjPerMol = dHvap, CpJPerMolK = cp,
                Soot = soot, Glare = 1, Note = note,
                Equation = $"{Coef(n)}{formula} + {Coef(n * o2)}O2 → {Coef(n * c)}CO2 + {Coef(n * h / 2)}H2O"
            };
        }

        private static string Coef(double v) => Math.Abs(v - 1) < 1e-9 ? string.Empty : Math.Round(v).ToString(CultureInfo.InvariantCulture);

        private static BurnFuel Element(string symbol, string name, string oxide, string equation, double dH, double o2,
                                        string colour, float r, float g, float b, double glare, bool smoke, bool sparks, string note)
        {
            // Li, Na, K and Ca have the colour of their flame test: one table for both.
            if (colour == null)
                foreach (var e in FlameTest.Entries)
                    if (e.Element == symbol) { colour = e.ColourName; r = e.R; g = e.G; b = e.B; }
            return new BurnFuel
            {
                Formula = symbol, Name = name, Equation = equation, MolarMass = Chemistry.MolarMass.Of(symbol).GramsPerMole,
                CombustionKjPerMol = dH, NetKjPerMol = -dH, O2PerMol = o2, ColourElement = symbol, ColourName = colour,
                R = r, G = g, B = b, Glare = glare, WhiteSmoke = smoke, Sparks = sparks,
                Note = "Product: " + oxide + ". " + note
            };
        }
    }
}
