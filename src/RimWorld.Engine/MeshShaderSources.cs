namespace RimWorld.Engine;

internal static class MeshShaderSources
{
    internal static readonly bool CutoutPlantAlpha0Enabled = IsOptIn("RIMWORLD_OPENGL_PLANT_ALPHA0");
    internal static readonly bool StarsAlphaDiscardEnabled = IsOptIn("RIMWORLD_OPENGL_STARS_ALPHA_DISCARD");
    internal static readonly bool StarsMipEnabled = IsOptIn("RIMWORLD_OPENGL_STARS_MIP");
    internal static readonly bool TerrainLandEarlyEnabled = IsOptIn("RIMWORLD_OPENGL_TERRAIN_LAND_EARLY");

    internal static bool IsOptIn(string variable)
    {
        string value = Environment.GetEnvironmentVariable(variable);
        return string.Equals(value, "on", StringComparison.OrdinalIgnoreCase)
            || string.Equals(value, "1", StringComparison.Ordinal)
            || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    internal static string SpecializeTerrainMode(string source, int terrainMode)
    {
        if (!source.Contains("uniform int uTerrainMode;", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Mesh shader does not declare uTerrainMode");
        }

        string specialized = source.Replace("uniform int uTerrainMode;", $"const int uTerrainMode = {terrainMode};", StringComparison.Ordinal);
        if (terrainMode == 35 && CutoutPlantAlpha0Enabled)
        {
            const string discardBranch = """
                    if (plant.a < uAlphaCutoff)
                    {
                        discard;
                    }
                    """;
            const string zeroBranch = """
                    if (plant.a < uAlphaCutoff)
                    {
                        FragColor = vec4(0.0);
                        return;
                    }
                    """;
            specialized = specialized.Replace(discardBranch, zeroBranch, StringComparison.Ordinal);
        }

        return specialized;
    }

    internal static string SpecializeWorldFragment(string source, int terrainMode, int worldFastPath)
    {
        string specialized = SpecializeTerrainMode(source, terrainMode);
        const string declaration = "uniform int uWorldFastPath;";
        if (!specialized.Contains(declaration, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Mesh shader does not declare uWorldFastPath");
        }

        string result = specialized.Replace(declaration, $"const int uWorldFastPath = {worldFastPath};", StringComparison.Ordinal);
        if (terrainMode is 1 or 57 && TerrainLandEarlyEnabled)
        {
            result = result.Replace("const int uTerrainLandEarly = 0;", "const int uTerrainLandEarly = 1;", StringComparison.Ordinal);
        }

        if (terrainMode == 54 && (StarsAlphaDiscardEnabled || StarsMipEnabled))
        {
            const string originalStars = "    if (uTerrainMode == 54)\n    {\n        FragColor = textureLod(uTex, uniUv, 0.0);\n        return;\n    }\n";
            string sample = StarsMipEnabled ? "texture(uTex, uniUv)" : "textureLod(uTex, uniUv, 0.0)";
            string replacement = StarsAlphaDiscardEnabled
                ? "    if (uTerrainMode == 54)\n    {\n        vec4 star = " + sample
                    + ";\n        if (star.a <= 0.001)\n        {\n            discard;\n        }\n        FragColor = star;\n        return;\n    }\n"
                : "    if (uTerrainMode == 54)\n    {\n        FragColor = " + sample
                    + ";\n        return;\n    }\n";
            if (!result.Contains(originalStars, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Stars shader branch was not found");
            }

            result = result.Replace(originalStars, replacement, StringComparison.Ordinal);
        }

        return result;
    }

    internal static string SpecializeCutoutPlantNoFall(string source)
    {
        int startMatch = source.IndexOf("if (uTerrainMode == 35)", StringComparison.Ordinal);
        int endMatch = source.IndexOf("if (uTerrainMode == 36)", startMatch + 1, StringComparison.Ordinal);
        if (startMatch < 0 || endMatch < 0)
        {
            throw new InvalidOperationException("CutoutPlant shader branch was not found");
        }

        int start = source.LastIndexOf('\n', startMatch) + 1;
        int end = source.LastIndexOf('\n', endMatch) + 1;
        string noFallBranch = CutoutPlantAlpha0Enabled
            ? """
            if (uTerrainMode == 35)
            {
                vec4 plant = texture(uTex, uv);
                FragColor = plant * step(uAlphaCutoff, plant.a);
                return;
            }
            """
            : """
            if (uTerrainMode == 35)
            {
                vec4 plant = texture(uTex, uv);
                if (plant.a < uAlphaCutoff)
                {
                    discard;
                }
                FragColor = plant;
                return;
            }
            """;
        return source[..start] + noFallBranch + source[end..];
    }

    internal const string Vertex = """
        #version 330 core
        layout(location = 0) in vec3 aPos;
        layout(location = 1) in vec3 aUv;
        layout(location = 2) in vec4 aColor;
        layout(location = 3) in vec3 aNormal;
        layout(location = 4) in vec2 aUv2;
        layout(location = 5) in vec4 aInstance0;
        layout(location = 6) in vec4 aInstance1;
        layout(location = 7) in vec4 aInstance2;
        layout(location = 8) in vec4 aInstance3;
        uniform mat4 uViewProj;
        uniform mat4 uWorldToCamera;
        uniform mat4 uModel;
        uniform int uInstanced;
        uniform int uTerrainMode;
        uniform vec3 uCamPos;
        uniform vec3 uCastVect;
        uniform vec4 uColor;
        uniform float uSwayHead;
        uniform float uPlantWindSwayEnabled;
        out vec2 vUv;
        out vec2 vUv2;
        out vec4 vColor;
        out vec3 vNormal;
        out vec3 vWorldPos;
        out vec3 vObjectPos;
        out vec4 vClip;
        flat out float vFallSeed;
        void main()
        {
            vec3 pos = aPos;
            if ((uTerrainMode == 35 || uTerrainMode == 36) && uPlantWindSwayEnabled > 0.5)
            {
                const float Freq = 0.15;
                const float Amp = 0.1;
                vec3 windOffset = vec3(sin(uSwayHead * Freq + aPos.x * 4.0), 0.0, sin(uSwayHead * Freq + aPos.z * 4.0)) * Amp;
                pos += windOffset * aColor.a;
            }
            vUv = aUv.xy;
            vUv2 = aUv2;
            vColor = uTerrainMode == 29 ? mix(uColor, vec4(1.0), aColor.r) : aColor;
            vObjectPos = aPos;
            vFallSeed = aUv.z;
            mat4 model = uModel;
            if (uInstanced != 0)
            {
                model = mat4(aInstance0, aInstance1, aInstance2, aInstance3);
            }
            vec4 worldPos = model * vec4(pos, 1.0);
            if (uTerrainMode == 28 || uTerrainMode == 29)
            {
                worldPos.xyz += uCastVect * aColor.a;
            }
            if (uTerrainMode == 54 || uTerrainMode == 55)
            {
                mat3 viewRotation = mat3(uWorldToCamera);
                vec3 cameraWorldPos = -(uWorldToCamera[3].xyz * viewRotation);
                worldPos.xyz += cameraWorldPos;
            }
            vWorldPos = worldPos.xyz;
            vNormal = mat3(model) * aNormal;
            vClip = uViewProj * worldPos;
            if (uTerrainMode == 54 || uTerrainMode == 55)
            {
                vClip.z = vClip.w;
            }
            gl_Position = vClip;
        }
        """;

    internal const string Fragment = """
        #version 330 core
        in vec2 vUv;
        in vec2 vUv2;
        in vec4 vColor;
        in vec3 vNormal;
        in vec3 vWorldPos;
        in vec3 vObjectPos;
        in vec4 vClip;
        flat in float vFallSeed;
        out vec4 FragColor;
        uniform sampler2D uTex;
        uniform vec4 uColor;
        uniform vec3 uCamPos;
        uniform mat4 uWorldToCamera;
        uniform int uGlow;
        uniform sampler2D uMacroTex;
        uniform sampler2D uSecondaryTex;
        uniform sampler2D uMaskTex;
        uniform int uTerrainMode;
        uniform vec3 uSunDir;
        uniform sampler2D uCloudTex;
        uniform sampler2D uNoiseTex;
        uniform sampler2D uSunsetTex;
        uniform vec2 uSeed;
        uniform float uFinalOpacity;
        uniform float uGameTime;
        uniform float uSunEnabled;
        uniform float uBackgroundEnabled;
        uniform vec4 uMainTexST;
        uniform float uFlipTextureST;
        uniform float uAlphaCutoff;
        uniform vec4 uColorTwo;
        uniform int uWorldFastPath;
        const int uTerrainLandEarly = 0;
        uniform vec4 uEffectParams;
        uniform vec4 uEffectParams2;
        uniform float uEffectGameSeconds;
        uniform sampler2D uAlphaAddTex;
        uniform sampler2D uDetailTex;
        uniform sampler2D uWaterOutputTex;
        uniform sampler2D uRippleTex;
        uniform sampler2D uWaterOffsetTex;
        uniform vec4 uWaterDepthParams;
        uniform float uWaterUseOffset;
        uniform sampler2D uWaterReflectionTex;
        uniform sampler2D uPollutedTex;
        uniform sampler2D uBurnTex;
        uniform sampler2D uFallColorDestination;
        uniform vec4 uWaterCastVectSun;
        uniform vec4 uWaterCastVectMoon;
        uniform vec2 uMainCameraScreenParams;
        uniform float uDayPercent;
        uniform float uLightsourceShineSizeReduction;
        uniform float uLightsourceShineIntensity;
        uniform float uWorldBlend;
        uniform vec4 uBurnColor;
        uniform vec4 uBurnScale;
        uniform vec2 uScrollSpeed;
        uniform vec3 uFallColorSource;
        uniform vec2 uFallTransitionRange;
        uniform vec3 uFallParams;
        uniform vec3 uFallSource;
        uniform vec3 uFallDestination;
        uniform vec2 uFallRange;
        float roughFade(vec2 position, float rawAlpha)
        {
            float noise = texture(uAlphaAddTex, position * 2.0).r * 0.333
                        + texture(uAlphaAddTex, position * 5.0).g * 0.333
                        + texture(uAlphaAddTex, position * 10.0).b * 0.333;
            float alpha = mix(rawAlpha, noise, 0.6);
            alpha -= 0.4 * 0.5;
            alpha /= 0.4;
            float clampSpeed = 1.5;
            alpha = clamp(alpha, max(rawAlpha * clampSpeed - clampSpeed + 1.0, 0.0), min(rawAlpha * clampSpeed, 1.0));
            return alpha;
        }
        vec2 flipV(vec2 uv)
        {
            return vec2(uv.x, mix(uv.y, 1.0 - uv.y, uFlipTextureST));
        }
        float waterDiffuseIntensity(vec3 normal, vec3 lightDirection)
        {
            float current = dot(-lightDirection, normal);
            float vertical = dot(-lightDirection, vec3(0.0, 0.0, 1.0));
            if (current < vertical)
            {
                return pow(current / vertical, 100.0) * 0.5;
            }
            return (1.0 - pow(1.0 - (current - vertical) / (1.0 - vertical), 5.0)) * 0.5 + 0.5;
        }
        float waterSpecularIntensity(vec3 normal, vec3 lightDirection, vec3 viewDirection)
        {
            return pow(max(0.0, dot(reflect(-lightDirection, normal), viewDirection)), uLightsourceShineSizeReduction) * uLightsourceShineIntensity;
        }
        vec3 calculateWaterViewDirection(vec2 pos)
        {
            float fovPerPixel = 0.2 / max(uMainCameraScreenParams.x, uMainCameraScreenParams.y);
            return normalize(vec3(pos.x * uMainCameraScreenParams.x * -fovPerPixel, pos.y * uMainCameraScreenParams.y * -fovPerPixel, -1.0));
        }
        vec4 calculateWaterColor(float diffuse, float specular)
        {
            return texture(uTex, vec2(diffuse, 1.0 - specular));
        }
        float waterRoughFade(vec2 position, float rawAlpha)
        {
            const float noiseImportance = 0.6;
            const float exPart = 1.0 - noiseImportance;
            float noise = texture(uAlphaAddTex, flipV(position * 2.0)).r * 0.333
                        + texture(uAlphaAddTex, flipV(position * 5.0)).g * 0.333
                        + texture(uAlphaAddTex, flipV(position * 10.0)).b * 0.333;
            float alpha = mix(rawAlpha, noise, noiseImportance);
            alpha -= (1.0 - exPart) * 0.5;
            alpha /= exPart;
            const float clampSpeed = 1.5;
            return clamp(alpha, max(rawAlpha * clampSpeed - clampSpeed + 1.0, 0.0), min(rawAlpha * clampSpeed, 1.0));
        }
        vec3 softLight(vec3 base, vec3 blend)
        {
            vec3 limit = step(vec3(0.5), blend);
            return mix(2.0 * base * blend + base * base * (1.0 - 2.0 * blend),
                       sqrt(max(base, vec3(0.0))) * (2.0 * blend - 1.0) + (2.0 * base) * (1.0 - blend),
                       limit);
        }
        vec4 renderWater(bool polluted)
        {
            const float WaterRippleIntensity = 0.002;
            const float SunDistanceReduction = 50.0;
            const float ParallaxFactor = 0.2;
            const float ReflectionIntensityDay = 0.04;
            const float ReflectionIntensityNight = 0.06;
            const float ReflectionDistance = 10.0;
            const float ReflectionScale = 3.0;
            const float ReflectionSpeed = 0.003;
            vec2 screenBase = (vClip.xy / vClip.w) * 0.5 + 0.5;
            vec2 postex = vec2(vClip.x, -vClip.y) / vClip.w;
            vec2 waterUv = vObjectPos.xz / 16.0;
            vec3 viewDirection = calculateWaterViewDirection(postex);
            vec2 texelSize = 1.0 / vec2(textureSize(uWaterOutputTex, 0));
            float heighttl = texture(uWaterOutputTex, vec2(screenBase.x - texelSize.x * 0.5, screenBase.y - texelSize.y * 0.5)).r - 0.5;
            float heighttr = texture(uWaterOutputTex, vec2(screenBase.x + texelSize.x * 0.5, screenBase.y - texelSize.y * 0.5)).r - 0.5;
            float heightbl = texture(uWaterOutputTex, vec2(screenBase.x - texelSize.x * 0.5, screenBase.y + texelSize.y * 0.5)).r - 0.5;
            float heightbr = texture(uWaterOutputTex, vec2(screenBase.x + texelSize.x * 0.5, screenBase.y + texelSize.y * 0.5)).r - 0.5;
            float hdx = (heighttr + heightbr) - (heighttl + heightbl);
            float hdy = (heightbl + heightbr) - (heighttl + heighttr);
            float dist = length(vec2(dFdx(waterUv.x), dFdy(waterUv.y)));
            float colorA = max(vColor.a, 1e-4);
            vec3 normal = normalize(vec3(hdx, hdy, dist / colorA / WaterRippleIntensity));
            vec3 castVectorSun = normalize(vec3(-uWaterCastVectSun.x, -uWaterCastVectSun.z, -SunDistanceReduction));
            float specularIntensitySun = waterSpecularIntensity(normal, castVectorSun, viewDirection);
            float diffuseIntensitySun = waterDiffuseIntensity(normal, castVectorSun);
            vec3 castVectorMoon = normalize(vec3(-uWaterCastVectMoon.x, -uWaterCastVectMoon.z, -SunDistanceReduction));
            float specularIntensityMoon = waterSpecularIntensity(normal, castVectorMoon, viewDirection);
            float diffuseIntensityMoon = waterDiffuseIntensity(normal, castVectorMoon);
            float moonW = uWaterCastVectMoon.w;
            float sunW = uWaterCastVectSun.w;
            float lightDenom = max(moonW + sunW, 1e-4);
            vec4 litCol = mix(calculateWaterColor(diffuseIntensitySun, specularIntensitySun),
                              calculateWaterColor(diffuseIntensityMoon, specularIntensityMoon), moonW / lightDenom);
            float sunAmount = length(vec2(moonW, sunW));
            vec4 finalCol = mix(calculateWaterColor(0.0, 0.0), litCol, sunAmount) * vColor;
            float adjustedDay = 2.0 * mix(uDayPercent, 1.0 - uDayPercent, step(uDayPercent, 0.5));
            vec2 aspect2 = vec2(1.0, uMainCameraScreenParams.y / uMainCameraScreenParams.x);
            float reflectionIntensity = mix(ReflectionIntensityNight, ReflectionIntensityDay, adjustedDay);
            vec2 reflectionUV = (mix(waterUv / 16.0, postex * aspect2 * 0.5 + 0.5, ParallaxFactor)
                               + vec2(uEffectGameSeconds * ReflectionSpeed)) * ReflectionScale + normal.xz * ReflectionDistance;
            finalCol.rgb += (1.0 - 2.0 * texture(uWaterReflectionTex, flipV(reflectionUV)).rgb) * reflectionIntensity;
            finalCol.a = waterRoughFade(waterUv, finalCol.a);
            finalCol.xyz = mix(finalCol.xyz, finalCol.xyz + texture(uNoiseTex, flipV(waterUv)).xyz - vec3(0.5), 0.025);
            if (polluted)
            {
                vec4 burnTex = texture(uBurnTex, flipV(waterUv * uBurnScale.xy + uEffectGameSeconds * uScrollSpeed));
                burnTex.rgb = mix(burnTex.rgb, vec3(0.5), 1.0 - burnTex.a * uBurnColor.a);
                finalCol.rgb = softLight(finalCol.rgb, burnTex.rgb);
            }
            return finalCol * uColor;
        }
        float waterDepthSampleHeight(vec2 originUv, vec2 flow, vec2 phaseOffsets, float rotate, float cycleOffset)
        {
            mat2 rot = mat2(cos(rotate), sin(rotate), -sin(rotate), cos(rotate));
            vec2 uvRotated = rot * originUv + uEffectGameSeconds * phaseOffsets * 0.00055;
            float timeLoopScale = 4.0;
            float time = mod(uEffectGameSeconds * 0.75, timeLoopScale);
            float phase0 = time + cycleOffset;
            float phase1 = time + cycleOffset - timeLoopScale;
            float heighta = textureLod(uRippleTex, uvRotated * uWaterDepthParams.w * 15.0 - flow * phase0 * 0.05, 0.0).r;
            float heightb = textureLod(uRippleTex, uvRotated * uWaterDepthParams.w * 15.0 - flow * phase1 * 0.05, 0.0).r;
            float flowLerp = smoothstep(0.0, 1.0, abs(phase0 / timeLoopScale));
            return mix(heighta, heightb, flowLerp);
        }
        vec4 renderWaterDepth()
        {
            vec2 origin = vObjectPos.xz / max(uWaterDepthParams.xy, vec2(1.0));
            vec2 flow = vec2(0.0);
            if (uWaterUseOffset > 0.5)
            {
                flow = textureLod(uWaterOffsetTex, vec2(origin.x, 1.0 - origin.y), 0.0).xy;
            }
            float cycle = textureLod(uRippleTex, origin, 0.0).x * 2.0 - 1.0;
            float heighta = waterDepthSampleHeight(origin, flow, vec2(0.0, 5.0), 0.3, cycle);
            float heightb = waterDepthSampleHeight(origin, flow, vec2(2.1, 3.333), -0.35, cycle);
            float heightc = waterDepthSampleHeight(origin, flow, vec2(-2.3, 1.877), -0.8, cycle);
            float heightd = waterDepthSampleHeight(origin, flow, vec2(3.312, 0.444), 0.65, cycle);
            float height = (heighta * heightb * heightc * heightd - 0.0625) * uWaterDepthParams.z;
            float depthWeight = vColor.a;
            return vec4(height, 0.0, 0.0, depthWeight * depthWeight);
        }
        float fallRandCentered(float x)
        {
            return fract(sin(x) * 43758.5453);
        }
        float fallRand(float x)
        {
            return abs(fallRandCentered(x));
        }
        vec3 fallRgbToHsv(vec3 c)
        {
            vec4 K = vec4(0.0, -1.0 / 3.0, 2.0 / 3.0, -1.0);
            vec4 p = mix(vec4(c.bg, K.wz), vec4(c.gb, K.xy), step(c.b, c.g));
            vec4 q = mix(vec4(p.xyw, c.r), vec4(c.r, p.yzx), step(p.x, c.r));
            float d = q.x - min(q.w, q.y);
            float e = 1.0e-10;
            return vec3(abs(q.z + (q.w - q.y) / (6.0 * d + e)), d / (q.x + e), q.x);
        }
        vec3 fallHsvToRgb(vec3 c)
        {
            vec4 K = vec4(1.0, 2.0 / 3.0, 1.0 / 3.0, 3.0);
            vec3 p = abs(fract(c.xxx + K.xyz) * 6.0 - K.www);
            return c.z * mix(K.xxx, clamp(p - K.xxx, 0.0, 1.0), c.y);
        }
        float cloudCoverAt(vec2 uv)
        {
            uv.x += uGameTime * 0.0002 + uSeed.x;
            vec2 distortionUV = uv * 10.0;
            distortionUV.y += uGameTime * 0.015 + uSeed.x;
            distortionUV.x *= 2.0;
            vec2 distortion = 1.0 - 2.0 * texture(uNoiseTex, vec2(distortionUV.x, -distortionUV.y)).xy;
            uv += distortion * 0.0015;
            float u = mix(uv.x, 1.0 - uv.x, step(0.5, fract(uSeed.y)));
            float cover = textureLod(uCloudTex, flipV(vec2(u, uv.y)), 0.0).r;
            cover = smoothstep(0.2, 0.5, pow(cover, 0.5)) * cover;
            return cover;
        }
        vec2 sphereCoordsToUV(vec3 n)
        {
            float ax = abs(n.x), ay = abs(n.y), az = abs(n.z);
            float maxAxis, uc, vc;
            if (ax >= ay && ax >= az) { maxAxis = ax; vc = n.y; uc = n.x > 0.0 ? -n.z : n.z; }
            else if (ay >= ax && ay >= az) { maxAxis = ay; uc = n.x; vc = n.y > 0.0 ? -n.z : n.z; }
            else { maxAxis = az; vc = n.y; uc = n.z > 0.0 ? n.x : -n.x; }
            return vec2(0.5 * (uc / maxAxis + 1.0), 0.5 * (vc / maxAxis + 1.0));
        }
        vec3 sunLight(vec3 normal)
        {
            if (dot(uSunDir, uSunDir) < 1e-6)
            {
                return vec3(1.0);
            }
            float light = 1.0 - (dot(normal, normalize(uSunDir)) * 0.5 + 0.5);
            float t = clamp((light - 0.45) / 0.1, 0.0, 1.0);
            return mix(vec3(0.482, 0.603, 0.682), vec3(1.0), t);
        }
        float worldOceanSpecular(vec3 normal, vec3 lightDir)
        {
            vec3 viewDirection = -vec3(uWorldToCamera[0][2], uWorldToCamera[1][2], uWorldToCamera[2][2]);
            return 0.15 * pow(max(0.0, dot(reflect(-lightDir, normal), viewDirection)), 15.0);
        }
        void main()
        {
            if (uTerrainMode == 56)
            {
                mat3 viewRotation = mat3(uWorldToCamera);
                vec3 cameraWorldPos = -(uWorldToCamera[3].xyz * viewRotation);
                vec3 rayDir = normalize(vWorldPos - cameraWorldPos);
                vec3 closestPoint = cameraWorldPos - dot(cameraWorldPos, rayDir) * rayDir;
                float dist = length(closestPoint);
                float nearOutlineFactor = clamp(1.0 - abs((dist - 100.0) / 16.0), 0.0, 1.0);
                if (uWorldFastPath > 0 && nearOutlineFactor <= 0.0)
                {
                    discard;
                }
                float light = dot(closestPoint / max(dist, 1e-4), -uSunDir) / 2.0 + 0.5;
                light = mix(0.02, 0.3, pow(light, 2.0));
                float glow = pow(nearOutlineFactor, 3.0) * light * 2.0;
                FragColor = vec4(vec3(0.706, 0.839, 1.0) * glow, 1.0);
                return;
            }
            if (uTerrainMode == 3)
            {
                vec3 normal = normalize(vWorldPos);
                vec4 fin = vColor;
                float blur = max(length(vec2(dFdx(vColor.a), dFdy(vColor.a))), 1e-5);
                fin.a = clamp((vColor.a - 0.5) / blur + 0.5, 0.0, 1.0);
                if (fin.a <= 0.0)
                {
                    discard;
                }
                fin.rgb += pow(clamp(vUv.x / 4500.0, 0.0, 1.0), 0.8) * 0.12;
                fin.rgb *= sunLight(normal);
                FragColor = fin;
                return;
            }
            if (uTerrainMode == 11)
            {
                vec3 normal = normalize(vWorldPos);
                vec4 fin = vColor;
                float blur = max(length(vec2(dFdx(vColor.a), dFdy(vColor.a))), 1e-5);
                float aa = (vColor.a - 0.5) / blur + 0.5;
                if (aa < 0.0)
                {
                    discard;
                }
                fin.a = clamp(aa, 0.0, 1.0) * uFinalOpacity;
                fin.rgb += pow(clamp(vUv.x / 4500.0, 0.0, 1.0), 0.8) * 0.12;
                fin.rgb *= sunLight(normal);
                FragColor = fin;
                return;
            }
            if (uTerrainMode == 12)
            {
                float a = vColor.a;
                if (vUv.x > 0.02 && vUv.y > 0.02)
                {
                    a = 0.0;
                }
                if (a <= 0.0)
                {
                    discard;
                }
                FragColor = vec4(vColor.rgb, a);
                return;
            }
            if (uTerrainMode == 4)
            {
                vec3 normal = normalize(vWorldPos);
                vec4 fin = texture(uTex, vUv);
                fin *= vColor * uColor;
                fin.rgb *= sunLight(normal);
                if (fin.a < 0.1)
                {
                    discard;
                }
                FragColor = fin;
                return;
            }
            if (uTerrainMode == 5)
            {
                vec3 normal = normalize(vWorldPos);
                vec4 fin = texture(uTex, sphereCoordsToUV(normal) * vec2(16.0, -16.0));
                fin *= vColor * uColor;
                fin.rgb *= sunLight(normal);
                FragColor = fin;
                return;
            }
            if (uTerrainMode == 6)
            {
                vec4 fin = texture(uTex, vUv) * uColor;
                if (fin.a <= 0.0)
                {
                    discard;
                }
                FragColor = fin;
                return;
            }
            if (uTerrainMode == 7)
            {
                vec4 fin = texture(uTex, vUv) * uColor;
                if (fin.a <= 0.5)
                {
                    discard;
                }
                FragColor = fin;
                return;
            }
            if (uTerrainMode == 8)
            {
                if (vColor.a <= 0.5)
                {
                    discard;
                }
                FragColor = vColor;
                return;
            }
            if (uTerrainMode == 9)
            {
                vec3 normal = normalize(vWorldPos);
                vec4 fin = vec4(0.173, 0.204, 0.259, 1.0);
                fin.rgb *= sunLight(normal);
                fin.rgb += worldOceanSpecular(normal, uSunDir);
                fin.a = 1.0;
                FragColor = fin;
                return;
            }
            if (uTerrainMode == 10)
            {
                vec3 normal = normalize(vWorldPos);
                vec3 sunDir = uSunDir;
                float NdotL = dot(normal, -sunDir);
                mat3 viewRotation = mat3(uWorldToCamera);
                vec3 cameraWorldPos = -(uWorldToCamera[3].xyz * viewRotation);
                float NdotV = dot(normal, normalize(cameraWorldPos));
                float sunsetPercent = 1.0 - smoothstep(-0.2, 0.2, NdotL);
                vec3 atmosphere = textureLod(uSunsetTex, vec2(sunsetPercent, 0.0), 0.0).rgb;
                float angle = atan(normal.z, normal.x) / 3.1415;
                vec2 uv = 0.5 + 0.5 * vec2(angle, normal.y);
                float cloudSample = cloudCoverAt(uv);
                vec3 normalS = normal - sunDir * 0.01;
                float angleS = atan(normalS.z, normalS.x) / 3.1415;
                vec2 uvS = 0.5 + 0.5 * vec2(angleS, normalS.y);
                float shadow = cloudCoverAt(uvS);
                float NdotVpos = max(NdotV, 0.0);
                float atmosphereBoost = mix(0.40, 0.3, uBackgroundEnabled);
                float primaryFresnel = clamp(1.0 - pow(NdotVpos, 0.1) + atmosphereBoost, 0.0, 1.0);
                float secondaryFresnel = clamp(NdotV + 0.7, 0.0, 1.0);
                float tertiaryFresnel = clamp((1.0 - pow(NdotVpos, 0.01)) * 60.0, 0.0, 1.0);
                float diffuse = smoothstep(-0.2, 0.2, NdotL) * uSunEnabled;
                float atmosphereOpacity = mix((primaryFresnel + tertiaryFresnel) * diffuse, 0.6, sunsetPercent) * secondaryFresnel;
                float alpha = mix(atmosphereOpacity, 1.0, cloudSample) * uFinalOpacity;
                vec3 applyShadow = mix(atmosphere, vec3(0.4, 0.4, 0.4), clamp(shadow - cloudSample, 0.0, 1.0));
                vec3 applyCloud = mix(applyShadow, vec3(0.9, 0.9, 0.95), cloudSample);
                vec3 applyNightCloud = mix(applyCloud, mix(vec3(0.0, 0.12, 0.2), vec3(0.25, 0.25, 0.35), cloudSample), 1.0 - diffuse);
                FragColor = vec4(applyNightCloud, alpha);
                return;
            }
            if (uTerrainMode == 1 || uTerrainMode == 57)
            {
                vec3 normal = normalize(vWorldPos);
                vec2 suv = sphereCoordsToUV(normal) * vec2(1.0, -1.0);
                vec4 landTexCol = texture(uTex, suv * 40.0);
                vec4 macroCol = texture(uMacroTex, suv * 3.0);
                vec4 terrain = landTexCol * macroCol;
                terrain.rgb += pow(min(vUv.x / 4500.0, 1.0), 0.8) * 0.12;
                vec3 sunlight = sunLight(normal);
                terrain.rgb *= sunlight;
                terrain.a = 1.0;
                if (uWorldFastPath >= 2)
                {
                    FragColor = terrain;
                    return;
                }
                vec4 maskTexCol = texture(uMaskTex, flipV(vUv2));
                if (uTerrainLandEarly > 0 && maskTexCol.a >= 0.9999)
                {
                    if (uWorldBlend == 0.0)
                    {
                        maskTexCol.rgb *= sunlight;
                        maskTexCol.a = 1.0;
                        FragColor = maskTexCol;
                        return;
                    }
                    if (maskTexCol.r < 0.5 && maskTexCol.g < 0.5 && maskTexCol.b < 0.5)
                    {
                        FragColor = vec4(maskTexCol.rgb * sunlight, 1.0);
                        return;
                    }
                    FragColor = terrain;
                    return;
                }
                vec4 secondaryTexCol = texture(uSecondaryTex, suv * 40.0);
                vec4 ocean = secondaryTexCol * macroCol;
                float elevY = min(vUv.y, 0.0);
                float depthBase = min(elevY / -320.0, 1.0);
                float depthFactor = uWorldFastPath > 0 ? depthBase * sqrt(max(depthBase, 0.0)) : pow(depthBase, 1.5);
                ocean *= 1.0 - depthFactor * 0.2;
                ocean = mix(ocean, vec4(0.173, 0.204, 0.259, 1.0), depthFactor);
                ocean.rgb += (1.0 - min(elevY / -100.0, 1.0)) * 0.07;
                ocean.rgb *= sunlight;
                ocean.rgb += worldOceanSpecular(normal, uSunDir);
                ocean.a = 1.0;
                if (uWorldBlend == 0.0)
                {
                    vec4 fin = maskTexCol;
                    fin.rgb *= sunlight;
                    fin.a = 1.0;
                    FragColor = mix(fin, ocean, 1.0 - maskTexCol.a);
                    return;
                }
                if (maskTexCol.r < 0.5 && maskTexCol.g < 0.5 && maskTexCol.b < 0.5)
                {
                    terrain = maskTexCol;
                    terrain.rgb *= sunlight;
                    terrain.a = 1.0;
                }
                FragColor = mix(terrain, ocean, 1.0 - maskTexCol.a);
                return;
            }
            if (uTerrainMode == 2)
            {
                vec3 normal = normalize(vWorldPos);
                vec2 suv = sphereCoordsToUV(normal) * vec2(1.0, -1.0);
                vec4 fin = texture(uTex, suv * 40.0);
                fin *= texture(uMacroTex, suv * 3.0);
                float elevY = min(vUv.y, 0.0);
                float depthBase = min(elevY / -320.0, 1.0);
                float depthFactor = uWorldFastPath > 0 ? depthBase * sqrt(max(depthBase, 0.0)) : pow(depthBase, 1.5);
                fin *= 1.0 - depthFactor * 0.2;
                fin = mix(fin, vec4(0.173, 0.204, 0.259, 1.0), depthFactor);
                fin.rgb += (1.0 - min(elevY / -100.0, 1.0)) * 0.07;
                fin.rgb *= sunLight(normal);
                fin.rgb += worldOceanSpecular(normal, uSunDir);
                fin.a = 1.0;
                FragColor = fin;
                return;
            }
            vec2 uniUv = vUv * uMainTexST.zw + uMainTexST.xy;
            vec2 uv = flipV(uniUv);
            if (uTerrainMode == 54)
            {
                FragColor = textureLod(uTex, uniUv, 0.0);
                return;
            }
            if (uTerrainMode == 55)
            {
                float val = max(1.0 - distance(vUv, vec2(0.5, 0.5)) * 2.0, 0.0);
                vec3 color = vec3(1.0, 0.847, 0.0) * pow(val, 4.0);
                color += val;
                color = min(color, vec3(1.0));
                color *= val;
                FragColor = vec4(color, 1.0);
                return;
            }
            if (uTerrainMode == 27)
            {
                float skyCover = vColor.a;
                vec4 skyContribution = uColor * (1.0 - skyCover);
                vec4 color = skyContribution + vColor;
                const float clampExtraFactor = 0.5;
                float clampBase = 1.0 + clampExtraFactor - clampExtraFactor * min(skyContribution.r, skyContribution.b);
                if (color.r > clampBase) color *= clampBase / color.r;
                if (color.g > clampBase) color *= clampBase / color.g;
                if (color.b > clampBase) color *= clampBase / color.b;
                FragColor = color * 0.5;
                return;
            }
            if (uTerrainMode == 62)
            {
                vec4 baked = texture(uTex, vUv);
                float skyCover = baked.a;
                vec4 skyContribution = uColor * (1.0 - skyCover);
                vec4 color = skyContribution + baked;
                const float clampExtraFactor = 0.5;
                float clampBase = 1.0 + clampExtraFactor - clampExtraFactor * min(skyContribution.r, skyContribution.b);
                if (color.r > clampBase) color *= clampBase / color.r;
                if (color.g > clampBase) color *= clampBase / color.g;
                if (color.b > clampBase) color *= clampBase / color.b;
                FragColor = color * 0.5;
                return;
            }
            if (uTerrainMode == 63)
            {
                FragColor = vColor;
                return;
            }
            if (uTerrainMode == 28)
            {
                FragColor = uColor;
                return;
            }
            if (uTerrainMode == 29)
            {
                FragColor = vColor;
                return;
            }
            if (uTerrainMode == 30)
            {
                FragColor = vColor * uColor;
                return;
            }
            if (uTerrainMode == 31)
            {
                vec2 fogUv = vec2(vWorldPos.x, -vWorldPos.z) / 64.0;
                FragColor = texture(uTex, fogUv) * texture(uDetailTex, fogUv * 8.0) * vColor * uColor;
                return;
            }
            if (uTerrainMode == 32)
            {
                FragColor = vec4(0.0);
                return;
            }
            if (uTerrainMode == 60)
            {
                if (texture(uTex, uv).a < 0.5)
                {
                    discard;
                }
                FragColor = vec4(0.0);
                return;
            }
            if (uTerrainMode == 20)
            {
                vec2 terrainUv = vec2(vWorldPos.x, vWorldPos.z) / 16.0;
                FragColor = texture(uTex, terrainUv) * uColor * vColor;
                return;
            }
            if (uTerrainMode == 26)
            {
                vec2 roughUv = vec2(vWorldPos.x, vWorldPos.z) / 16.0;
                vec4 rawCol = texture(uTex, roughUv) * vColor;
                rawCol.a = roughFade(roughUv, rawCol.a);
                FragColor = rawCol * uColor;
                return;
            }
            if (uTerrainMode == 49 || uTerrainMode == 50)
            {
                FragColor = renderWater(uTerrainMode == 50);
                return;
            }
            if (uTerrainMode == 52)
            {
                FragColor = renderWaterDepth();
                return;
            }
            if (uTerrainMode == 51)
            {
                vec2 snowUv = vObjectPos.xz / 16.0;
                snowUv.y = -snowUv.y;
                vec4 mainTexCol = texture(uTex, snowUv);
                vec4 pollutionTexCol = texture(uPollutedTex, snowUv / 2.0);
                float pollutionOpacity = vColor.r;
                vec4 snowColor = vColor;
                snowColor.r = 1.0;
                vec4 macroTexCol = texture(uMacroTex, snowUv / 4.0);
                float alphaOffset = texture(uAlphaAddTex, snowUv / 2.0).r * 0.333
                                  + texture(uAlphaAddTex, snowUv).g * 0.333
                                  + texture(uAlphaAddTex, snowUv * 8.0).b * 0.333;
                vec4 snowValue = mainTexCol * macroTexCol * snowColor;
                float interceptValue = alphaOffset * 0.4 + snowValue.a * 0.6;
                float alphaMultiplier = 0.6;
                if (interceptValue > 0.65) alphaMultiplier = 1.0;
                else if (interceptValue > 0.4) alphaMultiplier = 0.9;
                else if (interceptValue > 0.18) alphaMultiplier = 0.75;
                snowValue.a *= alphaMultiplier;
                float pollution = min(pollutionOpacity * (1.0 + (1.0 - snowValue.a * 0.5)), 1.0);
                snowValue.rgb = mix(snowValue.rgb, pollutionTexCol.rgb, pollution);
                FragColor = snowValue * uColor;
                return;
            }
            if (uTerrainMode == 22)
            {
                vec4 baseColor = texture(uTex, uv);
                vec4 mask = texture(uMaskTex, uv);
                float maskGate = clamp(mask.a * 255.0, 0.0, 1.0);
                float redPower = mask.r * maskGate;
                float greenPower = mask.g * maskGate;
                baseColor *= redPower * (uColor * vColor) + (1.0 - redPower);
                baseColor *= greenPower * uColorTwo + (1.0 - greenPower);
                if (baseColor.a < uAlphaCutoff)
                {
                    discard;
                }
                FragColor = baseColor;
                return;
            }
            if (uTerrainMode == 33)
            {
                vec4 bodyColor = texture(uTex, uv);
                if (bodyColor.a < 0.5)
                {
                    discard;
                }
                float bodyGray = dot(bodyColor.rgb, vec3(0.2126, 0.7152, 0.0722));
                vec2 texel = 1.0 / vec2(textureSize(uTex, 0));
                float mina = 1.0;
                float maxa = 0.0;
                for (int ang = 0; ang < 8; ++ang)
                {
                    float rang = 3.14159 * float(ang) / 4.0;
                    vec2 sc = uv + vec2(sin(rang) * texel.x * 3.0, cos(rang) * texel.y * 3.0);
                    float a = (sc.x < 0.0 || sc.x > 1.0 || sc.y < 0.0 || sc.y > 1.0) ? 0.0 : texture(uTex, sc).a;
                    mina = min(mina, a);
                    maxa = max(maxa, a);
                }
                float intensity = maxa - mina;
                vec2 cx0 = uv - vec2(texel.x * 4.0, 0.0);
                vec2 cx1 = uv + vec2(texel.x * 4.0, 0.0);
                vec2 cy0 = uv - vec2(0.0, texel.y * 4.0);
                vec2 cy1 = uv + vec2(0.0, texel.y * 4.0);
                float gx0 = (cx0.x < 0.0 || cx0.x > 1.0 || cx0.y < 0.0 || cx0.y > 1.0) ? 0.0 : dot(texture(uTex, cx0).rgb, vec3(0.2126, 0.7152, 0.0722));
                float gx1 = (cx1.x < 0.0 || cx1.x > 1.0 || cx1.y < 0.0 || cx1.y > 1.0) ? 0.0 : dot(texture(uTex, cx1).rgb, vec3(0.2126, 0.7152, 0.0722));
                float gy0 = (cy0.x < 0.0 || cy0.x > 1.0 || cy0.y < 0.0 || cy0.y > 1.0) ? 0.0 : dot(texture(uTex, cy0).rgb, vec3(0.2126, 0.7152, 0.0722));
                float gy1 = (cy1.x < 0.0 || cy1.x > 1.0 || cy1.y < 0.0 || cy1.y > 1.0) ? 0.0 : dot(texture(uTex, cy1).rgb, vec3(0.2126, 0.7152, 0.0722));
                float leastx = min(gx0, gx1);
                float leasty = min(gy0, gy1);
                float intensityInner = 0.0;
                if (bodyGray < leastx) intensityInner = max(intensityInner, clamp((leastx - bodyGray) * 35.0, 0.0, 1.0));
                if (bodyGray < leasty) intensityInner = max(intensityInner, clamp((leasty - bodyGray) * 35.0, 0.0, 1.0));
                intensityInner = max(intensityInner * 0.70, 0.45);
                vec4 outer = vec4(intensity, intensity, intensity, mix(bodyColor.a * 0.3, 1.0, intensity));
                vec4 inner = vec4(intensityInner, intensityInner, intensityInner, mix(bodyColor.a * 0.3, 1.0, intensityInner));
                FragColor = max(outer, inner) * uColor * vColor;
                return;
            }
            if (uTerrainMode == 34)
            {
                vec4 f = texture(uTex, uv);
                vec4 mask = texture(uMaskTex, uv);
                f *= mask.r * uColor + (1.0 - mask.r);
                f *= mask.g * uColorTwo + (1.0 - mask.g);
                float gray = dot(f.rgb, vec3(0.2126, 0.7152, 0.0722));
                FragColor = vec4(gray, gray, gray, f.a * vColor.a);
                return;
            }
            if (uTerrainMode == 35)
            {
                vec4 plant = texture(uTex, uv);
                if (plant.a < uAlphaCutoff)
                {
                    discard;
                }
                if (uFallParams.x == 0.0)
                {
                    FragColor = plant;
                    return;
                }
                vec3 hsv = fallRgbToHsv(plant.rgb);
                bool globalControls = uFallParams.z != 0.0;
                vec3 sourceHsv = globalControls ? fallRgbToHsv(uFallSource) : fallRgbToHsv(uFallColorSource);
                vec3 destinationHsv = globalControls
                    ? fallRgbToHsv(uFallDestination)
                    : fallRgbToHsv(texture(uFallColorDestination, vec2(fallRandCentered(vFallSeed * 3.0 + 5.0), 0.5)).rgb);
                float hueDifference = abs(sourceHsv.r - hsv.r);
                float hueDistance = min(hueDifference, 1.0 - hueDifference);
                vec3 delta = destinationHsv - sourceHsv;
                delta.r -= round(delta.r);
                vec2 fallRange = globalControls ? uFallRange : uFallTransitionRange;
                const float randomFactorRange = 2.0;
                float startIntensity = mix(-randomFactorRange, 0.0, fallRand(vFallSeed * 2.0 + 1.0));
                float endIntensity = mix(1.0, 1.0 + randomFactorRange, fallRand(vFallSeed * 4.0 - 3.0));
                float chromaKeyIntensity = 1.0 - smoothstep(fallRange.x, fallRange.y, hueDistance);
                float targetFallIntensity = clamp(mix(startIntensity, endIntensity, uFallParams.y), 0.0, 1.0);
                float lerpTarget = clamp(chromaKeyIntensity * targetFallIntensity, 0.0, 1.0);
                vec3 resultHsv = hsv + delta * lerpTarget;
                resultHsv.r = fract(resultHsv.r + 1.0);
                resultHsv.gb = clamp(resultHsv.gb, 0.0, 1.0);
                FragColor = vec4(fallHsvToRgb(resultHsv), plant.a);
                return;
            }
            if (uTerrainMode == 36)
            {
                FragColor = texture(uTex, uv);
                return;
            }
            if (uTerrainMode == 23)
            {
                vec4 cut = texture(uTex, uv) * uColor * vColor;
                if (cut.a < uAlphaCutoff)
                {
                    discard;
                }
                FragColor = cut;
                return;
            }
            if (uTerrainMode == 24)
            {
                FragColor = vColor * uColor;
                return;
            }
            if (uTerrainMode == 25)
            {
                FragColor = texture(uTex, uv) * uColor * vColor;
                return;
            }
            if (uTerrainMode == 41)
            {
                FragColor = texture(uTex, uv) * uColor * uColorTwo;
                return;
            }
            if (uTerrainMode == 42)
            {
                FragColor = clamp(texture(uTex, uv) * uColor * vColor * uColorTwo, 0.0, 1.0);
                return;
            }
            if (uTerrainMode == 43)
            {
                float interval = max(abs(uEffectParams.y), 0.0001);
                FragColor = texture(uTex, uv) * uColor * sin(uEffectParams.x / interval);
                return;
            }
            if (uTerrainMode == 44)
            {
                float interval = max(abs(uEffectParams.y), 0.0001);
                float pulse = uEffectParams.z + (sin(uEffectParams.x / interval) + 1.0) * 0.5 * (uEffectParams.w - uEffectParams.z);
                FragColor = clamp(texture(uTex, uv) * uColor * uColorTwo * pulse, 0.0, 1.0);
                return;
            }
            if (uTerrainMode == 45)
            {
                float interval = max(abs(uEffectParams.y), 0.0001);
                float pulse = (sin(uEffectParams.x / interval) + 1.0) * 0.5;
                FragColor = clamp(texture(uTex, uv) * uColor * pulse, 0.0, 1.0);
                return;
            }
            if (uTerrainMode == 46)
            {
                vec4 col = texture(uTex, uv);
                float noise = texture(uNoiseTex, vec2(uEffectGameSeconds * uEffectParams2.z)).r;
                float opacity = mix(uEffectParams2.x, uEffectParams2.y, noise);
                col.a *= opacity;
                FragColor = clamp(col * uColor * vColor * uColorTwo, 0.0, 1.0);
                return;
            }
            if (uTerrainMode == 47)
            {
                float mask = uEffectParams2.w + (1.0 - uEffectParams2.w) * texture(uMaskTex, uv).r;
                FragColor = clamp(texture(uTex, uv) * mask * uColor * vColor * uColorTwo, 0.0, 1.0);
                return;
            }
            if (uTerrainMode == 48)
            {
                vec4 color = texture(uTex, uv) * uColor * vColor;
                if (color.a <= 0.0)
                {
                    discard;
                }
                FragColor = color;
                return;
            }
            if (uTerrainMode == 40)
            {
                float coverage = texture(uTex, vUv).a;
                if (coverage <= 0.001)
                {
                    discard;
                }
                FragColor = vec4(uColor.rgb * vColor.rgb, uColor.a * vColor.a * coverage);
                return;
            }
            if (uTerrainMode == 58)
            {
                vec2 texCoord = vUv * uMainTexST.zw + uMainTexST.xy;
                vec2 centerDelta = 0.5 - texCoord;
                float angle = atan(centerDelta.y, centerDelta.x) - uEffectGameSeconds * uEffectParams.w;
                float offset = sin(angle * uEffectParams.z);
                float intensity = uEffectParams.y * length(centerDelta);
                vec2 sampleUv = flipV(texCoord + normalize(centerDelta) * offset * intensity);
                FragColor = texture(uTex, sampleUv) * uColor * vColor;
                return;
            }
            if (uTerrainMode == 21)
            {
                vec4 cutout = texture(uTex, uv) * uColor * vColor;
                if (cutout.a < uAlphaCutoff)
                {
                    discard;
                }
                FragColor = cutout;
                return;
            }
            FragColor = texture(uTex, uv) * uColor * vColor;
        }
        """;
}
