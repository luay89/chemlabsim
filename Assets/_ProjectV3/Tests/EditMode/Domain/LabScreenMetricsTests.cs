// Real devices (landscape pixels, pixels per inch) → layout.

using ChemLabSimV3.Views.Layout;
using NUnit.Framework;

namespace ChemLabSimV3.Tests
{
    public class LabScreenMetricsTests
    {
        [TestCase("iPhone SE 3", 1334, 750, 326, ScreenKind.Phone)]
        [TestCase("iPhone 15", 2556, 1179, 460, ScreenKind.Phone)]
        [TestCase("iPhone 15 Pro Max", 2796, 1290, 460, ScreenKind.Phone)]
        [TestCase("Galaxy S24", 2340, 1080, 416, ScreenKind.Phone)]
        [TestCase("Android 21:9", 2520, 1080, 449, ScreenKind.Phone)]
        [TestCase("iPad mini", 2266, 1488, 326, ScreenKind.Tablet)]
        [TestCase("iPad Air 11", 2360, 1640, 264, ScreenKind.Tablet)]
        [TestCase("iPad Pro 13", 2752, 2064, 264, ScreenKind.Tablet)]
        [TestCase("Galaxy Tab S9", 2560, 1600, 274, ScreenKind.Tablet)]
        [TestCase("Android 8 inch", 1280, 800, 189, ScreenKind.Tablet)]
        public void TouchDevices(string name, int w, int h, int dpi, ScreenKind kind)
        {
            var m = LabScreenMetrics.For(w, h, dpi, true);
            Assert.AreEqual(kind, m.Kind, name);
            Assert.IsTrue(m.Compact || kind == ScreenKind.Tablet, name + ": phones use drawers");

            // A 44-unit button is at least 6 mm (Apple and Google ask for about 7 mm of 44–48 dp).
            float buttonMm = 44f * m.ScaleFactor / dpi * 25.4f;
            Assert.GreaterOrEqual(buttonMm, 6f, name);

            // The widest drawer, its handle and part of the bench fit beside each other.
            Assert.GreaterOrEqual(m.Width, m.ColumnWidth + 120f + 2f * m.Margin, name);
            Assert.AreEqual(w, m.Width * m.ScaleFactor, 0.5f);
            Assert.AreEqual(h, m.Height * m.ScaleFactor, 0.5f);
        }

        [Test]
        public void UnknownDensity_GoesByShape()
        {
            Assert.AreEqual(ScreenKind.Phone, LabScreenMetrics.For(2400, 1080, 0, true).Kind);
            Assert.AreEqual(ScreenKind.Tablet, LabScreenMetrics.For(2048, 1536, 0, true).Kind);
        }

        [Test]
        public void Desktop_ShowsBothColumns()
        {
            var m = LabScreenMetrics.For(1920, 1080, 96, false);
            Assert.AreEqual(ScreenKind.Desktop, m.Kind);
            Assert.IsFalse(m.Compact);
            Assert.AreEqual(900f, m.Height, 0.5f);
        }

        [Test]
        public void NarrowDesktopWindow_UsesDrawers() => Assert.IsTrue(LabScreenMetrics.For(1024, 768, 96, false).Compact);
    }
}
