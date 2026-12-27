using System;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static readonly string WorldCullSetting = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_WORLD_CULL") ?? "on";
    private static readonly bool WorldCullEnabled = !string.Equals(WorldCullSetting, "off", StringComparison.OrdinalIgnoreCase);
    private static readonly bool WorldCullFrontCcw = string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_WORLD_CULL_FRONT"), "ccw", StringComparison.OrdinalIgnoreCase);
    private static readonly bool SkipEmptyCloudsEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_SKIP_CLOUDS"), "off", StringComparison.OrdinalIgnoreCase);
    private static readonly bool WorldShaderFastEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_WORLD_SHADER_FAST"), "off", StringComparison.OrdinalIgnoreCase);
    private static readonly bool SkipStarsProfile = string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_SKIP_STARS"), "1", StringComparison.OrdinalIgnoreCase);
    private static bool worldPassOptionsLogged;
    private int meshWorldFastPathLocation = -1;

    private void InitializeWorldPassProgram(int program)
    {
        meshWorldFastPathLocation = GL.GetUniformLocation(program, "uWorldFastPath");
    }

    private static int WorldFastPathLevel(MeshDrawItem item)
    {
        if (!WorldShaderFastEnabled || item.CameraPass != 1)
        {
            return 0;
        }

        if (item.TerrainMode is 1 or 57)
        {
            return item.MaskTexId < 0 && item.SecondaryTexId < 0 && item.WorldBlend != 0f ? 2 : 1;
        }

        if (item.TerrainMode is 2 or 56)
        {
            return 1;
        }

        return 0;
    }

    private void UpdateWorldPassUniforms(MeshUniformCache cache, MeshDrawItem item)
    {
        if (meshWorldFastPathLocation < 0)
        {
            return;
        }

        cache.SetInt(MeshIntegerUniformSlot.WorldFastPath, meshWorldFastPathLocation, WorldFastPathLevel(item));
    }

    private static bool IsOriginalWorldCullMode(int terrainMode)
    {
        return terrainMode is 1 or 2 or 3 or 4 or 5 or 7 or 8 or 9 or 10 or 11 or 12 or 56 or 57;
    }

    private static bool ShouldCullWorldItem(MeshDrawItem item, int effectiveCameraPass)
    {
        if (item.CullMode == MeshDrawItem.CullNone || item.RenderTargetTextureId >= 0)
        {
            return false;
        }

        if (effectiveCameraPass == 2)
        {
            // El map pass también respeta el cull declarado por el shader.
            return true;
        }

        if (effectiveCameraPass != 1 || !WorldCullEnabled)
        {
            return false;
        }

        // Conserva el comportamiento legacy del world pass para los modos
        // originales; Front y None se respetan explicitamente.
        return item.CullMode != MeshDrawItem.CullBack || IsOriginalWorldCullMode(item.TerrainMode);
    }

    private void UpdateWorldCullState(MeshDrawItem item, int effectiveCameraPass, ref int cullModeState, ref int frontFaceState)
    {
        LogWorldPassOptionsOnce();
        bool cull = ShouldCullWorldItem(item, effectiveCameraPass);
        int mode = cull ? item.CullMode == MeshDrawItem.CullFront ? 1 : 0 : -1;
        FrontFaceDirection front = effectiveCameraPass == 1 && WorldCullFrontCcw
            ? FrontFaceDirection.Ccw
            : FrontFaceDirection.Cw;
        if (cullModeState == mode && frontFaceState == (int)front)
        {
            return;
        }

        if (!cull)
        {
            GL.Disable(EnableCap.CullFace);
        }
        else
        {
            GL.Enable(EnableCap.CullFace);
            GL.CullFace(mode == 1 ? TriangleFace.Front : TriangleFace.Back);
            GL.FrontFace(front);
        }

        cullModeState = mode;
        frontFaceState = (int)front;
    }

    private bool ShouldSkipWorldItem(MeshDrawItem item)
    {
        LogWorldPassOptionsOnce();
        if (SkipStarsProfile && item.TerrainMode == 54)
        {
            return true;
        }

        return SkipEmptyCloudsEnabled
            && item.CameraPass == 1
            && item.TerrainMode == 10
            && item.Additive == 0
            && item.FinalOpacity <= 0.001f;
    }

    private static void LogWorldPassOptionsOnce()
    {
        if (worldPassOptionsLogged)
        {
            return;
        }

        worldPassOptionsLogged = true;
        Engine.Log.Message($"[gl] world culling {(WorldCullEnabled ? "on" : "off")} front={(WorldCullFrontCcw ? "ccw" : "cw")}");
        Engine.Log.Message($"[gl] skip empty clouds {(SkipEmptyCloudsEnabled ? "on" : "off")}");
        Engine.Log.Message($"[gl] world shader fast path {(WorldShaderFastEnabled ? "on" : "off")}");
        Engine.Log.Message($"[gl] world batch {(WorldBatchEnabled ? "on" : "off")}");
        Engine.Log.Message($"[gl] additive alpha blend {(AdditiveAlphaEnabled ? "on" : "off")}");
    }
}
