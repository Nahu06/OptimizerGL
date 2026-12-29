using System;
using OpenTK.Graphics.OpenGL4;

namespace RimWorld.Engine;

public sealed partial class GlGraphics
{
    private sealed class MeshBuffers
    {
        public int Vao;
        public int Vbo;
        public int Uvbo;
        public int Uv2bo;
        public int Colbo;
        public int Nbo;
        public int Ibo;
        public int Count;
        public int UnfilteredCount = -1;
        public int OccupancyVersion = -1;
        public int VertexLength = -1;
        public int Version = -1;
        public int VboBytes;
        public int UvboBytes;
        public int Uv2boBytes;
        public int ColboBytes;
        public int NboBytes;
        public int IboBytes;
        public bool InstanceAttributesConfigured;
        public bool InstanceAttributesEnabled;
    }

    private static readonly int MeshBufferUploadMode = ResolveMeshBufferUploadMode();
    private float[] meshScratchUvs;
    private float[] meshScratchUvs2;
    private float[] meshScratchColors;
    private float[] meshScratchNormals;

    private static int ResolveMeshBufferUploadMode()
    {
        string configured = Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_MESH_BUFFER_MODE");
        if (string.Equals(configured, "orphan", StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        if (string.Equals(configured, "bufferdata", StringComparison.OrdinalIgnoreCase))
        {
            return 2;
        }

        return 0;
    }

    private static float[] EnsureScratch(ref float[] scratch, int length, float fill)
    {
        if (scratch is null || scratch.Length < length)
        {
            scratch = new float[length];
        }

        for (int i = 0; i < length; i++)
        {
            scratch[i] = fill;
        }

        return scratch;
    }

    private static unsafe void UploadIndexBuffer(int buffer, int[] data, int count, ref int capacityBytes)
    {
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, buffer);
        int bytes = count * sizeof(int);
        fixed (int* ptr = data)
        {
            IntPtr source = (IntPtr)ptr;
            if (capacityBytes > 0 && capacityBytes == bytes)
            {
                if (MeshBufferUploadMode == 1)
                {
                    GL.BufferData(BufferTarget.ElementArrayBuffer, bytes, IntPtr.Zero, BufferUsageHint.DynamicDraw);
                    GL.BufferSubData(BufferTarget.ElementArrayBuffer, IntPtr.Zero, bytes, source);
                    return;
                }

                if (MeshBufferUploadMode == 2)
                {
                    GL.BufferData(BufferTarget.ElementArrayBuffer, bytes, source, BufferUsageHint.DynamicDraw);
                    return;
                }

                GL.BufferSubData(BufferTarget.ElementArrayBuffer, IntPtr.Zero, bytes, source);
                return;
            }

            GL.BufferData(BufferTarget.ElementArrayBuffer, bytes, source, BufferUsageHint.DynamicDraw);
            capacityBytes = bytes;
        }
    }

    private static unsafe void UploadFloatBuffer(int buffer, float[] data, int count, ref int capacityBytes)
    {
        GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
        int bytes = count * sizeof(float);
        fixed (float* ptr = data)
        {
            IntPtr source = (IntPtr)ptr;
            if (capacityBytes > 0 && capacityBytes == bytes)
            {
                if (MeshBufferUploadMode == 1)
                {
                    GL.BufferData(BufferTarget.ArrayBuffer, bytes, IntPtr.Zero, BufferUsageHint.DynamicDraw);
                    GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, bytes, source);
                    return;
                }

                if (MeshBufferUploadMode == 2)
                {
                    GL.BufferData(BufferTarget.ArrayBuffer, bytes, source, BufferUsageHint.DynamicDraw);
                    return;
                }

                GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, bytes, source);
                return;
            }

            GL.BufferData(BufferTarget.ArrayBuffer, bytes, source, BufferUsageHint.DynamicDraw);
            capacityBytes = bytes;
        }
    }
}
