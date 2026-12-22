using System;
using System.Collections.Generic;
using System.IO;
using Fishing.Core;
using Fishing.Fish;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.EditorTools
{
    /// <summary>
    /// 把全部鱼种渲染成图片，用来检查外形和皮肤，不必跑完整试玩。
    /// 命令行：Unity -batchmode -projectPath ... -executeMethod Fishing.EditorTools.FishPreview.RenderBatch
    /// </summary>
    public static class FishPreview
    {
        const string Folder = "Logs/fish";
        const int Width = 1920;
        const int Height = 1500;

        [MenuItem("Fishing/渲染鱼种预览")]
        public static void Render()
        {
            // 会切换到临时场景，先让用户保存当前修改。
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Directory.CreateDirectory(Folder);
            // 等着色器编译完再渲染，否则会拍到占位颜色。
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.5f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(42f, 28f, 0f);
            RenderSettings.sun = sun;
            RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Sky.mat");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.56f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.44f, 0.47f);
            RenderSettings.ambientGroundColor = new Color(0.15f, 0.18f, 0.2f);
            DynamicGI.UpdateEnvironment();

            var camera = new GameObject("Camera").AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.33f, 0.42f, 0.47f);
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 50f;
            camera.fieldOfView = 20f;

            var all = new List<string>();
            foreach (FishSpecies species in FishDatabase.All) all.Add(species.Id);
            Shoot(camera, all, 3, 90f, 0f, 1.12f, 0.56f, "side");
            Shoot(camera, all, 3, 138f, 0f, 1.0f, 0.6f, "front");
            // 头部特写，画面中心对准眼睛附近。
            Shoot(camera, new List<string> { "carp", "zander", "clarias", "culter", "grouper", "shark" }, 3, 90f, 0.36f, 0.42f, 0.36f, "heads");
            Debug.Log("[FishPreview] 已输出到 " + Path.GetFullPath(Folder));
        }

        public static void RenderBatch()
        {
            try
            {
                Render();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                EditorApplication.Exit(1);
            }
        }

        /// <param name="focus">对准身体上的哪一点，0 为中心，0.5 为吻端。</param>
        static void Shoot(Camera camera, List<string> species, int columns, float yaw, float focus, float cellWidth, float cellHeight, string label)
        {
            int rows = (species.Count + columns - 1) / columns;
            int width = Width / columns, height = Height / rows;

            // 退到刚好装下一格的距离。
            float tangent = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            float half = Mathf.Max(cellHeight * 0.5f, cellWidth * 0.5f * height / width);
            camera.transform.position = new Vector3(0f, 0f, -half / tangent);

            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var image = new Texture2D(width * columns, height * rows, TextureFormat.RGB24, false);
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = target;

            // 每条鱼单独渲染再拼图，特写时不会互相遮挡。
            for (int i = 0; i < species.Count; i++)
            {
                var go = new GameObject(species[i]);
                var fish = go.AddComponent<FishVisual>();
                SceneBuilder.AssignFishMaterials(fish);
                fish.effort = 0.25f;
                fish.Build(species[i], 1f);
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                go.transform.position = -go.transform.forward * focus;

                // 新物体第一次渲染时光照参数还没就绪，画面会过曝，先空渲染一次。
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, width, height), i % columns * width, (rows - 1 - i / columns) * height);
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(go);
            }
            image.Apply();
            File.WriteAllBytes(Path.Combine(Folder, label + ".png"), image.EncodeToPNG());

            camera.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(target);
        }
    }
}
