using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Настройка проекта и сборка. Можно из меню StrikeZone или из CLI через -executeMethod.</summary>
public static class BuildTools
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("StrikeZone/1. Setup Project")]
    public static void Setup()
    {
        Directory.CreateDirectory("Assets/Resources/Mats");
        Directory.CreateDirectory("Assets/Scenes");
        Mat("Std", "Standard");
        Mat("Unlit", "Unlit/Color");
        Mat("Additive", "Legacy Shaders/Particles/Additive");
        Mat("Alpha", "Legacy Shaders/Particles/Alpha Blended");
        Mat("Sky", "Skybox/Procedural");
        AssetDatabase.SaveAssets();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        new GameObject("Game").AddComponent<GameManager>();
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.008f;
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Mats/Sky.mat");
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.companyName = "Lyokha";
        PlayerSettings.productName = "Strike Zone";
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.usePlayerLog = true;
        AssetDatabase.SaveAssets();
        Debug.Log("SETUP OK");
    }

    static void Mat(string name, string shader)
    {
        string p = "Assets/Resources/Mats/" + name + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(p) != null) return;
        var s = Shader.Find(shader);
        if (s == null) { Debug.LogError("Shader not found: " + shader); return; }
        AssetDatabase.CreateAsset(new Material(s), p);
    }

    [MenuItem("StrikeZone/2. Build Windows")]
    public static void Build()
    {
        Setup();
        string outDir = Path.GetFullPath("../Build");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = Path.Combine(outDir, "StrikeZone.exe"),
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        };
        var rep = BuildPipeline.BuildPlayer(opts);
        Debug.Log("BUILD RESULT: " + rep.summary.result + " errors=" + rep.summary.totalErrors + " size=" + rep.summary.totalSize);
        if (Application.isBatchMode) EditorApplication.Exit(rep.summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
