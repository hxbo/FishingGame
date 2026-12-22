using System;
using System.IO;
using Fishing.Audio;
using Fishing.Fish;
using Fishing.Game;
using Fishing.Tackle;
using Fishing.World;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Fishing.EditorTools
{
    /// <summary>
    /// 生成渲染设置、材质和湖边场景，可重复运行。
    /// 命令行：Unity -batchmode -projectPath ... -executeMethod Fishing.EditorTools.SceneBuilder.BuildSceneBatch
    /// </summary>
    public static class SceneBuilder
    {
        const string SettingsFolder = "Assets/Settings";
        const string MaterialFolder = "Assets/Materials";
        const string ModelFolder = "Assets/Models";
        const string SceneFolder = "Assets/Scenes";
        const string ScenePath = SceneFolder + "/Lake.unity";
        const string PlayerPath = "Build/FishingGame.exe";

        [MenuItem("Fishing/生成湖边场景")]
        public static void BuildScene()
        {
            foreach (string folder in new[] { SettingsFolder, MaterialFolder, ModelFolder, SceneFolder })
                Directory.CreateDirectory(folder);
            AssetDatabase.Refresh();

            ConfigureProject();
            ConfigurePipeline();
            Compose();
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] 场景已生成：" + ScenePath);
        }

        [MenuItem("Fishing/导出 Windows 程序")]
        public static void BuildPlayer()
        {
            BuildScene();
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = PlayerPath,
                target = BuildTarget.StandaloneWindows64,
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("导出失败：" + report.summary.result);
            Debug.Log("[SceneBuilder] 已导出：" + Path.GetFullPath(PlayerPath));
        }

        public static void BuildSceneBatch() => RunBatch(BuildScene);
        public static void BuildPlayerBatch() => RunBatch(BuildPlayer);

        static void RunBatch(Action action)
        {
            try
            {
                action();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        // ---- 项目和渲染设置 ----

        static void ConfigureProject()
        {
            PlayerSettings.companyName = "FishingGame";
            PlayerSettings.productName = "湖畔垂钓";
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = false;
        }

        static void ConfigurePipeline()
        {
            string rendererPath = SettingsFolder + "/LakeRenderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (renderer.postProcessData == null) Debug.LogWarning("[SceneBuilder] 找不到 URP 后处理资源，画面将没有后处理");
            EditorUtility.SetDirty(renderer);

            string pipelinePath = SettingsFolder + "/LakePipeline.asset";
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }
            // 水面的折射和深浅变化依赖这两张图。
            pipeline.supportsCameraDepthTexture = true;
            pipeline.supportsCameraOpaqueTexture = true;
            pipeline.supportsHDR = true;
            pipeline.msaaSampleCount = 4;
            pipeline.shadowDistance = 70f;
            pipeline.shadowCascadeCount = 3;

            // 这些属性没有公开的写入接口。
            var serialized = new SerializedObject(pipeline);
            SetInt(serialized, "m_MainLightShadowmapResolution", 2048);
            SetBool(serialized, "m_SoftShadowsSupported", true);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
                QualitySettings.vSyncCount = 1;
            }
            QualitySettings.SetQualityLevel(current, false);
        }

        static void SetInt(SerializedObject target, string name, int value)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property != null) property.intValue = value;
            else Debug.LogWarning("[SceneBuilder] 渲染设置缺少 " + name);
        }

        static void SetBool(SerializedObject target, string name, bool value)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property != null) property.boolValue = value;
            else Debug.LogWarning("[SceneBuilder] 渲染设置缺少 " + name);
        }

        // ---- 场景 ----

        static void Compose()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material sky = NewMaterial("Sky", "Skybox/Procedural");
            sky.SetFloat("_SunSize", 0.035f);
            sky.SetColor("_SkyTint", new Color(0.48f, 0.5f, 0.52f));
            sky.SetColor("_GroundColor", new Color(0.36f, 0.4f, 0.42f));

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(15f, 150f, 0f);

            // 场景里先打开雾，导出时才会保留雾的着色器变体。
            RenderSettings.skybox = sky;
            RenderSettings.sun = sun;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.008f;

            var water = new GameObject("Water Surface").AddComponent<WaterSurface>();
            BuildLake(water);
            Volume grading = BuildPostProcessing();

            // 玩家和手中的鱼竿
            var player = new GameObject("Player") { layer = LayerMask.NameToLayer("Ignore Raycast") };
            player.transform.position = new Vector3(0f, LakeBuilder.DockHeight + 0.05f, 4f);
            var body = player.AddComponent<CharacterController>();
            body.height = 1.75f;
            body.radius = 0.3f;
            body.center = new Vector3(0f, 0.9f, 0f);
            body.stepOffset = 0.35f;

            var eye = new GameObject("Main Camera") { tag = "MainCamera" };
            eye.transform.SetParent(player.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            var camera = eye.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 450f;
            camera.fieldOfView = 65f;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            eye.AddComponent<AudioListener>();

            var pivot = new GameObject("Rod Pivot").transform;
            pivot.SetParent(eye.transform, false);
            pivot.localPosition = new Vector3(0.24f, -0.3f, 0.38f);
            RodRig rod = BuildRod(pivot);
            HandRig hands = BuildHands(eye.transform, pivot);
            BuildReel(pivot, hands);

            // 钓组、鱼线和鱼
            Transform tackle = new GameObject("Tackle").transform;
            GameObject floatVisual = BuildFloat(tackle);
            GameObject lureVisual = BuildLure(tackle);

            var lineObject = new GameObject("Fishing Line");
            var lineRenderer = lineObject.AddComponent<LineRenderer>();
            lineRenderer.sharedMaterial = ColorMaterial("Line", new Color(0.82f, 0.88f, 0.9f), 0f, 0.6f);
            lineRenderer.shadowCastingMode = ShadowCastingMode.Off;
            var line = lineObject.AddComponent<FishingLine>();
            line.rod = rod;
            line.end = tackle;

            var fish = new GameObject("Fish").AddComponent<FishVisual>();
            AssignFishMaterials(fish);
            var sound = new GameObject("Audio").AddComponent<FishingAudio>();

            // 主流程
            var game = new GameObject("Game");
            var fishing = game.AddComponent<FishingController>();
            fishing.view = eye.transform;
            fishing.rodPivot = pivot;
            fishing.rod = rod;
            fishing.line = line;
            fishing.tackle = tackle;
            fishing.floatVisual = floatVisual;
            fishing.lureVisual = lureVisual;
            fishing.fishVisual = fish;
            fishing.hands = hands;
            fishing.sound = sound;

            var rig = player.AddComponent<PlayerRig>();
            rig.view = camera;
            rig.fishing = fishing;

            var day = game.AddComponent<DayCycle>();
            day.sun = sun;
            day.sky = sky;
            day.water = water;
            day.fishing = fishing;
            day.sound = sound;
            day.grading = grading;

            var hud = game.AddComponent<Hud>();
            hud.fishing = fishing;
            hud.day = day;

            var splash = new GameObject("Splash Effects").AddComponent<SplashEffects>();
            splash.fishing = fishing;
            splash.particle = ParticleMaterial();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("场景保存失败：" + ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void BuildLake(WaterSurface water)
        {
            var lake = new GameObject("Lake").AddComponent<LakeBuilder>();
            lake.waterSurface = water;
            lake.water = NewMaterial("Water", "Fishing/Water");
            lake.ground = ColorMaterial("Ground", Color.white, 0f, 0.12f);
            lake.rock = ColorMaterial("Rock", new Color(0.34f, 0.34f, 0.32f), 0f, 0.3f);
            lake.leaves = ColorMaterial("Leaves", new Color(0.09f, 0.17f, 0.08f), 0f, 0.1f);

            Texture2D grain = GrainTexture();
            lake.wood = ColorMaterial("Wood", new Color(0.47f, 0.39f, 0.3f), 0f, 0.22f);
            lake.wood.SetTexture("_BaseMap", grain);
            lake.bark = ColorMaterial("Bark", new Color(0.25f, 0.19f, 0.14f), 0f, 0.08f);
            lake.bark.SetTexture("_BaseMap", grain);

            // 芦苇是单片叶子，需要双面显示。
            lake.reed = ColorMaterial("Reed", new Color(0.42f, 0.43f, 0.2f), 0f, 0.15f);
            lake.reed.SetFloat("_Cull", (float)CullMode.Off);
            lake.reed.doubleSidedGI = true;
        }

        static Volume BuildPostProcessing()
        {
            string path = SettingsFolder + "/LakePostProcess.asset";
            AssetDatabase.DeleteAsset(path);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);

            var tone = AddEffect<Tonemapping>(profile);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = AddEffect<Bloom>(profile);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.65f);
            var color = AddEffect<ColorAdjustments>(profile);
            color.postExposure.Override(0.25f);
            color.contrast.Override(6f);
            var vignette = AddEffect<Vignette>(profile);
            vignette.intensity.Override(0.2f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Post Processing").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            return volume;
        }

        static T AddEffect<T>(VolumeProfile profile) where T : VolumeComponent
        {
            T effect = profile.Add<T>();
            effect.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(effect, profile);
            return effect;
        }

        // ---- 鱼竿和钓组 ----

        /// <summary>竿身沿本地 +Z 伸出，握把和渔轮在原点附近。</summary>
        static RodRig BuildRod(Transform pivot)
        {
            var go = new GameObject("Rod");
            go.transform.SetParent(pivot, false);
            var rod = go.AddComponent<RodRig>();
            go.GetComponent<MeshRenderer>().sharedMaterial = ColorMaterial("Rod", new Color(0.05f, 0.06f, 0.07f), 0.35f, 0.75f);

            Material cork = ColorMaterial("Cork", new Color(0.62f, 0.46f, 0.3f), 0f, 0.15f);
            Material dark = DarkPlastic();
            Quaternion along = Quaternion.Euler(90f, 0f, 0f);

            // Unity 圆柱默认高 2 米，y 缩放是半长。
            AddPart(pivot, PrimitiveType.Cylinder, "Grip", new Vector3(0f, 0f, 0.02f), along, new Vector3(0.032f, 0.17f, 0.032f), cork);
            AddPart(pivot, PrimitiveType.Cylinder, "Butt", new Vector3(0f, 0f, -0.16f), along, new Vector3(0.036f, 0.015f, 0.036f), dark);
            return rod;
        }

        static Material Metal() => ColorMaterial("Metal", new Color(0.55f, 0.57f, 0.6f), 0.9f, 0.7f);
        static Material DarkPlastic() => ColorMaterial("Dark Plastic", new Color(0.04f, 0.04f, 0.045f), 0.1f, 0.45f);

        /// <summary>
        /// 纺车轮：轮脚从右手中指和无名指之间穿过，转子、线杯和摇把各自独立，由 HandRig 驱动。
        /// </summary>
        static void BuildReel(Transform pivot, HandRig hands)
        {
            Material metal = Metal(), dark = DarkPlastic();
            Material wound = ColorMaterial("Wound Line", new Color(0.72f, 0.77f, 0.74f), 0f, 0.45f);
            Quaternion along = Quaternion.Euler(90f, 0f, 0f);
            Quaternion across = Quaternion.Euler(0f, 0f, 90f);

            AddPart(pivot, PrimitiveType.Cylinder, "Reel Foot", new Vector3(0f, -0.04f, 0.1f), Quaternion.identity, new Vector3(0.012f, 0.035f, 0.012f), dark);
            AddPart(pivot, PrimitiveType.Cylinder, "Reel Body", new Vector3(0f, -0.085f, 0.1f), across, new Vector3(0.055f, 0.02f, 0.055f), dark);
            AddPart(pivot, PrimitiveType.Cylinder, "Reel Neck", new Vector3(0f, -0.085f, 0.126f), along, new Vector3(0.026f, 0.008f, 0.026f), metal);

            hands.rotor = Group(pivot, "Rotor", new Vector3(0f, -0.085f, 0.138f));
            AddPart(hands.rotor, PrimitiveType.Cylinder, "Cup", Vector3.zero, along, new Vector3(0.054f, 0.007f, 0.054f), dark);
            foreach (float side in new[] { -1f, 1f })
                AddPart(hands.rotor, PrimitiveType.Cube, "Arm", new Vector3(side * 0.029f, 0f, 0.021f), Quaternion.identity, new Vector3(0.005f, 0.014f, 0.042f), dark);
            AddPart(hands.rotor, PrimitiveType.Cylinder, "Bail", new Vector3(0f, 0f, 0.043f), across, new Vector3(0.0032f, 0.031f, 0.0032f), metal);
            AddPart(hands.rotor, PrimitiveType.Sphere, "Line Roller", new Vector3(0.029f, 0f, 0.043f), Quaternion.identity, Vector3.one * 0.009f, metal);

            hands.spool = Group(pivot, "Spool", new Vector3(0f, -0.085f, 0.158f));
            AddPart(hands.spool, PrimitiveType.Cylinder, "Line", Vector3.zero, along, new Vector3(0.04f, 0.011f, 0.04f), wound);
            AddPart(hands.spool, PrimitiveType.Cylinder, "Skirt", new Vector3(0f, 0f, -0.01f), along, new Vector3(0.047f, 0.0025f, 0.047f), metal);
            AddPart(hands.spool, PrimitiveType.Cylinder, "Lip", new Vector3(0f, 0f, 0.011f), along, new Vector3(0.047f, 0.0015f, 0.047f), metal);
            AddPart(hands.spool, PrimitiveType.Cylinder, "Drag Knob", new Vector3(0f, 0f, 0.0145f), along, new Vector3(0.022f, 0.003f, 0.022f), dark);

            // 摇把绕本地 X 转动，曲柄让握球画圆，左手跟着握球走。
            hands.crank = Group(pivot, "Crank", new Vector3(-0.02f, -0.085f, 0.1f));
            AddPart(hands.crank, PrimitiveType.Cylinder, "Shaft", new Vector3(-0.0125f, 0f, 0f), across, new Vector3(0.009f, 0.0125f, 0.009f), metal);
            AddPart(hands.crank, PrimitiveType.Capsule, "Arm", new Vector3(-0.025f, -0.02f, 0f), Quaternion.identity, new Vector3(0.0085f, 0.024f, 0.0085f), metal);
            AddPart(hands.crank, PrimitiveType.Cylinder, "Stem", new Vector3(-0.036f, -0.04f, 0f), across, new Vector3(0.005f, 0.011f, 0.005f), metal);
            hands.knob = Group(hands.crank, "Knob", new Vector3(-0.047f, -0.04f, 0f));
            AddPart(hands.knob, PrimitiveType.Sphere, "Ball", Vector3.zero, Quaternion.identity, Vector3.one * 0.024f, dark);
        }

        /// <summary>戴手套的双手和衣袖。右手固定在握把上，其余每帧由 HandRig 摆放。</summary>
        static HandRig BuildHands(Transform view, Transform pivot)
        {
            var hands = new GameObject("Hands").AddComponent<HandRig>();
            hands.transform.SetParent(view, false);
            hands.view = view;

            Material glove = ColorMaterial("Glove", Color.white, 0f, 0.28f);
            glove.SetTexture("_BaseMap", SaveAsset(HandModels.Palette(new Color(0.36f, 0.37f, 0.32f), new Color(0.13f, 0.14f, 0.15f)), "GlovePalette"));
            Material cloth = ColorMaterial("Sleeve", new Color(0.13f, 0.2f, 0.25f), 0f, 0.15f);

            Mesh sleeve = SaveAsset(HandModels.Sleeve(), "Sleeve");
            hands.rightHand = MeshPart(pivot, "Right Hand", SaveAsset(HandModels.Right(), "RightHand"), glove);
            hands.leftHand = MeshPart(hands.transform, "Left Hand", SaveAsset(HandModels.Left(), "LeftHand"), glove);
            hands.rightSleeve = MeshPart(hands.transform, "Right Sleeve", sleeve, cloth);
            hands.leftSleeve = MeshPart(hands.transform, "Left Sleeve", sleeve, cloth);
            hands.rightWrist = HandModels.RightWrist;
            hands.leftWrist = HandModels.LeftWrist;
            return hands;
        }

        static T SaveAsset<T>(T asset, string label) where T : UnityEngine.Object
        {
            string path = ModelFolder + "/" + label + ".asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static Transform Group(Transform parent, string label, Vector3 position)
        {
            Transform group = new GameObject(label).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            return group;
        }

        static Transform MeshPart(Transform parent, string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            // 玩家没有身体，单独一双手的影子落在码头上会很怪。
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>原点在水线。露出部分低于 0.24 米，咬钩时才能完全沉没。</summary>
        static GameObject BuildFloat(Transform tackle)
        {
            var go = new GameObject("Float");
            go.transform.SetParent(tackle, false);
            Material red = GlowMaterial("Float Red", new Color(1f, 0.16f, 0.06f));
            Material yellow = GlowMaterial("Float Yellow", new Color(1f, 0.85f, 0.1f));
            Material body = ColorMaterial("Float Body", new Color(0.12f, 0.25f, 0.16f), 0f, 0.8f);

            AddPart(go.transform, PrimitiveType.Capsule, "Body", new Vector3(0f, -0.05f, 0f), Quaternion.identity, new Vector3(0.05f, 0.07f, 0.05f), body);
            for (int i = 0; i < 4; i++)
                AddPart(go.transform, PrimitiveType.Cylinder, "Antenna " + i, new Vector3(0f, 0.04f + i * 0.045f, 0f),
                    Quaternion.identity, new Vector3(0.022f, 0.0225f, 0.022f), i % 2 == 0 ? yellow : red);
            return go;
        }

        static GameObject BuildLure(Transform tackle)
        {
            var go = new GameObject("Lure");
            go.transform.SetParent(tackle, false);
            Material spoon = ColorMaterial("Spoon", new Color(0.95f, 0.75f, 0.35f), 0.95f, 0.88f);
            Material hook = ColorMaterial("Hook", new Color(0.3f, 0.3f, 0.32f), 0.9f, 0.6f);
            AddPart(go.transform, PrimitiveType.Sphere, "Spoon", new Vector3(0f, -0.035f, 0f), Quaternion.Euler(0f, 0f, 8f), new Vector3(0.028f, 0.07f, 0.008f), spoon);
            AddPart(go.transform, PrimitiveType.Cylinder, "Hook", new Vector3(0f, -0.085f, 0f), Quaternion.identity, new Vector3(0.004f, 0.018f, 0.004f), hook);
            return go;
        }

        static void AddPart(Transform parent, PrimitiveType type, string label, Vector3 position, Quaternion rotation, Vector3 scale, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = label;
            // 碰撞体会干扰落点判断和玩家移动。
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
        }

        // ---- 材质 ----

        static Material NewMaterial(string label, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null) throw new InvalidOperationException("找不到着色器：" + shaderName);
            string path = MaterialFolder + "/" + label + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            material.shader = shader;
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material ColorMaterial(string label, Color color, float metallic, float smoothness)
        {
            Material material = NewMaterial(label, "Universal Render Pipeline/Lit");
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        static Material GlowMaterial(string label, Color color)
        {
            Material material = ColorMaterial(label, color, 0f, 0.5f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.SetColor("_EmissionColor", color * 0.7f);
            return material;
        }

        /// <summary>鱼的身体、鳍和眼睛共用一个着色器，颜色和花纹由 FishVisual 按鱼种写入。</summary>
        public static void AssignFishMaterials(FishVisual fish)
        {
            Directory.CreateDirectory(MaterialFolder);
            fish.bodyMaterial = FishMaterial("FishBody", 0f, CullMode.Back, false);
            // 鳍是单层网格，两面都要显示；鳍膜靠多重采样呈现半透明。
            fish.finMaterial = FishMaterial("FishFin", 1f, CullMode.Off, true);
            fish.eyeMaterial = FishMaterial("FishEye", 2f, CullMode.Back, false);
        }

        static Material FishMaterial(string label, float part, CullMode cull, bool alphaToMask)
        {
            Material material = NewMaterial(label, "Fishing/Fish");
            material.SetFloat("_Part", part);
            material.SetFloat("_Cull", (float)cull);
            material.SetFloat("_AlphaToMask", alphaToMask ? 1f : 0f);
            return material;
        }

        static Material ParticleMaterial()
        {
            Material material = NewMaterial("Splash", "Universal Render Pipeline/Particles/Unlit");
            material.SetFloat("_Surface", 1f);
            material.SetFloat("_Blend", 0f);
            material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            material.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            material.SetFloat("_ZWrite", 0f);
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            return material;
        }

        /// <summary>沿 U 方向拉长的木纹。</summary>
        static Texture2D GrainTexture()
        {
            const int size = 512;
            string path = MaterialFolder + "/Grain.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "Grain", wrapMode = TextureWrapMode.Mirror, anisoLevel = 8,
            };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size, v = y / (float)size;
                    float warp = Mathf.PerlinNoise(u * 3f, v * 4f) * 0.08f;
                    float broad = Mathf.PerlinNoise(u * 2f + 7f, (v + warp) * 22f);
                    float fine = Mathf.PerlinNoise(u * 9f + 31f, (v + warp) * 120f);
                    float shade = 0.55f + 0.3f * broad + 0.25f * fine;
                    pixels[y * size + x] = new Color(shade, shade * 0.98f, shade * 0.95f, 1f);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }
    }
}
