// Connects this project to the MCP for Unity server on 127.0.0.1:8080 whenever the editor opens it.
using MCPForUnity.Editor.Services;
using UnityEditor;

[InitializeOnLoad]
static class McpAuto
{
    static double next;
    static McpAuto() { EditorApplication.update += Tick; }

    static async void Tick()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + 8;
        try { if (!MCPServiceLocator.Bridge.IsRunning) await MCPServiceLocator.Bridge.StartAsync(); }
        catch (System.Exception e) { UnityEngine.Debug.Log("MCP: " + e.Message); }
    }
}
