using System;
using System.Collections.Generic;
using System.IO;
using Fishing.Core;
using Fishing.Fish;
using Fishing.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Random = System.Random;

namespace Fishing.EditorTools
{
    /// <summary>
    /// 把鱼种和装备渲染成透明背景的图片，供界面使用；面板底纹也在这里生成。
    /// 图片名就是鱼种或装备的编号。新增鱼种或装备后重新运行即可。
    /// 命令行：Unity -batchmode -projectPath ... -executeMethod Fishing.EditorTools.IconBaker.RenderBatch
    /// </summary>
    public static class IconBaker
    {
        public const string Folder = "Assets/Textures/Icons";
        const int Width = 512, Height = 288;

        [MenuItem("Fishing/生成界面图片")]
        public static void Render()
        {
            // 会切换到临时场景，先让用户保存当前修改。
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Bake();
        }

        public static void RenderBatch()
        {
            try
            {
                Bake();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <summary>全部图片。缺图时先生成。</summary>
        public static Texture2D[] Load()
        {
            if (!Directory.Exists(Folder) || Directory.GetFiles(Folder, "*.png").Length == 0) Bake();
            var icons = new List<Texture2D>();
            foreach (string path in Directory.GetFiles(Folder, "*.png"))
                icons.Add(AssetDatabase.LoadAssetAtPath<Texture2D>(path.Replace('\\', '/')));
            icons.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
            return icons.ToArray();
        }

        static void Bake()
        {
            Directory.CreateDirectory(Folder);
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Camera camera = Studio();

            foreach (FishSpecies species in FishDatabase.All) Shoot(camera, species.Id, FishModel(species.Id), Width, Height);
            foreach (OreSpecies ore in OreDatabase.All) Shoot(camera, ore.Id, OreModel(ore), Width, Height);
            Shoot(camera, "ui_ore", OreModel(OreDatabase.Find("ore_amethyst") ?? OreDatabase.All[0]), 320, 320);
            Shoot(camera, "mystery_boot", VertexMeshModel("Boot", OreVisual.BuildBootMesh(1f), new Vector3(12f, -35f, 0f), 0.05f), Width, Height);
            Shoot(camera, "mystery_bottle", VertexMeshModel("Bottle", OreVisual.BuildBottleMesh(1f), new Vector3(14f, 20f, -18f), 0.75f), Width, Height);
            Shoot(camera, "mystery_chest", VertexMeshModel("Chest", OreVisual.BuildChestMesh(1f), new Vector3(18f, -28f, 0f), 0.16f), Width, Height);

            Shoot(camera, "rod_float", RodModel(new Color(0.62f, 0.44f, 0.27f), new Color(0.10f, 0.22f, 0.14f), new Color(0.75f, 0.62f, 0.3f), true), Width, Height);
            Shoot(camera, "rod_glass", RodModel(new Color(0.07f, 0.075f, 0.08f), new Color(0.80f, 0.36f, 0.12f), new Color(0.7f, 0.72f, 0.75f), false), Width, Height);
            Shoot(camera, "rod_metal", RodModel(new Color(0.62f, 0.44f, 0.27f), new Color(0.52f, 0.57f, 0.63f), new Color(0.75f, 0.78f, 0.82f), false), Width, Height);
            Shoot(camera, "rod_carbon", RodModel(new Color(0.06f, 0.06f, 0.07f), new Color(0.05f, 0.055f, 0.07f), new Color(0.90f, 0.62f, 0.18f), false), Width, Height);

            Shoot(camera, "line_white", LineModel(new Color(0.86f, 0.89f, 0.90f), new Color(0.16f, 0.30f, 0.42f)), Width, Height);
            Shoot(camera, "line_green", LineModel(new Color(0.24f, 0.62f, 0.26f), new Color(0.07f, 0.08f, 0.08f)), Width, Height);
            Shoot(camera, "line_blue", LineModel(new Color(0.12f, 0.40f, 0.85f), new Color(0.82f, 0.84f, 0.86f)), Width, Height);
            Shoot(camera, "line_purple", LineModel(new Color(0.48f, 0.20f, 0.74f), new Color(0.08f, 0.08f, 0.10f)), Width, Height);
            Shoot(camera, "line_gold", LineModel(new Color(0.95f, 0.66f, 0.14f), new Color(0.10f, 0.06f, 0.04f)), Width, Height);

            Shoot(camera, "reel_basic", ReelModel(new Color(0.13f, 0.14f, 0.15f), new Color(0.50f, 0.52f, 0.54f), new Color(0.72f, 0.77f, 0.74f), 0.94f), Width, Height);
            Shoot(camera, "reel_spin", ReelModel(new Color(0.60f, 0.64f, 0.68f), new Color(0.10f, 0.32f, 0.62f), new Color(0.80f, 0.85f, 0.88f), 1f), Width, Height);
            Shoot(camera, "reel_fast", ReelModel(new Color(0.62f, 0.07f, 0.06f), new Color(0.10f, 0.10f, 0.11f), new Color(0.92f, 0.86f, 0.40f), 1f), Width, Height);
            Shoot(camera, "reel_brake", ReelModel(new Color(0.07f, 0.075f, 0.085f), new Color(0.86f, 0.60f, 0.20f), new Color(0.88f, 0.70f, 0.24f), 1.08f), Width, Height);

            Shoot(camera, "dough_white", DoughModel(new Color(0.90f, 0.83f, 0.67f), new Color(0.97f, 0.93f, 0.82f), new Color(0.46f, 0.31f, 0.18f)), Width, Height);
            Shoot(camera, "dough_blue", DoughModel(new Color(0.78f, 0.72f, 0.46f), new Color(0.36f, 0.52f, 0.22f), new Color(0.17f, 0.33f, 0.46f)), Width, Height);
            Shoot(camera, "dough_purple", DoughModel(new Color(0.56f, 0.24f, 0.17f), new Color(0.98f, 0.72f, 0.16f), new Color(0.30f, 0.15f, 0.36f)), Width, Height);
            Shoot(camera, "lure_spoon", SpoonModel(), Width, Height);
            Shoot(camera, "lure_soft", WormModel(), Width, Height);
            Shoot(camera, "lure_deep", JigModel(), Width, Height);
            Shoot(camera, "lure_hunt", MinnowModel(), Width, Height);

            Shoot(camera, "ui_basket", CreelModel(), 320, 320);
            Shoot(camera, "ui_coin", CoinModel(), 160, 160);
            Save(PanelTexture(), "ui_panel");
            Save(CardTexture(), "ui_card");

            AssetDatabase.Refresh();
            foreach (string path in Directory.GetFiles(Folder, "*.png")) Import(path.Replace('\\', '/'));
            Debug.Log("[IconBaker] 已生成 " + Directory.GetFiles(Folder, "*.png").Length + " 张图片");
        }

        static GameObject OreModel(OreSpecies ore)
        {
            var go = new GameObject("Ore_" + ore.Id);
            go.transform.rotation = Quaternion.Euler(14f, 16f, -5f);
            go.AddComponent<MeshFilter>().sharedMesh = OreVisual.BuildOreMesh(ore, ore.Id.GetHashCode() & 0x7FFF, 1f, false);
            Shader crystalShader = Shader.Find("Fishing/CaveCrystal");
            Material mat;
            if (crystalShader != null)
            {
                mat = new Material(crystalShader);
                // 摄影棚无后处理色调映射，高光与自发光稍作克制以保留清晰晶面纹理与层次。
                mat.SetColor("_BaseColor", ore.PrimaryColor.grayscale > 0.78f ? new Color(0.82f, 0.87f, 0.93f) : new Color(0.95f, 0.95f, 0.97f));
                mat.SetTexture("_Detail", CaveTextures.RockDetail("Assets/Materials"));
                mat.SetFloat("_Smoothness", 0.78f);
                mat.SetFloat("_EmissionStrength", Mathf.Lerp(0.22f, 0.68f, Mathf.Clamp01(ore.EmissionStrength / 1.7f)));
                mat.SetFloat("_DetailSize", 6.5f);
                mat.SetFloat("_ObjectSpace", 1f);
            }
            else
            {
                mat = new Material(Shader.Find("Fishing/Foliage"));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_Smoothness", 0.80f);
                mat.SetFloat("_EmissionStrength", ore.EmissionStrength * 0.55f);
            }
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject VertexMeshModel(string name, Mesh mesh, Vector3 euler, float emission)
        {
            var go = new GameObject(name);
            go.transform.rotation = Quaternion.Euler(euler);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mat = new Material(Shader.Find("Fishing/Foliage"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.65f);
            mat.SetFloat("_WindAmp", 0f);
            mat.SetFloat("_WindFreq", 1f);
            mat.SetFloat("_Translucency", 0f);
            mat.SetFloat("_EmissionStrength", emission);
            mat.SetFloat("_Cull", (float)CullMode.Back);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // ---- 摄影棚 ----

        static Camera Studio()
        {
            void Sun(string label, float intensity, Color color, Vector3 euler)
            {
                var light = new GameObject(label).AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = intensity;
                light.color = color;
                light.transform.rotation = Quaternion.Euler(euler);
                if (label == "Key") RenderSettings.sun = light;
            }
            Sun("Key", 1.7f, new Color(1f, 0.96f, 0.9f), new Vector3(46f, 32f, 0f));
            Sun("Rim", 0.8f, new Color(0.72f, 0.86f, 1f), new Vector3(24f, 205f, 0f));
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Sky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.68f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.48f, 0.5f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.24f, 0.25f);
            RenderSettings.fog = false;
            DynamicGI.UpdateEnvironment();

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.fieldOfView = 18f;
            return camera;
        }

        /// <summary>自动取景后，分别在黑底和白底上渲染，由两者之差求出透明度。</summary>
        static void Shoot(Camera camera, string label, GameObject model, int width, int height)
        {
            var points = new List<Vector3>();
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
                foreach (Vector3 v in filter.sharedMesh.vertices) points.Add(filter.transform.TransformPoint(v));
            Vector3 low = points[0], high = points[0];
            foreach (Vector3 p in points)
            {
                low = Vector3.Min(low, p);
                high = Vector3.Max(high, p);
            }

            float tangent = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad), aspect = width / (float)height;
            const float margin = 1.07f;
            var center = new Vector3((low.x + high.x) * 0.5f, (low.y + high.y) * 0.5f, 0f);
            float distance = 0f;
            foreach (Vector3 p in points)
            {
                float half = Mathf.Max(Mathf.Abs(p.y - center.y), Mathf.Abs(p.x - center.x) / aspect) * margin;
                distance = Mathf.Max(distance, half / tangent - p.z);
            }
            camera.transform.SetPositionAndRotation(center + Vector3.back * distance, Quaternion.identity);
            camera.nearClipPlane = distance * 0.05f;
            camera.farClipPlane = distance * 4f;

            Color[] dark = Capture(camera, Color.black, width, height), bright = Capture(camera, Color.white, width, height);
            var pixels = new Color[dark.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                // 抗锯齿的混合发生在线性空间。
                Color b = dark[i].linear, w = bright[i].linear;
                float alpha = Mathf.Clamp01(1f - (w.r - b.r + w.g - b.g + w.b - b.b) / 3f);
                if (alpha < 0.004f) continue;
                var color = new Color(Mathf.Clamp01(b.r / alpha), Mathf.Clamp01(b.g / alpha), Mathf.Clamp01(b.b / alpha));
                color = color.gamma;
                color.a = alpha;
                pixels[i] = color;
            }
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.SetPixels(pixels);
            Save(image, label);
            UnityEngine.Object.DestroyImmediate(model);
        }

        static Color[] Capture(Camera camera, Color background, int width, int height)
        {
            var target = new RenderTexture(width * 2, height * 2, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var small = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            camera.backgroundColor = background;
            camera.targetTexture = target;
            // 新物体第一次渲染时光照参数还没就绪，先空渲染一次。
            camera.Render();
            camera.Render();
            camera.targetTexture = null;
            target.filterMode = FilterMode.Bilinear;
            Graphics.Blit(target, small);
            RenderTexture.active = small;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = previous;
            Color[] pixels = image.GetPixels();
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(small);
            return pixels;
        }

        static void Save(Texture2D image, string label)
        {
            File.WriteAllBytes(Folder + "/" + label + ".png", image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
        }

        static void Import(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        // ---- 模型部件 ----

        static Material Paint(Color color, float metallic, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            return material;
        }

        static Material Steel() => Paint(new Color(0.66f, 0.68f, 0.70f), 0.75f, 0.7f);

        static Transform Part(Transform parent, Mesh mesh, Material material, Vector3 position = default, Quaternion? rotation = null, Vector3? scale = null)
        {
            var go = new GameObject("Part", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale ?? Vector3.one;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }

        static Vector2 P(float along, float radius) => new Vector2(along, radius);

        /// <summary>绕 X 轴旋转成形。profile 的 x 是轴向位置，y 是半径，从左到右。折角处重复一个点可得到硬边。</summary>
        static Mesh Lathe(params Vector2[] profile)
        {
            const int sides = 48;
            var path = new Vector3[profile.Length];
            var radii = new float[profile.Length];
            for (int i = 0; i < profile.Length; i++)
            {
                path[i] = new Vector3(profile[i].x, 0f, 0f);
                radii[i] = profile[i].y;
            }
            return Skin(path, radii, sides, i => Vector3.right);
        }

        /// <summary>沿折线的管子，radii 可以逐点变化。</summary>
        static Mesh Tube(IList<Vector3> path, Func<float, float> radius, int sides = 16)
        {
            var points = new Vector3[path.Count];
            var radii = new float[path.Count];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = path[i];
                radii[i] = radius(i / (points.Length - 1f));
            }
            return Skin(points, radii, sides, i => (points[Mathf.Min(i + 1, points.Length - 1)] - points[Mathf.Max(i - 1, 0)]).normalized);
        }

        static Mesh Skin(Vector3[] path, float[] radii, int sides, Func<int, Vector3> tangent)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 side = Vector3.zero;
            for (int i = 0; i < path.Length; i++)
            {
                Vector3 t = tangent(i);
                // 截面方向沿路径平移，避免扭转。
                side = Vector3.ProjectOnPlane(side == Vector3.zero ? (Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right) : side, t).normalized;
                Vector3 other = Vector3.Cross(t, side);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    vertices.Add(path[i] + (side * Mathf.Cos(a) + other * Mathf.Sin(a)) * Mathf.Max(radii[i], 1e-5f));
                    if (i == path.Length - 1) continue;
                    int v = i * sides + s, n = i * sides + (s + 1) % sides;
                    triangles.AddRange(new[] { v, v + sides, n, n, v + sides, n + sides });
                }
            }
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            // 两端半径为零时所有顶点重合，法线取轴向。
            Vector3[] normals = mesh.normals;
            if (radii[0] < 1e-4f) for (int s = 0; s < sides; s++) normals[s] = -tangent(0);
            if (radii[path.Length - 1] < 1e-4f) for (int s = 0; s < sides; s++) normals[(path.Length - 1) * sides + s] = tangent(path.Length - 1);
            // 确认朝外，否则翻面。
            int middle = 0;
            for (int i = 0; i < radii.Length; i++) if (radii[i] > radii[middle]) middle = i;
            if (Vector3.Dot(normals[middle * sides], vertices[middle * sides] - path[middle]) < 0f)
            {
                triangles.Reverse();
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                normals = mesh.normals;
                if (radii[0] < 1e-4f) for (int s = 0; s < sides; s++) normals[s] = -tangent(0);
                if (radii[path.Length - 1] < 1e-4f) for (int s = 0; s < sides; s++) normals[(path.Length - 1) * sides + s] = tangent(path.Length - 1);
            }
            mesh.normals = normals;
            mesh.RecalculateBounds();
            return mesh;
        }

        static List<Vector3> Path(int count, Func<float, Vector3> at)
        {
            var points = new List<Vector3>();
            for (int i = 0; i <= count; i++) points.Add(at(i / (float)count));
            return points;
        }

        static Mesh Ring(float radius, float thickness) =>
            Tube(Path(48, t => new Vector3(Mathf.Cos(t * Mathf.PI * 2f) * radius, Mathf.Sin(t * Mathf.PI * 2f) * radius, 0f)), t => thickness, 10);

        /// <summary>表面有起伏的球。</summary>
        static Mesh Lump(float radius, float rough, int seed)
        {
            Mesh mesh = Ball(radius, 56);
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 d = vertices[i] / radius;
                float n = Mathf.PerlinNoise(d.x * 1.9f + seed, d.y * 1.9f + d.z * 1.3f + 9f) + 0.45f * Mathf.PerlinNoise(d.x * 5f + d.z * 4f + seed, d.y * 5f + 3f) - 0.72f;
                vertices[i] = d * (radius * (1f + rough * n));
            }
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>用样条把稀疏的轮廓点加密，得到圆滑的外形。</summary>
        static Mesh SmoothLathe(params Vector2[] keys)
        {
            const int steps = 10;
            var profile = new List<Vector2>();
            for (int i = 0; i < keys.Length - 1; i++)
            {
                Vector2 a = keys[Mathf.Max(i - 1, 0)], b = keys[i], c = keys[i + 1], d = keys[Mathf.Min(i + 2, keys.Length - 1)];
                for (int k = 0; k < steps; k++)
                {
                    float t = k / (float)steps;
                    Vector2 q = 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * (t * t) + (3f * b - a - 3f * c + d) * (t * t * t));
                    profile.Add(P(q.x, Mathf.Max(q.y, 0f)));
                }
            }
            profile.Add(keys[keys.Length - 1]);
            return Lathe(profile.ToArray());
        }

        static Mesh Ball(float radius, int rings = 32)
        {
            var profile = new Vector2[rings + 1];
            for (int i = 0; i <= rings; i++)
            {
                float a = Mathf.PI * i / rings;
                profile[i] = P(-Mathf.Cos(a) * radius, i == 0 || i == rings ? 0f : Mathf.Sin(a) * radius);
            }
            return Lathe(profile);
        }

        static Transform Root(string label, float roll = 0f, float yaw = 0f, float pitch = 0f)
        {
            Transform root = new GameObject(label).transform;
            root.rotation = Quaternion.Euler(0f, 0f, roll) * Quaternion.Euler(pitch, yaw, 0f);
            return root;
        }

        /// <summary>单钩，眼在原点，钩柄朝 -Y，钩尖朝 +X。</summary>
        static void Hook(Transform parent, Vector3 position, Quaternion rotation, float size, Material material)
        {
            var path = new List<Vector3> { Vector3.zero, new Vector3(0f, -0.35f, 0f), new Vector3(0f, -0.62f, 0f) };
            for (int i = 1; i <= 14; i++)
            {
                float a = Mathf.PI * (1f + i / 14f);
                path.Add(new Vector3(0.2f + 0.2f * Mathf.Cos(a), -0.62f + 0.24f * Mathf.Sin(a), 0f));
            }
            path.Add(new Vector3(0.395f, -0.52f, 0f));
            path.Add(new Vector3(0.375f, -0.40f, 0f));
            Transform hook = Part(parent, Tube(path, t => t > 0.93f ? 0.004f : 0.024f, 12), material, position, rotation, Vector3.one * size);
            Part(hook, Tube(Path(4, t => new Vector3(0.39f - 0.09f * t, -0.50f - 0.05f * t, 0f)), t => Mathf.Lerp(0.02f, 0.003f, t), 8), material);
            Part(hook, Ring(0.055f, 0.02f), material, new Vector3(0f, 0.05f, 0f));
        }

        static void Treble(Transform parent, Vector3 position, float size, Material material)
        {
            for (int i = 0; i < 3; i++) Hook(parent, position, Quaternion.Euler(0f, 20f + i * 120f, 0f), size, material);
        }

        // ---- 鱼 ----

        static GameObject FishModel(string id)
        {
            var go = new GameObject(id);
            var fish = go.AddComponent<FishVisual>();
            SceneBuilder.AssignFishMaterials(fish);
            fish.effort = 0.3f;
            fish.curl = 0.35f;
            fish.Build(id, 1f);
            go.transform.rotation = Quaternion.Euler(0f, 104f, 0f) * Quaternion.Euler(-4f, 0f, 0f);
            return go;
        }

        // ---- 鱼竿 ----

        /// <summary>两节竿并排斜放：下面是带握把的后节，上面是装着导环的前节。</summary>
        static GameObject RodModel(Color handle, Color blank, Color accent, bool simple)
        {
            Transform root = Root("Rod", 21f, 12f);
            bool cork = handle.r > 0.4f;
            Material grip = Paint(handle, 0f, cork ? 0.18f : 0.28f), body = Paint(blank, simple ? 0.05f : 0.35f, 0.82f), trim = Paint(accent, 0.8f, 0.75f), black = Paint(new Color(0.03f, 0.03f, 0.035f), 0.1f, 0.6f);

            var lower = new GameObject("Lower").transform;
            lower.SetParent(root, false);
            lower.localPosition = new Vector3(0f, -0.075f, 0f);
            // 按真实比例画会细得看不清，图标里加粗。
            lower.localScale = new Vector3(1f, 1.7f, 1.7f);
            Part(lower, Lathe(P(-1f, 0f), P(-1f, 0.036f), P(-0.985f, 0.044f), P(-0.95f, 0.046f), P(-0.93f, 0.040f)), black);
            Part(lower, Lathe(P(-0.935f, 0.036f), P(-0.90f, 0.043f), P(-0.80f, 0.044f), P(-0.70f, 0.038f), P(-0.62f, 0.033f), P(-0.56f, 0.034f), P(-0.56f, 0.02f)), grip);
            for (float x = -0.89f; cork && x < -0.60f; x += 0.055f)
                Part(lower, Lathe(P(x, 0.030f), P(x + 0.0005f, Mathf.Lerp(0.0442f, 0.0345f, (x + 0.85f) / 0.25f)), P(x + 0.003f, Mathf.Lerp(0.0442f, 0.0345f, (x + 0.85f) / 0.25f)), P(x + 0.0035f, 0.030f)), Paint(handle * 0.66f, 0f, 0.1f));
            Part(lower, Lathe(P(-0.56f, 0.02f), P(-0.56f, 0.036f), P(-0.545f, 0.036f), P(-0.545f, 0.02f)), trim);
            // 轮座
            Part(lower, Lathe(P(-0.545f, 0.024f), P(-0.54f, 0.032f), P(-0.50f, 0.034f), P(-0.44f, 0.029f), P(-0.36f, 0.029f), P(-0.30f, 0.034f), P(-0.27f, 0.032f), P(-0.265f, 0.02f)), black);
            Part(lower, Lathe(P(-0.30f, 0.030f), P(-0.298f, 0.0365f), P(-0.272f, 0.0365f), P(-0.27f, 0.030f)), trim);
            Part(lower, Lathe(P(-0.265f, 0.02f), P(-0.26f, 0.035f), P(-0.20f, 0.036f), P(-0.10f, 0.026f), P(-0.05f, 0.020f), P(-0.05f, 0.01f)), grip);
            Part(lower, Lathe(P(-0.052f, 0.012f), P(-0.05f, 0.021f), P(-0.035f, 0.020f), P(-0.033f, 0.012f)), trim);
            Part(lower, Lathe(P(-0.05f, 0.0150f), P(1f, 0.0105f), P(1f, 0f)), body);
            foreach (float x in new[] { 0.02f, 0.045f, 0.94f }) Part(lower, Lathe(P(x, 0.01f), P(x, 0.0165f), P(x + 0.012f, 0.0165f), P(x + 0.012f, 0.01f)), trim);

            var upper = new GameObject("Upper").transform;
            upper.SetParent(root, false);
            upper.localPosition = new Vector3(0f, 0.16f, 0f);
            upper.localScale = new Vector3(1f, 1.6f, 1.6f);
            Part(upper, Lathe(P(-0.98f, 0f), P(-0.98f, 0.0115f), P(0.99f, 0.0035f), P(1f, 0f)), body);
            Part(upper, Lathe(P(-0.98f, 0.005f), P(-0.98f, 0.0155f), P(-0.90f, 0.015f), P(-0.90f, 0.005f)), trim);

            float[] at = simple ? new[] { 0.985f } : new[] { -0.55f, -0.10f, 0.28f, 0.58f, 0.80f, 0.985f };
            for (int i = 0; i < at.Length; i++)
            {
                float size = simple ? 0.02f : Mathf.Lerp(0.052f, 0.017f, i / (at.Length - 1f));
                Vector3 center = new Vector3(at[i], -size - 0.018f, 0f);
                Quaternion turned = Quaternion.Euler(0f, 62f, 0f);
                Part(upper, Ring(size, 0.0055f), Paint(new Color(0.75f, 0.77f, 0.8f), 0.8f, 0.8f), center, turned);
                Part(upper, Ring(size - 0.007f, 0.0035f), trim, center, turned);
                foreach (float side in new[] { -1f, 1f })
                    Part(upper, Tube(new[] { new Vector3(at[i] + side * 0.045f, -0.008f, 0f), center + new Vector3(side * 0.004f, size * 0.2f, 0f) }, t => 0.0045f, 8), black);
                Part(upper, Lathe(P(at[i] - 0.055f, 0.004f), P(at[i] - 0.05f, 0.0125f - i * 0.0012f), P(at[i] + 0.05f, 0.0125f - i * 0.0012f), P(at[i] + 0.055f, 0.004f)), trim);
            }
            return root.gameObject;
        }

        // ---- 鱼线 ----

        static GameObject LineModel(Color line, Color flange)
        {
            Transform root = Root("Line", 0f, 48f, -16f);
            Material body = Paint(flange, 0.05f, 0.62f), wound = Paint(line, 0f, 0.62f), dark = Paint(line * 0.62f, 0f, 0.4f);

            foreach (float side in new[] { -1f, 1f })
            {
                var profile = new[] { P(0.30f, 0.18f), P(0.30f, 0.60f), P(0.31f, 0.615f), P(0.34f, 0.615f), P(0.355f, 0.60f), P(0.355f, 0.50f), P(0.34f, 0.48f), P(0.34f, 0.28f), P(0.37f, 0.26f), P(0.37f, 0.17f), P(0.30f, 0.17f) };
                Part(root, Lathe(profile), body, Vector3.zero, side < 0f ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity);
            }
            Part(root, Lathe(P(-0.36f, 0.16f), P(-0.36f, 0.175f), P(0.36f, 0.175f), P(0.36f, 0.16f), P(-0.36f, 0.155f)), Paint(flange * 0.5f, 0f, 0.3f));

            // 一圈圈绕上去的线。
            const int turns = 26;
            var coil = new List<Vector2>();
            for (int i = 0; i <= turns * 6; i++)
            {
                float x = Mathf.Lerp(-0.298f, 0.298f, i / (turns * 6f));
                float bulge = 0.5f + 0.02f * Mathf.Sin((x + 0.3f) / 0.6f * Mathf.PI);
                coil.Add(P(x, bulge + 0.0085f * Mathf.Abs(Mathf.Sin(i / 6f * Mathf.PI))));
            }
            Part(root, Lathe(coil.ToArray()), wound);
            var random = new Random(5);
            for (int k = 0; k < 7; k++)
            {
                float from = -0.27f + 0.08f * k, slope = 0.05f + 0.05f * (float)random.NextDouble();
                float phase = (float)random.NextDouble() * 6f;
                Part(root, Tube(Path(60, t => Around(from + slope * Mathf.Sin(t * Mathf.PI * 2f + phase) * 0.7f, 0.523f, t * 360f)), t => 0.0085f, 8), k % 3 == 0 ? dark : wound);
            }
            // 松出来的线头。
            Part(root, Tube(Path(40, t => new Vector3(0.12f + 0.32f * t + 0.10f * Mathf.Sin(t * 5f), -0.50f - 0.16f * Mathf.Sin(t * 3.4f), -0.12f - 0.62f * t)), t => 0.010f, 8), wound);
            return root.gameObject;
        }

        static Vector3 Around(float x, float radius, float degrees)
        {
            float a = degrees * Mathf.Deg2Rad;
            return new Vector3(x, Mathf.Cos(a) * radius, Mathf.Sin(a) * radius);
        }

        // ---- 渔轮 ----

        /// <summary>纺车轮侧视图，轮脚朝上，线杯朝右。</summary>
        static GameObject ReelModel(Color shell, Color accent, Color line, float size)
        {
            Transform root = Root("Reel", 6f, 24f, -8f);
            Material body = Paint(shell, 0.45f, 0.7f), trim = Paint(accent, 0.75f, 0.76f), steel = Steel(), black = Paint(new Color(0.035f, 0.035f, 0.04f), 0.1f, 0.5f), wound = Paint(line, 0f, 0.55f);

            // 轮脚和颈
            Part(root, Tube(Path(16, t => new Vector3(-0.10f + 0.06f * t - 0.10f * t * t, 0.20f + 0.52f * t, 0f)), t => Mathf.Lerp(0.085f, 0.05f, Mathf.Sin(t * Mathf.PI * 0.6f)), 20), body, default, null, new Vector3(1f, 1f, 0.62f));
            Part(root, Tube(new[] { new Vector3(-0.50f, 0.735f, 0f), new Vector3(-0.42f, 0.745f, 0f), new Vector3(-0.14f, 0.75f, 0f), new Vector3(0.14f, 0.745f, 0f), new Vector3(0.24f, 0.735f, 0f) }, t => 0.012f + 0.042f * Mathf.Sin(t * Mathf.PI), 20), body, default, null, new Vector3(1f, 1f, 1.5f));

            // 机身：侧面是圆盘
            Part(root, Lathe(P(-0.15f, 0f), P(-0.15f, 0.20f), P(-0.13f, 0.25f), P(-0.05f, 0.285f), P(0.05f, 0.285f), P(0.13f, 0.25f), P(0.15f, 0.20f), P(0.15f, 0f)), body, new Vector3(-0.16f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f), new Vector3(1f, 0.94f, 1.12f));
            Part(root, Lathe(P(0f, 0f), P(0f, 0.15f), P(0.012f, 0.165f), P(0.026f, 0.165f), P(0.026f, 0.185f), P(0f, 0.19f)), trim, new Vector3(-0.16f, 0f, -0.145f), Quaternion.Euler(0f, 90f, 0f));
            Part(root, Lathe(P(-0.52f, 0f), P(-0.51f, 0.055f), P(-0.44f, 0.10f), P(-0.30f, 0.17f), P(-0.16f, 0.20f), P(0.08f, 0.185f), P(0.12f, 0.17f), P(0.12f, 0f)), body);

            // 转子和线杯
            Part(root, Lathe(P(0.11f, 0f), P(0.11f, 0.22f), P(0.13f, 0.262f), P(0.24f, 0.275f), P(0.27f, 0.265f), P(0.27f, 0f)), black);
            Part(root, Lathe(P(0.155f, 0.25f), P(0.157f, 0.279f), P(0.185f, 0.281f), P(0.187f, 0.25f)), trim);
            Part(root, Lathe(P(0.27f, 0.1f), P(0.27f, 0.255f), P(0.285f, 0.268f), P(0.40f, 0.268f), P(0.415f, 0.255f), P(0.415f, 0.1f)), trim);
            var coil = new List<Vector2>();
            for (int i = 0; i <= 96; i++) coil.Add(P(Mathf.Lerp(0.41f, 0.60f, i / 96f), 0.226f + 0.0055f * Mathf.Abs(Mathf.Sin(i / 6f * Mathf.PI))));
            Part(root, Lathe(coil.ToArray()), wound);
            Part(root, Lathe(P(0.595f, 0.1f), P(0.60f, 0.235f), P(0.618f, 0.262f), P(0.64f, 0.255f), P(0.655f, 0.22f), P(0.655f, 0f)), trim);
            Part(root, Lathe(P(0.65f, 0f), P(0.65f, 0.135f), P(0.665f, 0.15f), P(0.70f, 0.15f), P(0.725f, 0.125f), P(0.73f, 0f)), black);

            // 线架：两臂加一根弧形钢丝
            foreach (float side in new[] { -1f, 1f })
            {
                var arm = new Vector3(0.18f, 0.29f * side, 0f);
                Part(root, Tube(new[] { arm, arm + new Vector3(0.09f, 0.045f * side, 0f), arm + new Vector3(0.30f, 0.05f * side, 0f), arm + new Vector3(0.42f, 0.03f * side, 0f), arm + new Vector3(0.43f, 0.03f * side, 0f) }, t => t > 0.95f ? 0.002f : Mathf.Lerp(0.05f, 0.036f, t), 18), black);
                Part(root, Ball(0.034f, 16), trim, arm + new Vector3(0.38f, 0.03f * side, -0.045f));
            }
            Part(root, Tube(Path(36, t => new Vector3(0.57f + 0.13f * Mathf.Sin(t * Mathf.PI), 0.32f * Mathf.Cos(t * Mathf.PI), -0.34f * Mathf.Sin(t * Mathf.PI))), t => 0.013f, 12), steel);

            // 摇把
            Part(root, Lathe(P(0f, 0f), P(0f, 0.05f), P(0.16f, 0.042f), P(0.16f, 0f)), steel, new Vector3(-0.16f, 0f, -0.165f), Quaternion.Euler(0f, 90f, 0f));
            Part(root, Tube(Path(14, t => new Vector3(-0.16f - 0.36f * t, -0.40f * t, -0.31f - 0.07f * Mathf.SmoothStep(0f, 1f, t))), t => Mathf.Lerp(0.040f, 0.028f, t), 16), trim);
            var knob = new Vector3(-0.52f, -0.40f, -0.40f);
            Part(root, Lathe(P(0f, 0f), P(0f, 0.022f), P(0.05f, 0.022f), P(0.055f, 0.055f), P(0.09f, 0.086f), P(0.15f, 0.090f), P(0.20f, 0.075f), P(0.225f, 0.04f), P(0.23f, 0f)), black, knob, Quaternion.Euler(0f, 90f, 0f));
            root.localScale = Vector3.one * size;
            return root.gameObject;
        }

        // ---- 鱼饵 ----

        /// <summary>一碗面饵，旁边放两颗搓好的饵球和一枚鱼钩。</summary>
        static GameObject DoughModel(Color dough, Color bits, Color bowl)
        {
            Transform root = Root("Dough", 0f, 0f, -24f);
            Material flour = Paint(dough, 0f, 0.22f), speck = Paint(bits, 0f, 0.35f), clay = Paint(bowl, 0f, 0.72f);
            Quaternion upright = Quaternion.Euler(0f, 0f, 90f);
            Part(root, Lathe(P(-0.30f, 0f), P(-0.30f, 0.26f), P(-0.26f, 0.29f), P(-0.24f, 0.27f), P(-0.17f, 0.42f), P(-0.02f, 0.55f), P(0.10f, 0.60f), P(0.13f, 0.605f), P(0.135f, 0.585f), P(0.10f, 0.56f), P(0.02f, 0.52f), P(0f, 0f)), clay, new Vector3(-0.28f, 0f, 0f), upright);
            Part(root, Lathe(P(0.055f, 0.55f), P(0.058f, 0.592f), P(0.082f, 0.602f), P(0.085f, 0.56f)), Paint(Color.Lerp(bowl, Color.white, 0.6f), 0f, 0.7f), new Vector3(-0.28f, 0f, 0f), upright);

            var random = new Random(11);
            float Next(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());

            // floor：低于这个高度的部分压平，免得从碗底漏出来。
            void Lumped(Vector3 position, float radius, float rough, int seed, int specks, Vector3 squash, float floor = 1f)
            {
                Mesh mesh = Lump(radius, rough, seed);
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < vertices.Length; i++) vertices[i].y = Mathf.Max(vertices[i].y, -floor);
                mesh.vertices = vertices;
                mesh.RecalculateNormals();
                Transform ball = Part(root, mesh, flour, position, Quaternion.Euler(0f, seed * 70f, 0f), squash);
                for (int i = 0; i < specks; i++)
                {
                    Vector3 v = vertices[random.Next(vertices.Length)];
                    float s = Next(0.010f, 0.021f);
                    Part(ball, Ball(1f, 8), speck, v * 0.995f, Quaternion.LookRotation(v.normalized, new Vector3(Next(-1f, 1f), Next(-1f, 1f), Next(-1f, 1f))), new Vector3(s * 1.7f, s, s * 0.5f));
                }
            }
            Lumped(new Vector3(-0.28f, 0.17f, 0f), 0.50f, 0.17f, 2, 130, Vector3.one * 0.96f, 0.10f);
            Lumped(new Vector3(0.55f, -0.16f, -0.30f), 0.165f, 0.10f, 4, 26, Vector3.one);
            Lumped(new Vector3(0.86f, -0.17f, 0.02f), 0.150f, 0.10f, 7, 22, Vector3.one);
            Hook(root, new Vector3(0.60f, 0.42f, -0.30f), Quaternion.Euler(0f, 0f, 14f), 0.62f, Steel());
            return root.gameObject;
        }

        static GameObject SpoonModel()
        {
            Transform root = Root("Spoon", 62f, 16f, 0f);
            Material gold = Paint(new Color(0.96f, 0.72f, 0.30f), 0.65f, 0.78f), red = Paint(new Color(0.78f, 0.10f, 0.07f), 0.1f, 0.8f), steel = Steel();

            // 水滴形薄片，中间内凹。
            Mesh blade = SmoothLathe(P(-0.60f, 0f), P(-0.592f, 0.07f), P(-0.565f, 0.135f), P(-0.50f, 0.21f), P(-0.39f, 0.268f), P(-0.22f, 0.29f), P(0f, 0.26f), P(0.25f, 0.19f), P(0.48f, 0.115f), P(0.60f, 0.065f), P(0.63f, 0f));
            Quaternion upright = Quaternion.Euler(0f, 0f, 90f);
            Part(root, blade, gold, Vector3.zero, upright, new Vector3(1f, 1f, 0.24f));
            // 红色斜条纹，贴在表面。
            for (int i = 0; i < 3; i++)
            {
                float y = -0.36f + 0.20f * i, half = 0.205f - 0.03f * i;
                Part(root, Tube(Path(14, t => new Vector3(Mathf.Lerp(-half, half, t), y + 0.10f * (t - 0.5f), -0.016f - 0.054f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(2f * t - 1f, 2f))))), t => 0.026f * Mathf.Sin(Mathf.Lerp(0.15f, 0.85f, t) * Mathf.PI), 12), red, default, null, new Vector3(1f, 1f, 1f));
            }
            Part(root, Ring(0.06f, 0.012f), steel, new Vector3(0f, 0.68f, 0f), Quaternion.Euler(0f, 30f, 0f));
            Part(root, Lathe(P(-0.03f, 0f), P(-0.03f, 0.03f), P(0.03f, 0.03f), P(0.03f, 0f)), steel, new Vector3(0f, 0.77f, 0f), upright);
            Part(root, Ring(0.05f, 0.010f), steel, new Vector3(0f, 0.84f, 0f));
            Part(root, Ring(0.055f, 0.012f), steel, new Vector3(0f, -0.64f, 0f), Quaternion.Euler(0f, 40f, 0f));
            Treble(root, new Vector3(0f, -0.72f, 0f), 0.50f, steel);
            return root.gameObject;
        }

        static GameObject WormModel()
        {
            Transform root = Root("Worm", 8f, 8f, 0f);
            Material skin = Paint(new Color(0.36f, 0.60f, 0.16f), 0f, 0.86f), belly = Paint(new Color(0.80f, 0.86f, 0.42f), 0f, 0.86f), black = Paint(new Color(0.02f, 0.02f, 0.02f), 0f, 0.9f), white = Paint(new Color(0.92f, 0.92f, 0.88f), 0f, 0.8f), steel = Steel();

            Vector3 Spine(float t) => new Vector3(0.95f - 1.9f * t, 0.07f * Mathf.Sin(t * 5.4f) + 0.16f * t * t, 0f);
            float Girth(float t)
            {
                float head = Mathf.Sqrt(Mathf.Clamp01(t / 0.09f)), tail = Mathf.Lerp(1f, 0.24f, Mathf.SmoothStep(0f, 1f, (t - 0.25f) / 0.62f));
                float ribs = t > 0.16f && t < 0.88f ? 0.92f + 0.08f * Mathf.Cos(t * 150f) : 1f;
                // 尾端展开成柳叶形的摆尾。
                float paddle = 0.62f * Mathf.Exp(-Mathf.Pow((t - 0.955f) / 0.032f, 2f));
                return Mathf.Max(0.0005f, 0.15f * head * (tail * ribs + paddle) * (t > 0.995f ? 0.05f : 1f));
            }
            Part(root, Tube(Path(260, Spine), Girth, 28), skin, default, null, new Vector3(1f, 1f, 0.8f));
            Part(root, Tube(Path(200, t => Spine(0.03f + t * 0.84f) + new Vector3(0f, -0.045f * Mathf.Lerp(1f, 0.3f, t), 0f)), t => Girth(0.03f + t * 0.84f) * 0.80f, 24), belly, default, null, new Vector3(1f, 1f, 0.86f));
            Part(root, Ball(0.036f, 16), white, new Vector3(0.80f, 0.075f, -0.098f));
            Part(root, Ball(0.024f, 14), black, new Vector3(0.805f, 0.078f, -0.122f));

            // 钩从头部穿入，钩尖在背上露出。
            Hook(root, new Vector3(1.02f, 0.03f, 0f), Quaternion.Euler(0f, 0f, -90f) * Quaternion.Euler(0f, 180f, 0f), 0.85f, steel);
            return root.gameObject;
        }

        static GameObject JigModel()
        {
            Transform root = Root("Jig", 14f, 10f, 0f);
            Material lead = Paint(new Color(0.38f, 0.24f, 0.56f), 0.35f, 0.78f), dark = Paint(new Color(0.10f, 0.08f, 0.14f), 0f, 0.7f), white = Paint(new Color(0.95f, 0.80f, 0.25f), 0f, 0.85f), black = Paint(new Color(0.02f, 0.02f, 0.02f), 0f, 0.9f), steel = Steel();

            Part(root, SmoothLathe(P(-0.20f, 0f), P(-0.19f, 0.10f), P(-0.10f, 0.185f), P(0.02f, 0.225f), P(0.14f, 0.205f), P(0.24f, 0.13f), P(0.31f, 0.045f), P(0.325f, 0f)), lead, new Vector3(0.48f, 0f, 0f));
            Part(root, Ring(0.05f, 0.017f), steel, new Vector3(0.52f, 0.265f, 0f));
            Part(root, Ball(0.062f, 20), white, new Vector3(0.58f, 0.05f, -0.165f));
            Part(root, Ball(0.036f, 16), black, new Vector3(0.59f, 0.052f, -0.207f));
            Part(root, Lathe(P(-0.05f, 0.02f), P(-0.045f, 0.095f), P(0.03f, 0.105f), P(0.04f, 0.02f)), dark, new Vector3(0.27f, 0f, 0f));

            // 胶丝裙
            var random = new Random(3);
            Material[] colors = { Paint(new Color(0.44f, 0.22f, 0.70f), 0f, 0.7f), Paint(new Color(0.16f, 0.12f, 0.24f), 0f, 0.7f), Paint(new Color(0.72f, 0.42f, 0.90f), 0f, 0.7f) };
            for (int i = 0; i < 64; i++)
            {
                float a = i * 2.399f, spread = 0.10f + 0.24f * Mathf.Sqrt((i + 0.5f) / 64f), length = Mathf.Lerp(0.75f, 1.05f, (float)random.NextDouble()), droop = 0.05f + 0.10f * (float)random.NextDouble();
                Vector3 out3 = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                Part(root, Tube(Path(18, t => new Vector3(0.25f - length * t, 0f, 0f) + out3 * (0.075f + spread * Mathf.Sin(t * 2.1f)) + new Vector3(0f, -droop * t * t, 0f)), t => Mathf.Lerp(0.013f, 0.008f, t), 7), colors[i % 3]);
            }
            Hook(root, new Vector3(0.50f, 0.02f, 0f), Quaternion.Euler(0f, 0f, -90f), 1.50f, steel);
            return root.gameObject;
        }

        static GameObject MinnowModel()
        {
            Transform root = Root("Minnow", 9f, 14f, 0f);
            Material back = Paint(new Color(0.06f, 0.24f, 0.46f), 0.4f, 0.86f), side = Paint(new Color(0.95f, 0.72f, 0.24f), 0.55f, 0.84f), belly = Paint(new Color(0.93f, 0.90f, 0.84f), 0.1f, 0.85f), red = Paint(new Color(0.80f, 0.12f, 0.08f), 0.1f, 0.85f), black = Paint(new Color(0.02f, 0.02f, 0.02f), 0f, 0.9f), white = Paint(new Color(0.96f, 0.93f, 0.80f), 0f, 0.85f), steel = Steel();

            // 末端的正弦值会略小于零，不截断的话开方得到非法数值。
            float Girth(float t) => 0.205f * Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.Pow(Mathf.Clamp01(t), 0.62f) * Mathf.PI)), 0.62f) * Mathf.Lerp(1.05f, 0.72f, t) + 0.012f;
            Vector3 Spine(float t) => new Vector3(0.95f - 1.8f * t, 0.05f * Mathf.Sin(t * Mathf.PI), 0f);
            var squash = new Vector3(1f, 1f, 0.66f);
            Part(root, Tube(Path(90, Spine), t => t < 0.005f || t > 0.995f ? 0.0005f : Girth(t), 40), side, default, null, squash);
            // 背和腹各叠一层略微偏移的外壳，形成三段配色。
            Part(root, Tube(Path(90, t => Spine(t) + new Vector3(0f, Girth(t) * 0.30f, 0f)), t => t < 0.005f || t > 0.995f ? 0.0005f : Girth(t) * 0.765f, 40), back, default, null, new Vector3(1f, 1f, 0.94f));
            Part(root, Tube(Path(90, t => Spine(t) - new Vector3(0f, Girth(t) * 0.36f, 0f)), t => t < 0.005f || t > 0.995f ? 0.0005f : Girth(t) * 0.69f, 40), belly, default, null, new Vector3(1f, 1f, 0.97f));
            // 鳃线
            Part(root, Tube(Path(16, t => new Vector3(0.55f - 0.05f * Mathf.Sin(t * Mathf.PI), 0.13f - 0.20f * t, -0.118f - 0.022f * Mathf.Sin(t * Mathf.PI))), t => 0.017f * Mathf.Sin(Mathf.Lerp(0.1f, 0.9f, t) * Mathf.PI), 10), red);
            for (int i = 0; i < 6; i++)
                Part(root, Tube(Path(8, t => new Vector3(0.34f - i * 0.17f - 0.03f * t, 0.165f - 0.10f * t - 0.010f * i, -0.085f - 0.050f * t + 0.012f * i)), t => 0.013f * Mathf.Sin(Mathf.Lerp(0.15f, 0.85f, t) * Mathf.PI), 8), back);
            Part(root, Ball(0.062f, 20), white, new Vector3(0.73f, 0.052f, -0.088f));
            Part(root, Ball(0.038f, 16), black, new Vector3(0.735f, 0.052f, -0.128f));

            // 透明舌板，用浅色代替。
            Part(root, Ball(1f, 24), Paint(new Color(0.70f, 0.82f, 0.88f), 0f, 0.92f), new Vector3(1.00f, -0.13f, 0f), Quaternion.Euler(0f, 0f, -42f), new Vector3(0.19f, 0.014f, 0.105f));
            Part(root, Ring(0.036f, 0.010f), steel, new Vector3(0.985f, 0.01f, 0f));
            Part(root, Ring(0.036f, 0.010f), steel, new Vector3(-0.88f, 0.005f, 0f));
            Part(root, Ring(0.034f, 0.010f), steel, new Vector3(0.28f, -0.185f, 0f), Quaternion.Euler(0f, 60f, 0f));
            Treble(root, new Vector3(0.28f, -0.235f, 0f), 0.40f, steel);
            Treble(root, new Vector3(-0.93f, -0.02f, 0f), 0.40f, steel);
            return root.gameObject;
        }

        // ---- 界面 ----

        /// <summary>藤编鱼篓，带盖子和背带。</summary>
        static GameObject CreelModel()
        {
            Transform root = Root("Creel", 0f, 24f, -18f);
            Material light = Paint(new Color(0.70f, 0.48f, 0.25f), 0f, 0.32f), dark = Paint(new Color(0.48f, 0.30f, 0.15f), 0f, 0.3f), leather = Paint(new Color(0.28f, 0.14f, 0.07f), 0f, 0.5f), brass = Paint(new Color(0.88f, 0.66f, 0.28f), 0.7f, 0.75f);

            // 横截面是圆角长方形，肚子略鼓。
            float Bulge(float y) => 1f + 0.10f * Mathf.Sin(Mathf.InverseLerp(-0.55f, 0.40f, y) * Mathf.PI) - 0.10f * Mathf.InverseLerp(0.1f, -0.55f, y);
            Vector3 Wall(float angle, float y, float push)
            {
                float c = Mathf.Cos(angle), s = Mathf.Sin(angle), n = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), 3f) + Mathf.Pow(Mathf.Abs(s), 3f), -1f / 3f), b = Bulge(y);
                return new Vector3(c * n * (0.72f * b + push), y, s * n * (0.46f * b + push));
            }

            const int stakes = 30, rows = 17;
            for (int r = 0; r < rows; r++)
            {
                float y = Mathf.Lerp(-0.54f, 0.38f, r / (rows - 1f)), flip = r % 2 == 0 ? 1f : -1f;
                Part(root, Tube(Path(stakes * 8, t => Wall(t * Mathf.PI * 2f, y, 0.017f * flip * Mathf.Sin(t * stakes * Mathf.PI))), t => 0.032f, 10), r % 5 == 2 ? dark : light);
            }
            for (int i = 0; i < stakes; i++)
            {
                float a = (i + 0.5f) * Mathf.PI * 2f / stakes;
                Part(root, Tube(Path(12, t => Wall(a, Mathf.Lerp(-0.56f, 0.40f, t), 0f)), t => 0.024f, 8), dark);
            }
            Part(root, Tube(Path(80, t => Wall(t * Mathf.PI * 2f, 0.43f, 0.01f)), t => 0.045f, 12), dark);
            Part(root, Tube(Path(80, t => Wall(t * Mathf.PI * 2f, -0.57f, 0.005f)), t => 0.042f, 12), dark);

            // 盖子：一圈圈向内收的藤条
            for (int k = 0; k < 9; k++)
            {
                float inset = k / 9f;
                Part(root, Tube(Path(120, t =>
                {
                    Vector3 w = Wall(t * Mathf.PI * 2f, 0.40f, 0.03f);
                    return new Vector3(w.x * (1f - inset), 0.50f + 0.11f * Mathf.Sin(inset * Mathf.PI * 0.5f) + 0.006f * Mathf.Sin(t * 60f * Mathf.PI + k * Mathf.PI), w.z * (1f - inset));
                }), t => 0.040f, 10), k % 4 == 0 ? dark : light);
            }
            // 皮带扣
            Vector3 front = Wall(-Mathf.PI * 0.5f, 0.2f, 0.05f);
            Part(root, Tube(new[] { new Vector3(0f, 0.63f, -0.12f), new Vector3(0f, 0.595f, -0.34f), new Vector3(0f, 0.52f, front.z - 0.01f), new Vector3(0f, 0.36f, front.z - 0.035f), new Vector3(0f, 0.06f, front.z - 0.03f), new Vector3(0f, 0.05f, front.z - 0.03f) }, t => t > 0.99f ? 0.01f : 0.03f, 12), leather, default, null, new Vector3(2.6f, 1f, 1f));
            Part(root, Ring(0.085f, 0.018f), brass, new Vector3(0f, 0.24f, front.z - 0.06f), null, new Vector3(1.15f, 0.8f, 1f));
            // 背带
            Part(root, Tube(Path(40, t => new Vector3(-0.80f * Mathf.Cos(t * Mathf.PI), 0.36f + 0.64f * Mathf.Sin(t * Mathf.PI), 0.10f)), t => 0.030f, 12), leather, default, null, new Vector3(1f, 1f, 2f));
            return root.gameObject;
        }

        static GameObject CoinModel()
        {
            Transform root = Root("Coin", 0f, 14f, -6f);
            Material gold = Paint(new Color(1f, 0.76f, 0.28f), 0.45f, 0.72f), deep = Paint(new Color(0.72f, 0.42f, 0.10f), 0.3f, 0.5f);
            Quaternion facing = Quaternion.Euler(0f, -90f, 0f);
            Part(root, Lathe(P(-0.04f, 0f), P(-0.04f, 0.385f), P(-0.055f, 0.395f), P(-0.07f, 0.41f), P(-0.07f, 0.475f), P(-0.055f, 0.50f), P(0.055f, 0.50f), P(0.07f, 0.475f), P(0.07f, 0f)), gold, default, facing);
            Part(root, Lathe(P(-0.044f, 0f), P(-0.044f, 0.388f), P(-0.03f, 0.388f)), deep, default, facing);
            // 正面压着一条小鱼。
            Part(root, Tube(Path(40, t => new Vector3(-0.30f + 0.46f * t, 0f, 0f)), t => t < 0.01f ? 0.0005f : 0.165f * Mathf.Pow(Mathf.Sin(Mathf.Lerp(0.02f, 0.93f, t) * Mathf.PI), 0.8f), 28), gold, new Vector3(0f, 0f, -0.05f), null, new Vector3(1f, 1f, 0.3f));
            foreach (float side in new[] { -1f, 1f })
                Part(root, Tube(new[] { new Vector3(0.12f, 0f, 0f), new Vector3(0.21f, 0.07f * side, 0f), new Vector3(0.31f, 0.17f * side, 0f) }, t => Mathf.Lerp(0.035f, 0.055f, Mathf.Sin(t * 2.4f)), 12), gold, new Vector3(0f, 0f, -0.055f), null, new Vector3(1f, 1f, 0.5f));
            Part(root, Ball(0.028f, 10), deep, new Vector3(-0.20f, 0.035f, -0.09f));
            return root.gameObject;
        }

        /// <summary>面板底图：深色旧木板，边缘压暗，四周一道黄铜细边。</summary>
        static Texture2D PanelTexture()
        {
            const int width = 1120, height = 800, planks = 6;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            var tint = new[] { 1.02f, 0.90f, 1.08f, 0.94f, 1.0f, 0.88f };
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float v = y / (float)height * planks;
                    int plank = Mathf.Min((int)v, planks - 1);
                    float across = v - plank, along = x / (float)width + plank * 3.7f;
                    // 年轮随噪声弯曲，偶尔绕过一个节疤。
                    float knotX = Mathf.Repeat(plank * 0.377f + 0.21f, 1f), dx = (x / (float)width - knotX) * 7f, dy = (across - 0.5f) * 1.5f;
                    float knot = Mathf.Exp(-(dx * dx + dy * dy) * 7f);
                    float warp = Mathf.PerlinNoise(along * 2.6f, across * 1.6f + plank * 5f) * 0.5f + knot * 0.55f;
                    float rings = Mathf.PerlinNoise(along * 1.1f, (across + warp) * 15f + plank * 11f);
                    float fibre = Mathf.PerlinNoise(along * 7f, across * 95f + plank * 31f);
                    float shade = (0.62f + 0.42f * rings + 0.24f * fibre - 0.32f * knot) * tint[plank];
                    // 板缝：上沿暗、下沿一道亮边。
                    float gap = Mathf.Min(across, 1f - across) * height / planks;
                    shade *= Mathf.Lerp(0.30f, 1f, Mathf.SmoothStep(0f, 1f, gap / 3.2f));
                    if (across < 0.5f) shade *= 1f + 0.22f * Mathf.Exp(-Mathf.Pow((gap - 4.5f) / 1.6f, 2f));

                    float ex = Mathf.Min(x, width - 1 - x), ey = Mathf.Min(y, height - 1 - y), edge = Mathf.Min(ex, ey);
                    shade *= Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, edge / 150f));
                    var color = new Color(0.185f * shade, 0.135f * shade, 0.098f * shade);

                    // 圆角矩形黄铜线
                    float line = Mathf.Abs(RoundedEdge(x, y, width, height, 11f, 12f));
                    float brass = Mathf.Clamp01(1.9f - line);
                    color = Color.Lerp(color, new Color(0.62f, 0.46f, 0.24f) * (0.8f + 0.35f * Mathf.PerlinNoise(x * 0.02f, y * 0.02f)), brass * 0.85f);

                    color.a = Mathf.Clamp01(0.5f - RoundedEdge(x, y, width, height, 0f, 18f));
                    pixels[y * width + x] = color;
                }
            }
            image.SetPixels(pixels);
            return image;
        }

        /// <summary>到内缩圆角矩形边界的距离，外侧为正。</summary>
        static float RoundedEdge(float x, float y, float width, float height, float inset, float radius)
        {
            float qx = Mathf.Abs(x + 0.5f - width * 0.5f) - (width * 0.5f - inset - radius), qy = Mathf.Abs(y + 0.5f - height * 0.5f) - (height * 0.5f - inset - radius);
            return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
        }

        /// <summary>图片后面的衬底：中间亮、四周暗，带一点水波光纹，着色后表示品质。</summary>
        static Texture2D CardTexture()
        {
            const int width = 320, height = 200;
            var image = new Texture2D(width, height, TextureFormat.RGBA32, false);
            var pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float u = x / (width - 1f) * 2f - 1f, v = y / (height - 1f) * 2f - 1f;
                    float glow = Mathf.Exp(-(u * u * 0.9f + (v - 0.1f) * (v - 0.1f) * 1.5f));
                    float a = Mathf.PerlinNoise(x * 0.022f + 3f, y * 0.036f), b = Mathf.PerlinNoise(x * 0.022f + 40f, y * 0.036f + 9f);
                    float caustic = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(a - b) * 2.4f), 3f);
                    float shade = Mathf.Clamp01(0.16f + 0.52f * glow + 0.10f * caustic * (0.3f + glow));
                    pixels[y * width + x] = new Color(shade, shade, shade, 1f);
                }
            }
            image.SetPixels(pixels);
            return image;
        }
    }
}
