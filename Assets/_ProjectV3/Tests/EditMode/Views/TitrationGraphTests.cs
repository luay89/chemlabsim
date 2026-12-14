using NUnit.Framework;
using ChemLabSimV3.Views.Layout;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLabSimV3.Tests.EditMode.Views
{
    /// <summary>
    /// TitrationGraph is a custom MaskableGraphic built at runtime by LabTestsView. Without its own
    /// CanvasRenderer, hiding its tab inside a RectMask2D threw MissingComponentException in the editor.
    /// </summary>
    public class TitrationGraphTests
    {
        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
        }

        [Test]
        public void AddingTheGraphAddsACanvasRenderer()
        {
            root = new GameObject("TitrationGraph", typeof(RectTransform));
            root.AddComponent<TitrationGraph>();
            Assert.That(root.GetComponent<CanvasRenderer>() != null, Is.True);
        }

        [Test]
        public void HidingTheGraphInsideARectMaskDoesNotThrow()
        {
            // Same shape as the Tests tab: Canvas > scroll viewport (RectMask2D) > graph, then the tab is hidden.
            root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(root.transform, false);
            var graphGo = new GameObject("TitrationGraph", typeof(RectTransform));
            graphGo.transform.SetParent(viewport.transform, false);
            graphGo.AddComponent<TitrationGraph>();

            Assert.DoesNotThrow(() => viewport.SetActive(false));
            Assert.DoesNotThrow(() => viewport.SetActive(true));
            Assert.DoesNotThrow(() => root.SetActive(false));
        }
    }
}
