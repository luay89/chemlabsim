using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Engine.Materials;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>The first-run guide keeps its promises with the shipped data, and speaks Arabic.</summary>
    public class GuideScriptTests
    {
        [Serializable] private class Wrapper { public List<ChemicalMaterial> items = new List<ChemicalMaterial>(); }

        private static string Data(params string[] path) => File.ReadAllText(Path.Combine(new[] { UnityEngine.Application.dataPath }.Concat(path).ToArray()));

        [Test]
        public void BothReagents_AreOnTheShelfItOpens()
        {
            var materials = JsonUtility.FromJson<Wrapper>("{\"items\":" + Data("_Project", "DataSrc", "materials.json") + "}").items;
            foreach (string f in new[] { GuideScript.ReagentA, GuideScript.ReagentB })
                Assert.That(MaterialCatalog.ShelfOf(materials.First(m => m.formula == f)).ToString(), Is.EqualTo(GuideScript.Shelf), f);
        }

        [Test]
        public void TheyMakeLeadIodide()
        {
            var db = JsonUtility.FromJson<ReactionDB>(Data("_Project", "DataSrc", "reactions.json"));
            var reaction = db.reactions.FirstOrDefault(r => new HashSet<string>(r.GetReactantFormulas()).SetEquals(new[] { GuideScript.ReagentA, GuideScript.ReagentB }));
            Assert.That(reaction, Is.Not.Null);
            Assert.That(reaction.products.Any(p => p.formula == "PbI2"));
        }

        [Test]
        public void TheFlameIsGreen_AndLastsLongEnoughToWatch()
        {
            Assert.That(BurnModel.Fuels[0].Formula, Is.Not.EqualTo(GuideScript.FuelFormula), "the guide starts with another fuel, so that the choice is the student's");
            var session = new BurnSession(BurnModel.Find(GuideScript.FuelFormula));
            Assert.That(session.TryAddFuel(GuideScript.FuelMl, out string why), why);
            Assert.That(session.TryAddSalt(GuideScript.Salt, out why), why);
            Assert.That(session.TryLight(out why), why);
            Assert.That(session.Look(false).Description, Does.Contain("green"));
            Assert.That(session.State.RemainingS, Is.GreaterThan(30));
        }

        [Test]
        public void EveryText_IsTranslated()
        {
            var ui = new ArabicUi(Data("_ProjectV3", "Resources", "Data", "ui_ar.txt"));
            for (int i = 0; i < GuideScript.Steps.Count; i++) ui.Translate(GuideScript.Progress(i));
            foreach (var step in GuideScript.Steps.Append(GuideScript.Welcome))
                foreach (string text in new[] { step.Title, step.Text, step.Button })
                    if (text.Length > 0) ui.Translate(text);
            Assert.IsEmpty(ui.Missing, string.Join("\n", ui.Missing));
        }

        [Test]
        public void Progress_CountsWithinEachPart()
        {
            Assert.That(GuideScript.Progress(0), Is.EqualTo("Mixing  ·  1 / 6"));
            Assert.That(GuideScript.Progress(6), Is.EqualTo("Burning  ·  1 / 7"));
        }
    }
}
