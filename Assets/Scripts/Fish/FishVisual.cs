using System.Collections.Generic;
using UnityEngine;

namespace Fishing.Fish
{
    /// <summary>
    /// 一条鱼的外观和游动。本地 +Z 为鱼头，全长为 1，通过 transform.localScale 设为实际长度。
    /// 身体结构见 FishShape，网格见 FishMesh，皮肤和摆动见 Fish.shader。
    /// 换成美术制作的模型时，只需保留 Build、effort、curl 和 MouthPosition。
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class FishVisual : MonoBehaviour
    {
        static readonly int BackColorId = Shader.PropertyToID("_BackColor");
        static readonly int SideColorId = Shader.PropertyToID("_SideColor");
        static readonly int BellyColorId = Shader.PropertyToID("_BellyColor");
        static readonly int FinColorId = Shader.PropertyToID("_FinColor");
        static readonly int IrisColorId = Shader.PropertyToID("_IrisColor");
        static readonly int PatternColorId = Shader.PropertyToID("_PatternColor");
        static readonly int SkinId = Shader.PropertyToID("_Skin");
        static readonly int PatternId = Shader.PropertyToID("_Pattern");
        static readonly int SpotsId = Shader.PropertyToID("_Spots");
        static readonly int MouthId = Shader.PropertyToID("_Mouth");
        static readonly int HeadId = Shader.PropertyToID("_Head");
        static readonly int SwimId = Shader.PropertyToID("_Swim");

        /// <summary>每个鱼种只生成一次网格，重复上钩时不再卡顿。</summary>
        static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        [Header("由场景生成器指定")]
        public Material bodyMaterial;
        public Material finMaterial;
        public Material eyeMaterial;

        /// <summary>摆尾力度：0 静止，1 全力冲刺。</summary>
        [Range(0f, 1f)] public float effort = 0.3f;
        /// <summary>整体弯曲，用于转向和出水后的挣扎，-1 到 1。</summary>
        [Range(-1f, 1f)] public float curl;

        Material[] parts;
        FishShape shape;
        float phase;

        /// <summary>鱼嘴的世界坐标，鱼线连接于此。</summary>
        public Vector3 MouthPosition =>
            transform.TransformPoint(new Vector3(SwayAt(0.5f), shape != null ? shape.Axis(0f) : 0f, 0.5f));

        float Amplitude => Mathf.Lerp(0.025f, 0.12f, effort);

        public void Build(string speciesId, float lengthMeters)
        {
            shape = FishShape.For(speciesId);
            if (!Meshes.TryGetValue(speciesId, out Mesh mesh) || mesh == null)
            {
                mesh = FishMesh.Build(shape, "Fish " + speciesId);
                Meshes[speciesId] = mesh;
            }
            GetComponent<MeshFilter>().sharedMesh = mesh;

            if (parts == null)
            {
                parts = new[] { new Material(bodyMaterial), new Material(finMaterial), new Material(eyeMaterial) };
                GetComponent<MeshRenderer>().sharedMaterials = parts;
            }
            foreach (Material part in parts) Paint(part);
            ApplySwim();
            transform.localScale = Vector3.one * lengthMeters;
        }

        void Paint(Material part)
        {
            part.SetColor(BackColorId, shape.BackColor);
            part.SetColor(SideColorId, shape.SideColor);
            part.SetColor(BellyColorId, shape.BellyColor);
            part.SetColor(FinColorId, shape.FinColor);
            part.SetColor(IrisColorId, shape.IrisColor);
            part.SetColor(PatternColorId, shape.PatternColor);
            part.SetVector(SkinId, new Vector4(shape.ScaleRows, shape.ScaleDepth, shape.Sheen, shape.Gloss));
            part.SetVector(PatternId, new Vector4(shape.StripeCount, shape.Stripes, shape.BarCount, shape.Bars));
            part.SetVector(SpotsId, new Vector4(shape.SpotScale, shape.Spots, shape.FinOpacity, shape.GillSlits ? 1f : 0f));
            part.SetVector(MouthId, new Vector4(shape.Axis(0f) + shape.MouthY, shape.MouthSlope, shape.MouthLength, shape.Gape));

            float side = shape.EyeHeight > 0f ? shape.Top(shape.EyeAt) : shape.Bottom(shape.EyeAt);
            part.SetVector(HeadId, new Vector4(shape.Head, shape.Z(shape.EyeAt), shape.Axis(shape.EyeAt) + shape.EyeHeight * side, shape.EyeSize));
        }

        void Update()
        {
            if (parts == null) return;
            phase += Time.deltaTime * Mathf.Lerp(3f, 17f, effort);
            ApplySwim();
        }

        void ApplySwim()
        {
            var swim = new Vector4(phase, Amplitude, curl, effort);
            foreach (Material part in parts) part.SetVector(SwimId, swim);
        }

        /// <summary>身体某处的横向偏移，必须与 Fish.shader 的 Deform 保持一致。</summary>
        float SwayAt(float z)
        {
            float back = Mathf.Clamp01(0.5f - z);
            float bend = z - 0.05f;
            return Mathf.Sin(phase - back * 4.2f) * Amplitude * (0.08f + back * back) + curl * 0.35f * bend * bend;
        }

        void OnDestroy()
        {
            if (parts == null) return;
            foreach (Material part in parts) Destroy(part);
        }
    }
}
