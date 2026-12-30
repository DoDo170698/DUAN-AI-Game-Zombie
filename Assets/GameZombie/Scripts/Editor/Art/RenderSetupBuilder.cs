using System;
using GameZombie.Client;
using GraphicsTier = GameZombie.Client.GraphicsTier;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace GameZombie.Editor
{
    /// <summary>
    /// Writes the four graphics tiers: one Quality Level, URP asset and renderer each, plus the shared volume profile.
    /// The numbers come from 07-rendering-plan.md section 1.1. Safe to run again.
    /// </summary>
    public static class RenderSetupBuilder
    {
        private const string Settings = "Assets/Settings";
        private const string Volumes = BuildPaths.Root + "/Art/Volumes";
        private const string GlobalProfile = Volumes + "/VP_Global.asset";
        private const string MirrorShader = BuildPaths.Root + "/Art/Shaders/Weather/GZ_Mirror.shader", MirrorDepth = BuildPaths.Root + "/Art/Shaders/Weather/GZ_MirrorDepth.compute";
        private const string AirShader = BuildPaths.Root + "/Art/Shaders/Weather/GZ_Air.shader", AirGather = BuildPaths.Root + "/Art/Shaders/Weather/GZ_AirGather.compute",
            CastShader = BuildPaths.Root + "/Art/Shaders/Weather/GZ_LampCast.shader";

        // GPUResidentDrawerMode.InstancedDrawing; the enum lives in an assembly this one does not reference.
        private const int InstancedDrawing = 1;
        private const float TemplateDetailBias = 2f;

        private sealed class Tier
        {
            public GraphicsTier Name;
            public float RenderScale, ShadowDistance, DetailBias = 1f;
            public int ShadowMap, Cascades, MipmapLimit, MirrorSteps, AirLayers, Lamps, Casts, CastSize;
            public SoftShadowQuality SoftShadows;
            public bool LampShadows, Occlusion, OcclusionHalfSize;
            public string RendererPath => Settings + "/PC_" + Name + "_Renderer.asset";
            /// <summary>With the decal buffers for normals and smoothness, which rain writes. Dry stages must not pay for them.</summary>
            public string RainRendererPath => Settings + "/PC_" + Name + "_Rain_Renderer.asset";
            public string AssetPath => Settings + "/PC_" + Name + "_RPAsset.asset";
        }

        // In the order of GraphicsTier.
        private static readonly Tier[] Tiers =
        {
            new Tier { Name = GraphicsTier.Low, RenderScale = 0.59f, ShadowMap = 1024, Cascades = 1, ShadowDistance = 20f, MipmapLimit = 2,
                SoftShadows = SoftShadowQuality.Low },
            new Tier { Name = GraphicsTier.Medium, RenderScale = 0.67f, Lamps = 8, Casts = 2, CastSize = 512, ShadowMap = 2048, Cascades = 2, ShadowDistance = 30f, MipmapLimit = 1,
                SoftShadows = SoftShadowQuality.Low, LampShadows = true, Occlusion = true, OcclusionHalfSize = true },
            new Tier { Name = GraphicsTier.High, RenderScale = 0.86f, MirrorSteps = 32, AirLayers = 48, Lamps = 16, Casts = 3, CastSize = 1024, ShadowMap = 2048, Cascades = 2, ShadowDistance = 35f,
                SoftShadows = SoftShadowQuality.Medium, LampShadows = true, Occlusion = true, OcclusionHalfSize = true },
            new Tier { Name = GraphicsTier.Ultra, RenderScale = 1f, MirrorSteps = 56, AirLayers = 64, Lamps = 24, Casts = 4, CastSize = 1536, DetailBias = 1.5f, ShadowMap = 4096, Cascades = 4, ShadowDistance = 60f,
                SoftShadows = SoftShadowQuality.High, LampShadows = true, Occlusion = true }
        };

        [MenuItem("GameZombie/Build Render Setup")]
        public static void Build()
        {
            VolumeProfile profile = BuildProfile();
            foreach (Tier tier in Tiers) BuildTier(tier, profile);
            // The GPU Resident Drawer needs both.
            var graphics = new SerializedObject(GraphicsSettings.GetGraphicsSettings());
            Field(graphics, "m_BrgStripping").intValue = (int)BatchRendererGroupStrippingMode.KeepAll;
            graphics.ApplyModifiedPropertiesWithoutUndo();
            PlayerSettings.SetStaticBatchingForPlatform(BuildTarget.StandaloneWindows64, false);
            BuildQualityLevels();
            AssetDatabase.SaveAssets();
            Debug.Log("GameZombie render setup built.");
        }

        private static VolumeProfile BuildProfile()
        {
            BuildPaths.EnsureFolder(Volumes);
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(GlobalProfile);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, GlobalProfile);
            }
            // Compared with ACES on the night scene: ACES turned shade black and teal into plain blue.
            Component<Tonemapping>(profile).mode.Override(TonemappingMode.Neutral);
            // Warm pools of lamp light against the cold night. Chosen from pictures of nine grades in the alley, the market and
            // the station: deep shade gives the lamps and the flashlight their weight, and hides nothing the player needs.
            var grade = Component<ColorAdjustments>(profile);
            grade.postExposure.Override(BrightnessVolume.GradeExposure);
            grade.contrast.Override(22f);
            grade.saturation.Override(9f);
            // An eye, and every camera, gets used to sodium light: what is lit by it alone looks nearly white after a minute, and
            // the shade blue. With the lamps as yellow as they are, plaster, road and skin had all the same colour of mustard.
            var white = Component<WhiteBalance>(profile);
            white.temperature.Override(-18f);
            white.tint.Override(0f);
            var tones = Component<SplitToning>(profile);
            tones.shadows.Override(new Color(0.42f, 0.49f, 0.56f));
            tones.highlights.Override(new Color(0.54f, 0.5f, 0.45f));
            tones.balance.Override(-15f);
            // Without this a plaster wall right under a sodium lamp clips to lemon yellow: red and green reach white long before
            // blue does. Film loses colour in its highlights instead, so do the brightest surfaces here.
            var curves = Component<ColorCurves>(profile);
            curves.lumVsSat.Override(new TextureCurve(new[]
            {
                new Keyframe(0f, 0.5f, 0f, 0f), new Keyframe(0.55f, 0.5f, 0f, 0f), new Keyframe(0.8f, 0.46f, -0.25f, -0.25f), new Keyframe(1f, 0.385f, -0.4f, 0f)
            }, 0.5f, false, new Vector2(0f, 1f)));
            // A fifth less of orange only; signs, blood and plants keep their colours.
            curves.hueVsSat.Override(new TextureCurve(new[]
            {
                new Keyframe(0.02f, 0.5f, 0f, 0f), new Keyframe(0.105f, 0.4f, 0f, 0f), new Keyframe(0.2f, 0.5f, 0f, 0f), new Keyframe(0.9f, 0.5f, 0f, 0f)
            }, 0.5f, true, new Vector2(0f, 1f)));
            var bloom = Component<Bloom>(profile);
            bloom.threshold.Override(0.92f);
            bloom.intensity.Override(0.5f);
            bloom.scatter.Override(0.7f);
            // Not stronger: a dark edge would hide the damage vignette of the HUD.
            var vignette = Component<Vignette>(profile);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.5f);
            var grain = Component<FilmGrain>(profile);
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.15f);
            grain.response.Override(0.8f);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        private static T Component<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component)) return component;
            component = profile.Add<T>();
            component.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(component, profile);
            return component;
        }

        private static void BuildTier(Tier tier, VolumeProfile profile)
        {
            CopyOnce(Settings + "/PC_RPAsset.asset", tier.AssetPath);
            // In the order of RainView.DryRenderer and RainRenderer.
            var renderers = new[] { BuildRenderer(tier, tier.RendererPath, false), BuildRenderer(tier, tier.RainRendererPath, true) };

            var asset = BuildPaths.Load<UniversalRenderPipelineAsset>(tier.AssetPath);
            asset.renderScale = tier.RenderScale;
            asset.upscalingFilter = UpscalingFilterSelection.STP;
            asset.msaaSampleCount = 1;
            asset.supportsHDR = true;
            asset.colorGradingMode = ColorGradingMode.HighDynamicRange;
            asset.shadowDistance = tier.ShadowDistance;
            asset.shadowCascadeCount = tier.Cascades;
            asset.supportsCameraDepthTexture = true;
            asset.supportsCameraOpaqueTexture = false;
            asset.volumeProfile = profile;

            var fields = new SerializedObject(asset);
            Field(fields, "m_RendererDataList").arraySize = renderers.Length;
            for (int i = 0; i < renderers.Length; i++) Field(fields, "m_RendererDataList").GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
            Field(fields, "m_DefaultRendererIndex").intValue = 0;
            Field(fields, "m_MainLightShadowmapResolution").intValue = tier.ShadowMap;
            Field(fields, "m_AdditionalLightShadowsSupported").boolValue = tier.LampShadows;
            Field(fields, "m_SoftShadowsSupported").boolValue = true;
            Field(fields, "m_SoftShadowQuality").intValue = (int)tier.SoftShadows;
            Field(fields, "m_UseAdaptivePerformance").boolValue = false;
            Field(fields, "m_GPUResidentDrawerMode").intValue = InstancedDrawing;
            // Walls hide most of the level from any one spot.
            Field(fields, "m_GPUResidentDrawerEnableOcclusionCullingInCameras").boolValue = true;
            Field(fields, "m_LightProbeSystem").intValue = (int)LightProbeSystem.ProbeVolumes;
            Field(fields, "m_ReflectionProbeBlending").boolValue = true;
            Field(fields, "m_ReflectionProbeBoxProjection").boolValue = true;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
        }

        private static UniversalRendererData BuildRenderer(Tier tier, string path, bool rain)
        {
            CopyOnce(Settings + "/PC_Renderer.asset", path);
            var renderer = BuildPaths.Load<UniversalRendererData>(path);
            renderer.renderingMode = RenderingMode.ForwardPlus;
            renderer.depthPrimingMode = DepthPrimingMode.Auto;
            BuildOcclusion(renderer, tier);
            BuildDecals(renderer, rain);
            BuildMirror(renderer, tier.MirrorSteps);
            BuildAir(renderer, tier);
            EditorUtility.SetDirty(renderer);
            return renderer;
        }

        private static void BuildOcclusion(UniversalRendererData renderer, Tier tier)
        {
            ScriptableRendererFeature occlusion = renderer.rendererFeatures.Find(feature => feature is ScreenSpaceAmbientOcclusion)
                ?? throw new InvalidOperationException(renderer.name + " has no ambient occlusion feature.");
            occlusion.SetActive(tier.Occlusion);
            var fields = new SerializedObject(occlusion);
            SerializedProperty settings = Field(fields, "m_Settings");
            settings.FindPropertyRelative("Downsample").boolValue = tier.OcclusionHalfSize;
            // Enum order in URP: high, medium, low.
            settings.FindPropertyRelative("Samples").intValue = tier.OcclusionHalfSize ? 1 : 0;
            settings.FindPropertyRelative("Intensity").floatValue = 0.6f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(occlusion);
        }

        /// <summary>Stains on the walls. The depth prepass that DBuffer decals need is already there for ambient occlusion.</summary>
        private static void BuildDecals(UniversalRendererData renderer, bool rain)
        {
            ScriptableRendererFeature decals = renderer.rendererFeatures.Find(feature => feature is DecalRendererFeature);
            if (decals == null) decals = AddFeature<DecalRendererFeature>(renderer, "Decals");
            var fields = new SerializedObject(decals);
            SerializedProperty settings = Field(fields, "m_Settings");
            // Enum orders in URP: automatic, DBuffer, screen space; then albedo, albedo and normal, everything. The stains
            // on dry walls are colour only; GZ_WetGround makes the street smooth through the same buffer.
            settings.FindPropertyRelative("technique").intValue = 1;
            settings.FindPropertyRelative("maxDrawDistance").floatValue = 60f;
            settings.FindPropertyRelative("dBufferSettings").FindPropertyRelative("surfaceData").intValue = rain ? 2 : 0;
            fields.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(decals);
        }

        /// <summary>The lamps in the wet street. A tier without them does not get the feature at all.</summary>
        private static void BuildMirror(UniversalRendererData renderer, int steps)
        {
            if (steps == 0) return;
            ScriptableRendererFeature mirror = renderer.rendererFeatures.Find(feature => feature is StreetMirrorFeature);
            if (mirror == null) mirror = AddFeature<StreetMirrorFeature>(renderer, "Street Mirror");
            var fields = new SerializedObject(mirror);
            Field(fields, "_shader").objectReferenceValue = BuildPaths.Load<Shader>(MirrorShader);
            Field(fields, "_depth").objectReferenceValue = BuildPaths.Load<ComputeShader>(MirrorDepth);
            Field(fields, "_steps").intValue = steps;
            fields.ApplyModifiedPropertiesWithoutUndo();
            mirror.Create();
            EditorUtility.SetDirty(mirror);
        }

        /// <summary>The light in the damp air, the gleam of baked lamps on wet ground and the shadows of the walkers. Medium has no air, Low nothing of it.</summary>
        private static void BuildAir(UniversalRendererData renderer, Tier tier)
        {
            if (tier.Lamps == 0) return;
            ScriptableRendererFeature air = renderer.rendererFeatures.Find(feature => feature is StreetAirFeature);
            if (air == null) air = AddFeature<StreetAirFeature>(renderer, "Street Air");
            var fields = new SerializedObject(air);
            Field(fields, "_shader").objectReferenceValue = BuildPaths.Load<Shader>(AirShader);
            Field(fields, "_gather").objectReferenceValue = BuildPaths.Load<ComputeShader>(AirGather);
            Field(fields, "_cells").vector3IntValue = new Vector3Int(160, 90, tier.AirLayers);
            Field(fields, "_lamps").intValue = tier.Lamps;
            Field(fields, "_castShader").objectReferenceValue = BuildPaths.Load<Shader>(CastShader);
            Field(fields, "_casts").intValue = tier.Casts;
            Field(fields, "_castSize").intValue = tier.CastSize;
            // At 0.005 the cones under the lamps were lost in the pictures. RenderLook +air shows other strengths.
            Field(fields, "_haze").floatValue = 0.012f;
            fields.ApplyModifiedPropertiesWithoutUndo();
            air.Create();
            EditorUtility.SetDirty(air);
        }

        private static T AddFeature<T>(UniversalRendererData renderer, string name) where T : ScriptableRendererFeature
        {
            var added = ScriptableObject.CreateInstance<T>();
            added.name = name;
            AssetDatabase.AddObjectToAsset(added, renderer);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(added, out string _, out long id);
            var list = new SerializedObject(renderer);
            SerializedProperty features = Field(list, "m_RendererFeatures"), map = Field(list, "m_RendererFeatureMap");
            int index = features.arraySize++;
            features.GetArrayElementAtIndex(index).objectReferenceValue = added;
            map.arraySize = features.arraySize;
            map.GetArrayElementAtIndex(index).longValue = id;
            list.ApplyModifiedPropertiesWithoutUndo();
            return added;
        }

        private static void BuildQualityLevels()
        {
            var settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            SerializedProperty levels = Field(settings, "m_QualitySettings");
            if (levels.arraySize != Tiers.Length || levels.GetArrayElementAtIndex(0).FindPropertyRelative("name").stringValue != Tiers[0].Name.ToString())
            {
                // The template's last level is the PC one; the four tiers start as copies of it.
                levels.MoveArrayElement(levels.arraySize - 1, 0);
                levels.arraySize = 1;
                levels.arraySize = Tiers.Length;
            }
            for (int i = 0; i < Tiers.Length; i++)
            {
                SerializedProperty level = levels.GetArrayElementAtIndex(i);
                level.FindPropertyRelative("name").stringValue = Tiers[i].Name.ToString();
                level.FindPropertyRelative("customRenderPipeline").objectReferenceValue = BuildPaths.Load<UniversalRenderPipelineAsset>(Tiers[i].AssetPath);
                level.FindPropertyRelative("globalTextureMipmapLimit").intValue = Tiers[i].MipmapLimit;
                level.FindPropertyRelative("lodBias").floatValue = TemplateDetailBias * Tiers[i].DetailBias;
                level.FindPropertyRelative("vSyncCount").intValue = 0;
                level.FindPropertyRelative("excludedTargetPlatforms").arraySize = 0;
            }
            Field(settings, "m_CurrentQuality").intValue = (int)GraphicsTier.High;
            SerializedProperty defaults = Field(settings, "m_PerPlatformDefaultQuality");
            for (int i = 0; i < defaults.arraySize; i++)
                defaults.GetArrayElementAtIndex(i).FindPropertyRelative("second").intValue = (int)GraphicsTier.High;
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void CopyOnce(string from, string to)
        {
            if (AssetDatabase.AssetPathExists(to)) return;
            if (!AssetDatabase.CopyAsset(from, to)) throw new InvalidOperationException("Cannot copy " + from + " to " + to);
        }

        private static SerializedProperty Field(SerializedObject owner, string field) =>
            owner.FindProperty(field) ?? throw new InvalidOperationException(owner.targetObject.GetType().Name + " has no serialized field " + field);
    }
}
