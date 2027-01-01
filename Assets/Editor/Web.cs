using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Menu Table Tennis / Build Web: makes the version for GitHub Pages in Build/web.</summary>
public static class Web
{
    [MenuItem("Table Tennis/Build Web")]
    public static void Build()
    {
        PlayerSettings.WebGL.template = "PROJECT:Full";
        // GitHub Pages cannot say that a file is compressed, so the page unpacks it itself.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        Directory.CreateDirectory("Build");
        if (Directory.Exists("Build/web")) Directory.Delete("Build/web", true);
        File.Delete("Build/result.txt");
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Main.unity" }, locationPathName = "Build/web", target = BuildTarget.WebGL });
        File.WriteAllText("Build/result.txt", $"{r.summary.result}, {r.summary.totalErrors} errors, {r.summary.totalTime}");
    }
}
