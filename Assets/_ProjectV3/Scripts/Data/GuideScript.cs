// ChemLabSim v3 — the steps of the first-run guide (pure, tested)
// The guide leads a new student through the real controls to two results worth seeing: a golden solid
// from two clear liquids (KI + Pb(NO3)2) and a green flame (methanol with boric acid). Each step
// names the button to light up; FirstRunGuide shows it and waits until the lab has done what was
// asked. Texts are English like the rest of the interface; Arabic is in ui_ar.txt.

using System.Collections.Generic;

namespace ChemLabSimV3.Data
{
    public enum GuideGoal
    {
        Read,            // nothing to do: a button leads on
        ShelfOpen, ReagentA, ReagentB, Mixed,
        ReadingOpen,
        HomeOpen, BurnOpen, Fuel, FuelAdded, SaltAdded, Lit
    }

    public class GuideStep
    {
        public string Part = string.Empty, Title = string.Empty, Text = string.Empty;
        public string Target = string.Empty;    // name of the button to press, "" = none
        public GuideGoal Goal;
        public string Value = string.Empty;     // what the goal needs: a formula or a shelf
        public string Button = string.Empty;    // for steps to read
        public float Delay;                     // seconds of watching before the text appears
        public bool OnRight;                    // the bubble keeps to the right, off the flame
    }

    public static class GuideScript
    {
        public const string ReagentA = "KI", ReagentB = "Pb(NO3)2", Shelf = "Salts";
        public const string FuelName = "Methanol", FuelFormula = "CH3OH", Salt = "H3BO3";
        public const int FuelButton = 2;        // the largest of the three amounts, so the flame lasts
        public const double FuelMl = 5.0;

        private const string Mixing = "Mixing", Burning = "Burning";

        public static readonly GuideStep Welcome = new GuideStep
        {
            Title = "Welcome to the chemistry lab",
            Text = "Learn the lab in two minutes: you will make a golden solid, then a green flame.",
            Button = "Start"
        };

        public static readonly IReadOnlyList<GuideStep> Steps = new[]
        {
            new GuideStep { Part = Mixing, Goal = GuideGoal.ShelfOpen, Value = Shelf, Target = "Shelf_" + Shelf,
                Title = "Open the salts", Text = "Substances are sorted by kind, one colour for each." },
            new GuideStep { Part = Mixing, Goal = GuideGoal.ReagentA, Value = ReagentA, Target = "Card_" + ReagentA,
                Title = "Choose potassium iodide", Text = "The first substance goes into the beaker." },
            new GuideStep { Part = Mixing, Goal = GuideGoal.ReagentB, Value = ReagentB, Target = "Card_" + ReagentB,
                Title = "Choose lead nitrate", Text = "The second one is poured onto the first." },
            new GuideStep { Part = Mixing, Goal = GuideGoal.Mixed, Target = "MixButton",
                Title = "Press Mix", Text = "Both liquids are clear. Watch the colour!" },
            new GuideStep { Part = Mixing, Goal = GuideGoal.Read, Delay = 5f, Button = "Next",
                Title = "A golden solid!", Text = "Two clear liquids made solid lead iodide. It hardly dissolves, so it sinks." },
            new GuideStep { Part = Mixing, Goal = GuideGoal.ReadingOpen, Value = "TemperatureCard", Target = "TemperatureCard",
                Title = "Tap a reading", Text = "It shows how the number was worked out." },
            new GuideStep { Part = Burning, Goal = GuideGoal.HomeOpen, Target = "HomeButton",
                Title = "Go to the home screen", Text = "Everything in the lab starts there." },
            new GuideStep { Part = Burning, Goal = GuideGoal.BurnOpen, Target = "Mode_burn",
                Title = "Choose burning", Text = "It has a bench of its own." },
            new GuideStep { Part = Burning, Goal = GuideGoal.Fuel, Value = FuelFormula, Target = "Fuel_" + FuelName,
                Title = "Choose methanol", Text = "Its own flame is almost invisible, so a colour shows well." },
            new GuideStep { Part = Burning, Goal = GuideGoal.FuelAdded, Target = "BurnAdd2",
                Title = "Add 5 mL of fuel", Text = "More fuel makes a wider and taller flame." },
            new GuideStep { Part = Burning, Goal = GuideGoal.SaltAdded, Value = Salt, Target = "Salt_" + Salt,
                Title = "Add boric acid", Text = "A pinch is enough to colour the flame." },
            new GuideStep { Part = Burning, Goal = GuideGoal.Lit, Target = "BurnLight",
                Title = "Light it", Text = "Now watch the flame." },
            new GuideStep { Part = Burning, Goal = GuideGoal.Read, Delay = 2.5f, Button = "Start exploring", OnRight = true,
                Title = "A green flame!", Text = "Boron gives it this colour. Try the other salts, or press the house to go home. Never try this outside a real lab." },
        };

        /// <summary>Place of a step in its part: "Mixing  ·  2 / 6".</summary>
        public static string Progress(int index)
        {
            var step = Steps[index];
            int at = 0, of = 0;
            for (int i = 0; i < Steps.Count; i++)
            {
                if (Steps[i].Part != step.Part) continue;
                of++;
                if (i <= index) at++;
            }
            return $"{step.Part}  ·  {at} / {of}";
        }
    }
}
