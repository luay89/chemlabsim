// ChemLabSim v3 — what the lab offers, as shown on the home screen
// One entry per mode: a picture (Resources/Modes/<Id>.png, drawn by tools/branding/modes), a name
// and how to open it. A new mode needs one entry here, its picture and its Arabic text in ui_ar.txt.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace ChemLabSimV3.Views.Layout
{
    public class HomeMode
    {
        public string Id, Title, Line = string.Empty;
        public Color Colour;
        public bool Large;                       // the two wide cards at the top
        public bool KeepsHome;                   // opens over the home screen instead of leaving it
        public Action<LabScreenLayout> Open;
    }

    public static class HomeModes
    {
        public static readonly IReadOnlyList<HomeMode> All = new[]
        {
            new HomeMode { Id = "mix", Title = "Mix substances", Line = "Mix two substances and watch them react",
                Colour = new Color(1.00f, 0.95f, 0.81f), Large = true, Open = lab => lab.OpenBench() },
            new HomeMode { Id = "burn", Title = "Burn substances", Line = "Light a fuel and colour its flame",
                Colour = new Color(0.85f, 0.96f, 0.89f), Large = true, Open = lab => lab.OpenTest(LabTest.Burning) },
            new HomeMode { Id = "air", Title = "Leave in air",
                Colour = new Color(0.97f, 0.91f, 0.84f), Open = lab => lab.OpenTest(LabTest.Air) },
            new HomeMode { Id = "titration", Title = "Titration",
                Colour = new Color(0.99f, 0.89f, 0.94f), Open = lab => lab.OpenTest(LabTest.Titration) },
            new HomeMode { Id = "heating", Title = "Heating",
                Colour = new Color(1.00f, 0.90f, 0.85f), Open = lab => lab.OpenTest(LabTest.Heating) },
            new HomeMode { Id = "flame", Title = "Flame test",
                Colour = new Color(1.00f, 0.87f, 0.89f), Open = lab => lab.OpenTest(LabTest.Flame) },
            new HomeMode { Id = "table", Title = "Periodic Table", KeepsHome = true,
                Colour = new Color(0.89f, 0.93f, 1.00f), Open = lab => lab.OpenPeriodicTable() },
            new HomeMode { Id = "learn", Title = "Guided experiments",
                Colour = new Color(0.90f, 0.95f, 0.93f), Open = lab => lab.OpenLearn() },
        };
    }
}
