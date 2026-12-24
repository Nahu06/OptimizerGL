namespace UnityEngine
{
    public class Material : Object
    {
        private readonly Dictionary<int, float> floats = new();
        private readonly Dictionary<int, int> ints = new();
        private readonly Dictionary<int, Color> colors = new();
        private readonly Dictionary<int, Vector4> vectors = new();
        private readonly Dictionary<int, Texture> textures = new();
        private readonly Dictionary<int, Vector2> textureOffsets = new();
        private readonly Dictionary<int, Vector2> textureScales = new();

        private System.Func<Material> deferredFactory;
        private bool queueOverridden;
        private int renderQueueValue = 2000;
        private static readonly System.Collections.Generic.List<Material> deferredRegistry = new();

        public static Material CreateDeferred(System.Func<Material> factory)
        {
            var material = new Material();
            material.deferredFactory = factory;
            deferredRegistry.Add(material);
            return material;
        }

        public static void ResolveAllDeferred()
        {
            foreach (var material in deferredRegistry)
            {
                material.ResolveDeferred();
            }

            deferredRegistry.Clear();
        }

        private void ResolveDeferred()
        {
            for (int attempt = 0; attempt < 4 && deferredFactory is not null; attempt++)
            {
                Material real = deferredFactory();
                if (real is null || ReferenceEquals(real, this))
                {
                    return;
                }

                if (real.deferredFactory is not null)
                {
                    real.ResolveDeferred();
                    if (real.deferredFactory is not null)
                    {
                        return;
                    }
                }

                deferredFactory = null;
                shaderValue ??= real.shaderValue ?? real.shader;
                enableInstancing = enableInstancing || real.enableInstancing;
                if (!queueOverridden)
                {
                    renderQueueValue = real.renderQueueValue;
                }

                foreach (var pair in real.floats) floats.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.ints) ints.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.colors) colors.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.vectors) vectors.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.textures) textures.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.textureOffsets) textureOffsets.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.textureScales) textureScales.TryAdd(pair.Key, pair.Value);
            }
        }

        public Material()
        {
        }

        public Material(Shader shader)
        {
            this.shader = shader;
        }

        public Material(Material source)
        {
            if (source is null)
            {
                return;
            }

            if (source.deferredFactory is not null || source.shaderValue is null)
            {
                deferredFactory = () =>
                {
                    source.ResolveDeferred();
                    if (source.deferredFactory is not null || source.shaderValue is null)
                    {
                        return null;
                    }

                    return new Material(source);
                };
                renderQueueValue = source.renderQueueValue;
                queueOverridden = source.queueOverridden;
                return;
            }

            CopyFrom(source);
        }

        private void CopyFrom(Material source)
        {
            shaderValue = source.shaderValue;
            color = source.color;
            mainTexture = source.mainTexture;
            renderQueueValue = source.renderQueueValue;
            enableInstancing = source.enableInstancing;
            mainTextureScale = source.mainTextureScale;
            mainTextureOffset = source.mainTextureOffset;
            foreach (var pair in source.floats) floats[pair.Key] = pair.Value;
            foreach (var pair in source.ints) ints[pair.Key] = pair.Value;
            foreach (var pair in source.colors) colors[pair.Key] = pair.Value;
            foreach (var pair in source.vectors) vectors[pair.Key] = pair.Value;
            foreach (var pair in source.textures) textures[pair.Key] = pair.Value;
            foreach (var pair in source.textureOffsets) textureOffsets[pair.Key] = pair.Value;
            foreach (var pair in source.textureScales) textureScales[pair.Key] = pair.Value;
        }

        private Shader shaderValue;

        public Shader shader
        {
            get
            {
                ResolveDeferred();
                return shaderValue ?? Shader.Find("Hidden/InternalErrorShader");
            }
            set
            {
                shaderValue = value;
                if (!queueOverridden && value is not null)
                {
                    renderQueueValue = Shader.RenderQueueFor(value.name);
                }
            }
        }
        private static readonly int MainColorId = Shader.PropertyToID("_Color");

        public Color color
        {
            get => colors.TryGetValue(MainColorId, out var value) ? value : Color.white;
            set => colors[MainColorId] = value;
        }

        public Texture mainTexture
        {
            get
            {
                ResolveDeferred();
                return textures.TryGetValue(Shader.PropertyToID("_MainTex"), out var tex) ? tex : null;
            }
            set => textures[Shader.PropertyToID("_MainTex")] = value;
        }

        public int renderQueue
        {
            get => renderQueueValue;
            set
            {
                renderQueueValue = value;
                queueOverridden = true;
            }
        }
        public bool enableInstancing { get; set; }
        public int passCount => 1;

        public Vector2 mainTextureScale
        {
            get => textureScales.TryGetValue(Shader.PropertyToID("_MainTex"), out var v) ? v : Vector2.one;
            set => textureScales[Shader.PropertyToID("_MainTex")] = value;
        }

        public Vector2 mainTextureOffset
        {
            get => textureOffsets.TryGetValue(Shader.PropertyToID("_MainTex"), out var v) ? v : Vector2.zero;
            set => textureOffsets[Shader.PropertyToID("_MainTex")] = value;
        }

        public void SetFloat(int nameID, float value) => floats[nameID] = value;
        public void SetFloat(string name, float value) => floats[Shader.PropertyToID(name)] = value;
        public void SetInt(int nameID, int value) => ints[nameID] = value;
        public void SetColor(int nameID, Color value) => colors[nameID] = value;
        public void SetColor(string name, Color value) => colors[Shader.PropertyToID(name)] = value;
        public void SetVector(int nameID, Vector4 value) => vectors[nameID] = value;
        public void SetVector(string name, Vector4 value) => vectors[Shader.PropertyToID(name)] = value;
        public void SetTexture(int nameID, Texture value) => textures[nameID] = value;
        public void SetTexture(string name, Texture value) => textures[Shader.PropertyToID(name)] = value;
        public void SetTextureOffset(int nameID, Vector2 value) => textureOffsets[nameID] = value;
        public void SetMatrix(string name, Matrix4x4 value) { }
        public void SetBuffer(string name, ComputeBuffer value) { }
        public float GetFloat(int nameID)
        {
            ResolveDeferred();
            return floats.TryGetValue(nameID, out var v) ? v : 0f;
        }

        internal bool TryGetFloat(int nameID, out float value)
        {
            ResolveDeferred();
            return floats.TryGetValue(nameID, out value);
        }

        public float GetFloat(string name) => GetFloat(Shader.PropertyToID(name));

        public Vector4 GetVector(int nameID)
        {
            ResolveDeferred();
            return vectors.TryGetValue(nameID, out var v) ? v : default;
        }

        public Vector4 GetVector(string name) => GetVector(Shader.PropertyToID(name));

        internal bool TryGetVector(int nameID, out Vector4 value)
        {
            ResolveDeferred();
            return vectors.TryGetValue(nameID, out value);
        }

        public Color GetColor(int nameID) => colors.TryGetValue(nameID, out var v) ? v : Color.white;
        public Texture GetTexture(int nameID)
        {
            ResolveDeferred();
            return textures.TryGetValue(nameID, out var v) ? v : null;
        }
        public Vector2 GetTextureScale(int nameID) => textureScales.TryGetValue(nameID, out var v) ? v : Vector2.one;
        public Vector2 GetTextureOffset(int nameID) => textureOffsets.TryGetValue(nameID, out var v) ? v : Vector2.zero;
        public void SetTextureScale(int nameID, Vector2 value)
        {
            textureScales[nameID] = value;
        }

        public void SetTextureScale(string name, Vector2 value)
        {
            textureScales[Shader.PropertyToID(name)] = value;
        }

        public void EnableKeyword(string keyword)
        {
        }

        public void DisableKeyword(string keyword)
        {
        }

        public bool IsKeywordEnabled(string keyword)
        {
            return false;
        }

        public void SetInt(string name, int value)
        {
            ints[Shader.PropertyToID(name)] = value;
        }

        public void SetBuffer(int nameID, ComputeBuffer value)
        {
        }

        public void SetOverrideTag(string tag, string value)
        {
        }

        public bool HasProperty(int nameID)
        {
            Shader current = shaderValue ?? shader;
            if (current is null)
            {
                return false;
            }

            return current.HasShaderProperty(nameID);
        }

        internal static Material CurrentPassMaterial;

        public bool SetPass(int pass)
        {
            CurrentPassMaterial = this;
            return true;
        }

        internal bool TryGetColor(int nameID, out Color value)
        {
            ResolveDeferred();
            return colors.TryGetValue(nameID, out value);
        }

        internal Texture ResolveMainTexture()
        {
            Texture main = mainTexture;
            if (main is not null)
            {
                return main;
            }

            foreach (var texture in textures.Values)
            {
                if (texture is not null)
                {
                    return texture;
                }
            }

            return null;
        }
    }

    public sealed class MaterialPropertyBlock
    {
        private readonly Dictionary<int, float> floats = new();
        private readonly Dictionary<int, Color> colors = new();
        private readonly Dictionary<int, Vector4> vectors = new();
        private readonly Dictionary<int, Texture> textures = new();

        public void Clear()
        {
            floats.Clear();
            colors.Clear();
            vectors.Clear();
            textures.Clear();
        }

        public void SetFloat(int nameID, float value) => floats[nameID] = value;
        public void SetFloat(string name, float value) => floats[Shader.PropertyToID(name)] = value;
        public void SetInt(int nameID, int value) => floats[nameID] = value;
        public void SetColor(int nameID, Color value) => colors[nameID] = value;
        public void SetColor(string name, Color value) => colors[Shader.PropertyToID(name)] = value;
        public void SetVector(int nameID, Vector4 value) => vectors[nameID] = value;
        public void SetVector(string name, Vector4 value) => vectors[Shader.PropertyToID(name)] = value;
        public void SetTexture(int nameID, Texture value) => textures[nameID] = value;
        public void SetTexture(string name, Texture value) => textures[Shader.PropertyToID(name)] = value;
        public void SetVectorArray(string name, Vector4[] values) { }
        public void SetFloatArray(int nameID, List<float> values) { }

        internal bool TryGetColor(int nameID, out Color value) => colors.TryGetValue(nameID, out value);
        internal bool TryGetVector(int nameID, out Vector4 value) => vectors.TryGetValue(nameID, out value);
        internal bool TryGetTexture(int nameID, out Texture value) => textures.TryGetValue(nameID, out value);
        internal bool TryGetFloat(int nameID, out float value) => floats.TryGetValue(nameID, out value);
    }
}
