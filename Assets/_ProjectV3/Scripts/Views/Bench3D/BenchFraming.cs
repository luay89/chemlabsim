// ChemLabSim v3 — centres the bench in the part of the screen that the open panels leave free
// The camera keeps its position and angle; only its projection is shifted sideways (like a lens
// shift) and widened when the free part is narrow, so the beaker slides to its place while a
// column opens or closes and is never hidden behind one. The bench also moves up or down, and
// shrinks when it must, so that the beaker and the tag under it fit between the headline and the
// buttons.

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

        /// <summary>The burn bench and the air bench choose their own distance; only the sideways shift applies then.</summary>
        public bool FixedZoom { get; set; }

        /// <summary>A point under the beaker and the height (0…1 of the screen) needed below it for its tag.</summary>
        public Transform Foot { get; set; }
        public Vector3 FootPoint { get; set; }
        public float FootRoom { get; set; }
        /// <summary>The highest point: the far rim of the beaker, or the burette in a titration. It stays below the headline.</summary>
        public Vector3 HeadPoint { get; set; }

        private const float SmallestFit = 0.62f, HeadGap = 0.03f, ChangePerSecond = 0.35f;
        private float fit = 1f, shift;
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
            float targetFit = 1f, targetShift = 0f;
            if (!FixedZoom && Foot != null) FitHeight(m, out targetFit, out targetShift);
            float step = ChangePerSecond * Time.unscaledDeltaTime;
            fit = Mathf.MoveTowards(fit, targetFit, step);
            shift = Mathf.MoveTowards(shift, targetShift, step);
            m.m00 *= fit;
            m.m11 *= fit;
            m.m12 = -2f * shift;            // clip space is two units high, and w = −z
            m.m02 = -(left + right - 1f);   // clip.x gains shift · w, because w = −z
            cam.projectionMatrix = m;
        }

        /// <summary>Size around the middle of the screen and shift (0…1 of its height) that fit the beaker in the free height.</summary>
        private void FitHeight(Matrix4x4 projection, out float size, out float move)
        {
            size = 1f;
            move = 0f;
            float foot = HeightOnScreen(projection, FootPoint), head = HeightOnScreen(projection, HeadPoint);
            float bottom = LabScreenLayout.FreeBottom + FootRoom, top = LabScreenLayout.HeadlineEdge - HeadGap;
            if (head <= foot) return;   // not in front of the camera
            size = Mathf.Clamp((top - bottom) / (head - foot), SmallestFit, 1f);
            foot = 0.5f + (foot - 0.5f) * size;
            head = 0.5f + (head - 0.5f) * size;
            if (head > top) move = top - head;
            if (foot + move < bottom) move = bottom - foot;   // the tag matters more than the rim
        }

        private float HeightOnScreen(Matrix4x4 projection, Vector3 point)
        {
            Vector4 at = Foot.TransformPoint(point);
            at.w = 1f;
            Vector4 clip = projection * cam.worldToCameraMatrix * at;
            return clip.w <= 0f ? 0f : 0.5f + 0.5f * clip.y / clip.w;
        }
    }
}
