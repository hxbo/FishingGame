using System;
using System.Collections.Generic;
using System.IO;
using Fishing.Tackle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.EditorTools
{
    /// <summary>
    /// 渲染双手的各种姿势，便于检查造型、材质和动作。姿势由 HandRig 实际推算，与游戏一致。
    /// 命令行：Unity -batchmode -projectPath ... -executeMethod Fishing.EditorTools.HandPreview.RenderBatch [-handOut 图片路径]
    /// </summary>
    public static class HandPreview
    {
        const string DefaultOutput = "Logs/hands.png";
        const int Columns = 3, CellWidth = 800, CellHeight = 560;

        [MenuItem("Fishing/渲染手部预览")]
        public static void Render()
        {
            // 会切换场景，先让用户保存当前修改。
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string path = OutputPath();
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            ShaderUtil.allowAsyncCompilation = false;
            EditorSceneManager.OpenScene("Assets/Scenes/Lake.unity", OpenSceneMode.Single);

            Light sun = RenderSettings.sun;
            sun.intensity = 1.6f;
            sun.color = new Color(1f, 0.96f, 0.9f);
            sun.transform.rotation = Quaternion.Euler(38f, 155f, 0f);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.65f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.45f, 0.48f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.24f, 0.25f, 0.23f);
            DynamicGI.UpdateEnvironment();

            Camera main = Camera.main;
            Transform view = main.transform;
            HandRig hands = UnityEngine.Object.FindAnyObjectByType<HandRig>();
            Transform pivot = hands.rightHand.transform.parent;
            // 同一帧里多次摆姿势并渲染，需要每次都重新蒙皮。
            foreach (SkinnedMeshRenderer skin in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>())
                skin.forceMatrixRecalculationPerRender = true;

            var close = new GameObject("Close Camera").AddComponent<Camera>();
            close.clearFlags = CameraClearFlags.SolidColor;
            close.backgroundColor = new Color(0.28f, 0.36f, 0.42f);
            close.nearClipPlane = 0.02f;
            close.farClipPlane = 5f;
            close.fieldOfView = 30f;

            var target = new RenderTexture(CellWidth, CellHeight, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 };
            var cells = new List<Texture2D>();

            void Shoot(Camera camera)
            {
                RenderTexture previous = RenderTexture.active;
                camera.targetTexture = target;
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                var cell = new Texture2D(CellWidth, CellHeight, TextureFormat.RGB24, false);
                cell.ReadPixels(new Rect(0, 0, CellWidth, CellHeight), 0, 0);
                RenderTexture.active = previous;
                camera.targetTexture = null;
                cells.Add(cell);
            }

            // offset 是镜头相对目标的位置，用玩家视角的方向表示。
            void ShootClose(Vector3 center, Vector3 offset, float fov = 30f)
            {
                close.fieldOfView = fov;
                close.transform.position = center + view.TransformDirection(offset);
                close.transform.LookAt(center, view.up);
                Shoot(close);
            }

            void Run(float seconds, float pitch)
            {
                pivot.localRotation = Quaternion.Euler(pitch, 0f, 0f);
                for (float t = 0f; t < seconds; t += 1f / 60f) hands.Step(1f / 60f);
            }

            Vector3 Right(Vector3 local) => hands.rightHand.transform.TransformPoint(local);

            // 待机：右手松握，左手在画面外。
            Run(2f, -42f);
            Shoot(main);
            var rightCenter = new Vector3(0.012f, 0.008f, 0.09f);
            ShootClose(Right(rightCenter), new Vector3(-0.26f, 0.20f, -0.24f));
            ShootClose(Right(rightCenter), new Vector3(0.20f, 0.30f, -0.16f));
            ShootClose(Right(rightCenter), new Vector3(-0.36f, -0.10f, 0.02f));

            // 抛竿：食指勾线，然后松开。
            hands.holdingLine = true;
            Run(0.6f, -60f);
            ShootClose(Right(rightCenter), new Vector3(-0.30f, 0.06f, -0.20f));
            hands.holdingLine = false;
            hands.releasing = true;
            Run(0.5f, -20f);
            ShootClose(Right(rightCenter), new Vector3(-0.30f, 0.06f, -0.20f));
            hands.releasing = false;

            // 左手伸向摇把的途中，张开、将要合拢。
            hands.onCrank = true;
            Run(0.24f, -24f);
            ShootClose(hands.leftHand.transform.position, new Vector3(-0.22f, 0.24f, -0.26f), 40f);
            Run(0.05f, -24f);
            ShootClose(hands.leftHand.transform.position, new Vector3(-0.22f, 0.24f, -0.26f), 40f);
            Run(1.5f, -24f);
            Shoot(main);
            ShootClose(hands.knob.position, new Vector3(-0.20f, 0.18f, -0.24f));
            ShootClose(hands.knob.position, new Vector3(0.04f, 0.30f, -0.20f));

            // 搏鱼收线：转到不同角度。
            hands.reeling = 0.9f;
            hands.strain = 0.85f;
            Run(1.2f, -52f);
            Shoot(main);
            ShootClose(hands.knob.position, new Vector3(-0.20f, 0.18f, -0.24f));
            Run(0.16f, -52f);
            ShootClose(hands.knob.position, new Vector3(-0.20f, 0.18f, -0.24f));
            ShootClose(Vector3.Lerp(Right(rightCenter), hands.knob.position, 0.45f), new Vector3(-0.12f, 0.18f, -0.42f), 36f);

            Save(cells, path);
            UnityEngine.Object.DestroyImmediate(target);
            Debug.Log("[HandPreview] 已输出到 " + Path.GetFullPath(path));
        }

        static void Save(List<Texture2D> cells, string path)
        {
            int rows = (cells.Count + Columns - 1) / Columns;
            var sheet = new Texture2D(CellWidth * Columns, CellHeight * rows, TextureFormat.RGB24, false);
            for (int i = 0; i < cells.Count; i++)
            {
                sheet.SetPixels(i % Columns * CellWidth, (rows - 1 - i / Columns) * CellHeight, CellWidth, CellHeight, cells[i].GetPixels());
                UnityEngine.Object.DestroyImmediate(cells[i]);
            }
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(sheet);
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

        static string OutputPath()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-handOut");
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : DefaultOutput;
        }
    }
}
