using Fishing.Game;
using UnityEngine;

namespace Fishing.World
{
    /// <summary>水花粒子：飞溅的水珠和贴近水面的水雾。</summary>
    public sealed class SplashEffects : MonoBehaviour
    {
        public FishingController fishing;
        /// <summary>透明粒子材质，贴图由代码生成。</summary>
        public Material particle;

        ParticleSystem drops, spray;
        Material runtimeMaterial;
        Texture2D dot;

        void Awake()
        {
            dot = SoftDot();
            runtimeMaterial = new Material(particle);
            runtimeMaterial.SetTexture("_BaseMap", dot);

            drops = Create("Drops", 1.25f, ParticleSystemRenderMode.Stretch);
            spray = Create("Spray", 0.12f, ParticleSystemRenderMode.Billboard);
        }

        void OnEnable() => fishing.Splashed += Emit;
        void OnDisable() => fishing.Splashed -= Emit;

        void OnDestroy()
        {
            if (runtimeMaterial != null) Destroy(runtimeMaterial);
            if (dot != null) Destroy(dot);
        }

        void Emit(Vector3 position, float strength)
        {
            int dropCount = Mathf.RoundToInt(Mathf.Lerp(12f, 110f, strength));
            for (int i = 0; i < dropCount; i++)
            {
                Vector2 ring = Random.insideUnitCircle;
                Vector3 outward = new Vector3(ring.x, 0f, ring.y);
                var p = new ParticleSystem.EmitParams
                {
                    position = position + outward * (0.15f * strength),
                    velocity = outward * Random.Range(0.6f, 2.4f) * (0.5f + strength)
                        + Vector3.up * Random.Range(1.2f, 4.6f) * (0.35f + 0.75f * strength),
                    startSize = Random.Range(0.012f, 0.04f) * (0.7f + 0.6f * strength),
                    startLifetime = Random.Range(0.45f, 1f),
                    startColor = new Color(0.9f, 0.96f, 1f, 0.75f),
                };
                drops.Emit(p, 1);
            }

            int sprayCount = Mathf.RoundToInt(Mathf.Lerp(2f, 16f, strength));
            for (int i = 0; i < sprayCount; i++)
            {
                Vector2 ring = Random.insideUnitCircle;
                var p = new ParticleSystem.EmitParams
                {
                    position = position + new Vector3(ring.x, 0.05f, ring.y) * (0.3f * strength),
                    velocity = new Vector3(ring.x, Random.Range(0.4f, 1.3f), ring.y) * (0.4f + strength),
                    startSize = Random.Range(0.25f, 0.7f) * (0.4f + strength),
                    startLifetime = Random.Range(0.5f, 1.1f),
                    startColor = new Color(0.9f, 0.95f, 1f, 0.16f),
                    rotation = Random.Range(0f, 360f),
                };
                spray.Emit(p, 1);
            }
        }

        ParticleSystem Create(string label, float gravity, ParticleSystemRenderMode mode)
        {
            var go = new GameObject(label);
            go.transform.SetParent(transform, false);
            var system = go.AddComponent<ParticleSystem>();

            var main = system.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = gravity;
            main.maxParticles = 600;

            var emission = system.emission;
            emission.enabled = false;
            var shape = system.shape;
            shape.enabled = false;

            var fade = system.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = runtimeMaterial;
            renderer.renderMode = mode;
            if (mode == ParticleSystemRenderMode.Stretch)
            {
                renderer.velocityScale = 0.03f;
                renderer.lengthScale = 1.2f;
            }
            return system;
        }

        static Texture2D SoftDot()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float alpha = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha * alpha * (3f - 2f * alpha));
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, true);
            return texture;
        }
    }
}
