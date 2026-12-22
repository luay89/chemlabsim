// ChemLabSim v3 — orbital shapes: points sampled from |ψ|²
// Each orbital is a hydrogen-like function: the exact angular part (real spherical harmonics, so
// the lobes and nodal planes are the real ones) and the hydrogenic radial part with all its nodes.
// A many-electron atom has no exact orbital of this form, so the size is approximate: it comes from
// Slater's rules (J. C. Slater, Phys. Rev. 36, 57, 1930) — effective nuclear charge Z − S and
// effective quantum number n* — and the radial part is scaled to Slater's mean radius
//     <r> = (n* + 1/2) · n* / (Z − S)   in bohr.
// For hydrogen this is exact. The view states that the model is approximate.
//
// Sampling is deterministic (seeded), so the same orbital always gives the same cloud.

using System;
using System.Collections.Generic;
using System.Linq;

namespace ChemLabSimV3.Engine.Chemistry
{
    public struct OrbitalPoint
    {
        public float X, Y, Z;      // pm, nucleus at the origin
        public bool Positive;      // sign of the wavefunction (its phase), not a charge
    }

    public static class OrbitalModel
    {
        public const double BohrPm = 52.9177;
        private const int RadialSteps = 1500;
        private static readonly double[] EffectiveN = { 0, 1, 2, 3, 3.7, 4.0, 4.2, 4.3 };   // n* (4.3 for n = 7: extrapolated)

        private static readonly string[][] Names =
        {
            new[] { "s" },
            new[] { "pz", "px", "py" },
            new[] { "dz²", "dxz", "dyz", "dx²−y²", "dxy" },
            new[] { "fz³", "fxz²", "fyz²", "fz(x²−y²)", "fxyz", "fx(x²−3y²)", "fy(3x²−y²)" },
        };

        /// <summary>Name of one orbital of a subshell, e.g. 3dxy.</summary>
        public static string Name(int n, int l, int index) => n + Names[l][index];

        /// <summary>Z − S for an electron of the subshell (n, l), by Slater's rules.</summary>
        public static double EffectiveCharge(int z, IList<Subshell> atom, int n, int l)
        {
            double s = 0;
            bool sp = l <= 1;
            foreach (var other in atom)
            {
                bool otherSp = other.L <= 1;
                bool sameGroup = other.N == n && (sp ? otherSp : other.L == l);
                int electrons = other.Electrons;
                if (sameGroup)
                {
                    if (other.L == l) electrons -= 1;              // not the electron itself
                    s += electrons * (n == 1 ? 0.30 : 0.35);
                }
                else if (sp)
                {
                    if (other.N == n - 1) s += electrons * 0.85;
                    else if (other.N < n - 1) s += electrons;
                }
                else if (other.N < n || (other.N == n && other.L < l)) s += electrons;   // groups further in
            }
            return Math.Max(z - s, 0.5);
        }

        /// <summary>Slater's mean distance of the electron from the nucleus, in pm (approximate for Z > 1).</summary>
        public static double MeanRadiusPm(int z, IList<Subshell> atom, int n, int l)
        {
            double nStar = EffectiveN[n];
            return (nStar + 0.5) * nStar / EffectiveCharge(z, atom, n, l) * BohrPm;
        }

        // ── Hydrogen-like functions ────────────────────────────────────

        /// <summary>Radial part without normalisation; rho = 2r/(n·a). Has n − l − 1 nodes.</summary>
        public static double Radial(int n, int l, double rho)
        {
            // Associated Laguerre polynomial L_k^a(rho) by recurrence.
            int k = n - l - 1;
            double a = 2 * l + 1, previous = 1, current = 1 + a - rho;
            double laguerre = k == 0 ? previous : current;
            for (int i = 1; i < k; i++)
            {
                laguerre = ((2 * i + 1 + a - rho) * current - (i + a) * previous) / (i + 1);
                previous = current;
                current = laguerre;
            }
            return Math.Exp(-rho / 2) * Math.Pow(rho, l) * laguerre;
        }

        /// <summary>Real spherical harmonic on the unit sphere, scaled so that its largest |value| is at most 1.</summary>
        public static double Angular(int l, int index, double x, double y, double z)
        {
            switch (l)
            {
                case 0: return 1;
                case 1: return index == 0 ? z : index == 1 ? x : y;
                case 2:
                    switch (index)
                    {
                        case 0: return (3 * z * z - 1) / 2;
                        case 1: return 2 * x * z;
                        case 2: return 2 * y * z;
                        case 3: return x * x - y * y;
                        default: return 2 * x * y;
                    }
                default:
                    const double A = 0.7261844;      // 1 / max of x(5z² − 1) on the sphere
                    const double B = 2.5980762;      // 1 / max of z(x² − y²) = 3√3/2
                    switch (index)
                    {
                        case 0: return (5 * z * z * z - 3 * z) / 2;
                        case 1: return A * x * (5 * z * z - 1);
                        case 2: return A * y * (5 * z * z - 1);
                        case 3: return B * z * (x * x - y * y);
                        case 4: return B * 2 * x * y * z;
                        case 5: return x * (x * x - 3 * y * y);
                        default: return y * (3 * x * x - y * y);
                    }
            }
        }

        // ── Sampling ───────────────────────────────────────────────────

        /// <summary>Points distributed as |ψ|² for one orbital of the subshell.</summary>
        public static List<OrbitalPoint> SampleOrbital(int z, IList<Subshell> atom, int n, int l, int index, int count, int seed = 1)
        {
            var random = new Random(seed * 7919 + n * 100 + l * 10 + index);
            var radius = new RadialSampler(n, l, MeanRadiusPm(z, atom, n, l));
            var points = new List<OrbitalPoint>(count);
            while (points.Count < count)
            {
                Direction(random, out double x, out double y, out double zz);
                double angular = Angular(l, index, x, y, zz);
                if (random.NextDouble() > angular * angular) continue;
                double r = radius.Next(random, out bool radialPositive);
                points.Add(new OrbitalPoint
                {
                    X = (float)(r * x), Y = (float)(r * y), Z = (float)(r * zz),
                    Positive = angular >= 0 == radialPositive,
                });
            }
            return points;
        }

        /// <summary>
        /// The whole atom: every subshell gets points in proportion to its electrons (at least a few,
        /// so inner shells stay visible in heavy atoms). A subshell's orbitals are drawn as their
        /// spherical average, which is exact for a full or half-full subshell.
        /// </summary>
        public static List<OrbitalPoint> SampleAtom(int z, IList<Subshell> atom, int count, int seed = 1)
        {
            var random = new Random(seed);
            var points = new List<OrbitalPoint>(count);
            foreach (var s in atom)
            {
                var radius = new RadialSampler(s.N, s.L, MeanRadiusPm(z, atom, s.N, s.L));
                int share = Math.Max(4, (int)Math.Round((double)count * s.Electrons / z));
                for (int i = 0; i < share; i++)
                {
                    Direction(random, out double x, out double y, out double zz);
                    double r = radius.Next(random, out _);
                    points.Add(new OrbitalPoint { X = (float)(r * x), Y = (float)(r * y), Z = (float)(r * zz), Positive = true });
                }
            }
            return points;
        }

        /// <summary>Radius that holds the given fraction of the points (used to fit the view).</summary>
        public static float RadiusHolding(List<OrbitalPoint> points, double fraction)
        {
            if (points.Count == 0) return 1f;
            var radii = points.Select(p => Math.Sqrt((double)p.X * p.X + (double)p.Y * p.Y + (double)p.Z * p.Z)).OrderBy(r => r).ToList();
            return (float)radii[Math.Min(radii.Count - 1, (int)(radii.Count * fraction))];
        }

        /// <summary>The largest 1, 2 or 5 × 10ⁿ that is not longer than the given length (for a scale bar).</summary>
        public static float RoundLength(float length)
        {
            double power = Math.Pow(10, Math.Floor(Math.Log10(Math.Max(length, 1e-3))));
            double lead = length / power;
            return (float)(power * (lead >= 5 ? 5 : lead >= 2 ? 2 : 1));
        }

        private static void Direction(Random random, out double x, out double y, out double z)
        {
            z = 2 * random.NextDouble() - 1;
            double phi = 2 * Math.PI * random.NextDouble(), s = Math.Sqrt(1 - z * z);
            x = s * Math.Cos(phi);
            y = s * Math.Sin(phi);
        }

        /// <summary>Draws r from r²R(r)² by inverting its cumulative sum.</summary>
        private class RadialSampler
        {
            private readonly double[] cumulative = new double[RadialSteps + 1];
            private readonly int n, l;
            private readonly double rhoMax, pmPerRho;

            public RadialSampler(int n, int l, double meanPm)
            {
                this.n = n;
                this.l = l;
                rhoMax = 6.0 * n + 14;      // beyond this the density is negligible for n ≤ 7
                double step = rhoMax / RadialSteps, first = 0;
                for (int i = 1; i <= RadialSteps; i++)
                {
                    double rho = (i - 0.5) * step, f = Radial(n, l, rho);
                    double p = rho * rho * f * f;
                    cumulative[i] = cumulative[i - 1] + p;
                    first += p * rho;
                }
                pmPerRho = meanPm / (first / cumulative[RadialSteps]);   // makes <r> equal Slater's
            }

            public double Next(Random random, out bool positive)
            {
                double u = random.NextDouble() * cumulative[RadialSteps];
                int hi = Array.BinarySearch(cumulative, u);
                if (hi < 0) hi = ~hi;
                hi = Math.Max(1, Math.Min(RadialSteps, hi));
                double rho = (hi - 1 + random.NextDouble()) * rhoMax / RadialSteps;
                positive = Radial(n, l, rho) >= 0;
                return rho * pmPerRho;
            }
        }
    }
}
