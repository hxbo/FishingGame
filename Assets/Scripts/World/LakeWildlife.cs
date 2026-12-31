using System.Collections.Generic;
using Fishing.Audio;
using UnityEngine;

namespace Fishing.World
{
    /// <summary>
    /// 湖畔生态动态：白天飞鸟盘旋、近水蜻蜓、夜晚草丛萤火虫、
    /// 湖面随机野生鱼花涟漪（鱼星），以及系岸木船和睡莲随水波轻晃。
    /// </summary>
    public sealed class LakeWildlife : MonoBehaviour
    {
        public LakeBuilder lake;
        public WaterSurface water;
        public DayCycle day;
        public FishingAudio sound;
        public Material birdMaterial;
        public Material fireflyMaterial;

        sealed class Bird
        {
            public Transform Root, LeftWing, RightWing;
            public Vector2 Center;
            public float Radius, Height, Speed, Phase, FlapRate;
        }

        sealed class Dragonfly
        {
            public Transform Root;
            public Vector3 Anchor;
            public float Speed, Phase, Radius;
        }

        readonly List<Bird> birds = new List<Bird>();
        readonly List<Dragonfly> dragonflies = new List<Dragonfly>();
        readonly List<Object> created = new List<Object>();

        ParticleSystem fireflies;
        ParticleSystem.EmissionModule fireflyEmission;
        Vector3 boatBasePos;
        Quaternion boatBaseRot;
        float nextRiseTime;
        System.Random rng;

        void Start()
        {
            rng = new System.Random(20261224);
            if (lake != null && lake.MooredBoat != null)
            {
                boatBasePos = lake.MooredBoat.position;
                boatBaseRot = lake.MooredBoat.rotation;
            }
            BuildBirds();
            BuildDragonflies();
            BuildFireflies();
            nextRiseTime = Time.time + 3.5f;
        }

        void OnDestroy()
        {
            foreach (var obj in created)
                if (obj != null) Destroy(obj);
        }

        void Update()
        {
            float t = Time.time;
            float dayWeight = day != null ? day.DayWeight : 1f;

            UpdateBoatAndLilies(t);
            UpdateBirds(t, dayWeight);
            UpdateDragonflies(t, dayWeight);
            UpdateFireflies(dayWeight);
            UpdateFishRises(t);
        }

        void UpdateBoatAndLilies(float t)
        {
            if (water == null || lake == null) return;

            if (lake.MooredBoat != null)
            {
                float h = water.HeightAt(boatBasePos);
                Vector3 n = water.NormalAt(boatBasePos);
                // 小木船轻柔起伏并略微随波摇摆
                float gentleRoll = Mathf.Sin(t * 1.15f) * 1.4f;
                float gentlePitch = Mathf.Cos(t * 0.9f + 0.8f) * 0.9f;
                Quaternion waveTilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, n), 0.45f);
                lake.MooredBoat.position = new Vector3(boatBasePos.x, h + 0.02f, boatBasePos.z);
                lake.MooredBoat.rotation = waveTilt * boatBaseRot * Quaternion.Euler(gentlePitch, 0f, gentleRoll);
            }

            for (int i = 0; i < lake.FloatingPatches.Count; i++)
            {
                Transform patch = lake.FloatingPatches[i];
                if (patch == null) continue;
                Vector3 p = patch.position;
                p.y = water.HeightAt(p);
                patch.position = p;
            }
        }

        void UpdateBirds(float t, float dayWeight)
        {
            bool visible = dayWeight > 0.08f;
            for (int i = 0; i < birds.Count; i++)
            {
                Bird b = birds[i];
                if (b.Root.gameObject.activeSelf != visible) b.Root.gameObject.SetActive(visible);
                if (!visible) continue;

                float a = b.Phase + t * b.Speed;
                float r = b.Radius + Mathf.Sin(a * 2f) * 6f;
                Vector3 pos = new Vector3(
                    b.Center.x + Mathf.Cos(a) * r,
                    b.Height + Mathf.Sin(t * 0.6f + b.Phase) * 2.2f,
                    b.Center.y + Mathf.Sin(a) * r * 0.82f);

                // 计算切线方向并顺弯倾斜
                float aNext = a + 0.04f;
                float rNext = b.Radius + Mathf.Sin(aNext * 2f) * 6f;
                Vector3 nextPos = new Vector3(
                    b.Center.x + Mathf.Cos(aNext) * rNext,
                    b.Height + Mathf.Sin((t + 0.04f / Mathf.Max(Mathf.Abs(b.Speed), 0.01f)) * 0.6f + b.Phase) * 2.2f,
                    b.Center.y + Mathf.Sin(aNext) * rNext * 0.82f);
                Vector3 fwd = (nextPos - pos).normalized;
                float bank = b.Speed > 0f ? 14f : -14f;
                b.Root.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, Vector3.up) * Quaternion.Euler(0f, 0f, bank));

                // 周期性振翅 + 滑翔，避免机械一直扇翅膀
                float glideCycle = Mathf.Sin(t * 0.55f + b.Phase * 2.3f);
                float flapAmp = glideCycle > -0.15f ? 28f : 4f;
                float flap = Mathf.Sin(t * b.FlapRate + b.Phase) * flapAmp + 6f;
                b.LeftWing.localRotation = Quaternion.Euler(0f, 0f, flap);
                b.RightWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
            }
        }

        void UpdateDragonflies(float t, float dayWeight)
        {
            bool visible = dayWeight > 0.25f;
            for (int i = 0; i < dragonflies.Count; i++)
            {
                Dragonfly d = dragonflies[i];
                if (d.Root.gameObject.activeSelf != visible) d.Root.gameObject.SetActive(visible);
                if (!visible) continue;

                float phase = t * d.Speed + d.Phase;
                // 蜻蜓典型的“悬停-轻点-划弧”轨迹
                float dart = Mathf.Sin(phase) + 0.35f * Mathf.Sin(phase * 2.7f);
                Vector3 pos = d.Anchor + new Vector3(
                    Mathf.Cos(phase * 0.8f) * d.Radius,
                    0.45f + Mathf.Sin(phase * 2.1f) * 0.22f,
                    dart * d.Radius * 0.75f);
                Vector3 dir = pos - d.Root.position;
                d.Root.position = pos;
                if (dir.sqrMagnitude > 0.00001f)
                    d.Root.rotation = Quaternion.Slerp(d.Root.rotation, Quaternion.LookRotation(dir.normalized, Vector3.up), 10f * Time.deltaTime);
            }
        }

        void UpdateFireflies(float dayWeight)
        {
            if (fireflies == null) return;
            float night = Mathf.SmoothStep(0.32f, 0.04f, dayWeight);
            fireflyEmission.rateOverTime = night * 14f;
        }

        void UpdateFishRises(float t)
        {
            if (water == null || t < nextRiseTime) return;
            nextRiseTime = t + Range(4.5f, 10.5f);

            // 在开阔湖面随机生成自然鱼跃涟漪（鱼星）
            float angle = Range(-0.55f, 0.55f) + Mathf.PI * 0.5f;
            float dist = Range(14f, 48f);
            var pos = new Vector3(Mathf.Cos(angle) * dist, 0f, 6f + Mathf.Sin(angle) * dist);
            if (LakeBuilder.LakeDistance(pos.x, pos.z) > 0.88f) return;

            water.AddRipple(pos, Range(0.35f, 0.72f));
            if (sound != null && dist < 34f)
                sound.PlayDistantPlop(Mathf.InverseLerp(36f, 12f, dist));
        }

        // ---- 极简程序化活物模型 ----

        void BuildBirds()
        {
            Mesh bodyMesh = MakeBodyMesh();
            Mesh leftMesh = MakeWingMesh(-1f);
            Mesh rightMesh = MakeWingMesh(1f);
            created.Add(bodyMesh);
            created.Add(leftMesh);
            created.Add(rightMesh);

            for (int i = 0; i < 6; i++)
            {
                var root = new GameObject("LakeBird_" + i).transform;
                root.SetParent(transform, false);
                AttachMesh(root, "Body", bodyMesh, birdMaterial);
                Transform lw = AttachMesh(root, "LWing", leftMesh, birdMaterial);
                Transform rw = AttachMesh(root, "RWing", rightMesh, birdMaterial);
                float scale = Range(0.85f, 1.25f);
                root.localScale = Vector3.one * scale;

                birds.Add(new Bird
                {
                    Root = root,
                    LeftWing = lw,
                    RightWing = rw,
                    Center = LakeBuilder.LakeCenter + new Vector2(Range(-18f, 18f), Range(-10f, 18f)),
                    Radius = Range(26f, 56f),
                    Height = Range(12f, 26f),
                    Speed = (i % 2 == 0 ? 1f : -1f) * Range(0.11f, 0.19f),
                    Phase = Range(0f, Mathf.PI * 2f),
                    FlapRate = Range(6.5f, 9.2f),
                });
            }
        }

        void BuildDragonflies()
        {
            Mesh dfMesh = MakeDragonflyMesh();
            created.Add(dfMesh);
            Vector3[] anchors =
            {
                new Vector3(-3.8f, 0.55f, 4.5f),
                new Vector3(4.2f, 0.55f, 5.2f),
                new Vector3(-6.5f, 0.45f, 8.0f),
                new Vector3(6.8f, 0.45f, 7.2f),
            };
            for (int i = 0; i < anchors.Length; i++)
            {
                Transform root = AttachMesh(transform, "Dragonfly_" + i, dfMesh, birdMaterial);
                dragonflies.Add(new Dragonfly
                {
                    Root = root,
                    Anchor = anchors[i],
                    Speed = Range(0.8f, 1.35f),
                    Phase = Range(0f, Mathf.PI * 2f),
                    Radius = Range(1.1f, 2.0f),
                });
            }
        }

        void BuildFireflies()
        {
            var go = new GameObject("Fireflies");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(0f, 1.35f, 7f);

            fireflies = go.AddComponent<ParticleSystem>();
            var main = fireflies.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f, 0.28f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.045f, 0.085f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 1f, 0.42f, 0.9f), new Color(1f, 0.85f, 0.35f, 0.95f));
            main.maxParticles = 90;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            fireflyEmission = fireflies.emission;
            fireflyEmission.rateOverTime = 0f;

            var shape = fireflies.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 1.8f, 24f);

            var noise = fireflies.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.45f;

            var col = fireflies.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(0.9f, 1f, 0.45f), 0f), new GradientColorKey(new Color(1f, 0.88f, 0.35f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0.85f, 0.72f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = fireflyMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static Transform AttachMesh(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        static Mesh MakeBodyMesh()
        {
            var m = new Mesh { name = "BirdBody" };
            m.vertices = new[]
            {
                new Vector3(0f, 0f, 0.32f), new Vector3(-0.07f, 0.03f, 0f), new Vector3(0.07f, 0.03f, 0f),
                new Vector3(0f, -0.05f, 0f), new Vector3(0f, 0.01f, -0.34f),
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3, 0, 3, 1, 4, 2, 1, 4, 3, 2, 4, 1, 3 };
            m.RecalculateNormals();
            return m;
        }

        static Mesh MakeWingMesh(float side)
        {
            var m = new Mesh { name = side < 0f ? "BirdLWing" : "BirdRWing" };
            m.vertices = new[]
            {
                new Vector3(0f, 0f, 0.14f),
                new Vector3(side * 0.45f, 0.03f, 0.08f),
                new Vector3(side * 0.72f, 0f, -0.08f),
                new Vector3(side * 0.32f, 0f, -0.14f),
                new Vector3(0f, 0f, -0.10f),
            };
            // 单面网格配材质 Cull Off，避免共享顶点正反面法线相互抵消成零向量。
            m.triangles = side > 0f
                ? new[] { 0, 1, 3, 0, 3, 4, 1, 2, 3 }
                : new[] { 0, 3, 1, 0, 4, 3, 1, 3, 2 };
            m.RecalculateNormals();
            return m;
        }

        static Mesh MakeDragonflyMesh()
        {
            var m = new Mesh { name = "Dragonfly" };
            m.vertices = new[]
            {
                new Vector3(0f, 0f, 0.06f), new Vector3(0f, 0f, -0.09f), new Vector3(0.012f, 0.01f, 0f),
                new Vector3(-0.075f, 0.012f, 0.02f), new Vector3(0.075f, 0.012f, 0.02f), new Vector3(0f, 0.01f, -0.01f),
            };
            m.triangles = new[] { 0, 2, 1, 0, 3, 5, 0, 5, 4 };
            m.RecalculateNormals();
            return m;
        }

        float Range(float min, float max) => min + (max - min) * (float)rng.NextDouble();
    }
}
