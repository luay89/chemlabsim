// ChemLabSim v3 — a substance left in air without lighting it (pure, no Unity types)
//
// Everything is at 25 °C. The air is one of four kinds (relative humidity, SO2 and sea salt).
//
// Fe, Zn, Al, Cu   a 50 × 50 mm sheet. Depth of metal lost D = r·t^b, t in years; r is the first-year
//                  loss of the ISO 9223:2012 dose-response functions, b the mean exponents of ISO 9224:2012
//                  (0.523, 0.813, 0.728, 0.667). Below about 70 % humidity no water film forms (Vernon's
//                  critical humidity), so Fe, Zn and Al are taken not to change. Copper then only grows
//                  Cu2O: d² = kp·t, kp = 6.85e-19 cm²/s (arXiv:2512.24180).
// Li               10 mm cube. LiOH layer x² = D·t, D = 5.1e-12 cm²/s at 50 % humidity (EPMA in room air,
//                  Trincavelli group), proportional to the humidity. Measured for minutes; longer is extrapolated.
// Na, K            10 mm cube. Every water molecule that reaches the surface by diffusion through DiffusionLayer
//                  of still air is taken to react or to dissolve the hydroxide. No published rate for room air was
//                  found, so this is an estimate of how fast it can go.
// NaOH             pellets: they draw water until the solution is in equilibrium with the air (osmotic
//                  coefficient 1 + k·m, which gives the 8.24 % and 8.23 % of NBS (Greenspan 1977) for saturated
//                  NaOH and KOH), and CO2 turns the hydroxide into carbonate.
// CuSO4            white powder: takes up water in steps (·H2O, ·3H2O, ·5H2O); the humidities of the steps
//                  come from ΔfG° in the NBS Tables 1982.
//
// Colours are illustrative; ExposureLook says how much of the surface is covered, the bench only draws it.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum ExposureKind { Sheet, Lithium, AlkaliMetal, Hydroxide, Hydrate }

    public sealed class AirKind
    {
        public string Id, Name, Note;
        public double Humidity;       // relative, 0…1
        public double So2, Chloride;  // deposition, mg/(m²·day), as in ISO 9223
    }

    public sealed class ExposureSample
    {
        public string Formula, Name, Equation, Product, Why, Safety;
        public ExposureKind Kind;
        public double MolarMass, Density;      // g/mol, g/cm³
        public double StartMoles;
        public double ProductGPerMol;          // g of product per mol of the sample
        public string BestAir;                 // where something worth seeing happens
        public int BestSpeed;                  // index in AirExposureModel.Speeds
        public float R, G, B;                  // fresh surface

        // Sheets: ISO 9223 r = a·Pd^p·exp(h·RH + f(T)) + c·Sd^q·exp(j·RH + k·T); ISO 9224 exponent
        internal double A, P, H, F, C, Q, J, K, Exponent;
        // Na, K, NaOH
        internal double Osmotic;               // k in the osmotic coefficient 1 + k·m of the hydroxide
        internal double HydroxideDrh, CarbonateDrh, CarbonateHydrate;
        internal string Hydroxide, Carbonate;
    }

    /// <summary>What the surface looks like. Colours 0…1, sRGB.</summary>
    public struct ExposureLook
    {
        public float Film, FilmR, FilmG, FilmB;       // an even layer over everything
        public float Spots, SpotR, SpotG, SpotB;      // patches: the share of the surface they cover
        public float Crust;                           // roughness and thickness of the product, 0…1
        public float Shine;                           // 1 = bright metal
    }

    public struct ExposureState
    {
        public ExposureSample Sample;
        public AirKind Air;
        public bool Exposed;           // false: in the closed jar
        public bool AtLimit;
        public double TimeS;
        public double DepthUm;         // metal lost, µm (sheets, Li, and Na, K while a cube is left)
        public double LeftFraction;    // of the metal or the hydroxide
        public double ProductG;        // rust, oxide …; NaOH/KOH: hydroxide + carbonate without water
        public double MassChangeG;     // what the balance would show
        public double WaterG, Co2G, HydrogenMl;
        public double HydroxideMol, CarbonateMol;
        public double SolutionMl;      // the puddle
        public double SolidHydroxideG, SolidCarbonateG;   // not dissolved
        public double WaterPerFormula; // CuSO4·xH2O
        public string Stage;
        public ExposureLook Look;
    }

    public static class AirExposureModel
    {
        public const double Year = 365.25 * 86400.0, MaxTime = 50 * Year;
        public const double CriticalHumidity = 0.70;
        public const double SheetAreaM2 = 2 * 0.05 * 0.05;     // both sides
        public const double CubeAreaM2 = 5e-4;                 // five faces of a 10 mm cube; also the pellets
        public const double PowderAreaM2 = 1.26e-3;            // 1 g spread 40 mm wide
        public const double WaterM = 18.015, Co2M = 44.009, O2M = 31.998;

        // Diffusion through still air to the surface
        public const double DiffusionLayer = 0.010;            // m
        internal const double WaterFlux = 2.5e-5 / DiffusionLayer * 1.2785;              // mol/(m²·s) at 100 % humidity
        internal const double Co2Flux = 1.6e-5 / DiffusionLayer * 420e-6 * 40.87;        // mol/(m²·s), 420 ppm

        public const double CopperKp = 6.85e-19;               // cm²/s
        public const double LithiumD50 = 5.1e-12;              // cm²/s at 50 % humidity
        public const double LithiumPerHydroxide = (1.46 / 23.95) * (6.94 / 0.534);   // depth of metal per depth of LiOH
        public const double CopperPerOxide = 2 * 7.11 / 23.85;                        // depth of metal per depth of Cu2O

        /// <summary>Humidity over a pair of CuSO4 hydrates at 25 °C, from ΔfG°: ·H2O/·3H2O and ·3H2O/·5H2O.</summary>
        public const double TrihydrateHumidity = 0.217, PentahydrateHumidity = 0.328;

        public const string Fidelity =
            "Sheets follow the ISO 9223 and ISO 9224 corrosion formulas, made for yearly averages outdoors. " +
            "Sodium, potassium, NaOH and CuSO4 are estimates from how fast water vapour and CO2 reach the surface through 1 cm of still air. " +
            "Colours are illustrative.";
        public const string Source = "ISO 9223:2012, ISO 9224:2012, NBS (Greenspan 1977), NBS Tables 1982";

        /// <summary>Simulated seconds in one second on screen.</summary>
        public static readonly double[] Speeds = { 1, 60, 3600, 86400, Year / 12, Year };
        public static readonly string[] SpeedNames = { "real time", "1 s = 1 minute", "1 s = 1 hour", "1 s = 1 day", "1 s = 1 month", "1 s = 1 year" };

        public static readonly AirKind[] Airs =
        {
            new AirKind { Id = "Dry", Name = "Dry air", Humidity = 0.05, So2 = 0, Chloride = 0, Note = "5 % humidity, as in a desiccator." },
            new AirKind { Id = "Room", Name = "Room air", Humidity = 0.50, So2 = 0, Chloride = 0, Note = "50 % humidity, indoors." },
            new AirKind { Id = "Humid", Name = "Humid air", Humidity = 0.90, So2 = 4, Chloride = 0, Note = "90 % humidity, countryside with a trace of SO2." },
            new AirKind { Id = "Sea", Name = "Sea air", Humidity = 0.85, So2 = 4, Chloride = 100, Note = "85 % humidity with sea salt." },
        };

        public static readonly ExposureSample[] Samples = Build();

        public static ExposureSample Find(string formula) => Array.Find(Samples, s => s.Formula == formula);
        public static AirKind Air(string id) => Array.Find(Airs, a => a.Id == id);

        /// <summary>Metal lost in the first year, µm (ISO 9223, 25 °C); 0 below the critical humidity.</summary>
        public static double FirstYearUm(ExposureSample s, AirKind air)
        {
            if (s.Kind != ExposureKind.Sheet || air.Humidity < CriticalHumidity) return 0;
            const double t = 25.0;
            double rh = air.Humidity * 100;
            return s.A * Math.Pow(air.So2, s.P) * Math.Exp(s.H * rh + s.F * (t - 10))
                 + s.C * Math.Pow(air.Chloride, s.Q) * Math.Exp(s.J * rh + s.K * t);
        }

        private static ExposureSample[] Build()
        {
            var list = new List<ExposureSample>
            {
                Sheet("Fe", "Iron", 7.87, "FeO(OH)", 1, "4Fe + 3O2 + 2H2O → 4FeO(OH)", 1.77, 0.52, 0.020, -0.054, 0.102, 0.62, 0.033, 0.040, 0.523,
                      "Rust is porous and flakes off, so water and oxygen keep reaching the iron. Sea salt makes the water film conduct and speeds it up.",
                      "Humid", 3, 0.66f, 0.67f, 0.69f),
                Sheet("Cu", "Copper", 8.96, "Cu2O", 2, "4Cu + O2 → 2Cu2O", 0.0053, 0.26, 0.059, -0.080, 0.01025, 0.27, 0.036, 0.049, 0.667,
                      "The brown oxide slows the attack. After years outdoors, water, CO2, SO2 or salt turn it into a green patina.",
                      "Sea", 5, 0.93f, 0.57f, 0.42f),
                Sheet("Zn", "Zinc", 7.14, "Zn5(CO3)2(OH)6", 5, "10Zn + 5O2 + 4CO2 + 6H2O → 2Zn5(CO3)2(OH)6", 0.0129, 0.44, 0.046, -0.071, 0.0175, 0.57, 0.008, 0.085, 0.813,
                      "A dense grey carbonate layer protects the zinc. This is why steel is galvanised.",
                      "Sea", 4, 0.74f, 0.77f, 0.81f),
                Sheet("Al", "Aluminium", 2.70, "Al2O3", 2, "4Al + 3O2 → 2Al2O3", 0.0042, 0.73, 0.025, -0.043, 0.0018, 0.60, 0.020, 0.094, 0.728,
                      "An oxide layer a few nanometres thick forms at once, sticks tightly and seals the metal, so the attack almost stops.",
                      "Sea", 5, 0.80f, 0.81f, 0.83f),
                Cube("Na", "Sodium", 0.968, "NaOH", "Na2CO3", 0.05, 0.0824, 0.87, 1, "2Na + 2H2O → 2NaOH + H2\n2NaOH + CO2 → Na2CO3 + H2O",
                     "The hydroxide draws water from the air and dissolves in it, so nothing protects the metal. CO2 then turns it into a white crust of carbonate.",
                     2, 0.86f, 0.86f, 0.87f),
                Cube("K", "Potassium", 0.862, "KOH", "K2CO3", 0.10, 0.0823, 0.432, 1.5, "2K + 2H2O → 2KOH + H2\n2KOH + CO2 → K2CO3 + H2O",
                     "Faster than sodium: its atoms are larger, so the same water uses up a thicker layer. Potassium carbonate draws water too and stays wet in room air.",
                     2, 0.82f, 0.83f, 0.88f),
                new ExposureSample
                {
                    Formula = "Li", Name = "Lithium", Kind = ExposureKind.Lithium, MolarMass = M("Li"), Density = 0.534, StartMoles = 0.534 / M("Li"),
                    Product = "LiOH", ProductGPerMol = M("LiOH"), Equation = "2Li + 2H2O → 2LiOH + H2", BestAir = "Room", BestSpeed = 1,
                    Why = "The solid hydroxide layer slows the attack, because water has to get through it. That is why lithium lasts longer in air than sodium.",
                    Safety = "Lithium is kept under oil and away from water.", R = 0.80f, G = 0.80f, B = 0.80f
                },
                new ExposureSample
                {
                    Formula = "NaOH", Name = "Sodium hydroxide", Kind = ExposureKind.Hydroxide, MolarMass = M("NaOH"), Density = 2.13, StartMoles = 1.0 / M("NaOH"),
                    Product = "Na2CO3", Equation = "2NaOH + CO2 → Na2CO3 + H2O", BestAir = "Room", BestSpeed = 2, Hydroxide = "NaOH", Carbonate = "Na2CO3",
                    Osmotic = 0.05, HydroxideDrh = 0.0824, CarbonateDrh = 0.87, CarbonateHydrate = 1,
                    Why = "Sodium hydroxide is deliquescent: it takes so much water from the air that it dissolves in it. That is why its bottle is kept tightly closed.",
                    Safety = "The puddle is a concentrated base that burns skin and eyes.", R = 0.95f, G = 0.95f, B = 0.94f
                },
                new ExposureSample
                {
                    Formula = "CuSO4", Name = "White copper sulfate", Kind = ExposureKind.Hydrate, MolarMass = M("CuSO4"), Density = 3.60, StartMoles = 1.0 / M("CuSO4"),
                    Product = "CuSO4·5H2O", Equation = "CuSO4 + 5H2O → CuSO4·5H2O", BestAir = "Room", BestSpeed = 2,
                    Why = "The blue colour comes from copper ions surrounded by water molecules. Without water the salt is white, so it is used to test for water.",
                    Safety = "Harmful if swallowed and toxic to water life.", R = 0.90f, G = 0.92f, B = 0.91f
                },
            };
            return list.ToArray();
        }

        private static double M(string formula) => MolarMass.Of(formula).GramsPerMole;

        private static ExposureSample Sheet(string f, string name, double density, string product, int perProduct, string equation,
            double a, double p, double h, double ft, double c, double q, double j, double k, double exponent, string why,
            string air, int speed, float r, float g, float b) => new ExposureSample
        {
            Formula = f, Name = name, Kind = ExposureKind.Sheet, MolarMass = M(f), Density = density, Equation = equation,
            StartMoles = SheetAreaM2 / 2 * 0.001 * density * 1e6 / M(f),   // 1 mm thick
            Product = product, ProductGPerMol = M(product) / perProduct,
            A = a, P = p, H = h, F = ft, C = c, Q = q, J = j, K = k, Exponent = exponent, Why = why, Safety = string.Empty,
            BestAir = air, BestSpeed = speed, R = r, G = g, B = b
        };

        private static ExposureSample Cube(string f, string name, double density, string hydroxide, string carbonate, double osmotic,
            double hydroxideDrh, double carbonateDrh, double hydrate, string equation, string why, int speed, float r, float g, float b) => new ExposureSample
        {
            Formula = f, Name = name, Kind = ExposureKind.AlkaliMetal, MolarMass = M(f), Density = density, StartMoles = density / M(f), Equation = equation,
            Product = hydroxide, Hydroxide = hydroxide, Carbonate = carbonate, Osmotic = osmotic, HydroxideDrh = hydroxideDrh,
            CarbonateDrh = carbonateDrh, CarbonateHydrate = hydrate, Why = why, BestAir = "Room", BestSpeed = speed, R = r, G = g, B = b,
            Safety = "It is kept under oil. The hydrogen can catch fire and the hydroxide burns skin: only a teacher handles it."
        };
    }

    public sealed class ExposureSession
    {
        private const double MaxStep = 900;     // s, for the substances that take up water

        private double timeS, depthUm;          // sheets and lithium
        private double metal, hydroxide, carbonate, water, hydrogen;   // mol; water: dissolved, bound in crystals

        public ExposureSample Sample { get; }
        public AirKind Air { get; set; }
        public bool Exposed { get; private set; }

        public ExposureSession(ExposureSample sample, AirKind air)
        {
            Sample = sample ?? throw new ArgumentNullException(nameof(sample));
            Air = air ?? throw new ArgumentNullException(nameof(air));
            if (sample.Kind == ExposureKind.Hydroxide) hydroxide = sample.StartMoles;
            else metal = sample.StartMoles;
        }

        public bool AtLimit => timeS >= AirExposureModel.MaxTime;

        public void SetExposed(bool exposed) => Exposed = exposed && !AtLimit;

        public void Step(double dt)
        {
            if (!Exposed || !(dt > 0)) return;
            dt = Math.Min(dt, AirExposureModel.MaxTime - timeS);
            switch (Sample.Kind)
            {
                case ExposureKind.Sheet: StepSheet(dt); break;
                case ExposureKind.Lithium: StepLithium(dt); break;
                default:
                    int n = (int)Math.Ceiling(dt / MaxStep);
                    for (int i = 0; i < n; i++)
                        if (Sample.Kind == ExposureKind.Hydrate) StepHydrate(dt / n); else StepAlkali(dt / n);
                    break;
            }
            timeS += dt;
            if (AtLimit) Exposed = false;
        }

        // ── Sheets and lithium: a layer that slows its own growth ───────

        private void StepSheet(double dt)
        {
            double rate = AirExposureModel.FirstYearUm(Sample, Air);
            if (rate > 0)
            {
                // Continue the curve of this air from the depth reached so far.
                double years = Math.Pow(depthUm / rate, 1 / Sample.Exponent) + dt / AirExposureModel.Year;
                depthUm = Math.Max(depthUm, rate * Math.Pow(years, Sample.Exponent));
            }
            else if (Sample.Formula == "Cu")
                depthUm = Parabolic(depthUm, AirExposureModel.CopperKp, AirExposureModel.CopperPerOxide, dt);
            depthUm = Math.Min(depthUm, 500);   // nothing is left of a 1 mm sheet
            metal = Sample.StartMoles * (1 - depthUm / 500);
        }

        private void StepLithium(double dt)
        {
            double d = AirExposureModel.LithiumD50 * Air.Humidity / 0.5;
            depthUm = Math.Min(5000, Parabolic(depthUm, d, AirExposureModel.LithiumPerHydroxide, dt));
            double left = 1 - depthUm / 5000;
            metal = Sample.StartMoles * left * left * left;
        }

        private static double Parabolic(double depth, double cm2PerS, double metalPerLayer, double dt)
        {
            double layerCm = depth / metalPerLayer * 1e-4;
            return Math.Sqrt(layerCm * layerCm + cm2PerS * dt) * 1e4 * metalPerLayer;
        }

        // ── Na, K, NaOH: water and CO2 arrive by diffusion ──────────────

        private void StepAlkali(double dt)
        {
            const double area = AirExposureModel.CubeAreaM2;
            double rh = Air.Humidity;
            bool wet = rh > Sample.HydroxideDrh;
            double arriving = AirExposureModel.WaterFlux * area * dt;
            if (metal > 0)
            {
                // Water reacts with the metal and dissolves what is made; a dry hydroxide takes none.
                double dissolving = wet ? WaterFor(1, 0, Sample.HydroxideDrh) : 0;
                double used = arriving * (rh - (wet ? Sample.HydroxideDrh : 0)) / (1 + dissolving)
                            * Math.Pow(metal / Sample.StartMoles, 2.0 / 3.0);
                if (metal < Sample.StartMoles * 1e-3) used = metal;   // the last crumb
                used = Math.Min(used, metal);
                metal -= used;
                hydroxide += used;
                hydrogen += used / 2;
                water += used * dissolving;
            }
            if (wet && hydroxide > 0)
            {
                double co2 = Math.Min(AirExposureModel.Co2Flux * area * dt, hydroxide / 2);
                hydroxide -= 2 * co2;
                if (hydroxide < 1e-9) hydroxide = 0;
                carbonate += co2;
                water += co2;
            }
            if (metal > 0 && wet) return;

            double dissolved = rh > Sample.CarbonateDrh ? carbonate : 0;
            double bound = (carbonate - dissolved) * Sample.CarbonateHydrate;
            double target = bound + (wet || dissolved > 0 ? WaterFor(hydroxide, dissolved, rh) : 0);
            double now = Activity(hydroxide, dissolved, water - bound);
            double flow = arriving * (rh - now);
            // Driven towards the equilibrium, never past it. The last water leaves slowly but does leave.
            if (water < target) water = Math.Min(target, water + Math.Max(flow, arriving * 0.001));
            else water = Math.Max(target, water - Math.Max(-flow, arriving * 0.02));
        }

        /// <summary>Water (mol) that keeps the dissolved hydroxide and carbonate in equilibrium with the humidity.</summary>
        private double WaterFor(double oh, double co3, double rh)
        {
            double x = -Math.Log(Math.Min(rh, 0.999)) / (AirExposureModel.WaterM / 1000);
            double b = 2 * oh + 3 * co3;
            double kg = (b + Math.Sqrt(b * b + 8 * Sample.Osmotic * oh * oh * x)) / (2 * x);
            return kg * 1000 / AirExposureModel.WaterM;
        }

        private double Activity(double oh, double co3, double freeWater)
        {
            if (oh + co3 <= 0) return freeWater > 0 ? 1 : 0;
            if (freeWater <= 0) return 0;
            double m = oh / (freeWater * AirExposureModel.WaterM / 1000), c = co3 / (freeWater * AirExposureModel.WaterM / 1000);
            return Math.Exp(-AirExposureModel.WaterM / 1000 * (2 * m * (1 + Sample.Osmotic * m) + 3 * c));
        }

        // ── CuSO4: hydrates ─────────────────────────────────────────────

        private void StepHydrate(double dt)
        {
            double x = water / metal, rh = Air.Humidity;
            double target = rh >= AirExposureModel.PentahydrateHumidity ? 5 : rh >= AirExposureModel.TrihydrateHumidity ? 3 : 1;
            if (Math.Abs(x - target) < 1e-9) return;
            bool up = x < target;
            // The pair of hydrates present sets the humidity right above the powder.
            double over = up ? (x < 1 ? 0 : x < 3 ? AirExposureModel.TrihydrateHumidity : AirExposureModel.PentahydrateHumidity)
                             : (x > 3 ? AirExposureModel.PentahydrateHumidity : AirExposureModel.TrihydrateHumidity);
            double change = AirExposureModel.WaterFlux * AirExposureModel.PowderAreaM2 * (rh - over) * dt / metal;
            double edge = up ? (x < 1 ? 1 : x < 3 ? 3 : 5) : (x > 3 ? 3 : 1);
            x = up ? Math.Min(edge, x + change) : Math.Max(edge, x + change);
            water = x * metal;
        }

        // ── Reading it off ──────────────────────────────────────────────

        public ExposureState State
        {
            get
            {
                var s = new ExposureState
                {
                    Sample = Sample, Air = Air, Exposed = Exposed, AtLimit = AtLimit, TimeS = timeS,
                    HydroxideMol = hydroxide, CarbonateMol = carbonate
                };
                double lost = Sample.StartMoles - metal;
                switch (Sample.Kind)
                {
                    case ExposureKind.Sheet:
                    case ExposureKind.Lithium:
                        s.DepthUm = depthUm;
                        s.LeftFraction = metal / Sample.StartMoles;
                        s.ProductG = lost * Sample.ProductGPerMol;
                        s.MassChangeG = s.ProductG - lost * Sample.MolarMass;
                        if (Sample.Kind == ExposureKind.Lithium) s.HydrogenMl = lost / 2 * 24465;
                        break;
                    case ExposureKind.Hydrate:
                        s.LeftFraction = 1;
                        s.WaterPerFormula = water / metal;
                        s.WaterG = s.MassChangeG = water * AirExposureModel.WaterM;
                        break;
                    default:
                        bool cube = Sample.Kind == ExposureKind.AlkaliMetal;
                        s.LeftFraction = cube ? metal / Sample.StartMoles : hydroxide / Sample.StartMoles;
                        if (cube) s.DepthUm = 5000 * (1 - Math.Pow(s.LeftFraction, 1.0 / 3.0));
                        double solids = hydroxide * MolarMass.Of(Sample.Hydroxide).GramsPerMole + carbonate * MolarMass.Of(Sample.Carbonate).GramsPerMole;
                        s.ProductG = solids;
                        s.WaterG = water * AirExposureModel.WaterM;
                        s.Co2G = carbonate * AirExposureModel.Co2M;
                        s.HydrogenMl = hydrogen * 24465;
                        s.MassChangeG = solids + s.WaterG + metal * Sample.MolarMass - Sample.StartMoles * Sample.MolarMass;
                        bool dissolvedCarbonate = Air.Humidity > Sample.CarbonateDrh;
                        s.SolidCarbonateG = dissolvedCarbonate ? 0 : s.ProductG - hydroxide * MolarMass.Of(Sample.Hydroxide).GramsPerMole;
                        double free = water - (dissolvedCarbonate ? 0 : carbonate * Sample.CarbonateHydrate);
                        double dry = hydroxide - Math.Max(0, free) / WaterFor(1, 0, Sample.HydroxideDrh);
                        s.SolidHydroxideG = Math.Max(0, dry) * MolarMass.Of(Sample.Hydroxide).GramsPerMole;
                        if (free * AirExposureModel.WaterM > 0.005)
                        {
                            double inside = hydroxide * MolarMass.Of(Sample.Hydroxide).GramsPerMole
                                          + (dissolvedCarbonate ? carbonate * MolarMass.Of(Sample.Carbonate).GramsPerMole : 0);
                            s.SolutionMl = free * AirExposureModel.WaterM + inside * 0.35;   // dissolved salts add little volume
                        }
                        break;
                }
                s.Look = ExposureLooks.Of(s);
                s.Stage = ExposureLooks.Stage(s);
                return s;
            }
        }
    }

    /// <summary>The look of a surface and the sentence that goes with it, from the state alone.</summary>
    public static class ExposureLooks
    {
        // Metal lost (µm) at which most of the surface shows it. Illustrative.
        private const double RustSpread = 3.0, PatinaFrom = 5.0, PatinaFull = 14.0;

        public static ExposureLook Of(ExposureState s)
        {
            var l = new ExposureLook { Shine = 1 };
            double d = s.DepthUm;
            switch (s.Sample.Formula)
            {
                case "Fe":
                    float dark = Ramp(d, 20, 120);
                    Spot(ref l, 1 - Math.Exp(-d / RustSpread), Mix(0.76f, 0.40f, dark), Mix(0.36f, 0.19f, dark), Mix(0.13f, 0.11f, dark));
                    Film(ref l, 0.55 * (1 - Math.Exp(-d / 1.5)), 0.40f, 0.37f, 0.35f);   // the iron between the spots only turns dull
                    l.Crust = Ramp(d, 0.5, 60);
                    break;
                case "Cu":
                    double oxideNm = d * 1000 / AirExposureModel.CopperPerOxide;
                    float brown = Ramp(oxideNm, 60, 900);
                    Film(ref l, 0.92 * (1 - Math.Exp(-oxideNm / 70)), Mix(0.62f, 0.24f, brown), Mix(0.32f, 0.16f, brown), Mix(0.20f, 0.12f, brown));
                    Spot(ref l, Ramp(d, PatinaFrom, PatinaFull), 0.36f, 0.66f, 0.56f);
                    l.Crust = 0.5f * l.Spots;
                    break;
                case "Zn":
                    Film(ref l, 0.9 * (1 - Math.Exp(-d / 0.8)), 0.58f, 0.60f, 0.62f);
                    Spot(ref l, 0.55 * Ramp(d, 2, 25), 0.82f, 0.83f, 0.83f);
                    l.Crust = 0.35f * Ramp(d, 1, 25);
                    break;
                case "Al":
                    Film(ref l, 0.6 * (1 - Math.Exp(-d / 4)), 0.52f, 0.53f, 0.54f);
                    Spot(ref l, 0.16 * Ramp(d, 2, 20), 0.90f, 0.90f, 0.90f);
                    l.Crust = 0.1f * Ramp(d, 2, 20);
                    break;
                case "Li":
                    Film(ref l, 1 - Math.Exp(-d / 0.25), 0.52f, 0.52f, 0.54f);
                    Spot(ref l, Ramp(d, 0.8, 5), 0.86f, 0.86f, 0.85f);
                    l.Crust = Ramp(d, 0.8, 60);
                    break;
                case "Na":
                case "K":
                    Film(ref l, 1 - Math.Exp(-d / 0.12), 0.60f, 0.61f, s.Sample.Formula == "K" ? 0.68f : 0.62f);
                    Spot(ref l, Ramp(d, 5, 300), 0.90f, 0.90f, 0.88f);
                    l.Crust = Ramp(d, 5, 600);
                    break;
                case "CuSO4":
                    double x = s.WaterPerFormula;
                    float pale = Ramp(x, 0.5, 3), full = Ramp(x, 3, 5);
                    Film(ref l, x > 0 ? 1 : 0, Mix(Mix(0.90f, 0.62f, pale), 0.10f, full), Mix(Mix(0.92f, 0.80f, pale), 0.42f, full), Mix(Mix(0.91f, 0.93f, pale), 0.82f, full));
                    l.Crust = 1;
                    break;
                default:
                    l.Crust = 0.2f;
                    break;
            }
            if (s.Sample.Kind == ExposureKind.Hydrate || s.Sample.Kind == ExposureKind.Hydroxide) l.Shine = 0;
            else l.Shine = (1 - l.Film) * (1 - l.Spots);
            return l;
        }

        public static string Stage(ExposureState s)
        {
            double d = s.DepthUm;
            if (s.TimeS <= 0) return "Fresh from the closed jar.";
            switch (s.Sample.Formula)
            {
                case "Fe":
                    if (d <= 0) return "No rust: below about 70 % humidity no water film forms on the iron.";
                    if (d < 0.3) return "The first orange specks of rust appear.";
                    if (d < 5) return "The rust spots grow and join.";
                    if (d < 40) return "Rust covers the sheet and goes on growing.";
                    return "A thick brown crust of rust that flakes off.";
                case "Cu":
                    double nm = d * 1000 / AirExposureModel.CopperPerOxide;
                    if (nm < 20) return "Still bright: the oxide is too thin to see.";
                    if (nm < 150) return "A thin oxide layer darkens the copper to reddish brown.";
                    if (d < 5) return "The copper is brown to nearly black.";
                    return d < 14 ? "Green patina starts to grow over the brown." : "A green patina covers and protects the copper.";
                case "Zn":
                    if (d <= 0) return "No visible change: the air is too dry for a water film.";
                    return d < 0.5 ? "The shine is fading." : "A dull grey layer protects the zinc.";
                case "Al":
                    return d < 2 ? "Still bright: a few nanometres of oxide protect it." : "Slightly dull with small white spots; the metal below is sound.";
                case "Li":
                    if (d < 0.05) return "Still shiny.";
                    return d < 2.5 ? "The surface turns grey: a layer of hydroxide is growing." : "A pale crust covers the metal and slows the attack.";
                case "Na":
                case "K":
                    if (d < 0.05) return "Freshly cut and shiny.";
                    if (d < 5) return "The shine is gone within moments: a grey layer covers the metal.";
                    if (s.LeftFraction > 0) return s.SolutionMl > 0 ? "The crust is wet: the hydroxide dissolves in water from the air." : "A white crust of dry hydroxide grows.";
                    break;
                case "CuSO4":
                    if (s.WaterPerFormula < 0.5) return "Still white: almost no water yet.";
                    if (s.WaterPerFormula <= 1.0001 && s.Air.Humidity < AirExposureModel.TrihydrateHumidity) return "Only the pale monohydrate forms: this air is too dry for the blue salt.";
                    return s.WaterPerFormula < 4.999 ? "The powder is turning blue as it takes up water." : "Fully blue: every copper ion has its water.";
            }
            // Na, K without metal, and NaOH
            if (s.HydroxideMol > 0)
            {
                if (s.SolutionMl <= 0) return s.Sample.Kind == ExposureKind.AlkaliMetal ? "No metal is left, only dry hydroxide." : "The pellets stay dry: this air has too little water.";
                if (s.SolidHydroxideG > 0.02) return "The pellets are wet and begin to melt away.";
                if (s.CarbonateMol * 2 < s.HydroxideMol && s.SolidCarbonateG > 0.05) return "White solid carbonate settles in the puddle of hydroxide solution.";
                return s.CarbonateMol * 2 < s.HydroxideMol ? "A puddle of concentrated hydroxide solution." : "CO2 is turning the hydroxide into carbonate.";
            }
            return s.SolutionMl > 0 ? "All the hydroxide is now carbonate, still dissolved in water." : "Only a dry white crust of carbonate is left.";
        }

        private static void Film(ref ExposureLook l, double share, float r, float g, float b) { l.Film = (float)share; l.FilmR = r; l.FilmG = g; l.FilmB = b; }
        private static void Spot(ref ExposureLook l, double share, float r, float g, float b) { l.Spots = (float)share; l.SpotR = r; l.SpotG = g; l.SpotB = b; }
        private static float Mix(float a, float b, float t) => a + (b - a) * t;

        private static float Ramp(double v, double from, double to)
        {
            double t = Math.Max(0, Math.Min(1, (v - from) / (to - from)));
            return (float)(t * t * (3 - 2 * t));
        }
    }
}
