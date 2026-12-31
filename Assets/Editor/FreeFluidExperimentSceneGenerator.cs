using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.IO;
using Seb.Fluid.Simulation;
using Seb.Fluid.Rendering;

[InitializeOnLoad]
public static class FreeFluidExperimentSceneGenerator
{
    const string ScenePath = "Assets/_ProjectV3/Experiments/FreeFluidSim/Scenes/FreeFluidBeakerTest.unity";
    static FreeFluidExperimentSceneGenerator()
    {
        EditorApplication.delayCall += GenerateOnce;
    }

    static void GenerateOnce()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { EditorApplication.delayCall += GenerateOnce; return; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null) return;
        Generate();
    }

    [MenuItem("ChemLabSim/Experiments/Generate Free Fluid Beaker Test")]
    public static void Generate()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "FreeFluidBeakerTest";
        var root = new GameObject("Free Fluid Beaker Experiment");

        var simGo = new GameObject("Fluid Simulation - Isolated Test");
        simGo.transform.SetParent(root.transform, false);
        simGo.transform.position = Vector3.zero;
        simGo.transform.localScale = new Vector3(1.2f, 1.4f, 1.2f);
        var sim = simGo.AddComponent<FluidSim>();
        var spawnerGo = new GameObject("Particle Spawner");
        spawnerGo.transform.SetParent(simGo.transform, false);
        var spawner = spawnerGo.AddComponent<Spawner3D>();
        spawner.particleSpawnDensity = 1500;
        spawner.jitterStrength = 0.012f;
        spawner.spawnRegions = new[] { new Spawner3D.SpawnRegion { centre = new Vector3(0, -0.22f, 0), size = 0.68f, debugDisplayCol = new Color(0.1f, 0.7f, 1f, 0.25f) } };
        sim.spawner = spawner;
        sim.compute = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/_ProjectV3/Experiments/FreeFluidSim/Scripts/Simulation/Compute/FluidSim.compute");
        sim.renderToTex3D = true;
        sim.densityTextureRes = 48;
        sim.iterationsPerFrame = 3;
        sim.viscosityStrength = 0.08f;
        sim.gravity = -9.81f;
        sim.maxTimestepFPS = 45;
        sim.foamActive = false;

        var renderGo = new GameObject("Marching Cubes Liquid Surface");
        renderGo.transform.SetParent(root.transform, false);
        var fluidRenderer = renderGo.AddComponent<MarchingCubesFluidRenderer>();
        fluidRenderer.sim = sim;
        fluidRenderer.drawShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_ProjectV3/Experiments/FreeFluidSim/Scripts/Rendering/Marching Cubes/MarchingCubesDraw.shader");
        fluidRenderer.renderArgsCompute = AssetDatabase.LoadAssetAtPath<ComputeShader>("Assets/_ProjectV3/Experiments/FreeFluidSim/Scripts/Rendering/Marching Cubes/RenderArgsCompute.compute");
        fluidRenderer.isoLevel = 0.5f;
        fluidRenderer.col = new Color(0.12f, 0.62f, 0.92f, 1f);

        // Glass cylinder: a visual reference around the simulation's cylindrical collision volume.
        var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        glass.name = "Transparent Beaker (visual reference)";
        glass.transform.SetParent(root.transform, false);
        glass.transform.localPosition = Vector3.zero;
        glass.transform.localScale = new Vector3(1.34f, 0.72f, 1.34f);
        Object.DestroyImmediate(glass.GetComponent<Collider>());
        var glassShader = Shader.Find("Universal Render Pipeline/Lit");
        if (glassShader != null)
        {
            var mat = new Material(glassShader);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_AlphaClip", 0f);
            mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3000;
            mat.SetColor("_BaseColor", new Color(0.62f, 0.88f, 0.98f, 0.12f));
            glass.GetComponent<Renderer>().sharedMaterial = mat;
        }

        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.name = "Test Platform";
        floor.transform.SetParent(root.transform, false);
        floor.transform.localPosition = new Vector3(0, -0.76f, 0);
        floor.transform.localScale = new Vector3(2.2f, 0.08f, 2.2f);
        var floorMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        floorMat.SetColor("_BaseColor", new Color(0.12f, 0.15f, 0.19f));
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        var cameraGo = new GameObject("Experiment Camera");
        cameraGo.tag = "MainCamera";
        var cam = cameraGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.025f, 0.04f, 0.065f);
        cam.fieldOfView = 42;
        cameraGo.transform.position = new Vector3(2.4f, 1.65f, 3.2f);
        cameraGo.transform.LookAt(new Vector3(0, 0.05f, 0));

        var lightGo = new GameObject("Key Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.35f;
        lightGo.transform.rotation = Quaternion.Euler(42, -28, 0);

        var fillGo = new GameObject("Fill Light");
        var fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.intensity = 22;
        fill.range = 5;
        fillGo.transform.position = new Vector3(-1.4f, 1.5f, -1.2f);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[FreeFluidExperiment] Created isolated scene: " + ScenePath);
    }
}
