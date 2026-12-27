namespace UnityEngine
{
    internal sealed class ShaderDefMetadata
    {
        public bool FlipTextureST = true;
        public string CullMode;
        public Dictionary<string, byte> TextureWrapOverrides;
    }

    internal static class ShaderDefMetadataRegistry
    {
        private static readonly Dictionary<string, ShaderDefMetadata> Metadata = Build();

        internal static bool TryGet(string name, out ShaderDefMetadata metadata)
        {
            return Metadata.TryGetValue(name, out metadata);
        }

        private static Dictionary<string, ShaderDefMetadata> Build()
        {
            var result = new Dictionary<string, ShaderDefMetadata>(StringComparer.OrdinalIgnoreCase);
            result["BillowOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MainTex2"] = 1,
                },
            };
            result["BioferriteHarvester"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["BioferriteHarvestPulse"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_DistortionTex"] = 1,
                },
            };
            result["BlitExact"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                CullMode = "None",
            };
            result["BuildingSquashNStretch"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                },
            };
            result["BulletShieldPsychic"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_DistortionTex"] = 1,
                },
            };
            result["CloudOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_ExtraTex"] = 1,
                },
            };
            result["Clouds"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_SunsetColorRamp"] = 2,
                    ["_NoiseTex"] = 1,
                    ["_CloudTex"] = 1,
                },
            };
            result["CutoutAnimated"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["CutoutComplexUI"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["CutoutTiling"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["Darkness"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["Ember"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["EmberGlow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["EndlessPit"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_NoiseTex"] = 1,
                },
            };
            result["ExpandingIconUI"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["FerroBlob"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_RippleTex"] = 1,
                },
            };
            result["FirefoamOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["FishShadow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["FogOfWar"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_DetailTex"] = 1,
                },
            };
            result["FogOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MainTex2"] = 1,
                },
            };
            result["GasRotating"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_RippleTex"] = 1,
                    ["_MainTex"] = 2,
                    ["_ToxGasTex"] = 2,
                    ["_RotGasTex"] = 2,
                    ["_DeadlifeDustTex"] = 2,
                },
            };
            result["GlowAnimated"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["GlowOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MainTex2"] = 1,
                    ["_NoiseTex"] = 1,
                },
            };
            result["Gravship"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["GravshipBlit"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["GravshipDistortion"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["GravshipDownwash"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["GravshipLensFlare"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_NoiseTex"] = 1,
                },
            };
            result["GravshipMaskMasked"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["GravshipShadow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["GrayscaleGUI"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["GroundFog"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["HoraxianSnake"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_RippleTex"] = 1,
                },
            };
            result["IndoorMaskMasked"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["Invisible"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_NoiseTex"] = 1,
                },
            };
            result["Lightshaft"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DustTex1"] = 1,
                },
            };
            result["MapEdgeTerrain"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["Metalblood"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_SpecularNoiseTex"] = 1,
                },
            };
            result["MetaOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                },
            };
            result["MetaOverlayDesaturated"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                },
            };
            result["MoteActivatedVoidStructure"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_NoiseTex"] = 1,
                },
            };
            result["MoteApocritonPulse"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_PulseTex"] = 1,
                },
            };
            result["MoteBeam"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_ExtraTexA"] = 1,
                    ["_ExtraTexB"] = 1,
                },
            };
            result["MoteBestowWarmup"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteBouncing"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_BounceTex"] = 1,
                },
            };
            result["MoteBouncingRotating"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_BounceTex"] = 1,
                    ["_RotationTex"] = 1,
                },
            };
            result["MoteChargingPulse"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_DistortionTex"] = 1,
                },
            };
            result["MoteCircularSparks"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 3,
                    ["_ExtraTex"] = 3,
                },
            };
            result["MoteDistorted"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DistortionTex"] = 1,
                },
            };
            result["MoteGlowCircularScrolling"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["MoteGlowCircularScrollingDistortion"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["MoteGlowDistortBackground"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteGlowDistorted"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DistortionTex"] = 1,
                },
            };
            result["MoteGlowFlicker"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_NoiseTex"] = 1,
                },
            };
            result["MoteGlowParentRotation"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteHateChant"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteHeatDiffusion"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MultiplyTex"] = 1,
                },
            };
            result["MoteHeatDistortion"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteHeatDistortionIntense"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["MoteHellfireCannon_Aim"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DistortionTex"] = 1,
                },
            };
            result["MoteHellfireCannon_Charge"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_RandomTex"] = 1,
                },
            };
            result["MoteHellfireCannon_Target"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_ScanTex"] = 1,
                },
            };
            result["MoteIncineratorBeam"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_AgeScalarNoise"] = 1,
                    ["_GradientTex"] = 2,
                },
            };
            result["MoteLargeDistortionWave"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_NoiseTex"] = 1,
                },
            };
            result["MoteMechGestatorGlow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MistTex"] = 1,
                },
            };
            result["MoteMultiplyAddCircular"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DistortionTex"] = 1,
                    ["_MultiplyTex"] = 1,
                    ["_MainTex"] = 2,
                },
            };
            result["MoteMultiplyAddCircularGrayscale"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MultiplyTex"] = 1,
                    ["_DistortionTex"] = 1,
                },
            };
            result["MoteMultiplyAddScroll"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MultiplyTexA"] = 1,
                    ["_MultiplyTexB"] = 1,
                    ["_DistortionTex"] = 1,
                    ["_DetailTex"] = 1,
                },
            };
            result["MoteMultiplyCircular"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DistortionTex"] = 1,
                    ["_MultiplyTex"] = 1,
                },
            };
            result["MoteMultiplyCircularGrayscale"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MultiplyTex"] = 1,
                    ["_DistortionTex"] = 1,
                },
            };
            result["MotePollutionPump"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MultiplyTex"] = 1,
                },
            };
            result["MoteProximityScannerRadius"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_ScanTex"] = 2,
                    ["_SmokeTex"] = 1,
                },
            };
            result["MotePsychicConditionCauser"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MotePsychicSkipFlash"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_Noise"] = 1,
                },
            };
            result["MotePsychicSkipInner"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["MotePsychicSkipRing"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MotePsychicWarmupNeuroquake"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                },
            };
            result["MotePsychicWarmupWordOf"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteSoftScannerGlow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteSubcoreEncoder"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["MoteWater"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["MovingShadesOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["OrbitalDebris"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["OxygenOverlayIndoors"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_Tex"] = 1,
                    ["_NoiseTex"] = 1,
                },
            };
            result["PawnSilhouetteStencil"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["PawnSilhouetteStencilColorAnimated"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["PawnSilhouetteStencilGlow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["PollutionCloud"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_FadeTex"] = 1,
                },
            };
            result["PsychicDistortionRibbon"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["PsychicRitualCandleMote"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["PsyfocusMeditationPulse"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["RainOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MainTex2"] = 1,
                },
            };
            result["RainOverlayGlobal"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MainTex2"] = 1,
                },
            };
            result["RevenantDeath"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["RitualGlow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["RitualGlowSingleRay"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_ExtraTex"] = 1,
                },
            };
            result["RitualOutline"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_GradientTex"] = 1,
                },
            };
            result["RitualSmoke"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_SmokeTex1"] = 1,
                    ["_SmokeTex2"] = 1,
                    ["_DistortionTex"] = 1,
                },
            };
            result["RitualSmokeNoMask"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_SmokeTex1"] = 1,
                    ["_SmokeTex2"] = 1,
                    ["_DistortionTex"] = 1,
                },
            };
            result["Snow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_PollutedTex"] = 1,
                    ["_MacroTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                },
            };
            result["Stars"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["Sun"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["TerrainCurtain"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                    ["_MaskTex"] = 2,
                },
            };
            result["TerrainEdge"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                },
            };
            result["TerrainFade"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["TerrainFadeLinearBurn"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_BurnTex"] = 1,
                },
            };
            result["TerrainFadeRough"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                },
            };
            result["TerrainFadeRoughLinearAdd"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_BurnTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                },
            };
            result["TerrainFadeRoughLinearBurn"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_BurnTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                },
            };
            result["TerrainFadeRoughSoftLight"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_BurnTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                },
            };
            result["TerrainHard"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["TerrainHardLinearBurn"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_BurnTex"] = 1,
                },
            };
            result["TerrainLavaShallow"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                    ["_NoiseTex"] = 1,
                    ["_MaskTex"] = 1,
                },
            };
            result["TerrainWater"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                CullMode = "None",
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                    ["_WaterReflectionTex"] = 1,
                    ["_NoiseTex"] = 1,
                },
            };
            result["TerrainWaterPolluted"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                CullMode = "None",
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_AlphaAddTex"] = 1,
                    ["_WaterReflectionTex"] = 1,
                    ["_NoiseTex"] = 1,
                    ["_BurnTex"] = 1,
                },
            };
            result["Transparent"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                },
            };
            result["TransparentAnimated"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["TransparentAnimatedColorLerp"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["TransparentBelowSnow"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                },
            };
            result["UnlitAdditive"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["VacuumOverlay"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["VacuumOverlayParticles"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MainTex2"] = 1,
                    ["_NoiseTex"] = 1,
                },
            };
            result["VacuumOverlayScreen"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            result["VoidNodeDistortion"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DistortionTex"] = 1,
                },
            };
            result["VoidNodeParallax"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_DustTex"] = 1,
                },
            };
            result["WaterDepth"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                CullMode = "None",
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_RippleTex"] = 1,
                },
            };
            result["WorldIce"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_SecondaryTex"] = 1,
                    ["_MaskTex"] = 2,
                    ["_MacroTex"] = 1,
                },
            };
            result["WorldOcean"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_MacroTex"] = 1,
                },
            };
            result["WorldOverlayAdditiveTwoSided"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["WorldOverlayTransparent"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["WorldOverlayTransparentLitPollution"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                },
            };
            result["WorldTerrain"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 1,
                    ["_SecondaryTex"] = 1,
                    ["_MaskTex"] = 2,
                    ["_MacroTex"] = 1,
                },
            };
            result["WorldText"] = new ShaderDefMetadata
            {
                FlipTextureST = true,
                CullMode = "None",
            };
            result["Wound"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
                TextureWrapOverrides = new Dictionary<string, byte>(StringComparer.OrdinalIgnoreCase)
                {
                    ["_MainTex"] = 2,
                    ["_MaskTex"] = 2,
                },
            };
            result["WoundSkin"] = new ShaderDefMetadata
            {
                FlipTextureST = false,
            };
            return result;
        }
    }
}
