namespace UnityEngine.Experimental.Rendering
{
    public enum TextureCreationFlags : int
    {
        Crunch = 64,
        DontInitializePixels = 4,
        DontUploadUponCreate = 1024,
        IgnoreMipmapLimit = 2048,
        MipChain = 1,
        None = 0
    }
}
