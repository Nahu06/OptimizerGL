using System;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

internal sealed class SpecializedWorldProgram
{
    public int TerrainMode { get; }
    public int FastPathLevel { get; }
    public bool PureLand { get; }
    public int Program { get; }
    public int InstancedLocation { get; }
    public int ViewProjLocation { get; }
    public int ModelLocation { get; }
    public int WorldToCameraLocation { get; }
    public int WorldBlendLocation { get; }
    public int SunDirLocation { get; }
    public int ColorLocation { get; }
    public int FinalOpacityLocation { get; }
    public int MainTexStLocation { get; }
    public int FlipTextureSTLocation { get; }

    private SpecializedWorldProgram(int terrainMode, int fastPathLevel, bool pureLand, int program)
    {
        TerrainMode = terrainMode;
        FastPathLevel = fastPathLevel;
        PureLand = pureLand;
        Program = program;
        InstancedLocation = GL.GetUniformLocation(program, "uInstanced");
        ViewProjLocation = GL.GetUniformLocation(program, "uViewProj");
        ModelLocation = GL.GetUniformLocation(program, "uModel");
        WorldToCameraLocation = GL.GetUniformLocation(program, "uWorldToCamera");
        WorldBlendLocation = GL.GetUniformLocation(program, "uWorldBlend");
        SunDirLocation = GL.GetUniformLocation(program, "uSunDir");
        ColorLocation = GL.GetUniformLocation(program, "uColor");
        FinalOpacityLocation = GL.GetUniformLocation(program, "uFinalOpacity");
        MainTexStLocation = GL.GetUniformLocation(program, "uMainTexST");
        FlipTextureSTLocation = GL.GetUniformLocation(program, "uFlipTextureST");
        if (InstancedLocation < 0 || ViewProjLocation < 0 || ModelLocation < 0)
        {
            throw new InvalidOperationException($"Specialized world mode {terrainMode} shader is missing a required transform uniform");
        }

        if (terrainMode is not (54 or 55 or 40) && SunDirLocation < 0)
        {
            throw new InvalidOperationException($"Specialized world mode {terrainMode} shader is missing sun uniform");
        }

        if (terrainMode is 54 or 55)
        {
            if (WorldToCameraLocation < 0)
            {
                throw new InvalidOperationException("Specialized skybox shader is missing camera uniform");
            }

            if (terrainMode == 54)
            {
                RequiresTexture(program, "uTex");
                if (MainTexStLocation < 0)
                {
                    throw new InvalidOperationException("Specialized Stars shader is missing main texture ST uniform");
                }
            }
        }

        if (terrainMode is 1 or 57)
        {
            if (!pureLand && (WorldToCameraLocation < 0 || WorldBlendLocation < 0))
            {
                throw new InvalidOperationException("Specialized WorldTerrain shader is missing world blend or camera uniforms");
            }

            RequiresTexture(program, "uTex");
            RequiresTexture(program, "uMacroTex");
            if (!pureLand)
            {
                RequiresTexture(program, "uSecondaryTex");
                RequiresTexture(program, "uMaskTex");
            }
        }
        else if (terrainMode == 2)
        {
            if (WorldToCameraLocation < 0)
            {
                throw new InvalidOperationException("Specialized WorldOcean shader is missing camera uniform");
            }

            RequiresTexture(program, "uTex");
            RequiresTexture(program, "uMacroTex");
        }
        else if (terrainMode == 56)
        {
            if (WorldToCameraLocation < 0)
            {
                throw new InvalidOperationException("Specialized PlanetGlow shader is missing camera uniform");
            }
        }
        else if (terrainMode is 4 or 5 or 40)
        {
            if (ColorLocation < 0)
            {
                throw new InvalidOperationException("Specialized world overlay shader is missing color uniform");
            }

            RequiresTexture(program, "uTex");
        }
        else if (terrainMode == 11 && FinalOpacityLocation < 0)
        {
            throw new InvalidOperationException("Specialized WorldOverlay shader is missing final opacity uniform");
        }
    }

    private static void RequiresTexture(int program, string name)
    {
        if (GL.GetUniformLocation(program, name) < 0)
        {
            throw new InvalidOperationException($"Specialized world shader is missing required sampler {name}");
        }
    }

    public static SpecializedWorldProgram Create(int terrainMode, int fastPathLevel, bool pureLand)
    {
        if (terrainMode is not (1 or 2 or 3 or 4 or 5 or 11 or 40 or 54 or 55 or 56 or 57) || (pureLand && terrainMode is not (1 or 57)))
        {
            throw new ArgumentOutOfRangeException(nameof(terrainMode));
        }

        string vertex = MeshShaderSources.SpecializeTerrainMode(MeshShaderSources.Vertex, terrainMode);
        string fragment = MeshShaderSources.SpecializeWorldFragment(MeshShaderSources.Fragment, terrainMode, fastPathLevel);
        int program = GlGraphics.BuildMeshProgram(vertex, fragment);
        try
        {
            GL.UseProgram(program);
            GlGraphics.ConfigureMeshSamplerUniforms(program);
            var specialized = new SpecializedWorldProgram(terrainMode, fastPathLevel, pureLand, program);
            GL.UseProgram(0);
            return specialized;
        }
        catch
        {
            GL.UseProgram(0);
            GL.DeleteProgram(program);
            throw;
        }
    }
}
