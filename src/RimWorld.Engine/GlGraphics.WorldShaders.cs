using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private static readonly bool WorldShaderSpecializationEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_WORLD_SHADER_SPECIALIZED"), "off", StringComparison.OrdinalIgnoreCase);
    private readonly Dictionary<int, SpecializedWorldProgram> worldSpecializedPrograms = new();
    private readonly Dictionary<int, SpecializedWorldProgram> worldPureLandPrograms = new();

    internal static void ConfigureMeshSamplerUniforms(int program)
    {
        SetMeshSamplerUniform(program, "uTex", 0);
        SetMeshSamplerUniform(program, "uMacroTex", 1);
        SetMeshSamplerUniform(program, "uSecondaryTex", 2);
        SetMeshSamplerUniform(program, "uMaskTex", 3);
        SetMeshSamplerUniform(program, "uCloudTex", 4);
        SetMeshSamplerUniform(program, "uNoiseTex", 5);
        SetMeshSamplerUniform(program, "uSunsetTex", 6);
        SetMeshSamplerUniform(program, "uAlphaAddTex", 7);
        SetMeshSamplerUniform(program, "uDetailTex", 8);
        SetMeshSamplerUniform(program, "uWaterOutputTex", 9);
        SetMeshSamplerUniform(program, "uWaterReflectionTex", 10);
        SetMeshSamplerUniform(program, "uPollutedTex", 11);
        SetMeshSamplerUniform(program, "uBurnTex", 12);
        SetMeshSamplerUniform(program, "uFallColorDestination", 13);
        SetMeshSamplerUniform(program, "uRippleTex", 14);
        SetMeshSamplerUniform(program, "uWaterOffsetTex", 15);
    }

    private static void SetMeshSamplerUniform(int program, string name, int unit)
    {
        int location = GL.GetUniformLocation(program, name);
        if (location >= 0)
        {
            GL.Uniform1(location, unit);
        }
    }

    private void InitializeWorldSpecializedPrograms()
    {
        if (!WorldShaderSpecializationEnabled)
        {
            Engine.Log.Message("[gl] world shader specialization off");
            return;
        }

        int fastLevel = WorldShaderFastEnabled ? 1 : 0;
        int[] modes = { 1, 2, 3, 4, 5, 11, 40, 54, 55, 56, 57 };
        for (int i = 0; i < modes.Length; i++)
        {
            int mode = modes[i];
            try
            {
                worldSpecializedPrograms[mode] = SpecializedWorldProgram.Create(mode, fastLevel, false);
            }
            catch (Exception exception)
            {
                Engine.Log.Warning($"[gl] world shader specialization mode {mode} unavailable: {exception.Message}");
            }
        }

        if (WorldShaderFastEnabled)
        {
            int[] pureModes = { 1, 57 };
            for (int i = 0; i < pureModes.Length; i++)
            {
                int mode = pureModes[i];
                try
                {
                    worldPureLandPrograms[mode] = SpecializedWorldProgram.Create(mode, 2, true);
                }
                catch (Exception exception)
                {
                    Engine.Log.Warning($"[gl] world pure-land shader mode {mode} unavailable: {exception.Message}");
                }
            }
        }

        Engine.Log.Message($"[gl] world shader specialization on modes={worldSpecializedPrograms.Count} pureland={worldPureLandPrograms.Count} fast={fastLevel}");
    }

    private void DeleteWorldSpecializedPrograms()
    {
        foreach (var program in worldSpecializedPrograms.Values)
        {
            GL.DeleteProgram(program.Program);
        }

        foreach (var program in worldPureLandPrograms.Values)
        {
            GL.DeleteProgram(program.Program);
        }

        worldSpecializedPrograms.Clear();
        worldPureLandPrograms.Clear();
    }

    private static int EffectiveCameraPass(MeshDrawItem item)
    {
        return EngineMeshQueue.IsDeferredSkyboxItem(item) ? 1 : item.CameraPass;
    }

    private SpecializedWorldProgram SelectWorldSpecializedProgram(MeshDrawItem item)
    {
        int mode = item.TerrainMode;
        if (!WorldShaderSpecializationEnabled || item.RenderTargetTextureId >= 0 || (item.CameraPass != 1 && mode is not (54 or 55)))
        {
            return null;
        }

        if (mode is 1 or 57 && WorldFastPathLevel(item) >= 2 && worldPureLandPrograms.TryGetValue(mode, out SpecializedWorldProgram pureLand))
        {
            return pureLand;
        }

        worldSpecializedPrograms.TryGetValue(mode, out SpecializedWorldProgram specialized);
        return specialized;
    }

    private void BindWorldSpecializedTextures(SpecializedWorldProgram program, MeshDrawItem item, ref long bindCalls, ref long bindSkips)
    {
        int mode = program.TerrainMode;
        if (mode is 1 or 57)
        {
            BindMeshTexture(0, item.TextureId, whiteTexture, ref bindCalls, ref bindSkips);
            BindMeshTexture(1, item.MacroTexId, whiteTexture, ref bindCalls, ref bindSkips);
            if (!program.PureLand)
            {
                BindMeshTexture(2, item.SecondaryTexId, whiteTexture, ref bindCalls, ref bindSkips);
                BindMeshTexture(3, item.MaskTexId, whiteTexture, ref bindCalls, ref bindSkips);
            }

            return;
        }

        if (mode == 2)
        {
            BindMeshTexture(0, item.TextureId, whiteTexture, ref bindCalls, ref bindSkips);
            BindMeshTexture(1, item.MacroTexId, whiteTexture, ref bindCalls, ref bindSkips);
            return;
        }

        if (mode is 4 or 5 or 40 or 54)
        {
            BindMeshTexture(0, item.TextureId, whiteTexture, ref bindCalls, ref bindSkips);
        }
    }

    private void ApplyWorldSpecializedUniforms(MeshUniformCache cache, MeshProgramUniformState state, SpecializedWorldProgram program, MeshDrawItem item)
    {
        if (program.SunDirLocation >= 0
            && (!state.HasSunDirection
                || item.SunDirectionX != state.LastSunX
                || item.SunDirectionY != state.LastSunY
                || item.SunDirectionZ != state.LastSunZ))
        {
            GL.Uniform3(program.SunDirLocation, item.SunDirectionX, item.SunDirectionY, item.SunDirectionZ);
            state.LastSunX = item.SunDirectionX;
            state.LastSunY = item.SunDirectionY;
            state.LastSunZ = item.SunDirectionZ;
            state.HasSunDirection = true;
        }

        if (program.WorldBlendLocation >= 0)
        {
            cache.Set1(MeshUniformSlot.WorldBlend, program.WorldBlendLocation, item.WorldBlend);
        }

        if (program.ColorLocation >= 0)
        {
            cache.Set4(MeshUniformSlot.MeshColor, program.ColorLocation, item.R, item.G, item.B, item.A);
        }

        if (program.FinalOpacityLocation >= 0)
        {
            cache.Set1(MeshUniformSlot.FinalOpacity, program.FinalOpacityLocation, item.FinalOpacity);
        }

        if (program.MainTexStLocation >= 0)
        {
            cache.Set4(MeshUniformSlot.MainTexSt, program.MainTexStLocation, item.UvOffsetX, item.UvOffsetY, item.UvScaleX, item.UvScaleY);
        }
    }
}
