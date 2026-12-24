using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using RimWorld.Engine;

namespace UnityEngine
{
    internal static class CameraCapture
    {
        private sealed class DrawCall
        {
            public Mesh Mesh;
            public Matrix4x4 Matrix;
            public Material Material;
        }

        private static readonly List<DrawCall> draws = new();
        private static RenderTexture activeTarget;
        private static Camera activeCamera;
        private static readonly int MaskTexId = Shader.PropertyToID("_MaskTex");
        private static readonly int ColorTwoId = Shader.PropertyToID("_ColorTwo");

        public static bool IsCapturing => activeTarget is not null;

        public static void AddDraw(Mesh mesh, Matrix4x4 matrix, Material material)
        {
            if (activeTarget is null || mesh is null)
            {
                return;
            }

            draws.Add(new DrawCall { Mesh = mesh, Matrix = matrix, Material = material });
        }

        public static void Render(Camera cam, RenderTexture target)
        {
            if (cam is null || target is null)
            {
                return;
            }

            int width = target.width;
            int height = target.height;
            if (width <= 0 || height <= 0)
            {
                return;
            }

            target.Allocate();
            Rect rect = cam.rect;
            int x0 = (int)MathF.Round(rect.x * width);
            int top = (int)MathF.Round((1f - rect.y - rect.height) * height);
            int vw = (int)MathF.Round(rect.width * width);
            int vh = (int)MathF.Round(rect.height * height);
            if (vw <= 0)
            {
                x0 = 0;
                vw = width;
            }

            if (vh <= 0)
            {
                top = 0;
                vh = height;
            }

            if (x0 < 0)
            {
                x0 = 0;
            }

            if (top < 0)
            {
                top = 0;
            }

            if (x0 + vw > width)
            {
                vw = width - x0;
            }

            if (top + vh > height)
            {
                vh = height - top;
            }

            if (vw <= 0 || vh <= 0)
            {
                return;
            }

            long captureStart = PerformanceDiagnostics.BeginTimedOperation();
            ClearRegion(target, x0, top, vw, vh, cam.backgroundColor);
            draws.Clear();
            activeTarget = target;
            activeCamera = cam;
            float oldAspect = cam.aspect;
            cam.aspect = vw / (float)vh;
            try
            {
                InvokePostRender(cam);
            }
            finally
            {
                activeTarget = null;
                activeCamera = null;
            }

            Matrix4x4 viewMatrix = cam.worldToCameraMatrix;
            Matrix4x4 projMatrix = cam.projectionMatrix;
            foreach (DrawCall draw in draws)
            {
                Rasterize(draw, target, x0, top, vw, vh, viewMatrix, projMatrix);
            }

            draws.Clear();
            cam.aspect = oldAspect;
            target.MarkUpdated();
            PerformanceDiagnostics.RecordCameraCapture(captureStart);
        }

        private static void InvokePostRender(Camera cam)
        {
            GameObject gameObject = cam.gameObject;
            if (gameObject is null)
            {
                return;
            }

            foreach (Component component in gameObject.GetComponents<Component>())
            {
                if (component is null)
                {
                    continue;
                }

                MethodInfo method = component.GetType().GetMethod("OnPostRender", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (method is null || method.DeclaringType == typeof(MonoBehaviour) || method.DeclaringType == typeof(Component))
                {
                    continue;
                }

                try
                {
                    method.Invoke(component, null);
                }
                catch (TargetInvocationException exception)
                {
                    Engine.Log.Exception(exception.InnerException ?? exception);
                }
                catch (Exception exception)
                {
                    Engine.Log.Exception(exception);
                }
            }
        }

        private static void ClearRegion(RenderTexture target, int x0, int top, int width, int height, Color color)
        {
            byte r = (byte)(Mathf.Clamp01(color.r) * 255f);
            byte g = (byte)(Mathf.Clamp01(color.g) * 255f);
            byte b = (byte)(Mathf.Clamp01(color.b) * 255f);
            byte a = (byte)(Mathf.Clamp01(color.a) * 255f);
            byte[] pixels = target.CpuPixels;
            int stride = target.width;
            for (int y = top; y < top + height; y++)
            {
                int row = y * stride * 4;
                for (int x = x0; x < x0 + width; x++)
                {
                    int index = row + x * 4;
                    if (index + 3 >= pixels.Length)
                    {
                        continue;
                    }

                    pixels[index] = r;
                    pixels[index + 1] = g;
                    pixels[index + 2] = b;
                    pixels[index + 3] = a;
                }
            }
        }

        private static void Rasterize(DrawCall draw, RenderTexture target, int x0, int top, int vw, int vh, Matrix4x4 viewMatrix, Matrix4x4 projMatrix)
        {
            Mesh mesh = draw.Mesh;
            List<Vector3> verts = mesh.VerticesList;
            int[] tris = mesh.TrianglesArray;
            if (verts.Count == 0 || tris.Length < 3)
            {
                return;
            }

            int count = verts.Count;
            float[] sx = new float[count];
            float[] sy = new float[count];
            float[] sw = new float[count];
            float[] su = new float[count];
            float[] sv = new float[count];
            float[] cr = new float[count];
            float[] cg = new float[count];
            float[] cb = new float[count];
            float[] ca = new float[count];
            List<Vector2> uvs = mesh.UvList;
            bool has32 = mesh.Colors32List.Count == count;
            bool hasColor = mesh.ColorsList.Count == count;
            for (int i = 0; i < count; i++)
            {
                Vector3 world = draw.Matrix.MultiplyPoint3x4(verts[i]);
                Vector3 view = viewMatrix.MultiplyPoint3x4(world);
                float cx = projMatrix.m00 * view.x + projMatrix.m01 * view.y + projMatrix.m02 * view.z + projMatrix.m03;
                float cy = projMatrix.m10 * view.x + projMatrix.m11 * view.y + projMatrix.m12 * view.z + projMatrix.m13;
                float cw = projMatrix.m30 * view.x + projMatrix.m31 * view.y + projMatrix.m32 * view.z + projMatrix.m33;
                if (MathF.Abs(cw) < 1e-6f)
                {
                    cw = 1f;
                }

                float ndcX = cx / cw;
                float ndcY = cy / cw;
                sx[i] = x0 + (ndcX * 0.5f + 0.5f) * vw;
                sy[i] = top + (0.5f - ndcY * 0.5f) * vh;
                sw[i] = cw;
                if (i < uvs.Count)
                {
                    su[i] = uvs[i].x;
                    sv[i] = uvs[i].y;
                }

                if (has32)
                {
                    Color32 c32 = mesh.Colors32List[i];
                    cr[i] = c32.r / 255f;
                    cg[i] = c32.g / 255f;
                    cb[i] = c32.b / 255f;
                    ca[i] = c32.a / 255f;
                }
                else if (hasColor)
                {
                    Color c = mesh.ColorsList[i];
                    cr[i] = c.r;
                    cg[i] = c.g;
                    cb[i] = c.b;
                    ca[i] = c.a;
                }
                else
                {
                    cr[i] = 1f;
                    cg[i] = 1f;
                    cb[i] = 1f;
                    ca[i] = 1f;
                }
            }

            Material material = draw.Material;
            string shaderName = material?.shader?.name ?? "";
            Color matColor = material?.color ?? Color.white;
            Color colorTwo = material?.GetColor(ColorTwoId) ?? Color.white;
            bool complex = shaderName.EndsWith("CutoutComplex", StringComparison.Ordinal) || shaderName.EndsWith("CutoutComplexBlend", StringComparison.Ordinal);
            float cutoff = CutoffFor(shaderName);
            bool transparent = shaderName.EndsWith("Transparent", StringComparison.Ordinal) || shaderName.EndsWith("Mote", StringComparison.Ordinal);
            byte[] texPixels;
            int texW;
            int texH;
            GetTextureData(material?.ResolveMainTexture(), out texPixels, out texW, out texH);
            byte[] maskPixels = null;
            int maskW = 0;
            int maskH = 0;
            if (complex)
            {
                GetTextureData(material?.GetTexture(MaskTexId), out maskPixels, out maskW, out maskH);
            }

            byte[] dst = target.CpuPixels;
            int targetWidth = target.width;
            int right = x0 + vw;
            int bottom = top + vh;
            for (int t = 0; t + 2 < tris.Length; t += 3)
            {
                int i0 = tris[t];
                int i1 = tris[t + 1];
                int i2 = tris[t + 2];
                if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= count || i1 >= count || i2 >= count)
                {
                    continue;
                }

                if (sw[i0] <= 0f || sw[i1] <= 0f || sw[i2] <= 0f)
                {
                    continue;
                }

                float ax = sx[i0], ay = sy[i0];
                float bx = sx[i1], by = sy[i1];
                float cx = sx[i2], cy = sy[i2];
                float minX = MathF.Min(ax, MathF.Min(bx, cx));
                float maxX = MathF.Max(ax, MathF.Max(bx, cx));
                float minY = MathF.Min(ay, MathF.Min(by, cy));
                float maxY = MathF.Max(ay, MathF.Max(by, cy));
                int px0 = Math.Max(x0, (int)MathF.Floor(minX));
                int px1 = Math.Min(right - 1, (int)MathF.Ceiling(maxX));
                int py0 = Math.Max(top, (int)MathF.Floor(minY));
                int py1 = Math.Min(bottom - 1, (int)MathF.Ceiling(maxY));
                if (px0 > px1 || py0 > py1)
                {
                    continue;
                }

                float denom = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy);
                if (MathF.Abs(denom) < 1e-7f)
                {
                    continue;
                }

                float invDenom = 1f / denom;
                for (int py = py0; py <= py1; py++)
                {
                    float fy = py + 0.5f;
                    for (int px = px0; px <= px1; px++)
                    {
                        float fx = px + 0.5f;
                        float b0 = ((by - cy) * (fx - cx) + (cx - bx) * (fy - cy)) * invDenom;
                        float b1 = ((cy - ay) * (fx - cx) + (ax - cx) * (fy - cy)) * invDenom;
                        float b2 = 1f - b0 - b1;
                        if (b0 < -1e-4f || b1 < -1e-4f || b2 < -1e-4f)
                        {
                            continue;
                        }

                        float u = b0 * su[i0] + b1 * su[i1] + b2 * su[i2];
                        float v = b0 * sv[i0] + b1 * sv[i1] + b2 * sv[i2];
                        float vr = b0 * cr[i0] + b1 * cr[i1] + b2 * cr[i2];
                        float vg = b0 * cg[i0] + b1 * cg[i1] + b2 * cg[i2];
                        float vb = b0 * cb[i0] + b1 * cb[i1] + b2 * cb[i2];
                        float va = b0 * ca[i0] + b1 * ca[i1] + b2 * ca[i2];
                        Sample(texPixels, texW, texH, u, v, out float tr, out float tg, out float tb, out float ta);
                        float sr = tr * matColor.r * vr;
                        float sg = tg * matColor.g * vg;
                        float sb = tb * matColor.b * vb;
                        float sa = ta * matColor.a * va;
                        if (complex)
                        {
                            Sample(maskPixels, maskW, maskH, u, v, out float mr, out float mg, out float _, out float ma);
                            float gate = Mathf.Clamp01(ma * 255f);
                            float rp = mr * gate;
                            float gp = mg * gate;
                            float mulR = rp * matColor.r * vr + (1f - rp);
                            float mulG = gp * matColor.g * vg + (1f - gp);
                            float mulB = rp * matColor.b * vb + (1f - rp);
                            sr *= mulR * (gp * colorTwo.r + (1f - gp));
                            sg *= mulG * (gp * colorTwo.g + (1f - gp));
                            sb *= mulB * (gp * colorTwo.b + (1f - gp));
                        }

                        if (!transparent && sa < cutoff)
                        {
                            continue;
                        }

                        if (sa <= 0.0001f)
                        {
                            continue;
                        }

                        sa = Mathf.Clamp01(sa);
                        int di = (py * targetWidth + px) * 4;
                        if (di + 3 >= dst.Length)
                        {
                            continue;
                        }

                        float dr = dst[di] / 255f;
                        float dg = dst[di + 1] / 255f;
                        float db = dst[di + 2] / 255f;
                        float da = dst[di + 3] / 255f;
                        float outA = sa + da * (1f - sa);
                        float outR;
                        float outG;
                        float outB;
                        if (outA <= 0.0001f)
                        {
                            outR = outG = outB = 0f;
                        }
                        else
                        {
                            float invA = 1f / outA;
                            outR = (sr * sa + dr * da * (1f - sa)) * invA;
                            outG = (sg * sa + dg * da * (1f - sa)) * invA;
                            outB = (sb * sa + db * da * (1f - sa)) * invA;
                        }

                        dst[di] = (byte)(Mathf.Clamp01(outR) * 255f);
                        dst[di + 1] = (byte)(Mathf.Clamp01(outG) * 255f);
                        dst[di + 2] = (byte)(Mathf.Clamp01(outB) * 255f);
                        dst[di + 3] = (byte)(Mathf.Clamp01(outA) * 255f);
                    }
                }
            }
        }

        private static float CutoffFor(string shaderName)
        {
            if (shaderName.EndsWith("CutoutHair", StringComparison.Ordinal) || shaderName.EndsWith("CutoutSkin", StringComparison.Ordinal))
            {
                return 0.1f;
            }

            if (shaderName.EndsWith("CutoutPlant", StringComparison.Ordinal) || shaderName.EndsWith("CutoutComplexBlend", StringComparison.Ordinal))
            {
                return 0.35f;
            }

            if (shaderName.EndsWith("CutoutFlying", StringComparison.Ordinal))
            {
                return 0.01f;
            }

            return 0.5f;
        }

        private static void GetTextureData(Texture texture, out byte[] pixels, out int width, out int height)
        {
            if (texture is Texture2D texture2D)
            {
                pixels = texture2D.GetRgbaData();
                width = texture2D.width;
                height = texture2D.height;
                return;
            }

            if (texture is RenderTexture renderTexture)
            {
                pixels = renderTexture.CpuPixels;
                width = renderTexture.width;
                height = renderTexture.height;
                return;
            }

            pixels = null;
            width = 0;
            height = 0;
        }

        private static void Sample(byte[] pixels, int width, int height, float u, float v, out float r, out float g, out float b, out float a)
        {
            if (pixels is null || width <= 0 || height <= 0 || pixels.Length < 4)
            {
                r = g = b = a = 1f;
                return;
            }

            float x = Mathf.Clamp01(u) * width - 0.5f;
            float y = Mathf.Clamp01(1f - v) * height - 0.5f;
            int x0 = (int)MathF.Floor(x);
            int y0 = (int)MathF.Floor(y);
            float fx = x - x0;
            float fy = y - y0;
            int x1 = x0 + 1;
            int y1 = y0 + 1;
            if (x0 < 0) x0 = 0;
            if (x0 >= width) x0 = width - 1;
            if (x1 < 0) x1 = 0;
            if (x1 >= width) x1 = width - 1;
            if (y0 < 0) y0 = 0;
            if (y0 >= height) y0 = height - 1;
            if (y1 < 0) y1 = 0;
            if (y1 >= height) y1 = height - 1;
            int i00 = (y0 * width + x0) * 4;
            int i10 = (y0 * width + x1) * 4;
            int i01 = (y1 * width + x0) * 4;
            int i11 = (y1 * width + x1) * 4;
            float w00 = (1f - fx) * (1f - fy);
            float w10 = fx * (1f - fy);
            float w01 = (1f - fx) * fy;
            float w11 = fx * fy;
            r = (pixels[i00] * w00 + pixels[i10] * w10 + pixels[i01] * w01 + pixels[i11] * w11) / 255f;
            g = (pixels[i00 + 1] * w00 + pixels[i10 + 1] * w10 + pixels[i01 + 1] * w01 + pixels[i11 + 1] * w11) / 255f;
            b = (pixels[i00 + 2] * w00 + pixels[i10 + 2] * w10 + pixels[i01 + 2] * w01 + pixels[i11 + 2] * w11) / 255f;
            a = (pixels[i00 + 3] * w00 + pixels[i10 + 3] * w10 + pixels[i01 + 3] * w01 + pixels[i11 + 3] * w11) / 255f;
        }
    }
}
