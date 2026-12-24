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

    private static void UploadIndexBuffer(int buffer, int[] data, ref int capacityBytes)
    {
        GL.BindBuffer(BufferTarget.ElementArrayBuffer, buffer);
        int bytes = data.Length * sizeof(int);
        if (capacityBytes > 0 && capacityBytes == bytes)
        {
            GL.BufferSubData(BufferTarget.ElementArrayBuffer, IntPtr.Zero, bytes, data);
            return;
        }

        GL.BufferData(BufferTarget.ElementArrayBuffer, bytes, data, BufferUsageHint.DynamicDraw);
        capacityBytes = bytes;
    }

    private static void UploadFloatBuffer(int buffer, float[] data, ref int capacityBytes)
    {
        GL.BindBuffer(BufferTarget.ArrayBuffer, buffer);
        int bytes = data.Length * sizeof(float);
        if (capacityBytes > 0 && capacityBytes == bytes)
        {
            GL.BufferSubData(BufferTarget.ArrayBuffer, IntPtr.Zero, bytes, data);
            return;
        }

        GL.BufferData(BufferTarget.ArrayBuffer, bytes, data, BufferUsageHint.DynamicDraw);
        capacityBytes = bytes;
    }
}
