namespace Waylith.Rendering
{
    public unsafe static class ShaderRegistry
    {
        private static readonly Dictionary<string, Shader> registered = new(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> known = new(StringComparer.OrdinalIgnoreCase)
        {
            "Cutout", "Transparent", "TerrainHard", "TerrainFade", "FogOfWar", "TerrainFadeRough", "TerrainWater", "WaterDepth", "LightOverlay", "CutoutPlant",
            "CutoutComplex", "SunShadow", "EdgeShadow", "CutoutComplexUI", "GrayscaleGUI", "Mote", "MoteGlow", "MotePulse", "MoteGlowPulse", "MoteGlowPulseLow",
            "MoteGlowPulseLink", "MoteGlowFlicker", "MoteGlowMasked", "MoteGlowParentRotation", "MotePawnBodyColor", "MotePawnBodyGlow", "MoteChargingPulse", "MoteDistorted", "MoteGlowDistorted", "MoteBestowWarmup",
            "MoteGlowDistortBackground", "MoteGlowCircularScrollingDistortion", "MoteLargeDistortionWave", "MoteHeatDistortion", "MoteHeatDistortionIntense", "MotePsychicConditionCauser", "MotePsychicSkipFlash", "MotePsychicSkipInner", "MotePsychicSkipRing", "MotePsychicWarmupWordOf",
            "MotePsychicWarmupNeuroquake", "MoteActivatedVoidStructure", "MoteApocritonPulse", "MoteHateChant", "PsychicDistortionRibbon", "PsyfocusMeditationPulse", "GravshipDistortion", "Darkness", "VacuumOverlayScreen", "VoidNodeDistortion",
            "Invisible", "OrbitalDebris", "VacuumOverlay", "VacuumOverlayParticles", "Gravship", "GravshipBlit", "GravshipChromaKey", "GravshipMask", "GravshipMaskMasked", "IndoorMaskMasked",
            "GravshipShadow", "GravshipDownwash", "GravshipLensFlare", "TerrainCurtain", "MoteMultiplyCircular", "MoteMultiplyCircularGrayscale", "MoteMultiplyAddCircular", "MoteMultiplyAddCircularGrayscale", "MoteGlowCircularScrolling", "MoteCircularSparks",
            "MoteGradientScan", "MoteSoftScannerGlow", "MoteProximityScannerRadius", "MoteMechGestatorGlow", "MotePollutionPump", "MoteSubcoreEncoder", "MoteHeatDiffusion", "MoteHateChantShadow", "PsychicRitualCandleMote", "MoteMultiplyAddScroll",
            "MoteBeam", "MoteIncineratorBeam", "MoteHellfireCannon_Aim", "MoteHellfireCannon_Charge", "MoteHellfireCannon_Target", "MoteBouncing", "MoteBouncingRotating", "Edgedetect", "MetaOverlay", "MetaOverlayDesaturated",
            "Silhouette", "IndoorMask", "RoofedOutdoorMask", "ShadowMask", "Snow", "TerrainLavaShallow", "TerrainHardLinearBurn", "TerrainFadeLinearBurn", "TerrainFadeRoughLinearBurn", "PollutionCloud",
            "TerrainFadeRoughSoftLight", "TerrainFadeRoughLinearAdd", "TerrainWaterPolluted", "CutoutSkin", "CutoutHair", "CutoutSkinOverride", "CutoutSkinOverlay", "TransparentPostLight", "Wound", "WoundSkin",
            "CutoutOverlay", "CutoutWithOverlay", "VertexColor", "SolidColor", "SolidColorBehind", "MapEdgeTerrain", "TerrainEdge", "TransparentPlant", "MoteWater", "CutoutFlying",
            "CutoutFlying01", "AdditiveChangeHue", "BillowOverlay", "BioferriteHarvestPulse", "BioferriteHarvester", "BlitExact", "BuildingSquashNStretch", "BuildingWorking", "BulletShieldPsychic", "CaveExitRope",
            "CloudOverlay", "CutoutAnimated", "CutoutComplexBlend", "CutoutTiling", "Ember", "EmberGlow", "EndlessPit", "ExpandingIconUI", "FerroBlob", "FerroWave",
            "FilledMask", "FirefoamOverlay", "FishShadow", "FogOverlay", "GasRotating", "GlowAnimated", "GlowOverlay", "GroundFog", "HighlightRing", "HoraxianSnake",
            "Lightshaft", "Metalblood", "MovingShadesOverlay", "OxygenOverlayIndoors", "PawnSilhouetteStencil", "PawnSilhouetteStencilColorAnimated", "PawnSilhouetteStencilGlow", "RainOverlay", "RainOverlayGlobal", "RevenantDeath",
            "RitualGlow", "RitualGlowSingleRay", "RitualOutline", "RitualSmoke", "RitualSmokeNoMask", "RitualStencil", "SunShadowFade", "TransparentAnimated", "TransparentAnimatedColorLerp", "TransparentBelowSnow",
            "TransparentColorLerp", "TransparentColoredMask", "TransparentShaking", "UnlitAdditive", "VoidNodeParallax", "WorldTerrain", "WorldOcean", "UngeneratedPlanetParts", "WorldIce", "WorldOverlayAdditive",
            "WorldOverlayAdditiveTwoSided", "WorldOverlayTransparent", "WorldOverlayTransparentLit", "WorldOverlayTransparentLitPollution", "PlanetGlow", "Clouds", "Roads", "Rivers", "Stars", "WorldText",
            "Sun", "WorldOverlayCutout", "WorldVertexColor", "WorldVertexColorTransparent"
        };
        public static global::Waylith.Rendering.Shader Default;

        public static global::System.Boolean TryResolve(global::System.String keyOrPath, out global::Waylith.Rendering.Shader shader)
        {
            string key = Normalize(keyOrPath);
            if (registered.TryGetValue(key, out shader))
            {
                return true;
            }

            if (known.Contains(key))
            {
                shader = new Shader(key, key, null, null, null, null, null, null, null);
                registered[key] = shader;
                return true;
            }

            shader = default;
            return false;
        }

        public static void Clear()
        {
            registered.Clear();
            Default = null;
        }

        public static global::Waylith.Rendering.Shader Register(global::Waylith.Rendering.Shader shader)
        {
            if (shader is not null)
            {
                string key = Normalize(shader.get_Key());
                if (key.Length > 0)
                {
                    registered[key] = shader;
                }
            }

            return shader;
        }

        private static string Normalize(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "";
            }

            int slash = value.LastIndexOf('/');
            string key = slash >= 0 ? value[(slash + 1)..] : value;
            if (key.EndsWith(".shader", StringComparison.OrdinalIgnoreCase))
            {
                key = key[..^7];
            }

            return key;
        }
    }
}
