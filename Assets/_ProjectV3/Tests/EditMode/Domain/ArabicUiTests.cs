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
