// ChemLabSim v3 — the Arabic interface: taking texts apart, templates, and full coverage of the
// texts that come from the data files.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ChemLabSimV3.Data;
using ChemLabSimV3.Engine.Assistant;
using NUnit.Framework;

namespace ChemLabSimV3.Tests.EditMode
{
    public class ArabicUiTests
    {
        private const string Small =
            "# comment\nMix\tاخلط\nWeak\tضعيف\nContact: {0}\tالتلامس: {0}\nWear gloves.\tالبس قفازات.\n" +
            "SO2 is toxic.\tSO₂ سام.\nHydrochloric Acid\tحمض الهيدروكلوريك\nActivation: {0}°C\tالبدء: {0} °C\nLimiting reactant: {0}\tالمحدِّدة: {0}";

        [TestCase("Mix", "اخلط")]
        [TestCase("▶  Mix", "▶  اخلط")]
        [TestCase("<b>Mix</b>", "<b>اخلط</b>")]
        [TestCase("Contact: Weak", "التلامس: ضعيف")]
        [TestCase("Contact: <color=#FF0000>Weak</color>", "التلامس: <color=#FF0000>ضعيف</color>")]
        [TestCase("⚠ Wear gloves.\n⚠ SO₂ is toxic.", "⚠ البس قفازات.\n⚠ SO₂ سام.")]
        [TestCase("Wear gloves. SO<sub>2</sub> is toxic.", "البس قفازات. SO₂ سام.")]
        [TestCase("HCl  -  Hydrochloric Acid", "HCl  -  حمض الهيدروكلوريك")]
        [TestCase("Activation: 85°C", "البدء: 85 °C")]
        [TestCase("Limiting reactant: NaOH", "المحدِّدة: NaOH")]
        public void Translates(string english, string arabic) => Assert.AreEqual(arabic, new ArabicUi(Small).Translate(english));

        [TestCase("2H₂O → 2H₂ + O₂")]
        [TestCase("NaOH")]
        [TestCase("25.0 °C")]
        [TestCase("12.5 g/mol")]
        [TestCase("Fe<sub>2</sub>O<sub>3</sub>")]
        [TestCase("ملح")]
        [TestCase("—")]
        public void NeutralTextsStay(string text)
        {
            var ui = new ArabicUi(Small);
            Assert.AreEqual(text, ui.Translate(text));
            Assert.IsEmpty(ui.Missing);
        }

        [Test]
        public void UnknownTextStaysEnglishAndIsReported()
        {
            var ui = new ArabicUi(Small);
            Assert.AreEqual("Purple elephant", ui.Translate("Purple elephant"));
            CollectionAssert.Contains(ui.Missing, "Purple elephant");
        }

        [Test]
        public void ReadsBilingualPairsOfADataFile()
        {
            var ui = new ArabicUi(string.Empty);
            ui.AddPairs("{ \"title_en\": \"Basic \\\"H\\u2082O\\\"\", \"title_ar\": \"أساسي\" }");
            Assert.AreEqual("أساسي", ui.Translate("Basic \"H₂O\""));
        }

        [Test]
        public void LongEnglishLinesAreBrokenAtSpacesAndTagsDoNotCount()
        {
            Assert.AreEqual("one two\nthree\nfour five", ArabicUi.BreakLeftToRight("one two three four five", 9));
            Assert.AreEqual("<b>one two</b>\nthree", ArabicUi.BreakLeftToRight("<b>one two</b> three", 9));
            Assert.AreEqual("نص عربي طويل جداً لا يُكسر هنا", ArabicUi.BreakLeftToRight("نص عربي طويل جداً لا يُكسر هنا", 9));
        }

        [Test]
        public void SearchIgnoresSpellingVariants()
            => Assert.AreEqual(ArabicUi.Fold("أكسيد الفضة"), ArabicUi.Fold("اكسيد الفضه"));

        // ── The shipped dictionary ─────────────────────────────────────

        private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "")
            => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here), "..", "..", "..", "..", ".."));
        private static string Read(string path) => File.ReadAllText(Path.Combine(Root(), path));
        private static ArabicUi Shipped() => new ArabicUi(Read("Assets/_ProjectV3/Resources/Data/ui_ar.txt"));

        [Test]
        public void EveryEntryHasArabicAndTheSamePlaceholders()
        {
            foreach (string line in Read("Assets/_ProjectV3/Resources/Data/ui_ar.txt").Split('\n'))
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var parts = line.Split('\t');
                Assert.AreEqual(2, parts.Length, line);
                string Slots(string s) => string.Join(",", Regex.Matches(s, @"\{\d\}").Select(m => m.Value).OrderBy(x => x));
                Assert.AreEqual(Slots(parts[0]), Slots(parts[1]), line);
            }
        }

        [Test]
        public void EverySafetyTextOfTheReactionsIsTranslated()
        {
            var ui = Shipped();
            string json = Read("Assets/_Project/DataSrc/reactions.json");
            foreach (Match list in Regex.Matches(json, "\"warnings_en\"\\s*:\\s*\\[(.*?)\\]", RegexOptions.Singleline))
                foreach (Match m in Regex.Matches(list.Groups[1].Value, "\"((?:\\\\.|[^\"\\\\])*)\"")) ui.Translate(Regex.Unescape(m.Groups[1].Value));
            foreach (Match m in Regex.Matches(json, "\"safety_notes\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\"")) ui.Translate(Regex.Unescape(m.Groups[1].Value));
            Assert.IsEmpty(ui.Missing, string.Join("\n", ui.Missing));
        }

        // Texts as the panels put them together; found untranslated by the screenshot tour.
        [TestCase("• A solid forms: AgCl (a precipitate) settles to the bottom.")]
        [TestCase("• Bubbles: H<sub>2</sub> gas is released.")]
        [TestCase("• It gives out heat (exothermic): ΔH° = −65.7 kJ per mol of reaction (Hess's law).")]
        [TestCase("Temperature: ✓ Reached  (25°C / 20°C)")]
        [TestCase("<color=#4DD980>✓</color> <b>Medium</b>: any medium works")]
        [TestCase("<color=#4DD980>✓</color> <b>Medium</b>: needs Acidic, you used Neutral")]
        [TestCase("<color=#4DD980>✓</color> <b>Contact</b>: factor 1.30 (solutions mix by themselves)")]
        [TestCase("<color=#4DD980>✓</color> <b>Contact</b>: factor 0.80 (a solid reacts only at its surface)")]
        [TestCase("<color=#4DD980>✓</color> <b>Temperature</b>: 25 °C, needs ≥ 20 °C (lowered by the catalyst)")]
        [TestCase("<color=#FF6B6B>✗</color> <b>Electric current</b>: off — electrolysis needs DC power")]
        [TestCase("<color=#4DD980>✓</color> <b>Electric current</b>: on — ions are discharged at the electrodes")]
        [TestCase("<color=#FF6B6B>✗</color> <b>Catalyst</b>: this reaction needs one")]
        [TestCase("<color=#4DD980>✓</color> <b>Catalyst</b>: added")]
        [TestCase("Model: complete reaction at 25 °C, ideal solution, volumes additive, Kw = 1.0 × 10⁻¹⁴. y axis pH 0–14, dashed line = equivalence volume. " +
                  "Weak acid (CH3COOH, Ka = 1.75 × 10⁻⁵, CRC) solved exactly from the charge balance. Weak bases (NH3) and H2SO4 are not modelled.")]
        [TestCase("Contact: ●● Strong  (1.30)")]
        [TestCase("B: bright green (BO<sub>2</sub> bands, strongest near 518 and 546 nm).")]
        [TestCase("before mixing: 25.0 °C\ncalculated from ΔH° and your amounts; no heat loss")]
        [TestCase("before mixing: 2.38\ncalculated (approx., concentrated)")]
        [TestCase("No visible change in reality: follow the thermometer and the pH meter, or add an indicator.")]
        [TestCase("No visible change in reality: follow the thermometer.")]
        [TestCase("REACTION  ·  <color=#FFBD47>No visible change in reality: follow the thermometer.</color>")]
        [TestCase("The indicator's colour is not shown: the pH of this mixture is not modelled.")]
        [TestCase("Indicator: phenolphthalein")]
        [TestCase("Objective (Lv4): Perform one valid successful reaction.")]
        [TestCase("<b>AgNO<sub>3</sub></b>  25 mL of 0.1 M bench stock  = 2.5 mmol  <color=#FF9F6B>limiting</color>")]
        [TestCase("For your amounts (ξ = 2.5 mmol): 0.164 kJ given out")]
        [TestCase("▸ Hint: This selection may need an extra reactant in slot 3 or 4.")]
        [TestCase("<color=#FFBD47>The reaction did not proceed under these conditions. The numbers below are what it would give if it did.</color>")]
        [TestCase("0 seconds")]
        [TestCase("1 hour")]
        [TestCase("Time in air: <b>5.1 hours</b>")]
        [TestCase("3. Speed: 1 s = 1 day")]
        [TestCase("FeO(OH) formed: about <b>60 mg</b>")]
        [TestCase("Time in air: <b>12 days</b>\n90 % humidity, countryside with a trace of SO<sub>2</sub>.")]
        [TestCase("Water held: about 1.61 g, CO<sub>2</sub> taken up: about 86 mg\nTurned into carbonate: about <b>9 %</b>")]
        [TestCase("Water per CuSO<sub>4</sub>: <b>3.2</b> of 5\nThe balance shows <b>+0.35 g</b>")]
        [TestCase("Equation: HCl(aq) + NaOH(aq) → NaCl(aq) + H2O(l)")]
        public void EveryPartOfAComposedTextIsTranslated(string text)
        {
            var ui = Shipped();
            string arabic = ui.Translate(text);
            Assert.IsEmpty(ui.Missing, arabic + "\n" + string.Join("\n", ui.Missing));
            Assert.AreNotEqual(text, arabic);
        }

        [Test]
        public void ATemplateDoesNotSwallowTheLinesAroundIt()
        {
            var ui = Shipped();
            Assert.AreEqual("<b>حديد</b>\nالفلز المفقود: بعمق نحو <b>2 µm</b>\nتكوّن FeO(OH): نحو <b>49 mg</b>\nيبيّن الميزان <b>+18 mg</b>",
                ui.Translate("<b>Iron</b>\nMetal lost: about <b>2 µm</b> deep\nFeO(OH) formed: about <b>49 mg</b>\nThe balance shows <b>+18 mg</b>"));
            Assert.IsEmpty(ui.Missing);
        }

        [Test]
        public void EveryHazardStatementOfTheElementsIsTranslated()
        {
            var ui = Shipped();
            string json = Read("Assets/_ProjectV3/Resources/Data/elements.json");
            var statements = Regex.Matches(json, @"• H\d{3}[A-Za-z]*: [^\\""]+");
            Assert.Greater(statements.Count, 50);
            foreach (Match m in statements) ui.Translate(m.Value);
            ui.Translate("<b>sodium</b> — Danger");
            Assert.IsEmpty(ui.Missing, string.Join("\n", ui.Missing));
        }

        [TestCase("ΔH° = −65.72 kJ/mol")]
        [TestCase("ΔH° = +25.45 kJ/mol")]
        public void EnthalpyIsNotReportedAsMissing(string text)
        {
            var ui = Shipped();
            ui.Translate(text);
            Assert.IsEmpty(ui.Missing);
        }

        [Test]
        public void SuggestedReactionsAreFullyTranslated()
        {
            var ui = Shipped();
            ui.Add("Dissolution (Exothermic)", "إذابة: كلوريد الكالسيوم");
            string arabic = ui.Translate("Reactions that use what you picked:\n" +
                "• <b>CaCl<sub>2</sub> + H<sub>2</sub>O</b> — Dissolution (Exothermic)\n" +
                "• <b>CaCl<sub>2</sub> + H<sub>2</sub>O</b> — Dissolution (Exothermic) (acidic medium, ≥ 80 °C)");
            Assert.IsEmpty(ui.Missing, arabic + "\n" + string.Join("\n", ui.Missing));
            StringAssert.DoesNotContain("Exothermic", arabic);
        }

        [Test]
        public void AssistantAnswerIsFullyTranslated()
        {
            var ui = Shipped();
            ui.Add("Silver Chloride Precipitation", "ترسيب كلوريد الفضة");
            string arabic = ui.Translate("<b>Silver Chloride Precipitation</b> (precipitation)\nAgNO3 + NaCl → AgCl + NaNO3\n\n" +
                "• A solid forms: AgCl (a precipitate) settles to the bottom.\n" +
                "Nothing visible happened: <b>Silver Chloride Precipitation</b> did not start under these conditions. " +
                "Ask <i>Why this result?</i> to see which condition was missing.");
            Assert.IsEmpty(ui.Missing, arabic + "\n" + string.Join("\n", ui.Missing));
        }

        [Test]
        public void EveryGuidedExperimentIsTranslated()
        {
            var ui = Shipped();
            string json = Read("Assets/_ProjectV3/Resources/Data/guided_experiments.json");
            foreach (Match m in Regex.Matches(json, "\"(title|summary|category|conclusion|instruction|observe|explanation|hint)\"\\s*:\\s*\"((?:\\\\.|[^\"\\\\])*)\""))
                ui.Translate(Regex.Unescape(m.Groups[2].Value));
            Assert.IsEmpty(ui.Missing, string.Join("\n", ui.Missing));
        }

        [Test]
        public void ReactionTextsUseTheArabicNames()
        {
            var r = new ReactionEntry { reactionType = "Neutralization", name_en = "HCl + NaOH", activationTempC = 60f, requiredMedium = "Acidic" };
            r.reactants = new List<ReactionChemical> { new ReactionChemical { formula = "HCl" }, new ReactionChemical { formula = "NaOH" } };
            Assert.AreEqual("تعادل: حمض + NaOH", ReactionTextAr.Name(r, f => f == "HCl" ? "حمض" : null));
            StringAssert.Contains("60 °C", ReactionTextAr.Conditions(r));
            StringAssert.Contains("وسط حمضي", ReactionTextAr.Conditions(r));
        }
    }
}
