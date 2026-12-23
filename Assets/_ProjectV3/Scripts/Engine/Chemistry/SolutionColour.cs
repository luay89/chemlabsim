// ChemLabSim v3 — the colour of a solution, calculated from what is dissolved in it
//
// Beer–Lambert: A(λ) = Σ ε_i(λ)·c_i·ℓ, transmitted light T = 10^(−A). The transmitted daylight
// (CIE illuminant D65) is seen through the CIE 1931 2° observer (EmissionSpectrum.Cie) and shown as sRGB.
// Dilution, mixing two coloured liquids, using up a coloured reagent and looking through a thinner
// layer therefore all change the colour the way they do in the beaker; no colour is stored here.
//
// Absorption bands are Gaussians in wavenumber: (band maximum nm, ε in L/(mol·cm), width σ in cm⁻¹).
//   I2, I3⁻       PMC11603272, Table 3 (25 °C, 430–476 nm): fitted within 0.3 %
//   HCrO4⁻/Cr2O7²⁻ ε(350 nm) = 3576 per Cr2O7²⁻: Burke & Mavrodineanu, J. Res. NBS 76A, 469 (1972)
//   Cu²⁺, Ni²⁺, Fe²⁺  ε = 11.3 / 2.0, 2.2, 5.0 / 1.3: ionicviper.org, aqua-ion laboratory experiment
//   FeSCN²⁺       ε(447 nm) = 4700, Frank & Oswalt (1947)
//   Cu(NH3)4²⁺    maximum 600–610 nm (ULM Chem 1010, exp. 7)
//   Br2           positions and widths: Apkarian et al., gas 24270/20830 cm⁻¹, water 26000/22590 cm⁻¹
//   CuCl_n        β and ε(380, 400 nm): 5 M ionic strength, 25 °C, "Stability and electronic spectra of
//                 the copper(II) chloro complexes in aqueous solution"
//   Cl2 (gas)     the two terms of the JPL-2010 formula for σ(λ, 298 K), MPI-Mainz UV/VIS Spectral Atlas
//   the others    MnO4⁻, CrO4²⁻, Cr³⁺, Cr²⁺, FeCl²⁺, Fe2(OH)2⁴⁺, Cl2(aq), ClO⁻, NO2, I2 vapour and the widths:
//                 usual textbook values, not checked against a primary source here. The weak red tail of
//                 MnO4⁻ (640 nm) is an estimate; it is what makes a strong solution dark purple, not red
// Fidelity: band shapes are approximate, the hue and its change with concentration are calculated.
// Mn²⁺ (ε ≈ 0.03) absorbs too little to be seen at the bench's 0.1 M: its solution looks colourless.

using System;
using System.Collections.Generic;

namespace ChemLabSimV3.Engine.Chemistry
{
    public enum Chromophore
    {
        CopperAqua, CopperAmmine, CuCl, CuCl2, CuCl3, CuCl4, NickelAqua, IronIIAqua, IronIIIChloro, IronIIIHydroxoDimer,
        IronThiocyanate, Permanganate, Chromate, Dichromate, ChromiumIII, ChromiumIIIChloro, ChromiumII,
        Iodine, Triiodide, Bromine, Chlorine, Hypochlorite,
        BromineGas, ChlorineGas, IodineGas, NitrogenDioxideGas
    }

    /// <summary>Colour seen through one thickness: sRGB of the light let through, and how much is held back (0..1).</summary>
    public struct SeenColour
    {
        public float R, G, B;
        public float Absorbed;      // 0 = colourless, 1 = one of the screen's colours is fully absorbed
        public float Layers;        // ≥ 1: how many times thicker the liquid is than the layer whose colour this is
    }

    public static class SolutionColour
    {
        /// <summary>Inside diameter of a 100 mL beaker and of a 50 mL graduated cylinder (cm).</summary>
        public const double BeakerCm = 4.7, CylinderCm = 2.2;

        private struct Band { public double Cm1, Epsilon, Sigma; }

        private static Band B(double nm, double epsilon, double sigma) => new Band { Cm1 = 1e7 / nm, Epsilon = epsilon, Sigma = sigma };

        private static readonly Dictionary<Chromophore, Band[]> Bands = new Dictionary<Chromophore, Band[]>
        {
            { Chromophore.CopperAqua,          new[] { B(810, 11.3, 1990) } },
            { Chromophore.CopperAmmine,        new[] { B(605, 52, 2100) } },
            { Chromophore.CuCl,                new[] { B(840, 20, 2000), B(250, 1042, 3000) } },
            { Chromophore.CuCl2,               new[] { B(860, 35, 2000), B(250, 2424, 3900) } },
            { Chromophore.CuCl3,               new[] { B(900, 60, 2000), B(270, 2500, 3900) } },
            { Chromophore.CuCl4,               new[] { B(1000, 90, 1900), B(380, 276, 1880) } },
            { Chromophore.NickelAqua,          new[] { B(395, 5.0, 1450), B(656, 2.0, 1000), B(725, 2.2, 1100), } },
            { Chromophore.IronIIAqua,          new[] { B(962, 1.3, 1600) } },
            { Chromophore.IronIIIChloro,       new[] { B(336, 1900, 2350) } },
            { Chromophore.IronIIIHydroxoDimer, new[] { B(335, 4500, 2350) } },
            { Chromophore.IronThiocyanate,     new[] { B(447, 4700, 2550) } },
            { Chromophore.Permanganate,        new[] { B(566, 1150, 300), B(545, 1900, 330), B(525, 2050, 340), B(506, 1500, 360),
                                                       B(487, 800, 420), B(465, 350, 600), B(640, 60, 1300), B(350, 1250, 1600), B(310, 1700, 1900) } },
            { Chromophore.Chromate,            new[] { B(372, 4830, 1400), B(420, 300, 1300) } },
            { Chromophore.Dichromate,          new[] { B(350, 3500, 1900), B(435, 340, 1700) } },
            { Chromophore.ChromiumIII,         new[] { B(418, 18, 1600), B(588, 17, 1500) } },      // sulfato-aqua
            { Chromophore.ChromiumIIIChloro,   new[] { B(445, 25, 1550), B(630, 23, 1450) } },
            { Chromophore.ChromiumII,          new[] { B(713, 5, 1900) } },
            { Chromophore.Iodine,              new[] { B(460.7, 722, 2031) } },
            { Chromophore.Triiodide,           new[] { B(353, 25100, 1400), B(396.8, 3745, 2146) } },
            { Chromophore.Bromine,             new[] { B(1e7 / 26000, 150, 2123), B(1e7 / 22590, 70, 2123) } },
            { Chromophore.Chlorine,            new[] { B(325, 70, 2300), B(406.5, 2.3, 1945) } },
            { Chromophore.Hypochlorite,        new[] { B(292, 350, 2400) } },
            { Chromophore.BromineGas,          new[] { B(1e7 / 24270, 160, 1656), B(1e7 / 20830, 75, 1550) } },
            { Chromophore.ChlorineGas,         new[] { B(329.5, 66.7, 2307), B(406.5, 2.28, 1945) } },
            { Chromophore.IodineGas,           new[] { B(530, 750, 1150) } },
            { Chromophore.NitrogenDioxideGas,  new[] { B(400, 157, 3100) } },
        };

        // CIE standard illuminant D65, 380–780 nm in steps of 10 nm.
        private static readonly double[] D65 =
        {
            49.9755, 54.6482, 82.7549, 91.486, 93.4318, 86.6823, 104.865, 117.008, 117.812, 114.861, 115.923, 108.811, 109.354, 107.802,
            104.79, 107.689, 104.405, 104.046, 100.0, 96.3342, 95.788, 88.6856, 90.0062, 89.5991, 87.6987, 83.2886, 83.6992, 80.0268,
            80.2146, 82.2778, 78.2842, 69.7213, 71.6091, 74.349, 61.604, 69.8856, 75.087, 63.5927, 46.4182, 66.8054, 63.3828
        };

        private const int StepNm = 5, Samples = 81;
        private static readonly double[,] ToRgb = new double[3, Samples];    // light at each wavelength → linear sRGB, white = 1

        static SolutionColour()
        {
            var white = new double[3];
            for (int i = 0; i < Samples; i++)
            {
                double nm = 380 + StepNm * i;
                double light = i % 2 == 0 ? D65[i / 2] : 0.5 * (D65[i / 2] + D65[i / 2 + 1]);
                EmissionSpectrum.Cie(nm, out double x, out double y, out double z);
                ToRgb[0, i] = light * (3.2406 * x - 1.5372 * y - 0.4986 * z);
                ToRgb[1, i] = light * (-0.9689 * x + 1.8758 * y + 0.0415 * z);
                ToRgb[2, i] = light * (0.0557 * x - 0.2040 * y + 1.0570 * z);
                for (int c = 0; c < 3; c++) white[c] += ToRgb[c, i];
            }
            for (int i = 0; i < Samples; i++)
                for (int c = 0; c < 3; c++) ToRgb[c, i] /= white[c];         // a colourless liquid is exactly white
        }

        /// <summary>Molar absorptivity in L/(mol·cm).</summary>
        public static double Epsilon(Chromophore species, double nm)
        {
            double k = 1e7 / nm, sum = 0;
            foreach (var b in Bands[species])
            {
                double t = (k - b.Cm1) / b.Sigma;
                sum += b.Epsilon * Math.Exp(-0.5 * t * t);
            }
            return sum;
        }

        // Luminance the eye still finds in a very dark liquid: near the glass, where the layer is thin. A layer that
        // would let less than this through is drawn as the thickest layer that still lets it through.
        private const double Darkest = 0.035;

        /// <summary>The colour of white light after <paramref name="cm"/> of this solution (mol/L of each absorber).</summary>
        public static SeenColour Through(IReadOnlyDictionary<Chromophore, double> molar, double cm)
        {
            var absorbance = new double[Samples];    // per cm
            if (molar != null)
                foreach (var species in molar)
                {
                    if (!(species.Value > 0) || double.IsInfinity(species.Value)) continue;
                    for (int i = 0; i < Samples; i++) absorbance[i] += species.Value * Epsilon(species.Key, 380 + StepNm * i);
                }
            if (!(cm > 0)) cm = 0;
            var rgb = Linear(absorbance, cm);
            double drawn = cm;
            if (Luminance(rgb) < Darkest)
            {
                double lo = 0, hi = cm;
                for (int i = 0; i < 40; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (Luminance(Linear(absorbance, mid)) < Darkest) hi = mid; else lo = mid;
                }
                rgb = Linear(absorbance, lo);
                drawn = Math.Max(lo, cm * 1e-3);
            }
            return new SeenColour
            {
                R = Encode(rgb[0]), G = Encode(rgb[1]), B = Encode(rgb[2]),
                Absorbed = (float)(1.0 - Math.Min(rgb[0], Math.Min(rgb[1], rgb[2]))),
                Layers = cm > 0 ? (float)(cm / drawn) : 1f
            };
        }

        private static double[] Linear(double[] absorbance, double cm)
        {
            var rgb = new double[3];
            for (int i = 0; i < Samples; i++)
            {
                double through = Math.Pow(10.0, -absorbance[i] * cm);
                for (int c = 0; c < 3; c++) rgb[c] += ToRgb[c, i] * through;
            }
            // Purer than the screen can show: darken until the strongest channel fits, then mix in grey of the
            // same luminance until no channel is negative. The hue is kept.
            double top = Math.Max(1.0, Math.Max(rgb[0], Math.Max(rgb[1], rgb[2])));
            for (int c = 0; c < 3; c++) rgb[c] /= top;
            double y = Math.Max(0.0, Luminance(rgb)), low = Math.Min(rgb[0], Math.Min(rgb[1], rgb[2]));
            double keep = low < 0 ? y / (y - low) : 1.0;
            for (int c = 0; c < 3; c++) rgb[c] = Math.Max(0.0, Math.Min(1.0, y + (rgb[c] - y) * keep));
            return rgb;
        }

        private static double Luminance(double[] rgb) => 0.2126 * rgb[0] + 0.7152 * rgb[1] + 0.0722 * rgb[2];

        private static float Encode(double v) => (float)(v <= 0.0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1.0 / 2.4) - 0.055);

        public static string Hex(SeenColour c)
            => $"#{(int)Math.Round(c.R * 255):X2}{(int)Math.Round(c.G * 255):X2}{(int)Math.Round(c.B * 255):X2}";
    }
}
