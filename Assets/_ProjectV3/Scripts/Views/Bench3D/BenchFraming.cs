// ChemLabSim v3 — centres the bench in the part of the screen that the open panels leave free
// The camera keeps its position and angle; only its projection is shifted sideways (like a lens
// shift) and widened when the free part is narrow, so the beaker slides to its place while a
// column opens or closes and is never hidden behind one.

using ChemLabSimV3.Views.Layout;
using UnityEngine;

namespace ChemLabSimV3.Views.Bench3D
{
    [DefaultExecutionOrder(-50)]   // before the cards that are pinned to the bench
    [RequireComponent(typeof(Camera))]
    public class BenchFraming : MonoBehaviour
    {
        private const float NeededAspect = 0.93f;   // width : height that shows the beaker, the cylinder and the cards
        private const float SmallestZoom = 0.6f;

        /// <summary>The burn bench chooses its own distance; only the sideways shift applies then.</summary>
        public bool FixedZoom { get; set; }

        private Camera cam;

        public static BenchFraming Of(Camera camera)
        {
            if (camera == null) return null;
            var framing = camera.GetComponent<BenchFraming>();
            return framing != null ? framing : camera.gameObject.AddComponent<BenchFraming>();
        }

        private void Awake() => cam = GetComponent<Camera>();

        private void LateUpdate()
        {
            float left = LabScreenLayout.FreeLeft, right = LabScreenLayout.FreeRight;
            float freeAspect = Mathf.Max(0.1f, right - left) * cam.aspect;
            float zoom = FixedZoom ? 1f : Mathf.Clamp(freeAspect / NeededAspect, SmallestZoom, 1f);

            cam.ResetProjectionMatrix();
            var m = cam.projectionMatrix;
            m.m00 *= zoom;
            m.m11 *= zoom;
            m.m02 = -(left + right - 1f);   // clip.x gains shift · w, because w = −z
            cam.projectionMatrix = m;
        }
    }
}
