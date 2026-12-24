namespace Brutal.VulkanApi
{
    public enum VkImageUsageFlags : int
    {
        None = 0,
        TransferSrcBit = 1,
        TransferDstBit = 2,
        SampledBit = 4,
        StorageBit = 8,
        ColorAttachmentBit = 16,
        DepthStencilAttachmentBit = 32,
        TransientAttachmentBit = 64,
        InputAttachmentBit = 128,
        HostTransferBit = 4194304,
        VideoDecodeDstBitKHR = 1024,
        VideoDecodeSrcBitKHR = 2048,
        VideoDecodeDpbBitKHR = 4096,
        FragmentDensityMapBitEXT = 512,
        FragmentShadingRateAttachmentBitKHR = 256,
        VideoEncodeDstBitKHR = 8192,
        VideoEncodeSrcBitKHR = 16384,
        VideoEncodeDpbBitKHR = 32768,
        AttachmentFeedbackLoopBitEXT = 524288,
        InvocationMaskBitHUAWEI = 262144,
        SampleWeightBitQCOM = 1048576,
        SampleBlockMatchBitQCOM = 2097152,
        TensorAliasingBitARM = 8388608,
        TileMemoryBitQCOM = 134217728,
        VideoEncodeQuantizationDeltaMapBitKHR = 33554432,
        VideoEncodeEmphasisMapBitKHR = 67108864,
        ShadingRateImageBitNV = 256,
        HostTransferBitEXT = 4194304,
        FlagBitsMaxEnum = 2147483647
    }
}
