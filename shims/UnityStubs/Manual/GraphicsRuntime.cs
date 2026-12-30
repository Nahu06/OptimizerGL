using System.Collections.Generic;
using System.Reflection;
using System.Runtime.Loader;

namespace UnityEngine
{
    public unsafe class Graphics
    {
        private const int MaxMeshInstancesPerDraw = 1023;

        private static readonly bool ShaderFamilyMapEnabled = string.Equals(
            Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_SHADER_FAMILY_MAP"), "on", StringComparison.OrdinalIgnoreCase);

        private static readonly HashSet<string> AdditiveShaderNames = new(StringComparer.OrdinalIgnoreCase)
        {
            "MoteGlow", "MoteGlowPulse", "MoteGlowPulseLow", "MoteGlowPulseLink", "MoteGlowFlicker", "MoteGlowMasked",
            "MoteGlowParentRotation", "MotePawnBodyGlow", "MoteGlowDistorted", "GravshipLensFlare", "MoteMultiplyAddCircular",
            "MoteMultiplyAddCircularGrayscale", "MoteGlowCircularScrolling", "MoteCircularSparks", "MoteGradientScan",
            "MoteSoftScannerGlow", "MoteProximityScannerRadius", "MoteMechGestatorGlow", "MoteSubcoreEncoder", "MoteHeatDiffusion",
            "PsychicRitualCandleMote", "MoteMultiplyAddScroll", "MoteBeam", "MoteIncineratorBeam", "MoteHellfireCannon_Aim",
            "MoteHellfireCannon_Charge", "MoteHellfireCannon_Target", "MoteWater", "BulletShieldPsychic", "EmberGlow",
            "GlowAnimated", "GlowOverlay", "OxygenOverlayIndoors", "PlanetGlow", "Sun", "PawnSilhouetteStencilGlow", "RitualGlow", "RitualGlowSingleRay",
            "RitualOutline", "UnlitAdditive"
        };

        private static readonly int MainTexPropertyId = Shader.PropertyToID("_MainTex");
        private static readonly int ColorPropertyId = Shader.PropertyToID("_Color");
        private static readonly int BlendPropertyId = Shader.PropertyToID("_Blend");
        private static readonly int SeedPropertyId = Shader.PropertyToID("_Seed");
        private static readonly int PlanetSunLightDirectionPropertyId = Shader.PropertyToID("_PlanetSunLightDirection");
        private static readonly int PlanetSunLightEnabledPropertyId = Shader.PropertyToID("_PlanetSunLightEnabled");
        private static readonly int BackgroundModeEnabledPropertyId = Shader.PropertyToID("_BackgroundModeEnabled");
        private static readonly int MainTexSTPropertyId = Shader.PropertyToID("_MainTex_ST");
        private static readonly int MainTexScalePropertyId = Shader.PropertyToID("_Main_TexScale");
        private static readonly int MainTexOffsetPropertyId = Shader.PropertyToID("_Main_TexOffset");
        private static readonly int Color2PropertyId = Shader.PropertyToID("_Color2");
        private static readonly int ColorTwoPropertyId = Shader.PropertyToID("_ColorTwo");
        private static readonly int AgeSecsPropertyId = Shader.PropertyToID("_AgeSecs");
        private static readonly int SwimIntensityPropertyId = Shader.PropertyToID("_SwimIntensity");
        private static readonly int IntervalPropertyId = Shader.PropertyToID("_Interval");
        private static readonly int SwimFrequencyPropertyId = Shader.PropertyToID("_SwimFrequency");
        private static readonly int SwimSpeedPropertyId = Shader.PropertyToID("_SwimSpeed");
        private static readonly int PulseMinPropertyId = Shader.PropertyToID("_PulseMin");
        private static readonly int PulseMaxPropertyId = Shader.PropertyToID("_PulseMax");
        private static readonly int MinOpacityPropertyId = Shader.PropertyToID("_MinOpacity");
        private static readonly int MaxOpacityPropertyId = Shader.PropertyToID("_MaxOpacity");
        private static readonly int FlickerSpeedPropertyId = Shader.PropertyToID("_FlickerSpeed");
        private static readonly int UnmaskedContributionPropertyId = Shader.PropertyToID("_UnmaskedContribution");
        private static readonly int GameSecondsPropertyId = Shader.PropertyToID("_GameSeconds");
        private static readonly int GameTimePropertyId = Shader.PropertyToID("_GameTime");
        private static readonly int SwayHeadPropertyId = Shader.PropertyToID("_SwayHead");
        private static readonly int MainCameraScreenParamsPropertyId = Shader.PropertyToID("_MainCameraScreenParams");
        private static readonly int WaterCastVectSunPropertyId = Shader.PropertyToID("_WaterCastVectSun");
        private static readonly int WaterCastVectMoonPropertyId = Shader.PropertyToID("_WaterCastVectMoon");
        private static readonly int BurnColorPropertyId = Shader.PropertyToID("_BurnColor");
        private static readonly int BurnScalePropertyId = Shader.PropertyToID("_BurnScale");
        private static readonly int ScrollSpeedPropertyId = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int FallColorSourcePropertyId = Shader.PropertyToID("_FallColorSource");
        private static readonly int FallTransitionRangePropertyId = Shader.PropertyToID("_FallTransitionRange");
        private static readonly int FallSrcPropertyId = Shader.PropertyToID("_FallSrc");
        private static readonly int FallDstPropertyId = Shader.PropertyToID("_FallDst");
        private static readonly int FallRangePropertyId = Shader.PropertyToID("_FallRange");
        private static readonly int FallBehaviorEnabledPropertyId = Shader.PropertyToID("_FallBehaviorEnabled");
        private static readonly int FallIntensityPropertyId = Shader.PropertyToID("_FallIntensity");
        private static readonly int FallGlobalControlsPropertyId = Shader.PropertyToID("_FallGlobalControls");
        private static readonly int DayPercentPropertyId = Shader.PropertyToID("_DayPercent");
        private static readonly int LightsourceShineSizeReductionPropertyId = Shader.PropertyToID("_LightsourceShineSizeReduction");
        private static readonly int LightsourceShineIntensityPropertyId = Shader.PropertyToID("_LightsourceShineIntensity");
        private static readonly int PollutedTexPropertyId = Shader.PropertyToID("_PollutedTex");
        private static readonly int WaterOutputTexPropertyId = Shader.PropertyToID("_WaterOutputTex");
        private static readonly int RippleTexPropertyId = Shader.PropertyToID("_RippleTex");
        private static readonly int WaterOffsetTexPropertyId = Shader.PropertyToID("_WaterOffsetTex");
        private static readonly int MapSizePropertyId = Shader.PropertyToID("_MapSize");
        private static readonly int WaterDepthIntensityPropertyId = Shader.PropertyToID("_WaterDepthIntensity");
        private static readonly int WaterRippleDensityPropertyId = Shader.PropertyToID("_WaterRippleDensity");
        private static readonly int UseWaterOffsetPropertyId = Shader.PropertyToID("_UseWaterOffset");
        private static readonly int WaterReflectionTexPropertyId = Shader.PropertyToID("_WaterReflectionTex");
        private static readonly int BurnTexPropertyId = Shader.PropertyToID("_BurnTex");
        private static readonly int FallColorDestinationPropertyId = Shader.PropertyToID("_FallColorDestination");
        private static readonly int MacroTexPropertyId = Shader.PropertyToID("_MacroTex");
        private static readonly int NoiseTexPropertyId = Shader.PropertyToID("_NoiseTex");
        private static readonly int AlphaAddTexPropertyId = Shader.PropertyToID("_AlphaAddTex");
        private static readonly int CastVectPropertyId = Shader.PropertyToID("_CastVect");
        private static readonly int MaskTexPropertyId = Shader.PropertyToID("_MaskTex");
        private static readonly int SecondaryTexPropertyId = Shader.PropertyToID("_SecondaryTex");
        private static readonly int CloudTexPropertyId = Shader.PropertyToID("_CloudTex");
        private static readonly int SunsetColorRampPropertyId = Shader.PropertyToID("_SunsetColorRamp");
        private static readonly int DetailTexPropertyId = Shader.PropertyToID("_DetailTex");
        private static readonly int AlphaPropertyId = Shader.PropertyToID("_Alpha");
        private static readonly int FinalOpacityMultPropertyId = Shader.PropertyToID("_FinalOpacityMult");

        private struct MaterialDrawInfoEntry
        {
            public Shader Shader;
            public Texture MainTexture;
            public string MaterialName;
            public int Mode;
            public int Additive;
            public float AlphaCutoff;
            public bool DepthTest;
            public bool DepthWrite;
            public byte CullMode;
            public bool FlipTextureST;
            public IReadOnlyDictionary<string, byte> TextureWrapOverrides;
            public string KeywordVariant;
            public int StateVersion;
        }

        private static readonly Dictionary<Material, MaterialDrawInfoEntry> materialDrawCache = new();

        private static Camera cachedViewProjCamera;
        private static Matrix4x4 cachedViewProjWorldToCamera;
        private static Matrix4x4 cachedViewProjProjection;
        private static Matrix4x4 cachedViewProjResult;
        private static bool hasCachedViewProj;
        private static float lastMapCameraOrthoSize = -1f;
        private static int mapCameraProbeCountdown;

        public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer)
        {
            Enqueue(mesh, matrix, material, null, 0, null, layer);
        }

        public static void DrawMesh(Mesh mesh, Vector3 position, Quaternion rotation, Material material, int layer)
        {
            Enqueue(mesh, Matrix4x4.TRS(position, rotation, Vector3.one), material, null, 0, null, layer);
        }

        public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer, Camera camera, int submeshIndex, MaterialPropertyBlock properties)
        {
            Enqueue(mesh, matrix, material, camera, submeshIndex, properties, layer);
        }

        public static void DrawMesh(Mesh mesh, Vector3 position, Quaternion rotation, Material material, int layer, Camera camera, int submeshIndex, MaterialPropertyBlock properties)
        {
            Enqueue(mesh, Matrix4x4.TRS(position, rotation, Vector3.one), material, camera, submeshIndex, properties, layer);
        }

        public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer, Camera camera, int submeshIndex)
        {
            Enqueue(mesh, matrix, material, camera, submeshIndex, null, layer);
        }

        public static void DrawMesh(Mesh mesh, Vector3 position, Quaternion rotation, Material material, int layer, Camera camera, int submeshIndex)
        {
            Enqueue(mesh, Matrix4x4.TRS(position, rotation, Vector3.one), material, camera, submeshIndex, null, layer);
        }

        public static void DrawMesh(Mesh mesh, Matrix4x4 matrix, Material material, int layer, Camera camera)
        {
            Enqueue(mesh, matrix, material, camera, 0, null, layer);
        }

        public static void DrawMeshNow(Mesh mesh, Vector3 position, Quaternion rotation)
        {
            DrawMeshNow(mesh, Matrix4x4.TRS(position, rotation, Vector3.one));
        }

        public static void DrawMeshNow(Mesh mesh, Matrix4x4 matrix)
        {
            if (CameraCapture.IsCapturing)
            {
                CameraCapture.AddDraw(mesh, matrix, Material.CurrentPassMaterial);
                return;
            }

            Enqueue(mesh, matrix, Material.CurrentPassMaterial, null, 0, null);
        }

        public static void DrawMeshInstanced(Mesh mesh, int submeshIndex, Material material, Matrix4x4[] matrices, int count, MaterialPropertyBlock properties, Rendering.ShadowCastingMode castShadows, bool receiveShadows, int layer)
        {
            if (matrices is null)
            {
                return;
            }

            EnqueueInstanced(mesh, submeshIndex, material, matrices, Math.Min(count, matrices.Length), properties, layer);
        }

        public static void DrawMeshInstanced(Mesh mesh, int submeshIndex, Material material, List<Matrix4x4> matrices)
        {
            DrawMeshInstanced(mesh, submeshIndex, material, matrices, null);
        }

        public static void DrawMeshInstanced(Mesh mesh, int submeshIndex, Material material, List<Matrix4x4> matrices, MaterialPropertyBlock properties)
        {
            if (matrices is null)
            {
                return;
            }

            EnqueueInstanced(mesh, submeshIndex, material, matrices, matrices.Count, properties, 0);
        }

        private static void EnqueueInstanced(Mesh mesh, int submeshIndex, Material material, IReadOnlyList<Matrix4x4> matrices, int count, MaterialPropertyBlock properties, int layer)
        {
            if (mesh is null || matrices is null || count <= 0)
            {
                return;
            }

            int limit = Math.Min(count, matrices.Count);
            if (material?.enableInstancing != true)
            {
                for (int i = 0; i < limit; i++)
                {
                    Enqueue(mesh, matrices[i], material, null, submeshIndex, properties, layer);
                }

                return;
            }

            for (int offset = 0; offset < limit; offset += MaxMeshInstancesPerDraw)
            {
                int batchCount = Math.Min(MaxMeshInstancesPerDraw, limit - offset);
                var instanceModels = new float[batchCount * 16];
                for (int i = 0; i < batchCount; i++)
                {
                    Matrix4x4 matrix = matrices[offset + i];
                    int start = i * 16;
                    instanceModels[start] = matrix.m00;
                    instanceModels[start + 1] = matrix.m10;
                    instanceModels[start + 2] = matrix.m20;
                    instanceModels[start + 3] = matrix.m30;
                    instanceModels[start + 4] = matrix.m01;
                    instanceModels[start + 5] = matrix.m11;
                    instanceModels[start + 6] = matrix.m21;
                    instanceModels[start + 7] = matrix.m31;
                    instanceModels[start + 8] = matrix.m02;
                    instanceModels[start + 9] = matrix.m12;
                    instanceModels[start + 10] = matrix.m22;
                    instanceModels[start + 11] = matrix.m32;
                    instanceModels[start + 12] = matrix.m03;
                    instanceModels[start + 13] = matrix.m13;
                    instanceModels[start + 14] = matrix.m23;
                    instanceModels[start + 15] = matrix.m33;
                }

                Enqueue(mesh, matrices[offset], material, null, submeshIndex, properties, layer, instanceModels, batchCount);
            }
        }

        public static void Blit(Texture source, RenderTexture dest)
        {
            if (dest is not null)
            {
                dest.BlitFrom(source);
            }
        }

        public static void Blit(Texture source, RenderTexture dest, Material mat)
        {
            Blit(source, dest);
        }

        public static void Blit(Texture source, RenderTexture dest, Material mat, int pass)
        {
            Blit(source, dest);
        }

        public static void BlitMultiTap(Texture source, RenderTexture dest, Material mat, Vector2[] offsets)
        {
            Blit(source, dest);
        }

        public static void CopyTexture(Texture src, int srcElement, int srcMip, int srcX, int srcY, int srcWidth, int srcHeight, Texture dst, int dstElement, int dstMip, int dstX, int dstY)
        {
            if (dst is RenderTexture renderTexture)
            {
                renderTexture.BlitFrom(src);
                return;
            }

            if (src is RenderTexture srcRenderTexture && dst is Texture2D dstTexture && srcWidth > 0 && srcHeight > 0)
            {
                if (srcRenderTexture.GpuBaked && !RimWorld.Engine.Engine.Headless
                    && !string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_GPU_ATLAS"), "off", StringComparison.OrdinalIgnoreCase))
                {
                    dstTexture.SetAliasData(srcRenderTexture.width, srcRenderTexture.height, srcRenderTexture.GetHashCode());
                    dstTexture.Apply();
                    srcRenderTexture.ReleaseCpuMemory();
                    return;
                }

                srcRenderTexture.Allocate();
                byte[] cropped = new byte[srcWidth * srcHeight * 4];
                for (int y = 0; y < srcHeight; y++)
                {
                    int sy = srcY + y;
                    if (sy < 0 || sy >= srcRenderTexture.height)
                    {
                        continue;
                    }

                    for (int x = 0; x < srcWidth; x++)
                    {
                        int sx = srcX + x;
                        if (sx < 0 || sx >= srcRenderTexture.width)
                        {
                            continue;
                        }

                        int si = (sy * srcRenderTexture.width + sx) * 4;
                        int di = (y * srcWidth + x) * 4;
                        if (si + 3 >= srcRenderTexture.CpuPixels.Length)
                        {
                            continue;
                        }

                        cropped[di] = srcRenderTexture.CpuPixels[si];
                        cropped[di + 1] = srcRenderTexture.CpuPixels[si + 1];
                        cropped[di + 2] = srcRenderTexture.CpuPixels[si + 2];
                        cropped[di + 3] = srcRenderTexture.CpuPixels[si + 3];
                    }
                }

                dstTexture.SetRgbaData(cropped, srcWidth, srcHeight, TextureFormat.RGBA32);
                dstTexture.Apply();
            }
        }

        public static void CopyTexture(Texture src, int srcElement, int srcMip, Texture dst, int dstElement, int dstMip)
        {
            CopyTexture(src, srcElement, srcMip, 0, 0, src.width, src.height, dst, dstElement, dstMip, 0, 0);
        }

        public static void DrawTexture(Rect screenRect, Texture texture, Rect sourceRect, int leftBorder, int rightBorder, int topBorder, int bottomBorder, Color color, Material mat)
        {
            DrawTextureInternal(screenRect, texture, sourceRect, color, mat);
        }

        public static void DrawTexture(Rect screenRect, Texture texture, Rect sourceRect, int leftBorder, int rightBorder, int topBorder, int bottomBorder, Material mat, int pass)
        {
            DrawTextureInternal(screenRect, texture, sourceRect, Color.white, mat);
        }

        public static void SetRenderTarget(RenderTexture rt)
        {
            RenderTexture.active = rt;
        }

        public static void SetRandomWriteTarget(int index, ComputeBuffer uav)
        {
        }

        public static void ClearRandomWriteTargets()
        {
        }

        public static void DrawProceduralIndirectNow(MeshTopology topology, ComputeBuffer bufferWithArgs, int argsOffset)
        {
        }

        private static void DrawTextureInternal(Rect screenRect, Texture texture, Rect sourceRect, Color color, Material mat)
        {
            if (texture is null)
            {
                return;
            }

            float u0 = sourceRect.x;
            float v0 = sourceRect.y;
            float u1 = sourceRect.x + sourceRect.width;
            float v1 = sourceRect.y + sourceRect.height;
            if (u1 > 1f || v1 > 1f)
            {
                int w = Math.Max(1, texture.width);
                int h = Math.Max(1, texture.height);
                u0 /= w;
                v0 /= h;
                u1 /= w;
                v1 /= h;
            }

            if (RenderTexture.active is RenderTexture target && texture is Texture2D sourceTexture)
            {
                // No heredar un bake anterior si este draw no fue confirmado.
                target.GpuBaked = false;
                if (!RimWorld.Engine.Engine.Headless
                    && !string.Equals(Environment.GetEnvironmentVariable("RIMWORLD_OPENGL_GPU_ATLAS"), "off", StringComparison.OrdinalIgnoreCase))
                {
                    int gpuDstX = Mathf.RoundToInt(screenRect.x);
                    int gpuDstY = Mathf.RoundToInt(screenRect.y);
                    int gpuDstW = Mathf.RoundToInt(screenRect.width);
                    int gpuDstH = Mathf.RoundToInt(screenRect.height);
                    if (gpuDstW > 0 && gpuDstH > 0 && target.width > 0 && target.height > 0)
                    {
                        try
                        {
                            bool blitted = RimWorld.Engine.Engine.Graphics.BlitToRenderTargetAndWait(target.GetHashCode(), GUI.Hash(sourceTexture),
                                gpuDstX, gpuDstY, gpuDstW, gpuDstH, u0, v0, u1, v1, GUI.Pack(color));
                            if (blitted)
                            {
                                target.GpuBaked = true;
                                return;
                            }
                        }
                        catch (Exception exception)
                        {
                            RimWorld.Engine.Engine.Log.Exception(exception);
                        }

                        // False o una excepción deben caer al fallback CPU, no
                        // dejar una textura marcada como bake GPU válida.
                        target.GpuBaked = false;
                    }
                }

                byte[] srcPixels = sourceTexture.GetRgbaData();
                if (srcPixels is not null && sourceTexture.width > 0 && sourceTexture.height > 0)
                {
                    target.Allocate();
                    int dstX = Mathf.RoundToInt(screenRect.x);
                    int dstY = Mathf.RoundToInt(screenRect.y);
                    int dstW = Mathf.RoundToInt(screenRect.width);
                    int dstH = Mathf.RoundToInt(screenRect.height);
                    byte tintR = (byte)(Mathf.Clamp01(color.r) * 255f);
                    byte tintG = (byte)(Mathf.Clamp01(color.g) * 255f);
                    byte tintB = (byte)(Mathf.Clamp01(color.b) * 255f);
                    byte tintA = (byte)(Mathf.Clamp01(color.a) * 255f);
                    for (int y = 0; y < dstH; y++)
                    {
                        int ty = dstY + y;
                        if (ty < 0 || ty >= target.height)
                        {
                            continue;
                        }

                        float v = v0 + (v1 - v0) * (dstH <= 0 ? 0f : y / (float)dstH);
                        int sy = Mathf.Clamp(Mathf.FloorToInt(v * sourceTexture.height), 0, sourceTexture.height - 1);
                        for (int x = 0; x < dstW; x++)
                        {
                            int tx = dstX + x;
                            if (tx < 0 || tx >= target.width)
                            {
                                continue;
                            }

                            float u = u0 + (u1 - u0) * (dstW <= 0 ? 0f : x / (float)dstW);
                            int sx = Mathf.Clamp(Mathf.FloorToInt(u * sourceTexture.width), 0, sourceTexture.width - 1);
                            int si = (sy * sourceTexture.width + sx) * 4;
                            int di = (ty * target.width + tx) * 4;
                            if (si + 3 >= srcPixels.Length || di + 3 >= target.CpuPixels.Length)
                            {
                                continue;
                            }

                            target.CpuPixels[di] = (byte)(srcPixels[si] * tintR / 255);
                            target.CpuPixels[di + 1] = (byte)(srcPixels[si + 1] * tintG / 255);
                            target.CpuPixels[di + 2] = (byte)(srcPixels[si + 2] * tintB / 255);
                            target.CpuPixels[di + 3] = (byte)(srcPixels[si + 3] * tintA / 255);
                        }
                    }

                    return;
                }
            }

            if (Event.current is not null && Event.current.type != EventType.Repaint)
            {
                return;
            }

            if (screenRect.width <= 0f || screenRect.height <= 0f)
            {
                return;
            }

            if (mat is not null && (mat.shader is null || !mat.shader.SupportsMask))
            {
                color = new Color(color.r * 2f, color.g * 2f, color.b * 2f, color.a * 2f);
            }

            string uiShader = Shader.ShortName(mat?.shader?.name);
            int uiMode = string.Equals(uiShader, "GrayscaleGUI", StringComparison.OrdinalIgnoreCase) ? 1
                : string.Equals(uiShader, "CutoutComplexUI", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
            int maskTexture = GUI.Hash(mat?.GetTexture(MaskTexPropertyId));
            uint matColor = GUI.Pack(mat?.color ?? Color.white);
            uint colorTwo = GUI.Pack(ResolveColor(mat, null, Color2PropertyId, ColorTwoPropertyId));
            uint rgba = GUI.Pack(color);
            float vTop = 1f - v1;
            float vBottom = 1f - v0;
            Vector2 cp0 = GUIUtility.GUIToScreenPoint(new Vector2(screenRect.x, screenRect.y));
            Vector2 cp1 = GUIUtility.GUIToScreenPoint(new Vector2(screenRect.xMax, screenRect.y));
            Vector2 cp2 = GUIUtility.GUIToScreenPoint(new Vector2(screenRect.xMax, screenRect.yMax));
            Vector2 cp3 = GUIUtility.GUIToScreenPoint(new Vector2(screenRect.x, screenRect.yMax));
            RimWorld.Engine.Engine.Graphics.DrawUiQuad(
                GUI.Hash(texture), maskTexture, uiMode, cp0.x, cp0.y, cp1.x, cp1.y, cp2.x, cp2.y, cp3.x, cp3.y, u0, vTop, u1, vBottom, rgba, matColor, colorTwo);
        }

        private static Type cachedWorldCameraManagerType;
        private static Type cachedWorldRendererUtilityType;
        private static PropertyInfo cachedWorldSelectedProperty;
        private static PropertyInfo cachedWorldCameraProperty;
        private static PropertyInfo cachedWorldSkyboxCameraProperty;
        private static bool fallbackTypesLoaded;
        private static bool plantWindSwayLookupAttempted;
        private static Func<bool> cachedPlantWindSwayGetter;

        private static void EnsureWorldCameraTypes()
        {
            if (fallbackTypesLoaded)
            {
                return;
            }

            fallbackTypesLoaded = true;
            try
            {
                var context = AssemblyLoadContext.GetLoadContext(typeof(Object).Assembly);
                if (context is not null)
                {
                    foreach (var candidate in context.Assemblies)
                    {
                        cachedWorldCameraManagerType ??= candidate.GetType("RimWorld.Planet.WorldCameraManager");
                        cachedWorldRendererUtilityType ??= candidate.GetType("RimWorld.Planet.WorldRendererUtility");
                    }
                }

                cachedWorldSelectedProperty = cachedWorldRendererUtilityType?.GetProperty("WorldSelected");
                cachedWorldSkyboxCameraProperty = cachedWorldCameraManagerType?.GetProperty("WorldSkyboxCamera");
                cachedWorldCameraProperty = cachedWorldCameraManagerType?.GetProperty("WorldCamera");
            }
            catch
            {
            }
        }

        private static bool PlantWindSwayEnabled()
        {
            if (!plantWindSwayLookupAttempted)
            {
                plantWindSwayLookupAttempted = true;
                try
                {
                    var context = AssemblyLoadContext.GetLoadContext(typeof(Object).Assembly);
                    if (context is not null)
                    {
                        foreach (var candidate in context.Assemblies)
                        {
                            Type prefsType = candidate.GetType("Verse.Prefs");
                            var getter = prefsType?.GetProperty("PlantWindSway")?.GetMethod;
                            if (getter is not null)
                            {
                                cachedPlantWindSwayGetter = (Func<bool>)getter.CreateDelegate(typeof(Func<bool>));
                                break;
                            }
                        }
                    }
                }
                catch
                {
                    cachedPlantWindSwayGetter = null;
                }
            }

            try
            {
                return cachedPlantWindSwayGetter?.Invoke() ?? true;
            }
            catch
            {
                return true;
            }
        }

        private static Camera ResolveFallbackCamera(Material material, out int cameraPass, int layer = 0)
        {
            cameraPass = 2;
            bool worldSelected = false;
            try
            {
                EnsureWorldCameraTypes();
                worldSelected = cachedWorldSelectedProperty?.GetValue(null) is true;
                if (worldSelected)
                {
                    string shaderShort = Shader.ShortName(material?.shader?.name);
                    int queue = material?.renderQueue ?? 2000;
                    if (queue < 2000 && (string.Equals(shaderShort, "Stars", StringComparison.OrdinalIgnoreCase) || string.Equals(shaderShort, "Sun", StringComparison.OrdinalIgnoreCase)))
                    {
                        var skyboxCamera = cachedWorldSkyboxCameraProperty?.GetValue(null) as Camera;
                        if (skyboxCamera is not null)
                        {
                            cameraPass = 0;
                            return skyboxCamera;
                        }
                    }

                    var worldCamera = cachedWorldCameraProperty?.GetValue(null) as Camera;
                    if (worldCamera is not null)
                    {
                        cameraPass = 1;
                        return worldCamera;
                    }
                }
            }
            catch
            {
            }

            if (!worldSelected && (layer == LayerMask.NameToLayer("WorldText") || string.Equals(Shader.ShortName(material?.shader?.name), "WorldText", StringComparison.OrdinalIgnoreCase)))
            {
                return null;
            }

            return Camera.main;
        }

        private static byte CullModeFor(Shader shader)
        {
            return shader?.CullModeName switch
            {
                "None" => RimWorld.Engine.MeshDrawItem.CullNone,
                "Front" => RimWorld.Engine.MeshDrawItem.CullFront,
                _ => RimWorld.Engine.MeshDrawItem.CullBack
            };
        }

        private static MaterialDrawInfoEntry MaterialDrawInfo(Material material)
        {
            Shader shader = material?.shader;
            Texture mainTexture = material?.ResolveMainTexture();
            string materialName = material?.name ?? "";
            if (material is not null
                && materialDrawCache.TryGetValue(material, out MaterialDrawInfoEntry cached)
                && ReferenceEquals(cached.Shader, shader)
                && ReferenceEquals(cached.MainTexture, mainTexture)
                && string.Equals(cached.MaterialName, materialName, StringComparison.Ordinal)
                && cached.StateVersion == material.StateVersion)
            {
                return cached;
            }

            int mode = ComputeTerrainModeFor(material, mainTexture);
            MaterialDrawInfoEntry entry = new()
            {
                Shader = shader,
                MainTexture = mainTexture,
                MaterialName = materialName,
                Mode = mode,
                Additive = AdditiveModeFor(material),
                AlphaCutoff = AlphaCutoffFor(material, mode),
                DepthTest = shader?.DepthTestEnabled ?? true,
                DepthWrite = shader?.DepthWriteEnabled ?? true,
                CullMode = CullModeFor(shader),
                FlipTextureST = shader?.FlipTextureST ?? true,
                TextureWrapOverrides = shader?.TextureWrapOverrides,
                KeywordVariant = material?.KeywordVariant() ?? string.Empty,
                StateVersion = material?.StateVersion ?? 0
            };
            if (material is not null)
            {
                materialDrawCache[material] = entry;
            }

            return entry;
        }

        private static Matrix4x4 ResolveMatrix(Material material, MaterialPropertyBlock properties, string name, Matrix4x4 fallback, out bool overridden)
        {
            int id = Shader.PropertyToID(name);
            if (properties is not null && properties.TryGetMatrix(id, out Matrix4x4 propertyValue))
            {
                overridden = true;
                return propertyValue;
            }

            if (material is not null && material.TryGetMatrix(id, out Matrix4x4 materialValue))
            {
                overridden = true;
                return materialValue;
            }

            if (Shader.HasGlobalMatrix(id))
            {
                overridden = true;
                return Shader.GetGlobalMatrix(id);
            }

            overridden = false;
            return fallback;
        }

        private static bool SameMatrix(Matrix4x4 left, Matrix4x4 right)
        {
            return left.m00 == right.m00 && left.m01 == right.m01 && left.m02 == right.m02 && left.m03 == right.m03
                && left.m10 == right.m10 && left.m11 == right.m11 && left.m12 == right.m12 && left.m13 == right.m13
                && left.m20 == right.m20 && left.m21 == right.m21 && left.m22 == right.m22 && left.m23 == right.m23
                && left.m30 == right.m30 && left.m31 == right.m31 && left.m32 == right.m32 && left.m33 == right.m33;
        }

        private static int ComputeTerrainModeFor(Material material, Texture mainTexture)
        {
            string rawShaderName = material?.shader?.name ?? "";
            string shaderName = Shader.ShortName(rawShaderName);
            string materialName = material?.name ?? "";
            string mainName = mainTexture?.name ?? "";

            if (shaderName.Equals("Stars", StringComparison.OrdinalIgnoreCase))
            {
                return 54;
            }

            if (shaderName.Equals("Sun", StringComparison.OrdinalIgnoreCase))
            {
                return 55;
            }

            if (shaderName.Equals("PlanetGlow", StringComparison.OrdinalIgnoreCase))
            {
                return 56;
            }

            if (shaderName.Equals("WorldText", StringComparison.OrdinalIgnoreCase))
            {
                return 40;
            }

            if (shaderName.Equals("Mote", StringComparison.OrdinalIgnoreCase))
            {
                return 41;
            }

            if (shaderName.Equals("FishShadow", StringComparison.OrdinalIgnoreCase))
            {
                return 58;
            }

            if (shaderName.Equals("MoteGlow", StringComparison.OrdinalIgnoreCase))
            {
                return 42;
            }

            if (shaderName.Equals("MotePulse", StringComparison.OrdinalIgnoreCase))
            {
                return 43;
            }

            if (shaderName.Equals("MoteGlowPulse", StringComparison.OrdinalIgnoreCase))
            {
                return 44;
            }

            if (shaderName.Equals("MoteGlowPulseLow", StringComparison.OrdinalIgnoreCase))
            {
                return 45;
            }

            if (shaderName.Equals("MoteGlowFlicker", StringComparison.OrdinalIgnoreCase))
            {
                return 46;
            }

            if (shaderName.Equals("MoteGlowMasked", StringComparison.OrdinalIgnoreCase))
            {
                return 47;
            }

            if (shaderName.Equals("TransparentPostLight", StringComparison.OrdinalIgnoreCase))
            {
                return 48;
            }

            if (shaderName.EndsWith("WorldOcean", StringComparison.OrdinalIgnoreCase) || materialName.Contains("WorldOcean", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            if (shaderName.EndsWith("WorldIce", StringComparison.OrdinalIgnoreCase) || materialName.Contains("WorldIce", StringComparison.OrdinalIgnoreCase))
            {
                return 57;
            }

            if (shaderName.EndsWith("WorldTerrain", StringComparison.OrdinalIgnoreCase) || materialName.Contains("WorldTerrain", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            if (shaderName.EndsWith("UngeneratedPlanetParts", StringComparison.Ordinal) || materialName.Contains("UngeneratedPlanetParts"))
            {
                return 9;
            }

            if (mainName.Contains("Ocean", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            if (shaderName.Equals("Rivers", StringComparison.OrdinalIgnoreCase))
            {
                return 11;
            }

            if (shaderName.Equals("Roads", StringComparison.OrdinalIgnoreCase))
            {
                return 3;
            }

            if (shaderName.EndsWith("WorldVertexColorTransparent", StringComparison.Ordinal))
            {
                return 12;
            }

            if (shaderName.EndsWith("WorldVertexColor", StringComparison.Ordinal))
            {
                return 8;
            }

            if (shaderName.EndsWith("WorldOverlayTransparentLitPollution", StringComparison.Ordinal) || materialName.Contains("Pollution"))
            {
                return 5;
            }

            if (shaderName.EndsWith("WorldOverlayTransparentLit", StringComparison.Ordinal) || materialName.Contains("WorldOverlayTransparentLit"))
            {
                return 4;
            }

            if (shaderName.EndsWith("WorldOverlayCutout", StringComparison.Ordinal))
            {
                return 7;
            }

            if (shaderName.Contains("WorldOverlay"))
            {
                return 6;
            }

            if (shaderName.EndsWith("Clouds", StringComparison.Ordinal) || materialName.Contains("Clouds"))
            {
                return 10;
            }

            if (shaderName.Equals("WaterDepth", StringComparison.OrdinalIgnoreCase))
            {
                return 52;
            }

            if (shaderName.EndsWith("TerrainFadeRough", StringComparison.Ordinal) || shaderName.EndsWith("TerrainFadeRoughLinearBurn", StringComparison.Ordinal) ||
                shaderName.EndsWith("TerrainFadeRoughLinearAdd", StringComparison.Ordinal) || shaderName.EndsWith("TerrainFadeRoughSoftLight", StringComparison.Ordinal))
            {
                return 26;
            }

            if (shaderName.EndsWith("TerrainWaterPolluted", StringComparison.Ordinal))
            {
                return 50;
            }

            if (shaderName.EndsWith("TerrainWater", StringComparison.Ordinal))
            {
                return 49;
            }

            if (shaderName.EndsWith("Snow", StringComparison.OrdinalIgnoreCase))
            {
                return 51;
            }

            if (shaderName.EndsWith("TerrainHard", StringComparison.Ordinal) || shaderName.EndsWith("TerrainFade", StringComparison.Ordinal) ||
                shaderName.EndsWith("TerrainHardLinearBurn", StringComparison.Ordinal) || shaderName.EndsWith("TerrainFadeLinearBurn", StringComparison.Ordinal) ||
                shaderName.EndsWith("MapEdgeTerrain", StringComparison.Ordinal) || shaderName.EndsWith("TerrainLavaShallow", StringComparison.Ordinal))
            {
                return 20;
            }

            if (shaderName.EndsWith("LightOverlay", StringComparison.Ordinal))
            {
                return 27;
            }

            if (shaderName.EndsWith("SunShadowFade", StringComparison.Ordinal))
            {
                return 29;
            }

            if (shaderName.EndsWith("SunShadow", StringComparison.Ordinal))
            {
                return 28;
            }

            if (shaderName.EndsWith("EdgeShadow", StringComparison.Ordinal))
            {
                return 30;
            }

            if (shaderName.EndsWith("FogOfWar", StringComparison.Ordinal))
            {
                return 31;
            }

            if (shaderName.EndsWith("IndoorMaskMasked", StringComparison.Ordinal))
            {
                return 60;
            }

            if (shaderName.EndsWith("IndoorMask", StringComparison.Ordinal))
            {
                return 32;
            }

            if (shaderName.EndsWith("RoofedOutdoorMask", StringComparison.Ordinal))
            {
                return 37;
            }

            if (shaderName.EndsWith("ShadowMask", StringComparison.Ordinal))
            {
                return 38;
            }

            if (shaderName.EndsWith("FilledMask", StringComparison.Ordinal) || shaderName.EndsWith("StencilMask", StringComparison.Ordinal))
            {
                return 39;
            }

            if (shaderName.EndsWith("CutoutComplex", StringComparison.OrdinalIgnoreCase) || shaderName.EndsWith("CutoutComplexBlend", StringComparison.OrdinalIgnoreCase) ||
                shaderName.EndsWith("CutoutComplexUI", StringComparison.OrdinalIgnoreCase) ||
                shaderName.EndsWith("CutoutWithOverlay", StringComparison.OrdinalIgnoreCase) || shaderName.EndsWith("CutoutSkinOverlay", StringComparison.OrdinalIgnoreCase))
            {
                return 22;
            }

            if (shaderName.Equals("EdgeDetect", StringComparison.OrdinalIgnoreCase))
            {
                return 33;
            }

            if (shaderName.Equals("GrayscaleGUI", StringComparison.OrdinalIgnoreCase))
            {
                return 34;
            }

            if (shaderName.EndsWith("CutoutPlant", StringComparison.Ordinal))
            {
                return 35;
            }

            if (shaderName.EndsWith("TransparentPlant", StringComparison.Ordinal))
            {
                return 36;
            }

            if (shaderName.EndsWith("CutoutSkin", StringComparison.Ordinal) || shaderName.EndsWith("CutoutHair", StringComparison.Ordinal) ||
                shaderName.EndsWith("CutoutFlying", StringComparison.Ordinal) ||
                shaderName.EndsWith("CutoutAnimated", StringComparison.Ordinal) || shaderName.EndsWith("CutoutTiling", StringComparison.Ordinal) ||
                shaderName.EndsWith("TerrainEdge", StringComparison.Ordinal) || shaderName.EndsWith("OrbitalDebris", StringComparison.Ordinal))
            {
                return 23;
            }

            if (shaderName.EndsWith("Cutout", StringComparison.Ordinal) || shaderName.EndsWith("BuildingWorking", StringComparison.Ordinal) ||
                shaderName.EndsWith("BuildingSquashNStretch", StringComparison.Ordinal))
            {
                return 21;
            }

            if (shaderName.EndsWith("VertexColor", StringComparison.Ordinal) || shaderName.EndsWith("SolidColor", StringComparison.Ordinal))
            {
                return 24;
            }

            if (shaderName.EndsWith("Transparent", StringComparison.Ordinal) || shaderName.EndsWith("Mote", StringComparison.Ordinal) ||
                shaderName.EndsWith("Ember", StringComparison.Ordinal))
            {
                return 25;
            }

            if (rawShaderName.StartsWith("Hidden/InternalErrorShader", StringComparison.Ordinal))
            {
                int queue = material?.renderQueue ?? 2000;
                if (queue == 3500 && material?.ResolveMainTexture() is not null)
                {
                    return mainName.Contains("Ocean") ? 2 : 1;
                }

                if (queue >= 3520 && queue <= 3545 && material?.ResolveMainTexture() is null)
                {
                    return 3;
                }
            }

            if (ShaderFamilyMapEnabled && ShaderDefRegistry.TryGet(shaderName, out ShaderDefInfo def))
            {
                if (shaderName.StartsWith("Mote", StringComparison.OrdinalIgnoreCase))
                {
                    if (shaderName.Contains("Masked", StringComparison.OrdinalIgnoreCase))
                    {
                        return 47;
                    }

                    if (shaderName.Contains("Glow", StringComparison.OrdinalIgnoreCase))
                    {
                        return 42;
                    }

                    return 41;
                }

                if (string.Equals(def.BlendMode, "Additive", StringComparison.OrdinalIgnoreCase))
                {
                    return 42;
                }

                if (def.Transparent)
                {
                    return 25;
                }
            }

            return 0;
        }

        private static float AlphaCutoffFor(Material material, int mode)
        {
            string name = material?.shader?.name ?? "";
            if (name.EndsWith("CutoutHair", StringComparison.Ordinal) || name.EndsWith("CutoutSkin", StringComparison.Ordinal))
            {
                return 0.1f;
            }

            if (name.EndsWith("CutoutPlant", StringComparison.Ordinal) || name.EndsWith("CutoutComplexBlend", StringComparison.Ordinal))
            {
                return 0.35f;
            }

            if (name.EndsWith("CutoutFlying", StringComparison.Ordinal))
            {
                return 0.01f;
            }

            if (name.EndsWith("TerrainEdge", StringComparison.Ordinal) || name.EndsWith("OrbitalDebris", StringComparison.Ordinal))
            {
                return 0.9f;
            }

            return 0.5f;
        }

        private static int AdditiveModeFor(Material material)
        {
            string shaderName = Shader.ShortName(material?.shader?.name);
            if (shaderName.Equals("WorldOverlayAdditive", StringComparison.OrdinalIgnoreCase) ||
                shaderName.Equals("WorldOverlayAdditiveTwoSided", StringComparison.OrdinalIgnoreCase))
            {
                return 1;
            }

            if (string.Equals(material?.shader?.BlendModeName, "Additive", StringComparison.OrdinalIgnoreCase))
            {
                return 2;
            }

            return AdditiveShaderNames.Contains(shaderName) ? 2 : 0;
        }

        private static Color ResolveColor(Material material, MaterialPropertyBlock properties, int primaryId, int fallbackId)
        {
            if (properties is not null && properties.TryGetColor(primaryId, out Color propertyColor))
            {
                return propertyColor;
            }

            if (properties is not null && properties.TryGetColor(fallbackId, out propertyColor))
            {
                return propertyColor;
            }

            if (material is not null && material.TryGetColor(primaryId, out Color materialColor))
            {
                return materialColor;
            }

            if (material is not null && material.TryGetColor(fallbackId, out materialColor))
            {
                return materialColor;
            }

            return Color.white;
        }

        private static float ResolveFloat(Material material, MaterialPropertyBlock properties, int propertyId, float fallback)
        {
            if (properties is not null && properties.TryGetFloat(propertyId, out float propertyValue))
            {
                return propertyValue;
            }

            if (material is not null && material.TryGetFloat(propertyId, out float materialValue))
            {
                return materialValue;
            }

            return fallback;
        }

        private static Vector4 ResolveVector(Material material, MaterialPropertyBlock properties, int propertyId, Vector4 fallback)
        {
            if (properties is not null && properties.TryGetVector(propertyId, out Vector4 propertyValue))
            {
                return propertyValue;
            }

            if (material is not null && material.TryGetVector(propertyId, out Vector4 materialValue))
            {
                return materialValue;
            }

            return fallback;
        }

        private static Texture ResolveTexture(Material material, MaterialPropertyBlock properties, int propertyId)
        {
            if (properties is not null && properties.TryGetTexture(propertyId, out Texture propertyTexture) && propertyTexture is not null)
            {
                return propertyTexture;
            }

            Texture materialTexture = material?.GetTexture(propertyId);
            return materialTexture ?? Shader.GetGlobalTexture(propertyId);
        }

        private static void Enqueue(Mesh mesh, Matrix4x4 model, Material material, Camera camera, int submeshIndex, MaterialPropertyBlock properties, int layer = 0, float[] instanceModels = null, int instanceCount = 0)
        {
            long enqueueStart = RimWorld.Engine.PerformanceDiagnostics.BeginTimedOperation();
            EnqueueCore(mesh, model, material, camera, submeshIndex, properties, layer, instanceModels, instanceCount);
            RimWorld.Engine.PerformanceDiagnostics.RecordEnqueue(enqueueStart);
        }

        private static void EnqueueCore(Mesh mesh, Matrix4x4 model, Material material, Camera camera, int submeshIndex, MaterialPropertyBlock properties, int layer = 0, float[] instanceModels = null, int instanceCount = 0)
        {
            if (mesh is null || mesh.VerticesList.Count == 0 || mesh.TrianglesArray.Length == 0)
            {
                return;
            }

            Camera cam = camera;
            int cameraPass;
            if (cam is null)
            {
                cam = ResolveFallbackCamera(material, out cameraPass, layer);
                if (cam is null)
                {
                    return;
                }
            }
            else
            {
                EnsureWorldCameraTypes();
                var skyboxCamera = cachedWorldSkyboxCameraProperty?.GetValue(null) as Camera;
                var worldCamera = cachedWorldCameraProperty?.GetValue(null) as Camera;
                cameraPass = ReferenceEquals(cam, skyboxCamera) ? 0 : ReferenceEquals(cam, worldCamera) ? 1 : 2;
            }

            if (cameraPass == 2)
            {
                float orthoSize = cam.orthographicSize;
                if (orthoSize != lastMapCameraOrthoSize || --mapCameraProbeCountdown <= 0)
                {
                    mapCameraProbeCountdown = 1024;
                    if (cam.transform is not null)
                    {
                        Vector3 cameraPosition = cam.transform.position;
                        RimWorld.Engine.PerformanceDiagnostics.RecordMapCamera(cameraPosition.x, cameraPosition.y, cameraPosition.z, orthoSize);
                    }

                    lastMapCameraOrthoSize = orthoSize;
                }
            }

            Matrix4x4 worldToCamera = cam.worldToCameraMatrix;
            Matrix4x4 projection = cam.projectionMatrix;
            Matrix4x4 viewProj;
            if (hasCachedViewProj
                && ReferenceEquals(cachedViewProjCamera, cam)
                && SameMatrix(worldToCamera, cachedViewProjWorldToCamera)
                && SameMatrix(projection, cachedViewProjProjection))
            {
                viewProj = cachedViewProjResult;
            }
            else
            {
                viewProj = projection * worldToCamera;
                cachedViewProjCamera = cam;
                cachedViewProjWorldToCamera = worldToCamera;
                cachedViewProjProjection = projection;
                cachedViewProjResult = viewProj;
                hasCachedViewProj = true;
            }

            // Los matrices explícitos tienen prioridad sobre la camara; si no
            // existen, se conserva el calculo optimizado y su cache.
            worldToCamera = ResolveMatrix(material, properties, "WorldToCamera", worldToCamera, out bool worldToCameraOverridden);
            viewProj = ResolveMatrix(material, properties, "ViewProj", viewProj, out bool viewProjOverridden);
            if (worldToCameraOverridden && !viewProjOverridden)
            {
                viewProj = projection * worldToCamera;
            }
            mesh.GetPackedArrays(out float[] pos, out float[] normArray, out float[] uvArray, out float[] uv2Array, out float[] colArray, out int[] indices);

            long materialStart = RimWorld.Engine.PerformanceDiagnostics.BeginTimedOperation();
            MaterialDrawInfoEntry drawInfo = MaterialDrawInfo(material);
            int terrainMode = drawInfo.Mode;
            bool fishShadowShader = terrainMode == 58;
            float fallBehaviorEnabledProbe = terrainMode == 35
                ? ResolveFloat(material, properties, FallBehaviorEnabledPropertyId, 0f)
                : 0f;
            bool specialized = RimWorld.Engine.EngineMeshQueue.UsesSpecializedProgram(terrainMode, fallBehaviorEnabledProbe);
            bool specializedNoFall = terrainMode == 35
                && RimWorld.Engine.EngineMeshQueue.SpecializedCutoutPlantNoFallAvailable
                && fallBehaviorEnabledProbe == 0f;
            int mainTexId = MainTexPropertyId;
            Texture mainTexture = properties is not null && properties.TryGetTexture(mainTexId, out Texture propTex) && propTex is not null
                ? propTex
                : material?.ResolveMainTexture();
            Color materialColor = specialized && terrainMode is 35 or 32
                ? Color.white
                : properties is not null && properties.TryGetColor(ColorPropertyId, out Color propColor)
                    ? propColor
                    : material?.color ?? Color.white;
            float worldBlend = specialized ? 1f : ResolveFloat(material, properties, BlendPropertyId, 1f);
            Vector4 seedVector = specialized
                ? default
                : properties is not null && properties.TryGetVector(SeedPropertyId, out Vector4 propSeed)
                    ? propSeed
                    : material?.GetVector(SeedPropertyId) ?? default;
            int sunDirId = PlanetSunLightDirectionPropertyId;
            Vector4 globalSunDir = specialized ? default : Shader.HasGlobalVector(sunDirId) ? Shader.GetGlobalVector(sunDirId) : new Vector4(0.45f, 0.35f, 0.82f, 0f);
            int sunEnabledId = PlanetSunLightEnabledPropertyId;
            float sunEnabled = specialized ? 1f : Shader.HasGlobalFloat(sunEnabledId) ? Shader.GetGlobalFloat(sunEnabledId) : 1f;
            int backgroundId = BackgroundModeEnabledPropertyId;
            float backgroundEnabled = specialized ? 0f : Shader.HasGlobalFloat(backgroundId) ? Shader.GetGlobalFloat(backgroundId) : 0f;
            bool needUv = !specialized || terrainMode is 21 or 25 or 35;
            Vector2 uvScale = needUv ? material?.GetTextureScale(mainTexId) ?? Vector2.one : Vector2.one;
            Vector2 uvOffset = needUv ? material?.GetTextureOffset(mainTexId) ?? Vector2.zero : Vector2.zero;
            if (needUv && properties is not null && properties.TryGetVector(MainTexSTPropertyId, out Vector4 propSt))
            {
                uvScale = new Vector2(propSt.x, propSt.y);
                uvOffset = new Vector2(propSt.z, propSt.w);
            }
            if (needUv && properties is not null && properties.TryGetVector(MainTexScalePropertyId, out Vector4 propMapScale))
            {
                uvScale = new Vector2(propMapScale.x, propMapScale.z);
            }
            if (needUv && properties is not null && properties.TryGetVector(MainTexOffsetPropertyId, out Vector4 propMapOffset))
            {
                uvOffset = new Vector2(propMapOffset.x, propMapOffset.z);
            }

            Color colorTwo = specialized ? default : ResolveColor(material, properties, Color2PropertyId, ColorTwoPropertyId);
            float effectAgeSecs = specialized ? 0f : fishShadowShader ? 0f : ResolveFloat(material, properties, AgeSecsPropertyId, 0f);
            float effectInterval = specialized ? 0.1f : fishShadowShader
                ? ResolveFloat(material, properties, SwimIntensityPropertyId, 0.05f)
                : ResolveFloat(material, properties, IntervalPropertyId, 0.1f);
            float pulseMin = specialized ? -1f : fishShadowShader
                ? ResolveFloat(material, properties, SwimFrequencyPropertyId, 10f)
                : ResolveFloat(material, properties, PulseMinPropertyId, -1f);
            float pulseMax = specialized ? 1f : fishShadowShader
                ? ResolveFloat(material, properties, SwimSpeedPropertyId, 1f)
                : ResolveFloat(material, properties, PulseMaxPropertyId, 1f);
            float minOpacity = specialized ? 0f : ResolveFloat(material, properties, MinOpacityPropertyId, 0f);
            float maxOpacity = specialized ? 1f : ResolveFloat(material, properties, MaxOpacityPropertyId, 1f);
            float flickerSpeed = specialized ? 1f : ResolveFloat(material, properties, FlickerSpeedPropertyId, 1f);
            float unmaskedContribution = specialized ? 0f : ResolveFloat(material, properties, UnmaskedContributionPropertyId, 0f);
            int gameSecondsId = GameSecondsPropertyId;
            float gameSeconds = specialized ? 0f : Shader.HasGlobalFloat(gameSecondsId)
                ? Shader.GetGlobalFloat(gameSecondsId)
                : RimWorld.Engine.Engine.RealtimeSinceStartup;
            int planetGameTimeId = GameTimePropertyId;
            float planetGameTime = specialized ? 0f : ResolveFloat(material, properties, GameTimePropertyId,
                Shader.HasGlobalFloat(planetGameTimeId) ? Shader.GetGlobalFloat(planetGameTimeId) : RimWorld.Engine.Engine.RealtimeSinceStartup);
            int swayHeadId = SwayHeadPropertyId;
            float swayHead = specialized && terrainMode != 35 ? 0f : ResolveFloat(material, properties, SwayHeadPropertyId,
                Shader.HasGlobalFloat(swayHeadId) ? Shader.GetGlobalFloat(swayHeadId) : RimWorld.Engine.Engine.RealtimeSinceStartup);
            Vector4 screenParams = specialized ? default : Shader.HasGlobalVector(MainCameraScreenParamsPropertyId)
                ? Shader.GetGlobalVector(MainCameraScreenParamsPropertyId)
                : new Vector4(RimWorld.Engine.Engine.ScreenWidth, RimWorld.Engine.Engine.ScreenHeight, 0f, 0f);
            float screenWidth = Math.Max(1f, screenParams.x);
            float screenHeight = Math.Max(1f, screenParams.y);
            Vector4 waterSun = specialized ? default : Shader.HasGlobalVector(WaterCastVectSunPropertyId)
                ? Shader.GetGlobalVector(WaterCastVectSunPropertyId)
                : ResolveVector(material, properties, WaterCastVectSunPropertyId, default);
            Vector4 waterMoon = specialized ? default : Shader.HasGlobalVector(WaterCastVectMoonPropertyId)
                ? Shader.GetGlobalVector(WaterCastVectMoonPropertyId)
                : ResolveVector(material, properties, WaterCastVectMoonPropertyId, default);
            Color burnColor = specialized ? default : ResolveColor(material, properties, BurnColorPropertyId, BurnColorPropertyId);
            Vector4 burnScale = specialized ? default : ResolveVector(material, properties, BurnScalePropertyId, new Vector4(1f, 1f, 1f, 1f));
            Vector4 scrollSpeed = specialized ? default : ResolveVector(material, properties, ScrollSpeedPropertyId, default);
            bool needFall = !specialized || (terrainMode == 35 && !specializedNoFall);
            Color fallColorSource = needFall ? ResolveColor(material, properties, FallColorSourcePropertyId, FallColorSourcePropertyId) : default;
            Vector4 fallTransitionRange = needFall ? ResolveVector(material, properties, FallTransitionRangePropertyId, default) : default;
            int fallSourceId = FallSrcPropertyId;
            Vector4 fallSource = needFall ? Shader.HasGlobalVector(fallSourceId)
                ? Shader.GetGlobalVector(fallSourceId)
                : ResolveVector(material, properties, FallSrcPropertyId, default) : default;
            int fallDestinationId = FallDstPropertyId;
            Vector4 fallDestination = needFall ? Shader.HasGlobalVector(fallDestinationId)
                ? Shader.GetGlobalVector(fallDestinationId)
                : ResolveVector(material, properties, FallDstPropertyId, default) : default;
            int fallRangeId = FallRangePropertyId;
            Vector4 fallRange = needFall ? Shader.HasGlobalVector(fallRangeId)
                ? Shader.GetGlobalVector(fallRangeId)
                : ResolveVector(material, properties, FallRangePropertyId, default) : default;
            float fallBehaviorEnabled = terrainMode == 35 ? fallBehaviorEnabledProbe : specialized ? 0f : ResolveFloat(material, properties, FallBehaviorEnabledPropertyId, 0f);
            float fallIntensity = needFall ? ResolveFloat(material, properties, FallIntensityPropertyId, 0f) : 0f;
            int fallGlobalControlsId = FallGlobalControlsPropertyId;
            float fallGlobalControls = needFall ? Shader.HasGlobalFloat(fallGlobalControlsId)
                ? Shader.GetGlobalFloat(fallGlobalControlsId)
                : ResolveFloat(material, properties, FallGlobalControlsPropertyId, 0f) : 0f;
            float dayPercent = specialized ? 0.5f : Shader.HasGlobalFloat(DayPercentPropertyId)
                ? Shader.GetGlobalFloat(DayPercentPropertyId)
                : 0.5f;
            float shineSizeReduction = specialized ? 20f : Shader.HasGlobalFloat(LightsourceShineSizeReductionPropertyId)
                ? Shader.GetGlobalFloat(LightsourceShineSizeReductionPropertyId)
                : 20f;
            float shineIntensity = specialized ? 0f : Shader.GetGlobalFloat(LightsourceShineIntensityPropertyId);
            Texture pollutedTexture = specialized ? null : ResolveTexture(material, properties, PollutedTexPropertyId);
            Texture waterOutputTexture = specialized ? null : ResolveTexture(material, properties, WaterOutputTexPropertyId);
            Texture waterRippleTexture = specialized ? null : ResolveTexture(material, properties, RippleTexPropertyId);
            Texture waterOffsetTexture = specialized ? null : ResolveTexture(material, properties, WaterOffsetTexPropertyId);
            int mapSizeId = MapSizePropertyId;
            Vector4 waterMapSize = specialized ? default : ResolveVector(material, properties, MapSizePropertyId,
                Shader.HasGlobalVector(mapSizeId) ? Shader.GetGlobalVector(mapSizeId) : new Vector4(1f, 1f, 0f, 0f));
            float waterDepthIntensity = specialized ? 1f : ResolveFloat(material, properties, WaterDepthIntensityPropertyId,
                Shader.HasGlobalFloat(WaterDepthIntensityPropertyId)
                    ? Shader.GetGlobalFloat(WaterDepthIntensityPropertyId)
                    : 1f);
            float waterRippleDensity = specialized ? 1f : ResolveFloat(material, properties, WaterRippleDensityPropertyId,
                Shader.HasGlobalFloat(WaterRippleDensityPropertyId)
                    ? Shader.GetGlobalFloat(WaterRippleDensityPropertyId)
                    : 1f);
            float waterUseOffset = specialized ? 0f : ResolveFloat(material, properties, UseWaterOffsetPropertyId,
                Shader.HasGlobalFloat(UseWaterOffsetPropertyId)
                    ? Shader.GetGlobalFloat(UseWaterOffsetPropertyId)
                    : 0f);
            RenderTexture waterDepthTarget = terrainMode == 52 ? waterOutputTexture as RenderTexture : null;
            Texture waterReflectionTexture = specialized ? null : ResolveTexture(material, properties, WaterReflectionTexPropertyId);
            Texture burnTexture = specialized ? null : ResolveTexture(material, properties, BurnTexPropertyId);
            Texture fallColorDestinationTexture = needFall ? ResolveTexture(material, properties, FallColorDestinationPropertyId) : null;
            Texture macroTexture = specialized ? null : ResolveTexture(material, properties, MacroTexPropertyId);
            Texture noiseTexture = specialized ? null : ResolveTexture(material, properties, NoiseTexPropertyId);
            Texture alphaAddTexture = specialized && terrainMode != 26 ? null : ResolveTexture(material, properties, AlphaAddTexPropertyId);
            int castId = CastVectPropertyId;
            Vector4 castVect = specialized && terrainMode != 29 ? default : Shader.HasGlobalVector(castId) ? Shader.GetGlobalVector(castId) : (material?.GetVector(castId) ?? default);
            bool plantWindSwayEnabled = (terrainMode is 35 or 36) && PlantWindSwayEnabled();
            bool depthTestEnabled = drawInfo.DepthTest;
            bool depthWriteEnabled = drawInfo.DepthWrite;
            int materialRenderQueue = material?.renderQueue ?? 2000;
            int drawRenderQueue = terrainMode == 52 ? 1999 : materialRenderQueue;
            int maskTexId = MaskTexPropertyId;
            Texture maskTexture = specialized ? null : properties is not null && properties.TryGetTexture(maskTexId, out Texture propMaskTex) && propMaskTex is not null
                ? propMaskTex
                : material?.GetTexture(maskTexId);
            RimWorld.Engine.PerformanceDiagnostics.RecordEnqueueMaterial(materialStart);
            var drawItem = RimWorld.Engine.EngineMeshQueue.Rent();

            drawItem.MeshId = mesh.GetHashCode();
            drawItem.MeshVersion = mesh.Version;
            drawItem.Vertices = pos;
            drawItem.Uvs = uvArray;
            drawItem.Uvs2 = uv2Array;
            drawItem.Colors = colArray;
            drawItem.Indices = indices;
            drawItem.TextureId = mainTexture?.GetHashCode() ?? -1;
            drawItem.TextureGeneration = drawItem.TextureId >= 0
                ? RimWorld.Engine.Engine.GetTextureGeneration(drawItem.TextureId)
                : -1;
            drawItem.ViewProjValue = new RimWorld.Engine.MeshMatrix4(
                    viewProj.m00, viewProj.m01, viewProj.m02, viewProj.m03,
                    viewProj.m10, viewProj.m11, viewProj.m12, viewProj.m13,
                    viewProj.m20, viewProj.m21, viewProj.m22, viewProj.m23,
                    viewProj.m30, viewProj.m31, viewProj.m32, viewProj.m33);
            drawItem.WorldToCameraValue = new RimWorld.Engine.MeshMatrix4(
                    worldToCamera.m00, worldToCamera.m01, worldToCamera.m02, worldToCamera.m03,
                    worldToCamera.m10, worldToCamera.m11, worldToCamera.m12, worldToCamera.m13,
                    worldToCamera.m20, worldToCamera.m21, worldToCamera.m22, worldToCamera.m23,
                    worldToCamera.m30, worldToCamera.m31, worldToCamera.m32, worldToCamera.m33);
            drawItem.R = materialColor.r;
            drawItem.G = materialColor.g;
            drawItem.B = materialColor.b;
            drawItem.A = materialColor.a;
            drawItem.Normals = normArray;
            drawItem.ModelMValue = new RimWorld.Engine.MeshMatrix4(
                    model.m00, model.m01, model.m02, model.m03,
                    model.m10, model.m11, model.m12, model.m13,
                    model.m20, model.m21, model.m22, model.m23,
                    model.m30, model.m31, model.m32, model.m33);
            drawItem.InstanceModels = instanceModels ?? Array.Empty<float>();
            drawItem.InstanceCount = instanceCount;
            drawItem.CameraPositionX = specialized ? 0f : cam.transform.position.x;
            drawItem.CameraPositionY = specialized ? 0f : cam.transform.position.y;
            drawItem.CameraPositionZ = specialized ? 0f : cam.transform.position.z;
            drawItem.Glow = material?.shader?.name?.EndsWith("PlanetGlow") == true ? 1 : 0;
            drawItem.TerrainMode = terrainMode;
            drawItem.UvScaleX = uvScale.x;
            drawItem.UvScaleY = uvScale.y;
            drawItem.UvOffsetX = uvOffset.x;
            drawItem.UvOffsetY = uvOffset.y;
            drawItem.AlphaCutoff = drawInfo.AlphaCutoff;
            drawItem.ColorTwoR = colorTwo.r;
            drawItem.ColorTwoG = colorTwo.g;
            drawItem.ColorTwoB = colorTwo.b;
            drawItem.ColorTwoA = colorTwo.a;
            drawItem.EffectAgeSecs = effectAgeSecs;
            drawItem.EffectInterval = effectInterval;
            drawItem.PulseMin = pulseMin;
            drawItem.PulseMax = pulseMax;
            drawItem.MinOpacity = minOpacity;
            drawItem.MaxOpacity = maxOpacity;
            drawItem.FlickerSpeed = flickerSpeed;
            drawItem.UnmaskedContribution = unmaskedContribution;
            drawItem.GameSeconds = gameSeconds;
            drawItem.PlanetGameTime = planetGameTime;
            drawItem.Additive = drawInfo.Additive;
            drawItem.TextureName = mainTexture?.name ?? "";
            drawItem.SecondaryTexId = specialized ? -1 : ResolveTexture(material, properties, SecondaryTexPropertyId)?.GetHashCode() ?? -1;
            drawItem.MaskTexId = maskTexture?.GetHashCode() ?? -1;
            drawItem.MacroTexId = macroTexture?.GetHashCode() ?? -1;
            drawItem.CloudTexId = specialized ? -1 : material?.GetTexture(CloudTexPropertyId)?.GetHashCode() ?? -1;
            drawItem.NoiseTexId = noiseTexture?.GetHashCode() ?? -1;
            drawItem.SunsetTexId = specialized ? -1 : material?.GetTexture(SunsetColorRampPropertyId)?.GetHashCode() ?? -1;
            drawItem.AlphaAddTexId = alphaAddTexture?.GetHashCode() ?? -1;
            drawItem.DetailTexId = specialized ? -1 : material?.GetTexture(DetailTexPropertyId)?.GetHashCode() ?? -1;
            drawItem.PollutedTexId = pollutedTexture?.GetHashCode() ?? -1;
            drawItem.WaterOutputTexId = terrainMode == 52 ? -1 : waterOutputTexture?.GetHashCode() ?? -1;
            drawItem.WaterRippleTexId = waterRippleTexture?.GetHashCode() ?? -1;
            drawItem.WaterOffsetTexId = waterOffsetTexture?.GetHashCode() ?? -1;
            drawItem.RenderTargetTextureId = waterDepthTarget?.GetHashCode() ?? -1;
            drawItem.RenderTargetIsFloat = waterDepthTarget is not null && waterDepthTarget.format == RenderTextureFormat.RFloat;
            drawItem.WaterMapSizeX = Math.Max(1f, waterMapSize.x);
            drawItem.WaterMapSizeY = Math.Max(1f, waterMapSize.y);
            drawItem.WaterDepthIntensity = waterDepthIntensity;
            drawItem.WaterRippleDensity = waterRippleDensity;
            drawItem.WaterUseOffset = waterUseOffset;
            drawItem.WaterReflectionTexId = waterReflectionTexture?.GetHashCode() ?? -1;
            drawItem.BurnTexId = burnTexture?.GetHashCode() ?? -1;
            drawItem.FallColorDestinationTexId = fallColorDestinationTexture?.GetHashCode() ?? -1;
            drawItem.CastX = castVect.x;
            drawItem.CastY = castVect.y;
            drawItem.CastZ = castVect.z;
            drawItem.CastOffset = terrainMode == 28 || terrainMode == 29 ? 1 : 0;
            drawItem.SeedX = seedVector.x;
            drawItem.SeedY = seedVector.y;
            drawItem.FinalOpacity = specialized ? 1f : terrainMode == 11
                    ? (material is not null && material.TryGetFloat(AlphaPropertyId, out float riverAlpha) ? riverAlpha : 1f)
                    : material?.GetFloat(FinalOpacityMultPropertyId) ?? 1f;
            drawItem.SunEnabled = sunEnabled;
            drawItem.BackgroundEnabled = backgroundEnabled;
            drawItem.SunDirectionX = globalSunDir.x;
            drawItem.SunDirectionY = globalSunDir.y;
            drawItem.SunDirectionZ = globalSunDir.z;
            drawItem.WaterSunX = waterSun.x;
            drawItem.WaterSunY = waterSun.y;
            drawItem.WaterSunZ = waterSun.z;
            drawItem.WaterSunW = waterSun.w;
            drawItem.WaterMoonX = waterMoon.x;
            drawItem.WaterMoonY = waterMoon.y;
            drawItem.WaterMoonZ = waterMoon.z;
            drawItem.WaterMoonW = waterMoon.w;
            drawItem.CameraScreenWidth = screenWidth;
            drawItem.CameraScreenHeight = screenHeight;
            drawItem.DayPercent = dayPercent;
            drawItem.LightSourceShineSizeReduction = shineSizeReduction;
            drawItem.LightSourceShineIntensity = shineIntensity;
            drawItem.BurnColorR = burnColor.r;
            drawItem.BurnColorG = burnColor.g;
            drawItem.BurnColorB = burnColor.b;
            drawItem.BurnColorA = burnColor.a;
            drawItem.BurnScaleX = burnScale.x;
            drawItem.BurnScaleY = burnScale.y;
            drawItem.ScrollSpeedX = scrollSpeed.x;
            drawItem.ScrollSpeedY = scrollSpeed.y;
            drawItem.SwayHead = swayHead;
            drawItem.PlantWindSwayEnabled = plantWindSwayEnabled ? 1f : 0f;
            drawItem.FallColorSourceR = fallColorSource.r;
            drawItem.FallColorSourceG = fallColorSource.g;
            drawItem.FallColorSourceB = fallColorSource.b;
            drawItem.FallTransitionRangeX = fallTransitionRange.x;
            drawItem.FallTransitionRangeY = fallTransitionRange.y;
            drawItem.FallBehaviorEnabled = fallBehaviorEnabled;
            drawItem.FallIntensity = fallIntensity;
            drawItem.FallGlobalControls = fallGlobalControls;
            drawItem.FallSourceR = fallSource.x;
            drawItem.FallSourceG = fallSource.y;
            drawItem.FallSourceB = fallSource.z;
            drawItem.FallDestinationR = fallDestination.x;
            drawItem.FallDestinationG = fallDestination.y;
            drawItem.FallDestinationB = fallDestination.z;
            drawItem.FallRangeX = fallRange.x;
            drawItem.FallRangeY = fallRange.y;
            drawItem.WorldBlend = worldBlend;
            drawItem.RenderQueue = drawRenderQueue;
            drawItem.CameraPass = cameraPass;
            drawItem.DepthTest = depthTestEnabled;
            drawItem.DepthWrite = depthWriteEnabled;
            drawItem.CullMode = drawInfo.CullMode;
            drawItem.FlipTextureST = drawInfo.FlipTextureST;
            drawItem.TextureWrapOverrides = drawInfo.TextureWrapOverrides;
            drawItem.KeywordVariant = drawInfo.KeywordVariant;
            RimWorld.Engine.Engine.EnqueueMesh(drawItem);
        }
    }
}
