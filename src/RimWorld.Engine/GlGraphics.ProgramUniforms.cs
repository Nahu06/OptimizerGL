using System;
using System.Collections.Generic;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private sealed class MeshProgramUniformState
    {
        public readonly MeshUniformCache Uniforms = new();
        public bool HasViewProj;
        public bool HasWorldToCamera;
        public bool HasCameraPosition;
        public bool HasSunDirection;
        public bool HasModelMatrix;
        public Matrix4 LastViewProj;
        public Matrix4 LastWorldToCamera;
        public Matrix4 LastModelMatrix;
        public float LastCameraX;
        public float LastCameraY;
        public float LastCameraZ;
        public float LastSunX;
        public float LastSunY;
        public float LastSunZ;
    }

    private readonly Dictionary<int, MeshProgramUniformState> meshProgramUniformStates = new();

    private MeshProgramUniformState GetMeshProgramUniformState(int program)
    {
        if (!meshProgramUniformStates.TryGetValue(program, out MeshProgramUniformState state))
        {
            state = new MeshProgramUniformState();
            meshProgramUniformStates[program] = state;
        }

        return state;
    }

    private static void LogActiveAttributes(string label, int program)
    {
        GL.GetProgram(program, (GetProgramParameterName)0x8B89, out int count);
        var names = new List<string>();
        for (int i = 0; i < count; i++)
        {
            GL.GetActiveAttrib(program, i, 256, out _, out _, out _, out string name);
            names.Add(name);
        }

        Engine.Log.Message($"[gl] active attribs {label}: {string.Join(",", names)}");
    }
}
