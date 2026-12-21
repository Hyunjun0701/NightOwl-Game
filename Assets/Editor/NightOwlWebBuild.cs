using System.IO;
using UnityEditor;
using UnityEngine;

// Browser build (WebGL 2). Run with -buildTarget WebGL so the editor imports for the web up front.
// Gzip + decompression fallback: plays from any plain static file server (no special headers needed).
public static class NightOwlWebBuild
{
    public static void BuildWebGL()
    {
        NightOwlGameSetup.ConfigureBuild();
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;          // second visit loads from the browser cache
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.WebGL.initialMemorySize = 512;
        PlayerSettings.WebGL.maximumMemorySize = 4096;    // the megacity + horde needs well over the 2 GB default
        PlayerSettings.WebGL.template = "APPLICATION:Default";
        PlayerSettings.runInBackground = true;
        string outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "NightOwlWeb"));
        var options = new BuildPlayerOptions
        {
            scenes = new[] { EditorBuildSettings.scenes[0].path },
            locationPathName = outPath,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        };
        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log($"[NightOwl] WebGL build {report.summary.result} -> {outPath} ({report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors)");
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
