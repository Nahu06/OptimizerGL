using System.Runtime.InteropServices;
using RimWorld.Engine;
using UnityEngine;

namespace TMPro
{
    public enum TMP_VertexDataUpdateFlags
    {
        None = 0,
        Colors32 = 1,
        Vertices = 2,
        All = 3
    }

    public struct TMP_CharacterInfo
    {
        public char character;
        public bool isVisible;
        public int vertexIndex;
        public int materialReferenceIndex;
    }

    public struct TMP_MeshInfo
    {
        public Vector3[] vertices;
        public Vector2[] uvs0;
        public Color32[] colors32;
        public int[] triangles;
        public int vertexCount;
    }

    public class TMP_TextInfo
    {
        public int characterCount;
        public TMP_CharacterInfo[] characterInfo;
        public TMP_MeshInfo[] meshInfo;
    }

    public abstract class TMP_Asset : ScriptableObject
    {
        public int hashCode;
        public Material material;
        public int materialHashCode;
    }

    internal static class TmpAtlasBridge
    {
        private static Texture2D atlasTexture;
        private static int uploadedVersion = -1;

        public static Texture2D GetAtlasTexture()
        {
            if (!TmpFontAtlas.TryGetAtlasRgba(out byte[] rgba, out int width, out int height, out int version))
            {
                return null;
            }

            if (atlasTexture is null)
            {
                atlasTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
                {
                    name = "TmpFontAtlas",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
            }

            if (uploadedVersion != version)
            {
                atlasTexture.SetRgbaData(rgba, width, height, TextureFormat.RGBA32);
                atlasTexture.Apply();
                uploadedVersion = version;
            }

            return atlasTexture;
        }
    }

    public class TMP_FontAsset : TMP_Asset
    {
        private static TMP_FontAsset defaultFont;
        private static readonly List<TMP_FontAsset> emptyFallbacks = new();
        private static readonly Lazy<string> supportedCharacters = new(() =>
        {
            var sb = new System.Text.StringBuilder(256);
            for (int i = 32; i <= 126; i++) sb.Append((char)i);
            for (int i = 160; i <= 255; i++) sb.Append((char)i);
            return sb.ToString();
        });

        public int fontIndex;

        public static TMP_FontAsset Default => defaultFont ??= new TMP_FontAsset(2);

        public TMP_FontAsset()
        {
            fontIndex = 2;
        }

        public TMP_FontAsset(int fontIndex)
        {
            this.fontIndex = fontIndex;
        }

        public List<TMP_FontAsset> fallbackFontAssetTable => emptyFallbacks;

        public Texture2D atlasTexture => TmpAtlasBridge.GetAtlasTexture();

        public static string GetCharacters(TMP_FontAsset font)
        {
            return supportedCharacters.Value;
        }
    }

    public abstract class TMP_Text : UnityEngine.UI.MaskableGraphic
    {
        public TMP_FontAsset font { get; set; }
        public string text { get; set; } = string.Empty;
        public float fontSize { get; set; } = 36f;
        public TMP_TextInfo textInfo { get; protected set; }
        public Bounds bounds { get; protected set; }

        public virtual Mesh mesh => null;

        public virtual void ForceMeshUpdate(bool ignoreActiveState = false, bool forceTextReparsing = false)
        {
        }

        public virtual void UpdateVertexData(TMP_VertexDataUpdateFlags flags = TMP_VertexDataUpdateFlags.All)
        {
        }
    }

    public class TextMeshPro : TMP_Text
    {
        private Mesh backingMesh;
        private Material backingMaterial;
        private string layoutText;
        private float layoutFontSize;
        private int layoutFontIndex;
        private int layoutAtlasVersion;
        private Color32 layoutColor;
        private Vector3[] flatVerts;
        private Vector3[] uploadedVerts;

        public override Mesh mesh => backingMesh;
        public Material fontMaterial => backingMaterial;
        private TMP_FontAsset ResolvedFont => font ?? TMP_FontAsset.Default;

        internal void EnsureRenderObjects()
        {
            if ((object)backingMesh == null)
            {
                backingMesh = new Mesh { name = "TextMeshPro Mesh" };
            }

            if ((object)backingMaterial == null)
            {
                backingMaterial = BuildMaterial();
            }

            var filter = GetComponent<MeshFilter>();
            if (filter is not null)
            {
                filter.sharedMesh = backingMesh;
            }

            var renderer = GetComponent<MeshRenderer>();
            if (renderer is not null && (renderer.sharedMaterials is null || renderer.sharedMaterials.Length == 0))
            {
                renderer.sharedMaterials = new[] { backingMaterial };
            }
        }

        private Material BuildMaterial()
        {
            Shader worldTextShader = Shader.Find("WorldText");
            var mat = new Material(worldTextShader)
            {
                name = "TextMeshPro Material",
                renderQueue = 3610
            };
            Texture2D tex = TmpAtlasBridge.GetAtlasTexture();
            if (tex is not null)
            {
                mat.mainTexture = tex;
            }

            return mat;
        }

        private void Awake()
        {
            EnsureRenderObjects();
        }

        private void LateUpdate()
        {
            if (backingMesh is null || backingMaterial is null || gameObject is null || !gameObject.activeInHierarchy)
            {
                return;
            }

            TMP_MeshInfo[] info = textInfo?.meshInfo;
            if (info is null || info.Length == 0 || info[0].vertexCount == 0)
            {
                return;
            }

            if (TmpFontAtlas.AtlasVersion != layoutAtlasVersion)
            {
                RefreshUvs(info[0]);
            }

            Texture2D tex = TmpAtlasBridge.GetAtlasTexture();
            if (tex is not null && !ReferenceEquals(backingMaterial.mainTexture, tex))
            {
                backingMaterial.mainTexture = tex;
            }

            backingMaterial.color = color;
            Graphics.DrawMesh(backingMesh, transform.localToWorldMatrix, backingMaterial, gameObject.layer, null);
        }

        public override void ForceMeshUpdate(bool ignoreActiveState = false, bool forceTextReparsing = false)
        {
            EnsureRenderObjects();
            if (!TryRestoreFlatLayout())
            {
                GenerateTextMesh();
            }
        }

        private bool TryRestoreFlatLayout()
        {
            if (flatVerts is null || layoutText != (text ?? string.Empty) || layoutFontSize != fontSize || layoutFontIndex != ResolvedFont.fontIndex || TmpFontAtlas.AtlasVersion != layoutAtlasVersion)
            {
                return false;
            }

            TMP_MeshInfo[] info = textInfo?.meshInfo;
            if (info is null || info.Length == 0 || info[0].vertices is null || info[0].vertices.Length != flatVerts.Length)
            {
                return false;
            }

            Array.Copy(flatVerts, info[0].vertices, flatVerts.Length);
            Color32 currentColor = color;
            if (!currentColor.Equals(layoutColor) && info[0].colors32 is not null)
            {
                Array.Fill(info[0].colors32, currentColor);
                layoutColor = currentColor;
            }

            return true;
        }

        private void RefreshUvs(TMP_MeshInfo mi)
        {
            layoutAtlasVersion = TmpFontAtlas.AtlasVersion;
            Vector2[] uvs = mi.uvs0;
            TMP_CharacterInfo[] charInfo = textInfo.characterInfo;
            if (backingMesh is null || uvs is null || charInfo is null || uvs.Length != mi.vertexCount)
            {
                return;
            }

            for (int i = 0; i < textInfo.characterCount; i++)
            {
                TMP_CharacterInfo ci = charInfo[i];
                if (ci.isVisible && TmpFontAtlas.TryGetGlyph(layoutFontIndex, ci.character, out var glyph) && glyph.Found)
                {
                    int v = ci.vertexIndex;
                    uvs[v] = new Vector2(glyph.U0, glyph.V1);
                    uvs[v + 1] = new Vector2(glyph.U0, glyph.V0);
                    uvs[v + 2] = new Vector2(glyph.U1, glyph.V0);
                    uvs[v + 3] = new Vector2(glyph.U1, glyph.V1);
                }
            }

            backingMesh.uv = uvs;
        }

        private static Vector3 MinVec3(Vector3 a, Vector3 b)
        {
            return new Vector3(MathF.Min(a.x, b.x), MathF.Min(a.y, b.y), MathF.Min(a.z, b.z));
        }

        private static Vector3 MaxVec3(Vector3 a, Vector3 b)
        {
            return new Vector3(MathF.Max(a.x, b.x), MathF.Max(a.y, b.y), MathF.Max(a.z, b.z));
        }

        private static bool SameVerts(Vector3[] a, Vector3[] b)
        {
            return a is not null && b is not null && MemoryMarshal.AsBytes((ReadOnlySpan<Vector3>)a).SequenceEqual(MemoryMarshal.AsBytes((ReadOnlySpan<Vector3>)b));
        }

        private void RememberUploaded(Vector3[] verts)
        {
            if (uploadedVerts is null || uploadedVerts.Length != verts.Length)
            {
                uploadedVerts = new Vector3[verts.Length];
            }

            Array.Copy(verts, uploadedVerts, verts.Length);
        }

        public override void UpdateVertexData(TMP_VertexDataUpdateFlags flags = TMP_VertexDataUpdateFlags.All)
        {
            if (backingMesh is null || textInfo?.meshInfo is null || textInfo.meshInfo.Length == 0)
            {
                return;
            }

            TMP_MeshInfo mi = textInfo.meshInfo[0];
            if (mi.vertices is not null && mi.vertices.Length != 0 && !SameVerts(mi.vertices, uploadedVerts))
            {
                backingMesh.vertices = mi.vertices;
                backingMesh.RecalculateBounds();
                RememberUploaded(mi.vertices);
            }
        }

        private void GenerateTextMesh()
        {
            textInfo ??= new TMP_TextInfo();
            flatVerts = null;
            string source = text ?? string.Empty;
            int length = source.Length;
            if (textInfo.characterInfo is null || textInfo.characterInfo.Length < length)
            {
                textInfo.characterInfo = new TMP_CharacterInfo[Math.Max(length, 8)];
            }

            if (textInfo.meshInfo is null || textInfo.meshInfo.Length < 1)
            {
                textInfo.meshInfo = new TMP_MeshInfo[1];
            }

            textInfo.characterCount = length;
            int fontIndex = ResolvedFont.fontIndex;
            if (!TmpFontAtlas.TryGetFontMetrics(fontIndex, out var metrics) || !metrics.Found)
            {
                EmitEmpty(source, length);
                return;
            }

            float bakeSize = metrics.BakedPixelSize > 0f ? metrics.BakedPixelSize : 1f;
            float scale = (fontSize <= 0f ? 1f : fontSize) / bakeSize * 0.1f;

            var lineWidths = new List<float>();
            int visibleCount = 0;
            float lineWidth = 0f;
            for (int i = 0; i < length; i++)
            {
                char c = source[i];
                if (c == '\n')
                {
                    lineWidths.Add(lineWidth);
                    lineWidth = 0f;
                }
                else if (TmpFontAtlas.TryGetGlyph(fontIndex, c, out var glyph) && glyph.Found)
                {
                    lineWidth += glyph.AdvanceX * scale;
                    if (glyph.Visible && glyph.X1 > glyph.X0 && glyph.Y1 > glyph.Y0)
                    {
                        visibleCount++;
                    }
                }
            }

            lineWidths.Add(lineWidth);
            int lineCount = lineWidths.Count;
            float lineHeight = (metrics.Ascent - metrics.Descent) * scale;
            float halfHeight = lineHeight * 0.5f;

            var verts = new Vector3[visibleCount * 4];
            var uvs = new Vector2[visibleCount * 4];
            var colors = new Color32[visibleCount * 4];
            var tris = new int[visibleCount * 6];
            Color32 vertColor = color;
            var minB = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            var maxB = new Vector3(float.MinValue, float.MinValue, float.MinValue);
            bool anyBounds = false;

            int quadIndex = 0;
            int lineIdx = 0;
            float penX = -lineWidths[0] * 0.5f;
            float lineCenterY = (lineCount - 1) * 0.5f * lineHeight;

            for (int i = 0; i < length; i++)
            {
                char c = source[i];
                if (c == '\n')
                {
                    textInfo.characterInfo[i] = new TMP_CharacterInfo
                    {
                        character = c,
                        isVisible = false,
                        materialReferenceIndex = 0,
                        vertexIndex = 0
                    };
                    lineIdx++;
                    penX = -lineWidths[lineIdx] * 0.5f;
                    lineCenterY = (lineCount - 1) * 0.5f * lineHeight - lineIdx * lineHeight;
                    continue;
                }

                bool found = TmpFontAtlas.TryGetGlyph(fontIndex, c, out var g) && g.Found;
                bool visible = found && g.Visible && g.X1 > g.X0 && g.Y1 > g.Y0;
                var ci = new TMP_CharacterInfo
                {
                    character = c,
                    isVisible = visible,
                    materialReferenceIndex = 0
                };

                if (visible)
                {
                    int vIdx = quadIndex * 4;
                    ci.vertexIndex = vIdx;
                    float x0 = penX + g.X0 * scale;
                    float x1 = penX + g.X1 * scale;
                    float yTop = (metrics.Ascent - g.Y0) * scale - halfHeight + lineCenterY;
                    float yBot = (metrics.Ascent - g.Y1) * scale - halfHeight + lineCenterY;
                    var p0 = new Vector3(x0, yBot, 0f);
                    var p1 = new Vector3(x0, yTop, 0f);
                    var p2 = new Vector3(x1, yTop, 0f);
                    var p3 = new Vector3(x1, yBot, 0f);
                    verts[vIdx] = p0;
                    verts[vIdx + 1] = p1;
                    verts[vIdx + 2] = p2;
                    verts[vIdx + 3] = p3;
                    uvs[vIdx] = new Vector2(g.U0, g.V1);
                    uvs[vIdx + 1] = new Vector2(g.U0, g.V0);
                    uvs[vIdx + 2] = new Vector2(g.U1, g.V0);
                    uvs[vIdx + 3] = new Vector2(g.U1, g.V1);
                    colors[vIdx] = vertColor;
                    colors[vIdx + 1] = vertColor;
                    colors[vIdx + 2] = vertColor;
                    colors[vIdx + 3] = vertColor;

                    int tIdx = quadIndex * 6;
                    tris[tIdx] = vIdx;
                    tris[tIdx + 1] = vIdx + 1;
                    tris[tIdx + 2] = vIdx + 2;
                    tris[tIdx + 3] = vIdx;
                    tris[tIdx + 4] = vIdx + 2;
                    tris[tIdx + 5] = vIdx + 3;

                    minB = MinVec3(minB, MinVec3(p0, MinVec3(p1, MinVec3(p2, p3))));
                    maxB = MaxVec3(maxB, MaxVec3(p0, MaxVec3(p1, MaxVec3(p2, p3))));
                    anyBounds = true;
                    quadIndex++;
                }

                textInfo.characterInfo[i] = ci;
                if (found)
                {
                    penX += g.AdvanceX * scale;
                }
            }

            textInfo.meshInfo[0] = new TMP_MeshInfo
            {
                vertices = verts,
                uvs0 = uvs,
                colors32 = colors,
                triangles = tris,
                vertexCount = verts.Length
            };
            bounds = anyBounds ? new Bounds((minB + maxB) * 0.5f, maxB - minB) : new Bounds(Vector3.zero, Vector3.zero);
            layoutText = source;
            layoutFontSize = fontSize;
            layoutFontIndex = fontIndex;
            layoutAtlasVersion = TmpFontAtlas.AtlasVersion;
            layoutColor = vertColor;
            flatVerts = (Vector3[])verts.Clone();
            ApplyToMesh();
        }

        private void EmitEmpty(string source, int n)
        {
            for (int i = 0; i < n; i++)
            {
                textInfo.characterInfo[i] = new TMP_CharacterInfo
                {
                    character = source[i],
                    isVisible = false
                };
            }

            textInfo.meshInfo[0] = new TMP_MeshInfo
            {
                vertices = Array.Empty<Vector3>(),
                uvs0 = Array.Empty<Vector2>(),
                colors32 = Array.Empty<Color32>(),
                triangles = Array.Empty<int>(),
                vertexCount = 0
            };
            bounds = new Bounds(Vector3.zero, Vector3.zero);
            backingMesh?.Clear();
            uploadedVerts = null;
        }

        private void ApplyToMesh()
        {
            if (backingMesh is null)
            {
                return;
            }

            TMP_MeshInfo mi = textInfo.meshInfo[0];
            backingMesh.Clear();
            uploadedVerts = null;
            if (mi.vertices is not null && mi.vertices.Length != 0)
            {
                backingMesh.vertices = mi.vertices;
                backingMesh.uv = mi.uvs0;
                backingMesh.triangles = mi.triangles;
                backingMesh.RecalculateBounds();
                RememberUploaded(mi.vertices);
            }
        }
    }
}
