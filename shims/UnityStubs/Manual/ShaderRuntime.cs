namespace UnityEngine
{
    public sealed class Shader : Object
    {
        private static readonly Dictionary<string, Shader> cache = new(StringComparer.Ordinal);
        private static readonly HashSet<string> GlobalKeywords = new(StringComparer.Ordinal);
        private static string GlobalKeywordKeyCache = "";
        private static bool GlobalKeywordsDirty = true;

        private static readonly string[] KnownPropertyNames =
        {
            "_MainTex", "_MaskTex", "_Color", "_ColorTwo", "_Color2", "_SecondaryTex", "_MacroTex", "_MainTex_ST",
            "_Blend", "_Alpha", "_Specular", "_PlanetSunLightDirection", "_PlanetSunLightEnabled",
            "_BackgroundModeEnabled", "_GameTime", "_Seed", "_FinalOpacityMult", "_NoiseTex",
            "_SunsetColorRamp", "_CloudTex"
        };

        private static readonly string[] NoMaskPropertyNames =
        {
            "_MainTex", "_Color", "_ColorTwo", "_Color2", "_SecondaryTex", "_MacroTex", "_MainTex_ST",
            "_Blend", "_Alpha", "_Specular", "_PlanetSunLightDirection", "_PlanetSunLightEnabled",
            "_BackgroundModeEnabled", "_GameTime", "_Seed", "_FinalOpacityMult", "_NoiseTex",
            "_SunsetColorRamp", "_CloudTex"
        };

        private static readonly HashSet<string> MaskShaders = new(StringComparer.OrdinalIgnoreCase)
        {
            "CutoutComplex", "CutoutComplexBlend", "CutoutComplexUI", "CutoutSkinOverlay",
            "CutoutWithOverlay", "FirefoamOverlay", "GrayscaleGUI", "Wound", "WorldIce", "WorldTerrain",
            "BioferriteHarvester", "MoteActivatedVoidStructure", "MoteGlowCircularScrolling",
            "MoteGlowCircularScrollingDistortion", "MoteGlowMasked", "MoteHateChant",
            "MoteHeatDistortionIntense", "RitualGlow", "RitualSmoke", "TerrainCurtain",
            "TerrainLavaShallow", "VacuumOverlay", "VacuumOverlayParticles", "VoidNodeParallax"
        };

        private static readonly HashSet<string> DepthTestDisabledShaders = new(StringComparer.OrdinalIgnoreCase)
        {
            "PlanetGlow", "Stars", "Sun", "WorldVertexColorTransparent", "WaterDepth", "CutoutComplexUI",
            "GrayscaleGUI", "GravshipBlit", "GravshipMask", "GravshipMaskMasked", "IndoorMaskMasked",
            "MetaOverlay", "MetaOverlayDesaturated", "IndoorMask", "RoofedOutdoorMask", "ShadowMask",
            "BlitExact", "ExpandingIconUI", "FilledMask"
        };

        private static readonly HashSet<string> DepthWriteDisabledShaders = new(StringComparer.OrdinalIgnoreCase)
        {
            "WorldOverlayAdditive", "WorldOverlayAdditiveTwoSided", "WorldOverlayTransparent",
            "WorldOverlayTransparentLitPollution", "PlanetGlow", "Clouds", "Roads", "Rivers", "Stars",
            "WorldText", "Sun", "WorldVertexColorTransparent", "Transparent", "TerrainHard", "TerrainFade",
            "FogOfWar", "TerrainFadeRough", "TerrainWater", "WaterDepth", "LightOverlay", "SunShadow",
            "EdgeShadow", "CutoutComplexUI", "GrayscaleGUI", "Mote", "MoteGlow", "MotePulse",
            "MoteGlowPulse", "MoteGlowPulseLow", "MoteGlowPulseLink", "MoteGlowFlicker", "MoteGlowMasked",
            "MoteGlowParentRotation", "MotePawnBodyColor", "MotePawnBodyGlow", "MoteChargingPulse",
            "MoteDistorted", "MoteGlowDistorted", "MoteBestowWarmup", "MoteGlowDistortBackground",
            "MoteGlowCircularScrollingDistortion", "MoteLargeDistortionWave", "MoteHeatDistortion",
            "MoteHeatDistortionIntense", "MotePsychicConditionCauser", "MotePsychicSkipFlash",
            "MotePsychicSkipInner", "MotePsychicSkipRing", "MotePsychicWarmupWordOf",
            "MotePsychicWarmupNeuroquake", "MoteActivatedVoidStructure", "MoteApocritonPulse",
            "MoteHateChant", "PsychicDistortionRibbon", "PsyfocusMeditationPulse", "GravshipDistortion",
            "Darkness", "VacuumOverlayScreen", "VoidNodeDistortion", "VacuumOverlay", "VacuumOverlayParticles",
            "GravshipChromaKey", "GravshipMask", "GravshipMaskMasked", "IndoorMaskMasked", "GravshipShadow",
            "GravshipDownwash", "GravshipLensFlare", "TerrainCurtain", "MoteMultiplyCircular",
            "MoteMultiplyCircularGrayscale", "MoteMultiplyAddCircular", "MoteMultiplyAddCircularGrayscale",
            "MoteGlowCircularScrolling", "MoteCircularSparks", "MoteGradientScan", "MoteSoftScannerGlow",
            "MoteProximityScannerRadius", "MoteMechGestatorGlow", "MotePollutionPump", "MoteSubcoreEncoder",
            "MoteHeatDiffusion", "MoteHateChantShadow", "PsychicRitualCandleMote", "MoteMultiplyAddScroll",
            "MoteBeam", "MoteIncineratorBeam", "MoteHellfireCannon_Aim", "MoteHellfireCannon_Charge",
            "MoteHellfireCannon_Target", "MoteBouncing", "MoteBouncingRotating", "Edgedetect",
            "MetaOverlay", "MetaOverlayDesaturated", "Silhouette", "IndoorMask", "RoofedOutdoorMask",
            "ShadowMask", "Snow", "TerrainLavaShallow", "TerrainHardLinearBurn", "TerrainFadeLinearBurn",
            "TerrainFadeRoughLinearBurn", "PollutionCloud", "TerrainFadeRoughSoftLight",
            "TerrainFadeRoughLinearAdd", "TerrainWaterPolluted", "CutoutSkinOverlay", "TransparentPostLight",
            "VertexColor", "SolidColor", "SolidColorBehind", "MapEdgeTerrain", "TransparentPlant", "MoteWater",
            "AdditiveChangeHue", "BillowOverlay", "BioferriteHarvestPulse", "BlitExact", "BulletShieldPsychic",
            "CaveExitRope", "CloudOverlay", "Ember", "EmberGlow", "ExpandingIconUI", "FerroBlob", "FerroWave",
            "FilledMask", "FishShadow", "FogOverlay", "GasRotating", "GlowAnimated", "GlowOverlay", "GroundFog",
            "HighlightRing", "HoraxianSnake", "Lightshaft", "MovingShadesOverlay", "OxygenOverlayIndoors",
            "PawnSilhouetteStencilColorAnimated", "PawnSilhouetteStencilGlow", "RainOverlay", "RainOverlayGlobal",
            "RevenantDeath", "RitualGlow", "RitualGlowSingleRay", "RitualOutline", "RitualSmoke",
            "RitualSmokeNoMask", "SunShadowFade", "TransparentAnimated", "TransparentAnimatedColorLerp",
            "TransparentBelowSnow", "TransparentColorLerp", "TransparentColoredMask", "TransparentShaking",
            "UnlitAdditive", "VoidNodeParallax"
        };

        private static readonly int MaskTexId = PropertyToID("_MaskTex");

        internal static string ShortName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return "";
            }

            int slash = name.LastIndexOf('/');
            string key = slash >= 0 ? name[(slash + 1)..] : name;
            if (key.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
            {
                key = key[..^7];
            }

            return key;
        }

        internal bool SupportsMask
        {
            get
            {
                string key = ShortName(name);
                if (ShaderDefRegistry.TryGet(key, out ShaderDefInfo def))
                {
                    return def.SupportsMask;
                }

                return MaskShaders.Contains(key);
            }
        }

        internal bool DepthTestEnabled
        {
            get
            {
                string key = ShortName(name);
                if (ShaderDefRegistry.TryGet(key, out ShaderDefInfo def))
                {
                    return def.DepthTest;
                }

                return !DepthTestDisabledShaders.Contains(key);
            }
        }

        internal bool DepthWriteEnabled
        {
            get
            {
                string key = ShortName(name);
                if (ShaderDefRegistry.TryGet(key, out ShaderDefInfo def))
                {
                    return def.DepthWrite;
                }

                return !DepthWriteDisabledShaders.Contains(key);
            }
        }

        internal bool TransparentEnabled
        {
            get
            {
                string key = ShortName(name);
                return ShaderDefRegistry.TryGet(key, out ShaderDefInfo def) && def.Transparent;
            }
        }

        internal string BlendModeName
        {
            get
            {
                string key = ShortName(name);
                if (ShaderDefRegistry.TryGet(key, out ShaderDefInfo def))
                {
                    return def.BlendMode ?? "Auto";
                }

                return "Auto";
            }
        }

        internal string CullModeName
        {
            get
            {
                string key = ShortName(name);
                if (ShaderDefRegistry.TryGet(key, out ShaderDefInfo def))
                {
                    return def.CullMode ?? "Back";
                }

                return "Back";
            }
        }

        internal bool StencilEnabled
        {
            get
            {
                string key = ShortName(name);
                return ShaderDefRegistry.TryGet(key, out ShaderDefInfo def) && def.StencilEnabled;
            }
        }

        internal bool FlipTextureST
        {
            get
            {
                string key = ShortName(name);
                return !ShaderDefRegistry.TryGet(key, out ShaderDefInfo def) || def.FlipTextureST;
            }
        }

        internal IReadOnlyDictionary<string, byte> TextureWrapOverrides
        {
            get
            {
                string key = ShortName(name);
                return ShaderDefRegistry.TryGet(key, out ShaderDefInfo def) ? def.TextureWrapOverrides : null;
            }
        }

        internal string[] ShaderKeywords
        {
            get
            {
                string key = ShortName(name);
                return ShaderDefRegistry.TryGet(key, out ShaderDefInfo def) && def.Keywords is not null ? def.Keywords : Array.Empty<string>();
            }
        }

        internal bool HasShaderProperty(int nameID)
        {
            if (nameID == MaskTexId)
            {
                return SupportsMask;
            }

            return true;
        }

        public int GetPropertyCount() => SupportsMask ? KnownPropertyNames.Length : NoMaskPropertyNames.Length;

        public int GetPropertyNameId(int propertyIndex)
        {
            string[] names = SupportsMask ? KnownPropertyNames : NoMaskPropertyNames;
            if (propertyIndex < 0 || propertyIndex >= names.Length)
            {
                return 0;
            }

            return PropertyToID(names[propertyIndex]);
        }
        public bool isSupported => true;

        public static void EnableKeyword(string keyword)
        {
            if (!string.IsNullOrWhiteSpace(keyword) && GlobalKeywords.Add(keyword))
            {
                GlobalKeywordsDirty = true;
            }
        }

        public static void DisableKeyword(string keyword)
        {
            if (!string.IsNullOrWhiteSpace(keyword) && GlobalKeywords.Remove(keyword))
            {
                GlobalKeywordsDirty = true;
            }
        }

        public static string BuildGlobalKeywordKey()
        {
            if (!GlobalKeywordsDirty)
            {
                return GlobalKeywordKeyCache;
            }

            if (GlobalKeywords.Count == 0)
            {
                GlobalKeywordKeyCache = string.Empty;
                GlobalKeywordsDirty = false;
                return GlobalKeywordKeyCache;
            }

            string[] keywords = new string[GlobalKeywords.Count];
            GlobalKeywords.CopyTo(keywords);
            Array.Sort(keywords, StringComparer.Ordinal);
            GlobalKeywordKeyCache = string.Join(";", keywords);
            GlobalKeywordsDirty = false;
            return GlobalKeywordKeyCache;
        }

        public static string GlobalKeywordKey => BuildGlobalKeywordKey();

        public static int PropertyToID(string name)
        {
            unchecked
            {
                int hash = 23;
                if (name is not null)
                {
                    foreach (char character in name)
                    {
                        hash = hash * 31 + character;
                    }
                }

                return hash;
            }
        }

        public static Shader CreateLateBound(string name)
        {
            return Find(name);
        }

        public static void MarkEngineRegistryReady()
        {
        }

        public static Shader ForDef(string name, Waylith.Rendering.Shader renderingShader)
        {
            return Find(name);
        }

        public static Shader FromEngineShader(string name, Waylith.Rendering.Shader renderingShader)
        {
            return Find(name);
        }

        private static readonly Dictionary<string, int> QueueByName = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Cutout"] = 2900, ["CutoutPlant"] = 2900, ["CutoutComplex"] = 2900, ["CutoutComplexBlend"] = 2900,
            ["CutoutSkin"] = 2900, ["CutoutHair"] = 2900, ["CutoutSkinOverride"] = 2900, ["CutoutSkinOverlay"] = 2900,
            ["CutoutWithOverlay"] = 2900, ["CutoutOverlay"] = 2000, ["CutoutAnimated"] = 2900, ["CutoutTiling"] = 2900,
            ["CutoutFlying"] = 2910, ["CutoutFlying01"] = 2910, ["BuildingSquashNStretch"] = 2900, ["BuildingWorking"] = 2900,
            ["Transparent"] = 2900, ["TransparentPlant"] = 2900, ["TransparentPostLight"] = 3150, ["TransparentShaking"] = 2900,
            ["TransparentColoredMask"] = 2900, ["TransparentAnimated"] = 3151, ["TransparentColorLerp"] = 2900,
            ["TransparentAnimatedColorLerp"] = 2900, ["TransparentBelowSnow"] = 2400,
            ["TerrainHard"] = 2000, ["TerrainFade"] = 2001, ["TerrainFadeRough"] = 2001, ["TerrainWater"] = 2001,
            ["TerrainWaterPolluted"] = 2001, ["MapEdgeTerrain"] = 2000, ["TerrainHardLinearBurn"] = 2000,
            ["TerrainFadeLinearBurn"] = 2001, ["TerrainFadeRoughLinearBurn"] = 2001, ["TerrainFadeRoughLinearAdd"] = 2001,
            ["TerrainFadeRoughSoftLight"] = 2001, ["TerrainLavaShallow"] = 2000, ["TerrainEdge"] = 1999, ["TerrainCurtain"] = 3175,
            ["WaterDepth"] = 2000, ["FogOfWar"] = 3175, ["LightOverlay"] = 3100, ["EdgeShadow"] = 2950,
            ["SunShadow"] = 3170, ["SunShadowFade"] = 3175, ["Snow"] = 2401,
            ["Mote"] = 3000, ["MoteGlow"] = 3151, ["MotePulse"] = 3151, ["MoteGlowPulse"] = 3151, ["MoteGlowPulseLow"] = 2990,
            ["MoteGlowPulseLink"] = 3151, ["MoteGlowFlicker"] = 3151, ["MoteGlowMasked"] = 3151, ["MoteGlowParentRotation"] = 3151,
            ["MotePawnBodyColor"] = 3151, ["MotePawnBodyGlow"] = 3151, ["MoteChargingPulse"] = 2900, ["MoteDistorted"] = 3151,
            ["MoteGlowDistorted"] = 3151, ["MoteBestowWarmup"] = 3152, ["MoteGlowDistortBackground"] = 3151,
            ["MoteGlowCircularScrollingDistortion"] = 3151, ["MoteLargeDistortionWave"] = 3151, ["MoteHeatDistortion"] = 3152,
            ["MoteHeatDistortionIntense"] = 3152, ["MotePsychicConditionCauser"] = 3152, ["MotePsychicSkipFlash"] = 3152,
            ["MotePsychicSkipInner"] = 3152, ["MotePsychicSkipRing"] = 3152, ["MotePsychicWarmupWordOf"] = 3152,
            ["MotePsychicWarmupNeuroquake"] = 3152, ["MoteActivatedVoidStructure"] = 3152, ["MoteApocritonPulse"] = 3152,
            ["MoteHateChant"] = 3152, ["MoteHateChantShadow"] = 3152, ["MoteMultiplyCircular"] = 3151,
            ["MoteMultiplyCircularGrayscale"] = 3151, ["MoteMultiplyAddCircular"] = 3151, ["MoteMultiplyAddCircularGrayscale"] = 3151,
            ["MoteGlowCircularScrolling"] = 3151, ["MoteCircularSparks"] = 3151, ["MoteGradientScan"] = 3151,
            ["MoteSoftScannerGlow"] = 3151, ["MoteProximityScannerRadius"] = 3151, ["MoteMechGestatorGlow"] = 3151,
            ["MotePollutionPump"] = 3151, ["MoteSubcoreEncoder"] = 3151, ["MoteHeatDiffusion"] = 3151, ["MoteMultiplyAddScroll"] = 3151,
            ["MoteBeam"] = 3151, ["MoteIncineratorBeam"] = 3151, ["MoteHellfireCannon_Aim"] = 3151,
            ["MoteHellfireCannon_Charge"] = 3151, ["MoteHellfireCannon_Target"] = 3151, ["MoteBouncing"] = 3151,
            ["MoteBouncingRotating"] = 3151, ["MoteWater"] = 3000, ["Ember"] = 3151, ["EmberGlow"] = 3151,
            ["VertexColor"] = 2901, ["SolidColor"] = 2900, ["SolidColorBehind"] = 2899, ["GrayscaleGUI"] = 3000,
            ["CutoutComplexUI"] = 3000, ["ExpandingIconUI"] = 3000, ["MetaOverlay"] = 4000, ["MetaOverlayDesaturated"] = 3999,
            ["Silhouette"] = 3250, ["Edgedetect"] = 2900, ["Wound"] = 2900, ["WoundSkin"] = 2900,
            ["Lightshaft"] = 2900, ["Metalblood"] = 2900, ["FirefoamOverlay"] = 2900, ["EndlessPit"] = 2900,
            ["FishShadow"] = 2900, ["CaveExitRope"] = 2900, ["BioferriteHarvester"] = 2900, ["BioferriteHarvestPulse"] = 2800,
            ["FogOverlay"] = 3169, ["BillowOverlay"] = 3169, ["GroundFog"] = 3000, ["CloudOverlay"] = 3151,
            ["RainOverlay"] = 3201, ["RainOverlayGlobal"] = 3201, ["GlowOverlay"] = 3201, ["GlowAnimated"] = 3151,
            ["MovingShadesOverlay"] = 3201, ["GasRotating"] = 3151, ["OxygenOverlayIndoors"] = 3170, ["VacuumOverlay"] = 3170,
            ["VacuumOverlayParticles"] = 3201, ["VacuumOverlayScreen"] = 3201, ["PollutionCloud"] = 3000,
            ["Darkness"] = 3180, ["AdditiveChangeHue"] = 3151, ["UnlitAdditive"] = 3700, ["BlitExact"] = 2000,
            ["Gravship"] = 3180, ["GravshipBlit"] = 2000, ["GravshipDistortion"] = 3178, ["GravshipShadow"] = 3176,
            ["GravshipDownwash"] = 3201, ["GravshipLensFlare"] = 3201, ["GravshipChromaKey"] = 4000,
            ["GravshipMask"] = 3160, ["GravshipMaskMasked"] = 3160, ["IndoorMaskMasked"] = 3160, ["IndoorMask"] = 3160,
            ["RoofedOutdoorMask"] = 3165, ["ShadowMask"] = 3165, ["FilledMask"] = 3160, ["RitualStencil"] = 2000,
            ["PawnSilhouetteStencil"] = 2000, ["PawnSilhouetteStencilColorAnimated"] = 3151, ["PawnSilhouetteStencilGlow"] = 3151,
            ["HighlightRing"] = 3000, ["RitualGlow"] = 3151, ["RitualGlowSingleRay"] = 3151, ["RitualOutline"] = 3151,
            ["RitualSmoke"] = 3151, ["RitualSmokeNoMask"] = 3151, ["PsychicRitualCandleMote"] = 3155,
            ["PsychicDistortionRibbon"] = 3152, ["PsyfocusMeditationPulse"] = 3152, ["VoidNodeDistortion"] = 3251,
            ["VoidNodeParallax"] = 3000, ["FerroBlob"] = 3000, ["FerroWave"] = 3000, ["HoraxianSnake"] = 3000,
            ["RevenantDeath"] = 3151, ["BulletShieldPsychic"] = 3151, ["Stars"] = 1000, ["Sun"] = 1001, ["WorldText"] = 3610
        };

        public static int RenderQueueFor(string name)
        {
            string key = ShortName(name);
            if (key.Length == 0)
            {
                return 2000;
            }

            if (ShaderDefRegistry.TryGet(key, out ShaderDefInfo def))
            {
                return def.RenderQueue;
            }

            return QueueByName.TryGetValue(key, out int queue) ? queue : 2000;
        }

        public static Shader Find(string name)
        {
            if (name is null)
            {
                return null;
            }

            if (!cache.TryGetValue(name, out var shader))
            {
                shader = new Shader { name = name };
                cache[name] = shader;
            }

            return shader;
        }

        private static readonly Dictionary<int, Texture> globalTextures = new();

        public static void SetGlobalTexture(string name, Texture value)
        {
            globalTextures[PropertyToID(name)] = value;
        }

        public static void SetGlobalTexture(int nameID, Texture value)
        {
            globalTextures[nameID] = value;
        }

        internal static Texture GetGlobalTexture(int nameID)
        {
            return globalTextures.TryGetValue(nameID, out var texture) ? texture : null;
        }

        private static readonly Dictionary<int, float> globalFloats = new();
        private static readonly Dictionary<int, Vector4> globalVectors = new();
        private static readonly Dictionary<int, Matrix4x4> globalMatrices = new();

        public static void SetGlobalFloat(int nameID, float value)
        {
            globalFloats[nameID] = value;
        }

        public static float GetGlobalFloat(int nameID)
        {
            return globalFloats.TryGetValue(nameID, out var value) ? value : 0f;
        }

        public static void SetGlobalVector(int nameID, Vector4 value)
        {
            globalVectors[nameID] = value;
        }

        public static Vector4 GetGlobalVector(int nameID)
        {
            return globalVectors.TryGetValue(nameID, out var value) ? value : default;
        }

        internal static bool HasGlobalFloat(int nameID)
        {
            return globalFloats.ContainsKey(nameID);
        }

        internal static bool HasGlobalVector(int nameID)
        {
            return globalVectors.ContainsKey(nameID);
        }

        public static void SetGlobalMatrix(int nameID, Matrix4x4 value)
        {
            globalMatrices[nameID] = value;
        }

        public static void SetGlobalMatrix(string name, Matrix4x4 value)
        {
            SetGlobalMatrix(PropertyToID(name), value);
        }

        internal static bool HasGlobalMatrix(int nameID)
        {
            return globalMatrices.ContainsKey(nameID);
        }

        internal static Matrix4x4 GetGlobalMatrix(int nameID)
        {
            return globalMatrices.TryGetValue(nameID, out Matrix4x4 value) ? value : Matrix4x4.identity;
        }

        public static void SetGlobalInt(int nameID, int value)
        {
            globalFloats[nameID] = value;
        }
    }
}
