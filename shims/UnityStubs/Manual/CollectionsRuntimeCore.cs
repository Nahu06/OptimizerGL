using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Unity.Collections
{
    public unsafe struct NativeArray<T>
    {
        private T* buffer;
        private int length;
        private Allocator allocator;

        public NativeArray(int length, Allocator allocator, NativeArrayOptions options)
        {
            this.length = Math.Max(0, length);
            this.allocator = allocator;
            buffer = this.length == 0 ? null : (T*)Marshal.AllocHGlobal((IntPtr)(this.length * Unsafe.SizeOf<T>()));
            if (buffer is not null && options != NativeArrayOptions.UninitializedMemory)
            {
                new Span<T>(buffer, this.length).Clear();
            }
        }

        public bool IsCreated => buffer is not null;
        public int Length => length;

        internal T* InternalBuffer => buffer;

        public T this[int index]
        {
            get
            {
                if ((uint)index >= (uint)length)
                {
                    throw new IndexOutOfRangeException();
                }

                return buffer[index];
            }
            set
            {
                if ((uint)index >= (uint)length)
                {
                    throw new IndexOutOfRangeException();
                }

                buffer[index] = value;
            }
        }

        public void Dispose()
        {
            if (buffer is not null)
            {
                Marshal.FreeHGlobal((IntPtr)buffer);
                buffer = null;
            }

            length = 0;
        }

        public ReadOnly AsReadOnly()
        {
            return new ReadOnly(buffer, length);
        }

        public void CopyFrom(NativeArray<T> array)
        {
            int count = Math.Min(length, array.length);
            if (count > 0 && buffer is not null && array.buffer is not null)
            {
                Buffer.MemoryCopy(array.buffer, buffer, (long)count * Unsafe.SizeOf<T>(), (long)count * Unsafe.SizeOf<T>());
            }
        }

        public void CopyFrom(T[] array)
        {
            if (array is null || buffer is null)
            {
                return;
            }

            int count = Math.Min(length, array.Length);
            if (count > 0)
            {
                array.AsSpan(0, count).CopyTo(new Span<T>(buffer, count));
            }
        }

        public T[] ToArray()
        {
            var result = new T[length];
            if (length > 0 && buffer is not null)
            {
                new Span<T>(buffer, length).CopyTo(result);
            }

            return result;
        }

        public unsafe struct ReadOnly
        {
            private T* buffer;
            private int length;

            internal ReadOnly(T* buffer, int length)
            {
                this.buffer = buffer;
                this.length = length;
            }

            public int Length => length;

            public T this[int index]
            {
                get
                {
                    if ((uint)index >= (uint)length)
                    {
                        throw new IndexOutOfRangeException();
                    }

                    return buffer[index];
                }
            }
        }
    }
}

namespace Unity.Collections.LowLevel.Unsafe
{
    public unsafe static class UnsafeUtility
    {
        public static int SizeOf<T>()
        {
            return global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
        }

        public static int AlignOf<T>()
        {
            int size = global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>();
            return size >= 8 ? 8 : size >= 4 ? 4 : size >= 2 ? 2 : 1;
        }

        public static void* Malloc(long size, int alignment, Allocator allocator)
        {
            if (size <= 0)
            {
                return null;
            }

            return (void*)Marshal.AllocHGlobal((IntPtr)size);
        }

        public static void Free(void* memory, Allocator allocator)
        {
            if (memory is not null)
            {
                Marshal.FreeHGlobal((IntPtr)memory);
            }
        }

        public static void MemCpy(void* destination, void* source, long size)
        {
            if (size > 0)
            {
                Buffer.MemoryCopy(source, destination, size, size);
            }
        }

        public static void MemClear(void* destination, long size)
        {
            if (size > 0)
            {
                new Span<byte>(destination, (int)size).Clear();
            }
        }

        public static void WriteArrayElement<T>(void* destination, int index, T value)
        {
            global::System.Runtime.CompilerServices.Unsafe.Write((byte*)destination + (uint)index * (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>(), value);
        }

        public static T ReadArrayElement<T>(void* source, int index)
        {
            return global::System.Runtime.CompilerServices.Unsafe.Read<T>((byte*)source + (uint)index * (uint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<T>());
        }

        public static ref TTo As<TFrom, TTo>(ref TFrom from)
        {
            return ref global::System.Runtime.CompilerServices.Unsafe.As<TFrom, TTo>(ref from);
        }
    }

    public unsafe static class NativeArrayUnsafeUtility
    {
        public static void* GetUnsafePtr<T>(NativeArray<T> nativeArray)
        {
            return nativeArray.InternalBuffer;
        }

        public static void* GetUnsafeBufferPointerWithoutChecks<T>(NativeArray<T> nativeArray)
        {
            return nativeArray.InternalBuffer;
        }
    }
}
