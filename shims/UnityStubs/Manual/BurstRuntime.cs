namespace Unity.Burst
{
    public unsafe static class BurstCompiler
    {
        public static BurstCompilerOptions Options;

        public static bool IsEnabled => false;

        public static System.IntPtr CompileILPPMethod2(System.RuntimeMethodHandle burstMethodHandle)
        {
            return System.IntPtr.Zero;
        }

        public static void* GetILPPMethodFunctionPointer2(System.IntPtr ilppMethod, System.RuntimeMethodHandle managedMethodHandle, System.RuntimeTypeHandle delegateTypeHandle)
        {
            return null;
        }

        public unsafe class StaticTypeReinitAttribute : System.Attribute
        {
            public System.Type reinitType;

            public StaticTypeReinitAttribute()
            {
            }

            public StaticTypeReinitAttribute(System.Type toReinit)
            {
                reinitType = toReinit;
            }
        }
    }
}
