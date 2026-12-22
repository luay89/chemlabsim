// ChemLabSim v3 — centres the bench in the part of the screen that the open panels leave free
// The camera keeps its position and angle; only its projection is shifted sideways (like a lens
// shift) and widened when the free part is narrow, so the beaker slides to its place while a
// column opens or closes and is never hidden behind one. The bench also shrinks towards the top
// edge when the reagent's tag under the beaker would not fit above the buttons and the hint.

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

        /// <summary>A point under the beaker and the height (0…1 of the screen) needed below it for its tag.</summary>
        public Transform Foot { get; set; }
        public Vector3 FootPoint { get; set; }
        public float FootRoom { get; set; }

        private const float LargestLift = 0.14f, LiftPerSecond = 0.35f;
        private float lift;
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
            float target = FixedZoom || Foot == null ? 0f : LiftFor(m);
            lift = Mathf.MoveTowards(lift, target, LiftPerSecond * Time.unscaledDeltaTime);
            m.m00 *= 1f - 2f * lift;      // the top edge of the picture stays where it is
            m.m11 *= 1f - 2f * lift;
            m.m12 = -2f * lift;           // clip space is two units high
            m.m02 = -(left + right - 1f);   // clip.x gains shift · w, because w = −z
            cam.projectionMatrix = m;
        }

        private float LiftFor(Matrix4x4 projection)
        {
            Vector4 at = Foot.TransformPoint(FootPoint);
            at.w = 1f;
            Vector4 clip = projection * cam.worldToCameraMatrix * at;
            if (clip.w <= 0f) return 0f;
            float y = 0.5f + 0.5f * clip.y / clip.w;
            float missing = LabScreenLayout.FreeBottom + FootRoom - y;
            return missing <= 0f || y >= 0.9f ? 0f : Mathf.Min(LargestLift, missing / (2f * (1f - y)));
        }
    }
}
