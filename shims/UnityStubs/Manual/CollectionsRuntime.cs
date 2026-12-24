using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Unity.Collections
{
    public unsafe static class AllocatorManager
    {
        public static AllocatorHandle Invalid = new AllocatorHandle(0, 0);
        public static AllocatorHandle None = new AllocatorHandle(1, 1);
        public static AllocatorHandle Temp = new AllocatorHandle(2, 1);
        public static AllocatorHandle TempJob = new AllocatorHandle(3, 1);
        public static AllocatorHandle Persistent = new AllocatorHandle(4, 1);
        public static AllocatorHandle AudioKernel = new AllocatorHandle(5, 1);

        public unsafe struct AllocatorHandle
        {
            public ushort Index;
            public ushort Version;

            public AllocatorHandle(ushort index, ushort version)
            {
                Index = index;
                Version = version;
            }

            public static implicit operator AllocatorHandle(Allocator allocator)
            {
                return new AllocatorHandle((ushort)allocator, 1);
            }
        }
    }

    public unsafe struct NativeList<T>
    {
        private LowLevel.Unsafe.UnsafeList<T>* listData;

        public NativeList(int initialCapacity, AllocatorManager.AllocatorHandle allocator)
        {
            listData = (LowLevel.Unsafe.UnsafeList<T>*)Marshal.AllocHGlobal(Unsafe.SizeOf<LowLevel.Unsafe.UnsafeList<T>>());
            *listData = new LowLevel.Unsafe.UnsafeList<T>(initialCapacity, allocator, NativeArrayOptions.ClearMemory);
        }

        public bool IsCreated => listData is not null;
        public int Length => listData is null ? 0 : listData->m_length;

        internal T* InternalPtr => listData is null ? null : listData->Ptr;

        public T this[int index]
        {
            get => listData->Ptr[index];
            set => listData->Ptr[index] = value;
        }

        public void Add(in T value)
        {
            listData->Add(in value);
        }

        public void RemoveAt(int index)
        {
            listData->RemoveAt(index);
        }

        public void Clear()
        {
            if (listData is not null)
            {
                listData->m_length = 0;
            }
        }

        public void Dispose()
        {
            if (listData is not null)
            {
                listData->Dispose();
                Marshal.FreeHGlobal((IntPtr)listData);
                listData = null;
            }
        }
    }

    public struct NativeReference<T>
    {
        private sealed class Storage
        {
            public T Value;
        }

        private Storage holder;

        public NativeReference(T value, AllocatorManager.AllocatorHandle allocator)
        {
            holder = new Storage { Value = value };
        }

        public T Value
        {
            get => holder is null ? default : holder.Value;
            set
            {
                holder ??= new Storage();
                holder.Value = value;
            }
        }

        public void Dispose()
        {
            holder = null;
        }
    }

    public unsafe struct NativeBitArray
    {
        private ulong[] bits;
        private int length;

        public NativeBitArray(int numBits, AllocatorManager.AllocatorHandle allocator, NativeArrayOptions options)
        {
            length = Math.Max(0, numBits);
            bits = new ulong[(length + 63) / 64];
        }

        public bool IsCreated => bits is not null;
        public int Length => length;

        public bool IsSet(int pos)
        {
            if (bits is null || (uint)pos >= (uint)length)
            {
                return false;
            }

            return (bits[pos >> 6] & (1UL << (pos & 63))) != 0;
        }

        public void Set(int pos, bool value)
        {
            if (bits is null || (uint)pos >= (uint)length)
            {
                return;
            }

            if (value)
            {
                bits[pos >> 6] |= 1UL << (pos & 63);
            }
            else
            {
                bits[pos >> 6] &= ~(1UL << (pos & 63));
            }
        }

        public void Clear()
        {
            if (bits is not null)
            {
                Array.Clear(bits);
            }
        }

        public void Copy(int dstPos, ref NativeBitArray srcBitArray, int srcPos, int numBits)
        {
            var values = new bool[numBits];
            for (int i = 0; i < numBits; i++)
            {
                values[i] = srcBitArray.IsSet(srcPos + i);
            }

            for (int i = 0; i < numBits; i++)
            {
                Set(dstPos + i, values[i]);
            }
        }

        public ReadOnly AsReadOnly()
        {
            return new ReadOnly(bits, length);
        }

        public void Dispose()
        {
            bits = null;
            length = 0;
        }

        public struct ReadOnly
        {
            private ulong[] bits;
            private int length;

            internal ReadOnly(ulong[] bits, int length)
            {
                this.bits = bits;
                this.length = length;
            }

            public int Length => length;

            public bool IsSet(int pos)
            {
                if (bits is null || (uint)pos >= (uint)length)
                {
                    return false;
                }

                return (bits[pos >> 6] & (1UL << (pos & 63))) != 0;
            }
        }
    }

    public static unsafe class NativeListExtensions
    {
        public static bool Contains<TList, TValue>(NativeList<TList> list, TValue value)
        {
            for (int i = 0; i < list.Length; i++)
            {
                if (Equals(list[i], value))
                {
                    return true;
                }
            }

            return false;
        }
    }
}

namespace Unity.Collections.LowLevel.Unsafe
{
    public unsafe struct UnsafeBitArray
    {
        public ulong* Ptr;
        public int Length;
        public int Capacity;
        public AllocatorManager.AllocatorHandle Allocator;

        public UnsafeBitArray(int numBits, Allocator allocator)
            : this(numBits, (AllocatorManager.AllocatorHandle)allocator, NativeArrayOptions.ClearMemory)
        {
        }

        public UnsafeBitArray(int numBits, AllocatorManager.AllocatorHandle allocator, NativeArrayOptions options)
        {
            Length = Math.Max(0, numBits);
            Capacity = (Length + 63) / 64;
            Allocator = allocator;
            Ptr = Capacity == 0 ? null : (ulong*)Marshal.AllocHGlobal((IntPtr)(Capacity * sizeof(ulong)));
            if (Ptr is not null)
            {
                new Span<ulong>(Ptr, Capacity).Clear();
            }
        }

        public bool IsCreated => Ptr is not null;

        public bool IsSet(int pos)
        {
            if (Ptr is null || (uint)pos >= (uint)Length)
            {
                return false;
            }

            return (Ptr[pos >> 6] & (1UL << (pos & 63))) != 0;
        }

        public void Set(int pos, bool value)
        {
            if (Ptr is null || (uint)pos >= (uint)Length)
            {
                return;
            }

            if (value)
            {
                Ptr[pos >> 6] |= 1UL << (pos & 63);
            }
            else
            {
                Ptr[pos >> 6] &= ~(1UL << (pos & 63));
            }
        }

        public void Clear()
        {
            if (Ptr is not null)
            {
                new Span<ulong>(Ptr, Capacity).Clear();
            }
        }

        public void Dispose()
        {
            if (Ptr is not null)
            {
                Marshal.FreeHGlobal((IntPtr)Ptr);
                Ptr = null;
            }

            Length = 0;
            Capacity = 0;
        }
    }

    public unsafe struct UnsafeList<T>
    {
        public T* Ptr;
        public int m_length;
        public int m_capacity;
        public AllocatorManager.AllocatorHandle Allocator;

        public UnsafeList(int initialCapacity, AllocatorManager.AllocatorHandle allocator, NativeArrayOptions options)
        {
            m_capacity = Math.Max(0, initialCapacity);
            m_length = 0;
            Allocator = allocator;
            Ptr = m_capacity == 0 ? null : (T*)Marshal.AllocHGlobal((IntPtr)(m_capacity * global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()));
            if (Ptr is not null && options != NativeArrayOptions.UninitializedMemory)
            {
                new Span<T>(Ptr, m_capacity).Clear();
            }
        }

        public bool IsCreated => Ptr is not null;
        public int Length => m_length;

        public T this[int index]
        {
            get => Ptr[index];
            set => Ptr[index] = value;
        }

        public void Resize(int length, NativeArrayOptions options)
        {
            if (length > m_capacity)
            {
                int newCapacity = Math.Max(length, m_capacity * 2);
                T* next = (T*)Marshal.AllocHGlobal((IntPtr)(newCapacity * global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>()));
                if (Ptr is not null && m_length > 0)
                {
                    Buffer.MemoryCopy(Ptr, next, (long)newCapacity * global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>(), (long)m_length * global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>());
                }

                if (Ptr is not null)
                {
                    Marshal.FreeHGlobal((IntPtr)Ptr);
                }

                Ptr = next;
                m_capacity = newCapacity;
            }

            if (options != NativeArrayOptions.UninitializedMemory && length > m_length && Ptr is not null)
            {
                new Span<T>(Ptr + m_length, length - m_length).Clear();
            }

            m_length = Math.Max(0, length);
        }

        public void Add(in T value)
        {
            if (m_length >= m_capacity)
            {
                Resize(m_length + 1, NativeArrayOptions.ClearMemory);
            }

            Ptr[m_length++] = value;
        }

        public void RemoveAt(int index)
        {
            if ((uint)index >= (uint)m_length)
            {
                throw new IndexOutOfRangeException();
            }

            if (index < m_length - 1)
            {
                Buffer.MemoryCopy(Ptr + index + 1, Ptr + index, (long)(m_length - index - 1) * global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>(), (long)(m_length - index - 1) * global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>());
            }

            m_length--;
        }

        public void Dispose()
        {
            if (Ptr is not null)
            {
                Marshal.FreeHGlobal((IntPtr)Ptr);
                Ptr = null;
            }

            m_length = 0;
            m_capacity = 0;
        }
    }

    public unsafe static class NativeListUnsafeUtility
    {
        public static T* GetUnsafePtr<T>(NativeList<T> list)
        {
            return list.InternalPtr;
        }
    }
}
