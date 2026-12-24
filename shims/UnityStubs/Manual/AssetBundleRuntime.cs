namespace UnityEngine
{
    public class AssetBundle : Object
    {
        public AssetBundle()
        {
        }

        public static AssetBundle LoadFromFile(string path)
        {
            return new AssetBundle { name = path };
        }

        public Object LoadAsset(string assetName, Type type)
        {
            if (type == typeof(Shader))
            {
                return Shader.Find(assetName);
            }

            if (type == typeof(Texture2D) || type == typeof(Texture))
            {
                return Resources.Load(assetName, type);
            }

            return Resources.Load(assetName, type);
        }

        public string[] GetAllAssetNames()
        {
            return Array.Empty<string>();
        }

        public void Unload(bool unloadAllLoadedObjects)
        {
        }
    }
}
