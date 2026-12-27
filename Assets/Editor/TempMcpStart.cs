#if UNITY_EDITOR
using System;
using System.Reflection;
using UnityEditor;
using UnityEngine;

// 임시: MCP 브리지를 다시 켠다 (끝나면 지운다)
[InitializeOnLoad]
static class TempMcpStart
{
    static TempMcpStart()
    {
        EditorApplication.delayCall += () =>
        {
            try
            {
                Type t = Type.GetType("MCPForUnity.Editor.Services.MCPServiceLocator, MCPForUnity.Editor");
                PropertyInfo p = t != null ? t.GetProperty("Bridge", BindingFlags.Public | BindingFlags.Static) : null;
                object bridge = p != null ? p.GetValue(null) : null;
                MethodInfo m = bridge != null ? bridge.GetType().GetMethod("StartAsync", Type.EmptyTypes) : null;
                if (m != null) m.Invoke(bridge, null);
            }
            catch (Exception e) { Debug.Log("[TempMcpStart] " + e.Message); }
        };
    }
}
#endif
