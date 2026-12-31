// ChemLabSim v3 — what the benches away from the beaker share (burn bench, air bench)
//   StationCamera  borrows the main camera and gives it back where the beaker's bench wants it
//   StationKit     simple parts: boxes, cylinders, quads, meshes, lights

using UnityEngine;
using UnityEngine.Rendering;

namespace ChemLabSimV3.Views.Bench3D
{
    /// <summary>LabBench3D may still move the camera while another bench has it: its last pose is remembered for the way back.</summary>
    public class StationCamera
    {
        private Vector3 returnPosition, lastSetPosition;
        private Quaternion returnRotation, lastSetRotation;

        public void Take()
        {
            var cam = Camera.main;
            if (cam == null) return;
            BenchFraming.Of(cam).FixedZoom = true;   // the bench sets its own distance
            returnPosition = lastSetPosition = cam.transform.position;
            returnRotation = lastSetRotation = cam.transform.rotation;
        }

        public void GiveBack()
        {
            var cam = Camera.main;
            if (cam == null) return;
            BenchFraming.Of(cam).FixedZoom = false;
            cam.transform.SetPositionAndRotation(returnPosition, returnRotation);
        }

        public void Place(Vector3 position, Vector3 target)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var ct = cam.transform;
            if (ct.position != lastSetPosition || ct.rotation != lastSetRotation)
            {
                returnPosition = ct.position;
                returnRotation = ct.rotation;
            }
            ct.position = position;
            ct.LookAt(target);
            lastSetPosition = ct.position;
            lastSetRotation = ct.rotation;
        }
    }

    public static class StationKit
    {
        public static Light PointLight(Transform parent, string name, Vector3 position, Color colour, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = colour;
            light.intensity = intensity;
            light.range = range;
            return light;
        }

        public static GameObject Renderer(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        public static GameObject Quad(Transform parent, string name, Material mat)
            => Strip(GameObject.CreatePrimitive(PrimitiveType.Quad), name, parent, mat);

        public static void Box(Transform parent, string name, Vector3 position, Vector3 size, Material mat)
        {
            var go = Strip(GameObject.CreatePrimitive(PrimitiveType.Cube), name, parent, mat);
            go.transform.localPosition = position;
            go.transform.localScale = size;
        }

        public static void Cylinder(Transform parent, string name, Vector3 position, float radius, float length, Material mat)
        {
            var go = Strip(GameObject.CreatePrimitive(PrimitiveType.Cylinder), name, parent, mat);
            go.transform.localPosition = position;
            go.transform.localScale = new Vector3(radius * 2f, length * 0.5f, radius * 2f);
        }

        public static GameObject Strip(GameObject go, string name, Transform parent, Material mat)
        {
            go.name = name;
            go.transform.SetParent(parent, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Object.Destroy(go.GetComponent<Collider>());
            return go;
        }
    }
}
