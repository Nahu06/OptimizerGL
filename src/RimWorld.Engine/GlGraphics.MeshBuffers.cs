using System;
using System.Runtime.InteropServices;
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
        public long ContentHash = long.MinValue;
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
    private static readonly bool MeshContentHashEnabled = !string.Equals(
        Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_MESH_CONTENT_HASH"), "off", StringComparison.OrdinalIgnoreCase);
    private const long MeshHashOffset = unchecked((long)14695981039346656037UL);
    private const long MeshHashPrime = 1099511628211L;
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

    private static long HashFloats(float[] data, int count, long hash)
    {
        hash = (hash ^ (uint)count) * MeshHashPrime;
        if (data is null || count <= 0)
        {
            return hash;
        }

        ReadOnlySpan<uint> bits = MemoryMarshal.Cast<float, uint>(data.AsSpan(0, count));
        for (int i = 0; i < bits.Length; i++)
        {
            hash ^= bits[i];
            hash *= MeshHashPrime;
        }

        return hash;
    }

    private static long HashDefaultFloats(float fill, int count, long hash)
    {
        hash = (hash ^ (uint)count) * MeshHashPrime;
        uint bits = BitConverter.SingleToUInt32Bits(fill);
        for (int i = 0; i < count; i++)
        {
            hash ^= bits;
            hash *= MeshHashPrime;
        }

        return hash;
    }

    private static long HashInts(int[] data, int count, long hash)
    {
        hash = (hash ^ (uint)count) * MeshHashPrime;
        if (data is null || count <= 0)
        {
            return hash;
        }

        for (int i = 0; i < count; i++)
        {
            hash ^= (uint)data[i];
            hash *= MeshHashPrime;
        }

        return hash;
    }

    private static bool ShouldVerifyMeshContent(MeshDrawItem item)
    {
        return MeshContentHashEnabled && item.PlantBatchSlot < 0 && item.WorldBatchSlot < 0;
    }

    private static long ComputeMeshContentHash(MeshDrawItem item, int vertexCount)
    {
        long hash = MeshHashOffset;
        hash = item.Uvs is not null && item.Uvs.Length > 0
            ? HashFloats(item.Uvs, item.Uvs.Length, hash)
            : HashDefaultFloats(0f, vertexCount * 3, hash);
        hash = item.Uvs2 is not null && item.Uvs2.Length > 0
            ? HashFloats(item.Uvs2, item.Uvs2.Length, hash)
            : HashDefaultFloats(0f, vertexCount * 2, hash);
        hash = item.Colors is not null && item.Colors.Length > 0
            ? HashFloats(item.Colors, item.Colors.Length, hash)
            : HashDefaultFloats(1f, vertexCount * 4, hash);
        hash = item.Normals is not null && item.Normals.Length > 0
            ? HashFloats(item.Normals, item.Normals.Length, hash)
            : HashDefaultFloats(0f, vertexCount * 3, hash);
        hash = HashInts(item.Indices, item.Indices?.Length ?? 0, hash);
        return hash;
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
