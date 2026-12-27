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
        private readonly HashSet<string> keywords = new(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<int, Matrix4x4> matrices = new();
        private readonly Dictionary<int, Vector4[]> vectorArrays = new();
        private readonly Dictionary<int, float[]> floatArrays = new();
        private readonly Dictionary<int, ComputeBuffer> buffers = new();

        private System.Func<Material> deferredFactory;
        private bool queueOverridden;
        private int renderQueueValue = 2000;
        private static readonly System.Collections.Generic.List<Material> deferredRegistry = new();

        internal int StateVersion { get; private set; }

        internal IReadOnlyCollection<string> EnabledKeywords => keywords;

        private void MarkChanged()
        {
            StateVersion++;
        }

        internal string KeywordVariant()
        {
            if (keywords.Count == 0)
            {
                return "";
            }

            string[] sorted = new string[keywords.Count];
            keywords.CopyTo(sorted);
            Array.Sort(sorted, StringComparer.Ordinal);
            return string.Join("+", sorted);
        }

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
                foreach (var pair in real.matrices) matrices.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.vectorArrays) vectorArrays.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.floatArrays) floatArrays.TryAdd(pair.Key, pair.Value);
                foreach (var pair in real.buffers) buffers.TryAdd(pair.Key, pair.Value);
                foreach (string keyword in real.keywords) keywords.Add(keyword);
                MarkChanged();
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
            queueOverridden = source.queueOverridden;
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
            foreach (var pair in source.matrices) matrices[pair.Key] = pair.Value;
            foreach (var pair in source.vectorArrays) vectorArrays[pair.Key] = pair.Value;
            foreach (var pair in source.floatArrays) floatArrays[pair.Key] = pair.Value;
            foreach (var pair in source.buffers) buffers[pair.Key] = pair.Value;
            keywords.Clear();
            foreach (string keyword in source.keywords) keywords.Add(keyword);
            MarkChanged();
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

                MarkChanged();
            }
        }
        private static readonly int MainColorId = Shader.PropertyToID("_Color");

        public Color color
        {
            get => colors.TryGetValue(MainColorId, out var value) ? value : Color.white;
            set
            {
                colors[MainColorId] = value;
                MarkChanged();
            }
        }

        public Texture mainTexture
        {
            get
            {
                ResolveDeferred();
                return textures.TryGetValue(Shader.PropertyToID("_MainTex"), out var tex) ? tex : null;
            }
            set
            {
                textures[Shader.PropertyToID("_MainTex")] = value;
                MarkChanged();
            }
        }

        public int renderQueue
        {
            get => renderQueueValue;
            set
            {
                renderQueueValue = value;
                queueOverridden = true;
                MarkChanged();
            }
        }
        public bool enableInstancing { get; set; }
        public int passCount => 1;

        public Vector2 mainTextureScale
        {
            get => textureScales.TryGetValue(Shader.PropertyToID("_MainTex"), out var v) ? v : Vector2.one;
            set
            {
                textureScales[Shader.PropertyToID("_MainTex")] = value;
                MarkChanged();
            }
        }

        public Vector2 mainTextureOffset
        {
            get => textureOffsets.TryGetValue(Shader.PropertyToID("_MainTex"), out var v) ? v : Vector2.zero;
            set
            {
                textureOffsets[Shader.PropertyToID("_MainTex")] = value;
                MarkChanged();
            }
        }

        public void SetFloat(int nameID, float value)
        {
            floats[nameID] = value;
            MarkChanged();
        }

        public void SetFloat(string name, float value)
        {
            floats[Shader.PropertyToID(name)] = value;
            MarkChanged();
        }

        public void SetInt(int nameID, int value)
        {
            ints[nameID] = value;
            MarkChanged();
        }

        public void SetInt(string name, int value)
        {
            ints[Shader.PropertyToID(name)] = value;
            MarkChanged();
        }

        public void SetColor(int nameID, Color value)
        {
            colors[nameID] = value;
            MarkChanged();
        }

        public void SetColor(string name, Color value)
        {
            colors[Shader.PropertyToID(name)] = value;
            MarkChanged();
        }

        public void SetVector(int nameID, Vector4 value)
        {
            vectors[nameID] = value;
            MarkChanged();
        }

        public void SetVector(string name, Vector4 value)
        {
            vectors[Shader.PropertyToID(name)] = value;
            MarkChanged();
        }

        public void SetTexture(int nameID, Texture value)
        {
            textures[nameID] = value;
            MarkChanged();
        }

        public void SetTexture(string name, Texture value)
        {
            textures[Shader.PropertyToID(name)] = value;
            MarkChanged();
        }

        public void SetTextureOffset(int nameID, Vector2 value)
        {
            textureOffsets[nameID] = value;
            MarkChanged();
        }

        public void SetTextureOffset(string name, Vector2 value)
        {
            textureOffsets[Shader.PropertyToID(name)] = value;
            MarkChanged();
        }

        public void SetMatrix(string name, Matrix4x4 value)
        {
            SetMatrix(Shader.PropertyToID(name), value);
        }

        public void SetMatrix(int nameID, Matrix4x4 value)
        {
            matrices[nameID] = value;
            MarkChanged();
        }

        public Matrix4x4 GetMatrix(int nameID)
        {
            ResolveDeferred();
            return matrices.TryGetValue(nameID, out Matrix4x4 value) ? value : Matrix4x4.identity;
        }

        public Matrix4x4 GetMatrix(string name) => GetMatrix(Shader.PropertyToID(name));

        internal bool TryGetMatrix(int nameID, out Matrix4x4 value)
        {
            ResolveDeferred();
            return matrices.TryGetValue(nameID, out value);
        }

        internal bool TryGetVectorArray(int nameID, out Vector4[] value)
        {
            ResolveDeferred();
            return vectorArrays.TryGetValue(nameID, out value);
        }

        internal bool TryGetFloatArray(int nameID, out float[] value)
        {
            ResolveDeferred();
            return floatArrays.TryGetValue(nameID, out value);
        }

        internal bool TryGetBuffer(int nameID, out ComputeBuffer value)
        {
            ResolveDeferred();
            return buffers.TryGetValue(nameID, out value);
        }

        public void SetBuffer(string name, ComputeBuffer value)
        {
            SetBuffer(Shader.PropertyToID(name), value);
        }

        public void SetBuffer(int nameID, ComputeBuffer value)
        {
            buffers[nameID] = value;
            MarkChanged();
        }

        public ComputeBuffer GetBuffer(int nameID)
        {
            ResolveDeferred();
            return buffers.TryGetValue(nameID, out ComputeBuffer value) ? value : null;
        }

        public ComputeBuffer GetBuffer(string name) => GetBuffer(Shader.PropertyToID(name));

        public void SetVectorArray(string name, Vector4[] values)
        {
            SetVectorArray(Shader.PropertyToID(name), values);
        }

        public void SetVectorArray(int nameID, Vector4[] values)
        {
            vectorArrays[nameID] = values is null ? null : (Vector4[])values.Clone();
            MarkChanged();
        }

        public Vector4[] GetVectorArray(int nameID)
        {
            ResolveDeferred();
            return vectorArrays.TryGetValue(nameID, out Vector4[] value) && value is not null ? (Vector4[])value.Clone() : Array.Empty<Vector4>();
        }

        public Vector4[] GetVectorArray(string name) => GetVectorArray(Shader.PropertyToID(name));

        public void SetFloatArray(int nameID, List<float> values)
        {
            floatArrays[nameID] = values is null ? Array.Empty<float>() : values.ToArray();
            MarkChanged();
        }

        public void SetFloatArray(string name, List<float> values)
        {
            SetFloatArray(Shader.PropertyToID(name), values);
        }

        public void SetFloatArray(string name, float[] values)
        {
            SetFloatArray(Shader.PropertyToID(name), values);
        }

        public void SetFloatArray(int nameID, float[] values)
        {
            floatArrays[nameID] = values is null ? Array.Empty<float>() : (float[])values.Clone();
            MarkChanged();
        }

        public float[] GetFloatArray(int nameID)
        {
            ResolveDeferred();
            return floatArrays.TryGetValue(nameID, out float[] value) && value is not null ? (float[])value.Clone() : Array.Empty<float>();
        }

        public float[] GetFloatArray(string name) => GetFloatArray(Shader.PropertyToID(name));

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
            MarkChanged();
        }

        public void SetTextureScale(string name, Vector2 value)
        {
            SetTextureScale(Shader.PropertyToID(name), value);
        }

        public void EnableKeyword(string keyword)
        {
            if (!string.IsNullOrEmpty(keyword) && keywords.Add(keyword))
            {
                MarkChanged();
            }
        }

        public void DisableKeyword(string keyword)
        {
            if (!string.IsNullOrEmpty(keyword) && keywords.Remove(keyword))
            {
                MarkChanged();
            }
        }

        public bool IsKeywordEnabled(string keyword)
        {
            return !string.IsNullOrEmpty(keyword) && keywords.Contains(keyword);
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
        private readonly Dictionary<int, Matrix4x4> matrices = new();
        private readonly Dictionary<int, Vector4[]> vectorArrays = new();
        private readonly Dictionary<int, float[]> floatArrays = new();
        private readonly Dictionary<int, ComputeBuffer> buffers = new();

        public void Clear()
        {
            floats.Clear();
            colors.Clear();
            vectors.Clear();
            textures.Clear();
            matrices.Clear();
            vectorArrays.Clear();
            floatArrays.Clear();
            buffers.Clear();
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
        public void SetMatrix(int nameID, Matrix4x4 value) => matrices[nameID] = value;
        public void SetMatrix(string name, Matrix4x4 value) => matrices[Shader.PropertyToID(name)] = value;
        public void SetVectorArray(string name, Vector4[] values) => SetVectorArray(Shader.PropertyToID(name), values);
        public void SetVectorArray(int nameID, Vector4[] values) => vectorArrays[nameID] = values is null ? null : (Vector4[])values.Clone();
        public void SetFloatArray(int nameID, List<float> values) => floatArrays[nameID] = values is null ? Array.Empty<float>() : values.ToArray();
        public void SetFloatArray(string name, List<float> values) => SetFloatArray(Shader.PropertyToID(name), values);
        public void SetFloatArray(string name, float[] values) => SetFloatArray(Shader.PropertyToID(name), values);
        public void SetFloatArray(int nameID, float[] values) => floatArrays[nameID] = values is null ? Array.Empty<float>() : (float[])values.Clone();
        public void SetBuffer(string name, ComputeBuffer value) => buffers[Shader.PropertyToID(name)] = value;
        public void SetBuffer(int nameID, ComputeBuffer value) => buffers[nameID] = value;

        internal bool TryGetColor(int nameID, out Color value) => colors.TryGetValue(nameID, out value);
        internal bool TryGetVector(int nameID, out Vector4 value) => vectors.TryGetValue(nameID, out value);
        internal bool TryGetTexture(int nameID, out Texture value) => textures.TryGetValue(nameID, out value);
        internal bool TryGetFloat(int nameID, out float value) => floats.TryGetValue(nameID, out value);
        internal bool TryGetMatrix(int nameID, out Matrix4x4 value) => matrices.TryGetValue(nameID, out value);
        internal bool TryGetVectorArray(int nameID, out Vector4[] value) => vectorArrays.TryGetValue(nameID, out value);
        internal bool TryGetFloatArray(int nameID, out float[] value) => floatArrays.TryGetValue(nameID, out value);
        internal bool TryGetBuffer(int nameID, out ComputeBuffer value) => buffers.TryGetValue(nameID, out value);
    }
}
