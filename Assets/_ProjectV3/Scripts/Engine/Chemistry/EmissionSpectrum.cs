// ChemLabSim v3 — visible emission spectrum of an element
// Lines come from Resources/Data/element_card.json (NIST Handbook of Basic Atomic Spectroscopic
// Data). A wavelength is turned into a screen colour with the CIE 1931 colour matching functions
// (multi-lobe fit: Wyman, Sloan & Shirley, JCGT 2(2), 2013). Pure spectral colours lie outside what
// a screen can show, so they are brought into the sRGB range: hue is right, saturation is not.

using System;

namespace ChemLabSimV3.Engine.Chemistry
{
    [Serializable]
    public class SpectralLine
    {
        public float nm;            // wavelength in air
        public float intensity;     // relative, as listed by the source; comparable within one element only
        public string spectrum;     // "Fe I": the neutral atom
    }

    public static class EmissionSpectrum
    {
        public const float MinNm = 380f, MaxNm = 750f;

        /// <summary>CIE 1931 2° colour matching functions at a wavelength.</summary>
        public static void Cie(double nm, out double x, out double y, out double z)
        {
            x = 1.056 * Lobe(nm, 599.8, 37.9, 31.0) + 0.362 * Lobe(nm, 442.0, 16.0, 26.7) - 0.065 * Lobe(nm, 501.1, 20.4, 26.2);
            y = 0.821 * Lobe(nm, 568.8, 46.9, 40.5) + 0.286 * Lobe(nm, 530.9, 16.3, 31.1);
            z = 1.217 * Lobe(nm, 437.0, 11.8, 36.0) + 0.681 * Lobe(nm, 459.0, 26.0, 13.8);
        }

        private static double Lobe(double x, double mean, double below, double above)
        {
            double t = (x - mean) / (x < mean ? below : above);
            return Math.Exp(-0.5 * t * t);
        }

        // Towards the ends the eye's response falls to almost nothing and the fit's relative error grows,
        // so scaling to full brightness would turn deep red green. The hue is held beyond these limits.
        private const double HueFrom = 420, HueTo = 660;

        /// <summary>Linear RGB (largest channel = 1) of one wavelength.</summary>
        public static void LinearRgb(double nm, out double r, out double g, out double b)
        {
            nm = Math.Max(HueFrom, Math.Min(HueTo, nm));
            Cie(nm, out double x, out double y, out double z);
            ToRgb(x, y, z, out r, out g, out b);
        }

        private static void ToRgb(double x, double y, double z, out double r, out double g, out double b)
        {
            r = 3.2406 * x - 1.5372 * y - 0.4986 * z;
            g = -0.9689 * x + 1.8758 * y + 0.0415 * z;
            b = 0.0557 * x - 0.2040 * y + 1.0570 * z;
            r = Math.Max(0, r);      // what the screen cannot show is cut off; adding white instead
            g = Math.Max(0, g);      // would tint deep red with blue
            b = Math.Max(0, b);
            double high = Math.Max(r, Math.Max(g, b));
            if (high > 0) { r /= high; g /= high; b /= high; }
        }

        /// <summary>
        /// Drawn brightness (0.25–1) of a line. Listed intensities span several orders of magnitude,
        /// so the scale is logarithmic; the strongest visible line is 1.
        /// </summary>
        public static float Brightness(float intensity, float strongest)
        {
            if (intensity <= 0 || strongest <= 0) return 0.25f;
            double decades = Math.Log10(strongest / intensity);
            return (float)Math.Max(0.25, 1 - 0.3 * decades);
        }

        public static string RegionEn(float nm)
        {
            if (nm < 450) return "violet";
            if (nm < 495) return "blue";
            if (nm < 570) return "green";
            if (nm < 590) return "yellow";
            if (nm < 620) return "orange";
            return "red";
        }

        /// <summary>Colour region of a wavelength, in Arabic.</summary>
        public static string RegionAr(float nm)
        {
            if (nm < 450) return "بنفسجي";
            if (nm < 495) return "أزرق";
            if (nm < 570) return "أخضر";
            if (nm < 590) return "أصفر";
            if (nm < 620) return "برتقالي";
            return "أحمر";
        }
    }
}
