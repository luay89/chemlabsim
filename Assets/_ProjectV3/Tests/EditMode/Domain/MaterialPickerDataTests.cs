using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using ChemLabSimV3.Engine.Assistant;
using ChemLabSimV3.Engine.Chemistry;
using ChemLabSimV3.Engine.Materials;

namespace ChemLabSimV3.Tests.EditMode.Domain
{
    /// <summary>Shelves, household products, dilution and the Arabic explanations, over the shipped data.</summary>
    public class MaterialPickerDataTests
    {
        [Serializable] private class Wrapper { public List<ChemicalMaterial> items = new List<ChemicalMaterial>(); }

        private static List<ChemicalMaterial> materials;
        private static ReactionDB db;
        private static HouseholdCatalog household;

        [OneTimeSetUp]
        public void LoadShippedData()
        {
            string data = UnityEngine.Application.dataPath;
            materials = JsonUtility.FromJson<Wrapper>("{\"items\":" + File.ReadAllText(Path.Combine(data, "_Project", "DataSrc", "materials.json")) + "}").items;
            db = JsonUtility.FromJson<ReactionDB>(File.ReadAllText(Path.Combine(data, "_Project", "DataSrc", "reactions.json")));
            household = HouseholdCatalog.Parse(File.ReadAllText(Path.Combine(data, "_ProjectV3", "Resources", "Data", "household.json")));
        }

        private static ChemicalMaterial Get(string formula) => materials.First(m => m.formula == formula);

        [TestCase("H2O", MaterialShelf.Water)]
        [TestCase("HCl", MaterialShelf.Acids)]
        [TestCase("NaOH", MaterialShelf.Bases)]
        [TestCase("CH3COONa", MaterialShelf.Salts)]
        [TestCase("CH3COOH", MaterialShelf.Acids)]
        [TestCase("Mg", MaterialShelf.Elements)]
        [TestCase("O2", MaterialShelf.Gases)]
        public void Substances_AreOnTheRightShelf(string formula, MaterialShelf shelf)
            => Assert.That(MaterialCatalog.ShelfOf(Get(formula)), Is.EqualTo(shelf));

        [Test]
        public void EveryMaterial_HasAnArabicNameAndAState()
        {
            foreach (var m in materials)
            {
                Assert.That(m.GetDisplayName(1).Any(ch => ch >= '\u0600' && ch <= '\u06FF'), $"{m.formula}: '{m.GetDisplayName(1)}'");
                Assert.That(MaterialCatalog.StateAr(m.GetState()), Is.Not.Empty, m.formula);
            }
        }

        private static bool HasArabic(string text) => text.Any(ch => ch >= '\u0600' && ch <= '\u06FF');

        [Test]
        public void ThePicker_HasNoArabicInEnglish()
        {
            foreach (MaterialShelf shelf in Enum.GetValues(typeof(MaterialShelf)))
                Assert.That(HasArabic(MaterialCatalog.NameEn(shelf)), Is.False, shelf.ToString());
            foreach (var m in materials)
            {
                string text = m.GetDisplayName(0) + MaterialCatalog.StateEn(m.GetState()) + MaterialCatalog.HazardEn(m.hazardLevel) + m.stockLabel;
                Assert.That(m.GetDisplayName(0), Is.Not.Empty, m.formula);
                Assert.That(MaterialCatalog.StateEn(m.GetState()), Is.Not.Empty, m.formula);
                Assert.That(HasArabic(text), Is.False, text);
            }
            foreach (var item in household.items)
            {
                Assert.That(item.noteEn.Length > 0, Is.EqualTo(item.noteAr.Length > 0), item.id);
                Assert.That(item.warningEn.Length > 0, Is.EqualTo(item.warningAr.Length > 0), item.id);
                Assert.That(HasArabic(item.nameEn + item.noteEn + item.warningEn), Is.False, item.id);
            }
        }

        [Test]
        public void EveryReactant_HasAMaterialRecord()
        {
            var known = new HashSet<string>(materials.Select(m => m.formula));
            foreach (var r in db.reactions.Where(r => !r.in_beaker))   // those start from a solid that only forms in the beaker
                foreach (string f in r.GetReactantFormulas())
                    if (f != "C20H14O4")   // phenolphthalein: on the indicator shelf, not a bottle
                        Assert.That(known, Does.Contain(f), r.id);
        }

        [Test]
        public void AcidStrength_FollowsGeneralChemistry()
        {
            foreach (string f in new[] { "HCl", "HNO3", "H2SO4" })
                Assert.That(MaterialCatalog.StrengthOf(Get(f)), Is.EqualTo(AcidStrength.Strong), f);
            foreach (string f in new[] { "CH3COOH", "H3PO4", "HF", "C6H8O7" })
                Assert.That(MaterialCatalog.StrengthOf(Get(f)), Is.EqualTo(AcidStrength.Weak), f);
            Assert.That(MaterialCatalog.StrengthOf(Get("NaCl")), Is.EqualTo(AcidStrength.NotAnAcid));
        }

        [Test]
        public void HouseholdProducts_AreMadeOfReagentsTheLabCanReact()
        {
            Assert.That(household.items.Count, Is.GreaterThanOrEqualTo(15));
            var reactants = new HashSet<string>(db.reactions.SelectMany(r => r.GetReactantFormulas()));
            foreach (var item in household.items)
            {
                Assert.That(reactants, Does.Contain(item.formula), item.id);
                Assert.That(item.nameAr, Is.Not.Empty, item.id);
                Assert.That(item.source, Is.Not.Empty, item.id);
                if (item.stockConcentrationM > 0f)
                    Assert.That(SubstanceSpec.ParseState(item.state), Is.EqualTo(MatterState.Aqueous), item.id);
            }
        }

        [Test]
        public void Vinegar_IsFivePercentAceticAcid()
        {
            var vinegar = household.items.First(i => i.id == "vinegar");
            // 5 g in 100 mL: 50 g/L ÷ 60.05 g/mol
            Assert.That(vinegar.stockConcentrationM, Is.EqualTo(50.0 / MolarMass.Of("CH3COOH").GramsPerMole).Within(0.002));
            var bottle = new BottleChoice { Formula = "CH3COOH", Product = vinegar }.AsMaterial(Get("CH3COOH"));
            Assert.That(bottle.GetDisplayName(1), Is.EqualTo(vinegar.nameAr));
            // pH = ½(pKa − log c) = ½(4.76 + 0.079) = 2.42
            Assert.That(PhModel.ForSolution("CH3COOH", bottle.stockConcentrationM).Ph, Is.EqualTo(2.42).Within(0.02));
        }

        [Test]
        public void Dilution_DividesTheConcentration_AndLeavesTheLabRecordAlone()
        {
            var lab = Get("HCl");
            float stock = lab.stockConcentrationM;
            var diluted = new BottleChoice { Formula = "HCl", Dilution = 10 }.AsMaterial(lab);
            Assert.That(diluted.stockConcentrationM, Is.EqualTo(stock / 10f).Within(1e-6));
            StringAssert.Contains("1:10", diluted.stockLabel);
            Assert.That(lab.stockConcentrationM, Is.EqualTo(stock));
            Assert.That(new BottleChoice { Formula = "HCl" }.AsMaterial(lab), Is.SameAs(lab));
        }

        [Test]
        public void EveryReaction_HasAnArabicExplanation()
        {
            foreach (var r in db.reactions)
            {
                string why = ReactionWhyAr.Explain(r);
                Assert.That(why, Is.Not.Empty, r.id);
                Assert.That(why, Does.Not.Contain("  "), r.id);
                Assert.That(why, Does.Not.Contain(" ،"), r.id);
            }
            // Only a few unusual reactions may fall back to the general sentence.
            var other = db.reactions.Where(r => ReactionWhyAr.ForceOf(r) == DrivingForce.Other).Select(r => $"{r.id} {r.name_en}").ToList();
            Assert.That(other.Count, Is.LessThanOrEqualTo(4), string.Join("\n", other));
        }

        [TestCase("rxn_001", DrivingForce.AcidBase)]
        [TestCase("rxn_050", DrivingForce.AcidBase)]              // Al(OH)3 with an acid
        [TestCase("rxn_163", DrivingForce.ActsAsAcid)]            // Al(OH)3 with a base
        [TestCase("rxn_006", DrivingForce.Precipitation)]
        [TestCase("rxn_009", DrivingForce.AcidCarbonate)]
        [TestCase("rxn_005", DrivingForce.MetalAcid)]
        [TestCase("rxn_018", DrivingForce.MetalDisplacement)]
        [TestCase("rxn_103", DrivingForce.HalogenDisplacement)]
        [TestCase("rxn_032", DrivingForce.Combustion)]
        [TestCase("rxn_107", DrivingForce.Electrolysis)]
        [TestCase("rxn_416", DrivingForce.Dissolving)]
        [TestCase("rxn_410", DrivingForce.Dilution)]
        [TestCase("rxn_029", DrivingForce.GasFromIons)]
        [TestCase("rxn_443", DrivingForce.MilkCurdling)]
        public void DrivingForce_IsReadFromTheEquation(string id, DrivingForce expected)
            => Assert.That(ReactionWhyAr.ForceOf(db.reactions.First(r => r.id == id)), Is.EqualTo(expected));

        [Test]
        public void BleachWithAcidOrAmmonia_CarriesAWarning()
        {
            foreach (string id in new[] { "rxn_382", "rxn_383" })
                StringAssert.Contains("سام", ReactionWhyAr.Explain(db.reactions.First(r => r.id == id)));
        }
    }
}
