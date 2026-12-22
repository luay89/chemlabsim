// ChemLabSim v3 — how fast a poured solution mixes into the beaker
// Drives one visual: the coloured cloud that spreads from the pour until the colour is even.
//
//   uniformity(t) = 1 − exp(−k·t)            0 = just poured, 1 = the same colour everywhere
//   k = k_still · D(T)/D(25 °C) + k_stir · stirring
//   D(T)/D(25 °C) = (T / 298.15 K) · η(25 °C)/η(T)      Stokes–Einstein: warm water mixes faster
//   η(T) = 2.414·10⁻⁵ · 10^(247.8 / (T − 140 K)) Pa·s    viscosity of liquid water (Vogel equation)
//
// Fidelity: the dependence on temperature follows the equations above; k_still and k_stir are
// illustrative and time-lapsed (an unstirred beaker really takes minutes to hours to even out).

using System;

namespace ChemLabSimV3.Engine.Chemistry
{
    public static class MixingModel
    {
        public const double StillRatePerS = 1.0 / 3.0;   // 95 % even after ~9 s with no stirring at 25 °C
        public const double StirRatePerS = 1.7;          // added at full stirring
        private const double ReferenceK = 298.15;

        /// <summary>Viscosity of liquid water in Pa·s; the temperature is kept inside 0–100 °C.</summary>
        public static double WaterViscosityPaS(double celsius)
            => 2.414e-5 * Math.Pow(10.0, 247.8 / (Kelvin(celsius) - 140.0));

        /// <summary>D(T)/D(25 °C) for a solute in water.</summary>
        public static double DiffusionRatio(double celsius)
            => Kelvin(celsius) / ReferenceK * WaterViscosityPaS(25.0) / WaterViscosityPaS(celsius);

        /// <summary>Mixing rate k (1/s) for a stirring setting 0–1 and a liquid temperature.</summary>
        public static double RatePerS(double stirring, double celsius)
        {
            double s = double.IsNaN(stirring) ? 0.0 : Math.Max(0.0, Math.Min(1.0, stirring));
            return StillRatePerS * DiffusionRatio(celsius) + StirRatePerS * s;
        }

        /// <summary>0..1 for the accumulated k·t (add k·dt every step, so changing conditions are followed).</summary>
        public static double Uniformity(double rateTime)
            => double.IsNaN(rateTime) || rateTime <= 0.0 ? 0.0 : 1.0 - Math.Exp(-rateTime);

        private static double Kelvin(double celsius)
            => 273.15 + (double.IsNaN(celsius) ? 25.0 : Math.Max(0.0, Math.Min(100.0, celsius)));
    }
}
