// ChemLabSim v3 — a continuous stream of liquid falling from a lip into the beaker
// The stream follows the path of free fall from the lip (position = lip + v₀·t + ½·g·t²) and gets
// thinner as it speeds up, because the same volume passes every cross-section each second:
// r = r₀·√(v₀/v). Its front falls to the surface when pouring starts and its tail follows when it
// stops. Droplets splash up where it lands. Distances are scene units, so g is a scene value.

using UnityEngine;
using UnityEngine.Rendering;

namespace ChemLabSimV3.Views.Bench3D
{
    public class PourStream : MonoBehaviour
    {
        private const float Gravity = 11f;
        private const float LipRadius = 0.024f;
        private const int Rings = 26, Sides = 10;
        private static readonly Vector3 StartVelocity = new Vector3(0.32f, -0.25f, 0f);

        private readonly Vector3[] vertices = new Vector3[Rings * Sides];
        private readonly Vector3[] normals = new Vector3[Rings * Sides];
        private Mesh mesh;
        private Material material;
        private ParticleSystem splash;

        private Vector3 lip;
        private float surfaceY, startedAt, stoppedAt;
        private bool flowing, visible;

        /// <summary>Where the stream meets the liquid surface (or the bottom of an empty beaker).</summary>
        public Vector3 Impact { get; private set; }
        /// <summary>The stream is landing in the beaker now.</summary>
        public bool Landing { get; private set; }
        /// <summary>Seconds a drop takes from the lip to the surface.</summary>
        public float FallSeconds { get; private set; }

        public static PourStream Create(Transform parent, Texture2D bead)
        {
            var go = new GameObject("LiquidStream");
            go.transform.SetParent(parent, false);
            var stream = go.AddComponent<PourStream>();
            stream.Build(bead);
            return stream;
        }

        private void Build(Texture2D bead)
        {
            mesh = new Mesh { name = "LiquidStream" };
            mesh.MarkDynamic();
            var triangles = new int[(Rings - 1) * Sides * 6];
            for (int r = 0, k = 0; r < Rings - 1; r++)
                for (int s = 0; s < Sides; s++)
                {
                    int a = r * Sides + s, b = r * Sides + (s + 1) % Sides, c = a + Sides, d = b + Sides;
                    triangles[k++] = a; triangles[k++] = b; triangles[k++] = c;
                    triangles[k++] = b; triangles[k++] = d; triangles[k++] = c;
                }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            // Both faces: the winding seen by the camera does not depend on the direction of the pour.
            material = Bench3DMeshes.Glass(Color.white, 3006, CullMode.Off);
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;

            splash = LabBench3D.CreateEmitter(transform, "Splash", Vector3.zero, 0.02f, Bench3DMeshes.Particle(bead, false, 3007));
            var main = splash.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.34f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.02f);
            main.gravityModifier = 0.9f;
            main.maxParticles = 120;
            var shape = splash.shape;
            shape.angle = 32f;

            Show(false);
        }

        public void Begin(Vector3 lipPosition, float liquidSurfaceY, Color colour)
        {
            lip = lipPosition;
            surfaceY = Mathf.Min(liquidSurfaceY, lip.y - 0.05f);
            Solve();
            startedAt = Time.time;
            flowing = true;
            Show(true);

            var c = new Color(colour.r, colour.g, colour.b, Mathf.Clamp(colour.a, 0.35f, 0.9f));
            material.SetColor("_BaseColor", c);
            material.SetColor("_Color", c);
            var main = splash.main;
            main.startColor = new Color(Mathf.Lerp(c.r, 1f, 0.4f), Mathf.Lerp(c.g, 1f, 0.4f), Mathf.Lerp(c.b, 1f, 0.4f), 0.8f);
        }

        /// <summary>The surface rises while the beaker fills, so the stream gets shorter.</summary>
        public void SetSurface(float y)
        {
            surfaceY = Mathf.Min(y, lip.y - 0.05f);
            if (visible) Solve();
        }

        public void End()
        {
            if (!flowing) return;
            flowing = false;
            stoppedAt = Time.time;
        }

        private void Solve()
        {
            // ½·g·t² − v_y·t − drop = 0
            float drop = lip.y - surfaceY, vy = StartVelocity.y;
            FallSeconds = (vy + Mathf.Sqrt(vy * vy + 2f * Gravity * drop)) / Gravity;
            Impact = At(FallSeconds);
        }

        private Vector3 At(float t) => lip + StartVelocity * t + Vector3.down * (0.5f * Gravity * t * t);

        private void Show(bool on)
        {
            visible = on;
            GetComponent<MeshRenderer>().enabled = on;
            if (!on) SetSplash(0f);
        }

        private void SetSplash(float rate)
        {
            var emission = splash.emission;
            emission.rateOverTime = rate;
        }

        private void LateUpdate()
        {
            if (!visible) { Landing = false; return; }
            float head = Mathf.Min(FallSeconds, Time.time - startedAt);
            float tail = flowing ? 0f : Time.time - stoppedAt;
            Landing = Time.time - startedAt >= FallSeconds && tail < FallSeconds;
            if (!flowing && tail >= head)   // on the first frame both are 0: nothing has fallen yet
            {
                Landing = false;
                Show(false);
                return;
            }
            splash.transform.position = Impact + Vector3.up * 0.005f;
            SetSplash(Landing ? 110f : 0f);

            float startSpeed = StartVelocity.magnitude;
            for (int r = 0; r < Rings; r++)
            {
                float k = r / (Rings - 1f);
                float t = Mathf.Lerp(tail, head, k);
                Vector3 velocity = StartVelocity + Vector3.down * (Gravity * t);
                float speed = velocity.magnitude;
                float radius = LipRadius * Mathf.Sqrt(startSpeed / speed);
                // Surface tension makes a thin stream bead slightly as it falls.
                radius *= 1f + 0.16f * k * Mathf.Sin((t - Time.time) * 95f);
                if (r == Rings - 1 && !Landing) radius *= 0.35f;   // rounded front
                if (r == 0 && !flowing) radius *= 0.2f;
                Vector3 forward = velocity / speed;
                Vector3 side = Vector3.Cross(forward, Vector3.forward).normalized;
                Vector3 centre = At(t);
                for (int s = 0; s < Sides; s++)
                {
                    float angle = s / (float)Sides * Mathf.PI * 2f;
                    Vector3 n = side * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle);
                    int i = r * Sides + s;
                    normals[i] = transform.InverseTransformDirection(n);
                    vertices[i] = transform.InverseTransformPoint(centre + n * radius);
                }
            }
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.RecalculateBounds();
        }

        private void OnDestroy()
        {
            if (mesh != null) Destroy(mesh);
            if (material != null) Destroy(material);
        }
    }
}
