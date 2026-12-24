namespace UnityEngine
{
    public sealed class Mesh : Object
    {
        private List<Vector3> verts = new();
        private List<Vector3> norms = new();
        private List<Vector2> uvs = new();
        private List<float> uv0Z = new();
        private List<Vector2> uv2s = new();
        private List<Color> colList = new();
        private List<Color32> col32List = new();
        private int[] tris = Array.Empty<int>();
        private int[] trisBuffer = Array.Empty<int>();
        private Bounds boundsValue = new Bounds(Vector3.zero, Vector3.zero);

        internal int Version;
        private int packedVersion = -1;
        private float[] packedPositions;
        private float[] packedNormals;
        private float[] packedUvs;
        private float[] packedUvs2;
        private float[] packedColors;
        private int[] packedIndices;

        internal void GetPackedArrays(out float[] positions, out float[] normals, out float[] uvsArray, out float[] uvs2Array, out float[] colors, out int[] indices)
        {
            if (packedVersion == Version && packedPositions is not null)
            {
                positions = packedPositions;
                normals = packedNormals;
                uvsArray = packedUvs;
                uvs2Array = packedUvs2;
                colors = packedColors;
                indices = packedIndices;
                return;
            }

            int count = verts.Count;
            if (packedPositions is null || packedPositions.Length != count * 3) packedPositions = new float[count * 3];
            if (packedNormals is null || packedNormals.Length != count * 3) packedNormals = new float[count * 3];
            if (packedUvs is null || packedUvs.Length != count * 3) packedUvs = new float[count * 3];
            if (packedUvs2 is null || packedUvs2.Length != count * 2) packedUvs2 = new float[count * 2];
            if (packedColors is null || packedColors.Length != count * 4) packedColors = new float[count * 4];
            bool hasNormals = norms.Count == count;
            bool hasColors32 = col32List.Count == count;
            bool hasColors = colList.Count == count;
            for (int i = 0; i < count; i++)
            {
                packedPositions[i * 3] = verts[i].x;
                packedPositions[i * 3 + 1] = verts[i].y;
                packedPositions[i * 3 + 2] = verts[i].z;
                if (hasNormals)
                {
                    packedNormals[i * 3] = norms[i].x;
                    packedNormals[i * 3 + 1] = norms[i].y;
                    packedNormals[i * 3 + 2] = norms[i].z;
                }

                Vector2 uvw = i < uvs.Count ? uvs[i] : Vector2.zero;
                packedUvs[i * 3] = uvw.x;
                packedUvs[i * 3 + 1] = uvw.y;
                packedUvs[i * 3 + 2] = i < uv0Z.Count ? uv0Z[i] : 0f;
                Vector2 uv2 = i < uv2s.Count ? uv2s[i] : Vector2.zero;
                packedUvs2[i * 2] = uv2.x;
                packedUvs2[i * 2 + 1] = uv2.y;
                Color c = Color.white;
                if (hasColors32)
                {
                    c = col32List[i];
                }
                else if (hasColors)
                {
                    c = colList[i];
                }

                packedColors[i * 4] = c.r;
                packedColors[i * 4 + 1] = c.g;
                packedColors[i * 4 + 2] = c.b;
                packedColors[i * 4 + 3] = c.a;
            }

            packedIndices = tris;
            packedVersion = Version;
            positions = packedPositions;
            normals = packedNormals;
            uvsArray = packedUvs;
            uvs2Array = packedUvs2;
            colors = packedColors;
            indices = packedIndices;
        }

        public Mesh()
        {
        }

        public int vertexCount => verts.Count;
        public Vector3[] vertices
        {
            get => verts.ToArray();
            set => SetVertices(value);
        }

        public Vector3[] normals
        {
            get => norms.ToArray();
            set => SetNormals(value);
        }

        public Vector2[] uv
        {
            get => uvs.ToArray();
            set
            {
                uvs = value is null ? new List<Vector2>() : new List<Vector2>(value);
                uv0Z = new List<float>(uvs.Count);
                for (int i = 0; i < uvs.Count; i++)
                {
                    uv0Z.Add(0f);
                }
                Version++;
            }
        }

        public Vector2[] uv2
        {
            get => uv2s.ToArray();
            set
            {
                uv2s = value is null ? new List<Vector2>() : new List<Vector2>(value);
                Version++;
            }
        }

        public int[] triangles
        {
            get => (int[])tris.Clone();
            set
            {
                tris = value is null ? Array.Empty<int>() : (int[])value.Clone();
                Version++;
            }
        }

        public Color32[] colors32
        {
            get => col32List.ToArray();
            set
            {
                col32List = value is null ? new List<Color32>() : new List<Color32>(value);
                Version++;
            }
        }

        public Bounds bounds
        {
            get => boundsValue;
            set => boundsValue = value;
        }

        internal List<Vector3> VerticesList => verts;
        internal List<Vector3> NormalsList => norms;
        internal List<Vector2> UvList => uvs;
        internal List<Color> ColorsList => colList;
        internal List<Color32> Colors32List => col32List;
        internal int[] TrianglesArray => tris;

        public void Clear()
        {
            verts.Clear();
            norms.Clear();
            uvs.Clear();
            uv0Z.Clear();
            uv2s.Clear();
            colList.Clear();
            col32List.Clear();
            tris = Array.Empty<int>();
            Version++;
        }

        public void SetVertices(Vector3[] inVertices)
        {
            verts.Clear();
            if (inVertices is not null) verts.AddRange(inVertices);
            Version++;
        }

        public void SetVertices(List<Vector3> inVertices)
        {
            verts.Clear();
            if (inVertices is not null) verts.AddRange(inVertices);
            Version++;
        }

        public void SetNormals(Vector3[] inNormals)
        {
            norms.Clear();
            if (inNormals is not null) norms.AddRange(inNormals);
            Version++;
        }

        public void SetNormals(List<Vector3> inNormals)
        {
            norms.Clear();
            if (inNormals is not null) norms.AddRange(inNormals);
            Version++;
        }

        public void SetUVs(int channel, List<Vector3> inUvs)
        {
            if (channel == 0)
            {
                uvs.Clear();
                uv0Z.Clear();
                if (inUvs is not null)
                {
                    for (int i = 0; i < inUvs.Count; i++)
                    {
                        Vector3 v = inUvs[i];
                        uvs.Add(new Vector2(v.x, v.y));
                        uv0Z.Add(v.z);
                    }
                }
            }
            else if (channel == 1)
            {
                uv2s.Clear();
                if (inUvs is not null)
                {
                    for (int i = 0; i < inUvs.Count; i++)
                    {
                        Vector3 v = inUvs[i];
                        uv2s.Add(new Vector2(v.x, v.y));
                    }
                }
            }

            Version++;
        }

        public void SetColors(List<Color> inColors)
        {
            colList.Clear();
            if (inColors is not null) colList.AddRange(inColors);
            Version++;
        }

        public void SetColors(List<Color32> inColors)
        {
            col32List.Clear();
            if (inColors is not null) col32List.AddRange(inColors);
            Version++;
        }

        private void SetTrianglesExact(int length, int sourceOffset, int[] source, List<int> sourceList)
        {
            if (length == 0)
            {
                tris = Array.Empty<int>();
                return;
            }

            if (trisBuffer.Length != length)
            {
                trisBuffer = new int[length];
            }

            tris = trisBuffer;
            if (source is not null)
            {
                Array.Copy(source, sourceOffset, tris, 0, length);
            }
            else
            {
                for (int i = 0; i < length; i++)
                {
                    tris[i] = sourceList[i];
                }
            }
        }

        public void SetTriangles(int[] newTriangles, int submesh)
        {
            SetTrianglesExact(newTriangles?.Length ?? 0, 0, newTriangles, null);
            Version++;
        }

        public void SetTriangles(List<int> newTriangles, int submesh)
        {
            SetTrianglesExact(newTriangles?.Count ?? 0, 0, null, newTriangles);
            Version++;
        }

        public void SetTriangles(int[] newTriangles, int trianglesStart, int trianglesLength, int submesh, bool calculateBounds, int baseVertex)
        {
            int length = newTriangles is null ? 0 : Math.Min(trianglesLength, Math.Max(0, newTriangles.Length - trianglesStart));
            SetTrianglesExact(length, trianglesStart, newTriangles, null);
            if (calculateBounds)
            {
                RecalculateBounds();
            }

            Version++;
        }

        public void RecalculateNormals()
        {
            norms.Clear();
            for (int i = 0; i < verts.Count; i++)
            {
                norms.Add(Vector3.zero);
            }
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                int a = tris[i];
                int b = tris[i + 1];
                int c = tris[i + 2];
                if (a < 0 || b < 0 || c < 0 || a >= verts.Count || b >= verts.Count || c >= verts.Count)
                {
                    continue;
                }

                Vector3 n = Vector3.Cross(verts[b] - verts[a], verts[c] - verts[a]).normalized;
                norms[a] += n;
                norms[b] += n;
                norms[c] += n;
            }

            for (int i = 0; i < norms.Count; i++)
            {
                norms[i] = norms[i].normalized;
            }

            Version++;
        }

        public void RecalculateBounds()
        {
            if (verts.Count == 0)
            {
                boundsValue = new Bounds(Vector3.zero, Vector3.zero);
                return;
            }

            Vector3 min = verts[0];
            Vector3 max = verts[0];
            for (int i = 0; i < verts.Count; i++)
            {
                Vector3 v = verts[i];
                min = new Vector3(MathF.Min(min.x, v.x), MathF.Min(min.y, v.y), MathF.Min(min.z, v.z));
                max = new Vector3(MathF.Max(max.x, v.x), MathF.Max(max.y, v.y), MathF.Max(max.z, v.z));
            }

            boundsValue = new Bounds((min + max) * 0.5f, max - min);
        }
    }
}
