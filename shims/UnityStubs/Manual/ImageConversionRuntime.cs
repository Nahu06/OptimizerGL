namespace UnityEngine
{
    public static class ImageConversion
    {
        public static bool LoadImage(Texture2D tex, byte[] data)
        {
            if (tex is null || data is null || data.Length == 0)
            {
                return false;
            }

            if (!RimWorld.Engine.TextureLibrary.TryDecodeBytes(data, out int width, out int height, out byte[] rgba))
            {
                return false;
            }

            tex.SetRgbaData(rgba, width, height, TextureFormat.RGBA32);
            tex.Apply();
            return true;
        }

        public static byte[] EncodeToPNG(Texture2D tex)
        {
            if (tex is null)
            {
                return null;
            }

            return RimWorld.Engine.TextureLibrary.EncodePng(tex.width, tex.height, tex.GetRgbaData());
        }
    }
}
