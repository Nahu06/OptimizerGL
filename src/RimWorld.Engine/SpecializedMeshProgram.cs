using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

internal sealed class SpecializedMeshProgram
{
    public int TerrainMode { get; }
    public int Program { get; }
    public int InstancedLocation { get; }
    public int ViewProjLocation { get; }
    public int ModelLocation { get; }
    public int TextureLocation { get; }
    public int AlphaAddTextureLocation { get; }
    public int FallColorDestinationLocation { get; }
    public int MainTexStLocation { get; }
    public int FlipTextureSTLocation { get; }
    public int AlphaCutoffLocation { get; }
    public int ColorLocation { get; }
    public int CastVectorLocation { get; }
    public int SwayHeadLocation { get; }
    public int PlantWindSwayEnabledLocation { get; }
    public int FallColorSourceLocation { get; }
    public int FallTransitionRangeLocation { get; }
    public int FallParamsLocation { get; }
    public int FallSourceLocation { get; }
    public int FallDestinationLocation { get; }
    public int FallRangeLocation { get; }
    public bool CutoutPlantNoFall { get; }

    private SpecializedMeshProgram(int terrainMode, int program, bool cutoutPlantNoFall)
    {
        TerrainMode = terrainMode;
        Program = program;
        CutoutPlantNoFall = cutoutPlantNoFall;
        InstancedLocation = GL.GetUniformLocation(program, "uInstanced");
        ViewProjLocation = GL.GetUniformLocation(program, "uViewProj");
        ModelLocation = GL.GetUniformLocation(program, "uModel");
        TextureLocation = GL.GetUniformLocation(program, "uTex");
        AlphaAddTextureLocation = GL.GetUniformLocation(program, "uAlphaAddTex");
        FallColorDestinationLocation = GL.GetUniformLocation(program, "uFallColorDestination");
        MainTexStLocation = GL.GetUniformLocation(program, "uMainTexST");
        FlipTextureSTLocation = GL.GetUniformLocation(program, "uFlipTextureST");
        AlphaCutoffLocation = GL.GetUniformLocation(program, "uAlphaCutoff");
        ColorLocation = GL.GetUniformLocation(program, "uColor");
        CastVectorLocation = GL.GetUniformLocation(program, "uCastVect");
        SwayHeadLocation = GL.GetUniformLocation(program, "uSwayHead");
        PlantWindSwayEnabledLocation = GL.GetUniformLocation(program, "uPlantWindSwayEnabled");
        FallColorSourceLocation = GL.GetUniformLocation(program, "uFallColorSource");
        FallTransitionRangeLocation = GL.GetUniformLocation(program, "uFallTransitionRange");
        FallParamsLocation = GL.GetUniformLocation(program, "uFallParams");
        FallSourceLocation = GL.GetUniformLocation(program, "uFallSource");
        FallDestinationLocation = GL.GetUniformLocation(program, "uFallDestination");
        FallRangeLocation = GL.GetUniformLocation(program, "uFallRange");
        if (InstancedLocation < 0 || ViewProjLocation < 0 || ModelLocation < 0 || (terrainMode is not (29 or 32) && TextureLocation < 0))
        {
            throw new InvalidOperationException($"Specialized TerrainMode {terrainMode} shader is missing a required transform or texture uniform");
        }

        if (terrainMode == 35 && (MainTexStLocation < 0 || AlphaCutoffLocation < 0
            || SwayHeadLocation < 0 || PlantWindSwayEnabledLocation < 0))
        {
            throw new InvalidOperationException("Specialized CutoutPlant shader is missing required texture or wind uniforms");
        }

        if (terrainMode == 35 && !cutoutPlantNoFall && (FallColorDestinationLocation < 0 || FallColorSourceLocation < 0
            || FallTransitionRangeLocation < 0 || FallParamsLocation < 0 || FallSourceLocation < 0
            || FallDestinationLocation < 0 || FallRangeLocation < 0))
        {
            throw new InvalidOperationException("Specialized CutoutPlant shader did not expose its required uniforms");
        }

        if (terrainMode == 26 && (AlphaAddTextureLocation < 0 || ColorLocation < 0))
        {
            throw new InvalidOperationException("Specialized TerrainFadeRough shader did not expose its required uniforms");
        }

        if (terrainMode == 21 && (ColorLocation < 0 || MainTexStLocation < 0 || AlphaCutoffLocation < 0))
        {
            throw new InvalidOperationException("Specialized Cutout shader did not expose its required uniforms");
        }

        if (terrainMode == 25 && (ColorLocation < 0 || MainTexStLocation < 0))
        {
            throw new InvalidOperationException("Specialized Transparent shader did not expose its required uniforms");
        }

        if (terrainMode == 29 && (ColorLocation < 0 || CastVectorLocation < 0))
        {
            throw new InvalidOperationException("Specialized SunShadowFade shader did not expose its required uniforms");
        }

    }

    public static SpecializedMeshProgram Create(int terrainMode, bool cutoutPlantNoFall = false)
    {
        if (terrainMode is not (21 or 25 or 26 or 29 or 32 or 35) || (cutoutPlantNoFall && terrainMode != 35))
        {
            throw new ArgumentOutOfRangeException(nameof(terrainMode));
        }

        string fragment = MeshShaderSources.SpecializeTerrainMode(MeshShaderSources.Fragment, terrainMode);
        if (cutoutPlantNoFall)
        {
            fragment = MeshShaderSources.SpecializeCutoutPlantNoFall(fragment);
        }

        int program = GlGraphics.BuildMeshProgram(
            MeshShaderSources.SpecializeTerrainMode(MeshShaderSources.Vertex, terrainMode),
            fragment);
        try
        {
            var specialized = new SpecializedMeshProgram(terrainMode, program, cutoutPlantNoFall);
            GL.UseProgram(program);
            if (specialized.TextureLocation >= 0)
            {
                GL.Uniform1(specialized.TextureLocation, 0);
            }
            if (terrainMode == 35 && !cutoutPlantNoFall)
            {
                GL.Uniform1(specialized.FallColorDestinationLocation, 13);
            }
            else if (terrainMode == 26)
            {
                GL.Uniform1(specialized.AlphaAddTextureLocation, 7);
            }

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
