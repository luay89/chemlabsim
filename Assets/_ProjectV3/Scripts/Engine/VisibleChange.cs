// ChemLabSim v3 — does a reaction change what the eye sees?
// A colourless neutralisation in water looks the same before and after. The lab says so instead of
// inventing an effect, and points to the instruments, where the change is.

namespace ChemLabSimV3.Engine
{
    public static class VisibleChange
    {
        /// <summary>
        /// True when the data give no visible sign at all: only dissolved substances (and water) on
        /// both sides, and no colour, solid, gas, vapour, foam or light.
        /// </summary>
        public static bool None(ReactionEntry reaction)
        {
            if (reaction?.reactants == null || reaction.products == null) return false;
            foreach (var c in reaction.reactants) if (!Dissolved(c)) return false;
            foreach (var c in reaction.products) if (!Dissolved(c)) return false;
            var v = reaction.visual_effects;
            return v == null
                || string.IsNullOrEmpty(v.color_change) && !v.color_from_indicator
                && !v.precipitate && !v.gas && !v.crystallization && !v.vapor && !v.turbidity && !v.dissolution && !v.electrical
                && !v.glow && !v.sparks && !v.smoke && !v.foam && !v.frost
                && (string.IsNullOrEmpty(v.effervescence) || v.effervescence == "none");
        }

        private static bool Dissolved(ReactionChemical c)
            => c != null && (c.state == "aq" || c.state == "l" && c.formula != null && c.formula.Trim() == "H2O");
    }
}
