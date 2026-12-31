using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fishing.World
{
    /// <summary>
    /// 溶洞里会动的部分：把天窗、阳光和时钟传给着色器，驱动光束和波光；
    /// 篝火火星、光束里的浮尘、瀑布水雾；钟乳石滴水激起涟漪；天窗附近盘旋的蝙蝠。
    /// </summary>
    public sealed class CaveAtmosphere : MonoBehaviour
    {
        static readonly int OpeningId = Shader.PropertyToID("_CaveOpening");
        static readonly int OpeningSizeId = Shader.PropertyToID("_CaveOpeningSize");
        static readonly int PoolId = Shader.PropertyToID("_CavePool");
        static readonly int BeamDirectionId = Shader.PropertyToID("_CaveBeamDirection");
        static readonly int BeamColorId = Shader.PropertyToID("_CaveBeamColor");

        sealed class Drop
        {
            public Transform Body;
            public float Wait, Speed;
        }

        sealed class Bat
        {
            public Transform Body, Left, Right;
            public Vector3 Centre;
            public float Radius, Speed, Phase, Beat;
        }

        public CaveBuilder cave;
        public List<Vector3> dripTips;
        public Material dropMaterial, dustMaterial, batMaterial;
        public Vector3 fire, opening, splash;
        public Vector2 openingSize;
        /// <summary>水潭中心 xz 和半径 xz。</summary>
        public Vector4 pool;

        readonly List<Drop> drops = new List<Drop>();
        readonly List<Bat> bats = new List<Bat>();
        readonly List<Mesh> created = new List<Mesh>();
        float clock;

        /// <summary>由 CaveBuilder 设好参数后调用一次。</summary>
        public void Build()
        {
            if (dustMaterial != null)
            {
                BuildEmbers();
                BuildDust();
                BuildMist();
            }
            if (dropMaterial != null && dripTips.Count > 0) BuildDrops();
            if (batMaterial != null) BuildBats();
            Publish();
        }

        void OnDisable() => Shader.SetGlobalVector(OpeningId, Vector4.zero);

        void OnDestroy()
        {
            foreach (Mesh mesh in created)
                if (mesh != null) Destroy(mesh);
        }

        // 在 DayCycle 更新完太阳之后执行。
        void LateUpdate() => Tick(Time.deltaTime);

        void Tick(float dt)
        {
            clock += dt;
            Publish();
            MoveDrops(dt);
            MoveBats();
            if (cave.CampLanternLight != null) cave.CampLanternLight.intensity = 1.1f + 0.06f * Mathf.Sin(clock * 6.1f) + 0.04f * Mathf.Sin(clock * 11.7f);
        }

        void Publish()
        {
            Light sun = RenderSettings.sun;
            Vector3 travel = sun != null ? sun.transform.forward : Vector3.down;
            Color light = sun != null ? sun.color.linear * sun.intensity : Color.white;
            // 太阳很低时光几乎平着擦过天窗，照不进来。
            float height = CaveShapes.Smooth(0.10f, 0.55f, -travel.y);
            float glow = (light.r + light.g + light.b) / 3f;
            Shader.SetGlobalVector(OpeningId, new Vector4(opening.x, opening.y, opening.z, 1f));
            Shader.SetGlobalVector(OpeningSizeId, new Vector4(openingSize.x, openingSize.y, 0.10f + 0.55f * height * Mathf.Clamp01(glow), clock));
            Shader.SetGlobalVector(PoolId, pool);
            Shader.SetGlobalVector(BeamDirectionId, travel);
            Shader.SetGlobalVector(BeamColorId, (Vector4)(light * (0.055f * height)));
        }

        // ---- 粒子 ----

        ParticleSystem NewParticles(string label, Vector3 position, int count, float rate, Vector2 life, Vector2 speed, Vector2 size, Color from, Color to)
        {
            var go = new GameObject(label) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            go.transform.SetParent(transform, false);
            go.transform.position = position;
            var system = go.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.prewarm = true;
            main.maxParticles = count;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(from, to);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = system.emission;
            emission.rateOverTime = rate;

            // 出现和消失都渐变。
            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = dustMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        void BuildEmbers()
        {
            ParticleSystem embers = NewParticles("Campfire Sparks", fire + Vector3.up * 0.18f, 60, 13f, new Vector2(0.9f, 2.3f), new Vector2(0.35f, 0.95f), new Vector2(0.007f, 0.018f),
                new Color(1f, 0.62f, 0.20f, 1f), new Color(1f, 0.32f, 0.08f, 1f));
            embers.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var shape = embers.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 14f;
            shape.radius = 0.14f;
            var noise = embers.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 1.1f;
        }

        void BuildDust()
        {
            ParticleSystem motes = NewParticles("Cave Dust", new Vector3(0f, 4.2f, 9f), 220, 24f, new Vector2(6f, 11f), new Vector2(0.01f, 0.06f), new Vector2(0.012f, 0.034f),
                new Color(0.80f, 0.90f, 1f, 0.30f), new Color(1f, 0.92f, 0.78f, 0.42f));
            var shape = motes.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(20f, 8f, 26f);
            var noise = motes.noise;
            noise.enabled = true;
            noise.strength = 0.12f;
            noise.frequency = 0.3f;
        }

        void BuildMist()
        {
            // 贴着湖面的薄雾，以及瀑布落点的水汽。
            ParticleSystem mist = NewParticles("Cave Mist", new Vector3(0f, 1.1f, 34f), 34, 2.4f, new Vector2(10f, 16f), new Vector2(0.05f, 0.18f), new Vector2(7f, 14f),
                new Color(0.42f, 0.62f, 0.70f, 0.022f), new Color(0.52f, 0.66f, 0.72f, 0.038f));
            var shape = mist.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(64f, 0.8f, 44f);

            if (splash == Vector3.zero) return;
            ParticleSystem spray = NewParticles("Cave Waterfall Spray", splash + Vector3.up * 0.5f, 46, 15f, new Vector2(1.6f, 3f), new Vector2(0.3f, 0.9f), new Vector2(1.4f, 3.4f),
                new Color(0.60f, 0.78f, 0.86f, 0.05f), new Color(0.72f, 0.86f, 0.92f, 0.09f));
            spray.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var cone = spray.shape;
            cone.shapeType = ParticleSystemShapeType.Cone;
            cone.angle = 38f;
            cone.radius = 1.1f;
        }

        // ---- 滴水 ----

        void BuildDrops()
        {
            var shape = new MeshBuilder(true);
            // 水滴下圆上尖，下落时拉长。
            shape.AddLathe(Vector3.zero, Quaternion.identity, new[]
            {
                new Vector2(0.001f, -0.050f), new Vector2(0.013f, -0.044f), new Vector2(0.019f, -0.026f), new Vector2(0.015f, 0.004f), new Vector2(0.007f, 0.044f), new Vector2(0.001f, 0.100f),
            }, 8, new[] { Color.white });
            Mesh mesh = shape.ToMesh("Cave Drop");
            created.Add(mesh);
            for (int i = 0; i < 6; i++)
            {
                Transform body = Part(transform, "Drop " + i, mesh, dropMaterial);
                body.gameObject.SetActive(false);
                drops.Add(new Drop { Body = body, Wait = Random.Range(0.4f, 5f) });
            }
        }

        void MoveDrops(float dt)
        {
            foreach (Drop drop in drops)
            {
                if (drop.Wait > 0f)
                {
                    drop.Wait -= dt;
                    if (drop.Wait > 0f) continue;
                    drop.Body.position = dripTips[Random.Range(0, dripTips.Count)];
                    drop.Speed = 0f;
                    drop.Body.gameObject.SetActive(true);
                }
                drop.Speed += 9.8f * dt;
                Vector3 p = drop.Body.position + Vector3.down * (drop.Speed * dt);
                drop.Body.position = p;
                if (p.y > 0f) continue;
                if (WaterSurface.Instance != null) WaterSurface.Instance.AddRipple(new Vector3(p.x, 0f, p.z), 0.16f);
                drop.Body.gameObject.SetActive(false);
                // 涟漪的记录数有限，滴得太密会挤掉鱼的水花。
                drop.Wait = Random.Range(5f, 14f);
            }
        }

        // ---- 蝙蝠 ----

        void BuildBats()
        {
            var fur = new Color(0.055f, 0.045f, 0.050f);
            var skin = new Color(0.10f, 0.075f, 0.075f);
            var trunk = new MeshBuilder(true);
            trunk.AddCushion(Vector3.zero, Quaternion.identity, new Vector3(0.045f, 0.042f, 0.085f), 2.2f, 0f, 8, 12, fur, fur);
            trunk.AddCushion(new Vector3(0f, 0.020f, 0.095f), Quaternion.identity, new Vector3(0.030f, 0.028f, 0.032f), 2f, 0f, 6, 10, fur * 1.3f, fur);
            for (int side = -1; side <= 1; side += 2)
                trunk.AddDripstone(new Vector3(side * 0.016f, 0.038f, 0.090f), new Vector3(side * 0.030f, 0.082f, 0.082f), 0.013f, side, 5, 3, skin, skin);
            Mesh body = trunk.ToMesh("Bat Body");
            Mesh left = Wing(-1f, skin), right = Wing(1f, skin);
            created.Add(body);
            created.Add(left);
            created.Add(right);

            for (int i = 0; i < 9; i++)
            {
                Transform root = new GameObject("Cave Bat " + i).transform;
                root.SetParent(transform, false);
                root.localScale = Vector3.one * Random.Range(1.5f, 2.3f);
                Part(root, "Body", body, batMaterial);
                bats.Add(new Bat
                {
                    Body = root, Left = Part(root, "Left Wing", left, batMaterial), Right = Part(root, "Right Wing", right, batMaterial),
                    Centre = new Vector3(Random.Range(-8f, 10f), Random.Range(8.5f, 15f), Random.Range(20f, 40f)),
                    Radius = Random.Range(5f, 13f), Speed = (i % 2 == 0 ? 1f : -1f) * Random.Range(0.45f, 0.8f), Phase = Random.Range(0f, 6.28f), Beat = Random.Range(13f, 18f),
                });
            }
        }

        /// <summary>翼膜：几根指骨之间内凹的后缘，双面。</summary>
        static Mesh Wing(float side, Color color)
        {
            var m = new MeshBuilder(true);
            Vector3[] lead = { new Vector3(0.03f, 0f, 0.05f), new Vector3(0.16f, 0.015f, 0.10f), new Vector3(0.30f, 0.010f, 0.06f), new Vector3(0.44f, 0f, -0.02f) };
            Vector3[] trail = { new Vector3(0.03f, 0f, -0.07f), new Vector3(0.13f, 0f, -0.045f), new Vector3(0.20f, 0f, -0.095f), new Vector3(0.28f, 0f, -0.055f), new Vector3(0.35f, 0f, -0.085f), new Vector3(0.44f, 0f, -0.02f) };
            for (int face = 0; face < 2; face++)
            {
                int start = m.Vertices.Count;
                for (int i = 0; i <= 10; i++)
                {
                    float t = i / 10f;
                    Vector3 a = Sample(lead, t), b = Sample(trail, t);
                    a.x *= side;
                    b.x *= side;
                    m.Vertex(a, color * 0.7f);
                    m.Vertex(b, color * 1.4f);
                }
                for (int i = 0; i < 10; i++)
                {
                    int a = start + i * 2;
                    if (face == 0 == side > 0f)
                    {
                        m.AddTriangle(a, a + 2, a + 3);
                        m.AddTriangle(a, a + 3, a + 1);
                    }
                    else
                    {
                        m.AddTriangle(a, a + 3, a + 2);
                        m.AddTriangle(a, a + 1, a + 3);
                    }
                }
            }
            return m.ToMesh("Bat Wing");
        }

        static Vector3 Sample(Vector3[] line, float t)
        {
            float at = t * (line.Length - 1);
            int i = Mathf.Min((int)at, line.Length - 2);
            return Vector3.Lerp(line[i], line[i + 1], at - i);
        }

        void MoveBats()
        {
            foreach (Bat bat in bats)
            {
                Vector3 now = Path(bat, clock), next = Path(bat, clock + 0.05f);
                bat.Body.SetPositionAndRotation(now, Quaternion.LookRotation(next - now) * Quaternion.Euler(0f, 0f, bat.Speed > 0f ? 18f : -18f));
                float flap = Mathf.Sin(clock * bat.Beat + bat.Phase) * 46f + 8f;
                bat.Left.localRotation = Quaternion.Euler(0f, 0f, -flap);
                bat.Right.localRotation = Quaternion.Euler(0f, 0f, flap);
            }
        }

        static Vector3 Path(Bat bat, float time)
        {
            float a = time * bat.Speed + bat.Phase;
            // 蝙蝠飞得忽高忽低，路线是扭动的圈。
            return bat.Centre + new Vector3(Mathf.Cos(a) * bat.Radius, Mathf.Sin(a * 2.3f) * 1.3f + Mathf.Sin(time * 2.9f + bat.Phase) * 0.35f, Mathf.Sin(a) * bat.Radius * 0.7f + Mathf.Sin(a * 3.1f) * 1.2f);
        }

        static Transform Part(Transform parent, string label, Mesh mesh, Material material)
        {
            var go = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer)) { layer = LayerMask.NameToLayer("Ignore Raycast") };
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return go.transform;
        }
    }
}
