using System;
using System.Buffers.Binary;
using System.Numerics;

namespace RimWorld.Engine;

public static class DdsJoin
{
    private static readonly byte[] Order = { 9, 6, 10, 5, 1, 3, 4, 0, 2, 7, 8 };
    private static readonly byte[] EndpointBytes = { 8, 8, 8, 8, 8, 9, 9, 8, 8, 6, 7 };
    private static readonly byte[] IndexBytes = { 8, 8, 8, 8, 8, 8, 8, 8, 8, 8, 4 };

    public static bool TryJoinBc7(ReadOnlySpan<byte> split, Span<byte> blocks)
    {
        int blockCount = blocks.Length / 16;
        if (split.Length < blockCount)
        {
            return false;
        }

        Span<int> perCommand = stackalloc int[11];
        for (int i = 0; i < blockCount; i++)
        {
            byte command = split[i];
            if (command >= 11)
            {
                return false;
            }

            perCommand[command]++;
        }

        Span<int> endpointAt = stackalloc int[11];
        Span<int> indexAt = stackalloc int[11];
        if (Layout(blockCount, perCommand, endpointAt, indexAt) != split.Length)
        {
            return false;
        }

        for (int j = 0; j < blockCount; j++)
        {
            byte command = split[j];
            ReadOnlySpan<byte> endpoints = split.Slice(endpointAt[command], EndpointBytes[command]);
            ReadOnlySpan<byte> indices = split.Slice(indexAt[command], IndexBytes[command]);
            endpointAt[command] += EndpointBytes[command];
            indexAt[command] += IndexBytes[command];
            ulong low;
            ulong high;
            switch (command)
            {
                case 6:
                    low = 0x40UL | JoinRgb(endpoints, 7) | ((ulong)endpoints[6] << 49) | ((ulong)endpoints[7] << 56) | ((ulong)endpoints[8] << 63);
                    high = BinaryPrimitives.ReadUInt64LittleEndian(indices);
                    break;
                case 9:
                    low = 0x40UL | JoinRgb(endpoints, 7) | 0xFFFE000000000000UL;
                    high = BinaryPrimitives.ReadUInt64LittleEndian(indices);
                    break;
                case 5:
                    low = 0x20UL | ((ulong)endpoints[0] << 6) | JoinRgb(endpoints.Slice(1), 8) | ((ulong)endpoints[7] << 50) | ((ulong)endpoints[8] << 58);
                    high = ((ulong)endpoints[8] >> 6)
                        | ((ulong)Unpad(BinaryPrimitives.ReadUInt32LittleEndian(indices)) << 2)
                        | ((ulong)Unpad(BinaryPrimitives.ReadUInt32LittleEndian(indices.Slice(4))) << 33);
                    break;
                case 10:
                    low = 0x20UL | JoinRgb(endpoints, 8) | 0x3FC000000000000UL | ((ulong)endpoints[6] << 58);
                    high = ((ulong)endpoints[6] >> 6) | ((ulong)Unpad(BinaryPrimitives.ReadUInt32LittleEndian(indices)) << 2);
                    break;
                default:
                    low = BinaryPrimitives.ReadUInt64LittleEndian(endpoints);
                    high = BinaryPrimitives.ReadUInt64LittleEndian(indices);
                    break;
            }

            BinaryPrimitives.WriteUInt64LittleEndian(blocks.Slice(j * 16), low);
            BinaryPrimitives.WriteUInt64LittleEndian(blocks.Slice(j * 16 + 8), high);
        }

        return true;
    }

    public static bool TryJoinBc4(ReadOnlySpan<byte> split, Span<byte> blocks)
    {
        if (split.Length != blocks.Length)
        {
            return false;
        }

        int blockCount = blocks.Length / 8;
        ReadOnlySpan<byte> endpoints = split.Slice(0, blockCount * 2);
        ReadOnlySpan<byte> indices = split.Slice(blockCount * 2);
        for (int i = 0; i < blockCount; i++)
        {
            ReadOnlySpan<byte> source = indices.Slice(i * 6, 6);
            ulong packedIndices = BinaryPrimitives.ReadUInt16LittleEndian(source)
                | ((ulong)BinaryPrimitives.ReadUInt32LittleEndian(source.Slice(2)) << 16);
            ulong value = BinaryPrimitives.ReadUInt16LittleEndian(endpoints.Slice(i * 2)) | (packedIndices << 16);
            BinaryPrimitives.WriteUInt64LittleEndian(blocks.Slice(i * 8), value);
        }

        return true;
    }

    private static int Layout(int count, ReadOnlySpan<int> perCommand, Span<int> endpointAt, Span<int> indexAt)
    {
        int position = count;
        foreach (byte command in Order)
        {
            endpointAt[command] = position;
            position += perCommand[command] * EndpointBytes[command];
        }

        foreach (byte command in Order)
        {
            indexAt[command] = position;
            position += perCommand[command] * IndexBytes[command];
        }

        return position;
    }

    private static ulong JoinRgb(ReadOnlySpan<byte> e, int position)
    {
        int greenBase = e[2];
        int greenTop = (e[3] + greenBase) & 0x7F;
        int c0 = (e[0] + greenBase) & 0x7F;
        int c1 = (e[1] + greenTop) & 0x7F;
        int c2 = greenBase;
        int c3 = greenTop;
        int c4 = (e[4] + greenBase) & 0x7F;
        int c5 = (e[5] + greenTop) & 0x7F;
        ulong result = 0;
        result |= (ulong)c0 << position;
        result |= (ulong)c1 << (position + 7);
        result |= (ulong)c2 << (position + 14);
        result |= (ulong)c3 << (position + 21);
        result |= (ulong)c4 << (position + 28);
        result |= (ulong)c5 << (position + 35);
        return result;
    }

    private static uint Unpad(uint padded)
    {
        return (padded & 1u) | ((padded >> 1) & 0x7FFFFFFEu);
    }
}
