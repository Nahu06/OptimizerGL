namespace UnityEngine
{
    public enum HideFlags
    {
        None = 0,
        HideInHierarchy = 1,
        HideInInspector = 2,
        DontSaveInEditor = 4,
        NotEditable = 8,
        DontSaveInBuild = 16,
        DontUnloadUnusedAsset = 32,
        DontSave = 52,
        HideAndDontSave = 61
    }

    public enum DepthTextureMode
    {
        None = 0,
        Depth = 1,
        DepthNormals = 2,
        AlphaChain = 4,
        MotionVectors = 8
    }

    public enum MeshTopology
    {
        Triangles = 0,
        Quads = 1,
        Lines = 2,
        LineStrip = 3,
        Points = 4
    }

    public class ComputeBuffer : Object
    {
        public ComputeBuffer(int count, int stride)
        {
            this.count = count;
            strideValue = stride;
        }

        public ComputeBuffer(int count, int stride, ComputeBufferType type)
        {
            this.count = count;
            strideValue = stride;
            bufferType = type;
        }

        private int count;
        private int strideValue;
        private ComputeBufferType bufferType;

        public int countValue => count;
        public int stride => strideValue;
        public bool isReleased { get; private set; }
        public string name { get; set; }

        public void Release()
        {
            isReleased = true;
        }

        public void SetData(System.Array data)
        {
        }
    }

    public enum ComputeBufferType
    {
        Default = 0,
        Raw = 1,
        DrawIndirect = 2,
        Append = 3,
        Counter = 4,
        Structured = 5,
        Constant = 6
    }
}

namespace UnityEngine.Networking
{
    public class DownloadHandler : Object
    {
    }

    public class UploadHandler : Object
    {
    }

    public class UnityWebRequestAsyncOperation : AsyncOperation
    {
    }
}

namespace Unity.Burst
{
    public struct BurstCompilerOptions
    {
        public static BurstCompilerOptions Default => new BurstCompilerOptions();
    }

    public enum BurstCompilerOptimizeFor
    {
        DefaultSize = 0,
        DefaultSpeed = 1,
        Fast2 = 2,
        Fastest = 3
    }
}
