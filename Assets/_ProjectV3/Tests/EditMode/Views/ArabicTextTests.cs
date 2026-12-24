using ChemLabSimV3.Views;
using NUnit.Framework;

namespace ChemLabSimV3.Tests.EditMode.Views
{
    /// <summary>ArabicText: letters are shaped, and formulas, numbers and tags survive the right-to-left order.</summary>
    public class ArabicTextTests
    {
        // Visual() is the line as seen from left to right, so Latin parts must read normally in it.
        [TestCase("الماء H₂O سائل", "H₂O")]
        [TestCase("الحمض HCl(aq) قوي", "HCl(aq)")]
        [TestCase("الملح (NH4)2SO4 ذائب", "(NH4)2SO4")]
        [TestCase("الطاقة −55.8 kJ/mol تنطلق", "−55.8 kJ/mol")]
        [TestCase("عند 25.0 °C تقريباً", "25.0 °C")]
        [TestCase("محلول بتركيز 5% فقط", "5%")]
        [TestCase("ينصهر عند 1811 K", "1811 K")]
        [TestCase("خلط HCl + NaOH معاً", "HCl + NaOH")]
        [TestCase("الأيون SO₄²⁻ متفرج", "SO₄²⁻")]
        [TestCase("على الزجاج: 2.5 mL (0.06 mol)", "2.5 mL (0.06 mol)")]
        [TestCase("الحمض (HCl) قوي", "(HCl)")]
        public void LatinParts_KeepTheirOrder(string text, string expected)
            => StringAssert.Contains(expected, ArabicText.Visual(text));

        [Test]
        public void Letters_AreShapedAndOrdered()
        {
            // باب: initial beh, final alef, isolated beh. TMP lays the string out from the right.
            Assert.That(ArabicText.Shape("باب"), Is.EqualTo("\uFE91\uFE8E\uFE8F"));
            // لا is one ligature glyph.
            Assert.That(ArabicText.Shape("لا"), Is.EqualTo("\uFEFB"));
        }

        [Test]
        public void Brackets_AroundArabic_AreMirrored()
            => Assert.That(ArabicText.Shape("(باب)"), Is.EqualTo(")\uFE91\uFE8E\uFE8F("));

        [Test]
        public void Tags_StayAroundTheCharactersTheyCovered()
        {
            Assert.That(ArabicText.Shape("<b>باب</b>"), Is.EqualTo("<b>\uFE91\uFE8E\uFE8F</b>"));
            Assert.That(ArabicText.Shape("باب <color=#FF0000>H₂O</color>"),
                        Is.EqualTo("\uFE91\uFE8E\uFE8F <color=#FF0000>O₂H</color>"));
            // A tag over part of a formula: the reversed run still opens before it closes.
            Assert.That(ArabicText.Shape("باب H<sub>2</sub>O"), Is.EqualTo("\uFE91\uFE8E\uFE8F O<sub>2</sub>H"));
        }

        [Test]
        public void EquationLineThatEndsInASign_KeepsItAtTheEnd()
            => Assert.That(ArabicText.Shape("باب\nA + B → C +\nD"), Is.EqualTo("\uFE91\uFE8E\uFE8F\n+ C → B + A\nD"));

        [Test]
        public void Lines_AreOrderedOneByOne()
            => Assert.That(ArabicText.Shape("باب 12\nباب"), Is.EqualTo("\uFE91\uFE8E\uFE8F 21\n\uFE91\uFE8E\uFE8F"));

        [Test]
        public void TextWithoutArabic_IsRecognised()
        {
            Assert.That(ArabicText.HasArabic("HCl(aq)"), Is.False);
            Assert.That(ArabicText.HasArabic("حمض"), Is.True);
            Assert.That(ArabicText.Shape(null), Is.Empty);
        }
    }
}
