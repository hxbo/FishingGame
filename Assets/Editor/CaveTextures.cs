using UnityEditor;
using UnityEngine;

namespace Fishing.EditorTools
{
    /// <summary>溶洞岩石和营地用品共用的细节贴图，四边可无缝平铺。</summary>
    static class CaveTextures
    {
        /// <summary>
        /// RG 为高度的负梯度（0.5 表示平），B 为高度，A 为大块斑驳；B、A 的均值都在 0.5 附近。
        /// </summary>
        public static Texture2D RockDetail(string folder) => Bake(folder, "RockDetail", 1024, (u, v) =>
        {
            // 先扭曲坐标，裂缝才不会是直的。
            float wu = u + (Fractal(u, v, 5, 3, 11) - 0.5f) * 0.09f, wv = v + (Fractal(u, v, 5, 3, 23) - 0.5f) * 0.09f;

            float lumps = Fractal(wu, wv, 4, 6, 1);
            float ridge = 1f - Mathf.Abs(Fractal(wu, wv, 7, 4, 37) * 2f - 1f) * 2.2f;
            // 裂缝只在一部分区域明显，否则像铺了地砖。
            float cracks = Crack(wu, wv, 6, 51, 0.050f) * Mathf.SmoothStep(0f, 1f, Fractal(u, v, 3, 2, 61) * 2.4f - 0.95f)
                + Crack(wu, wv, 17, 71, 0.10f) * 0.40f * Mathf.SmoothStep(0f, 1f, Fractal(u, v, 4, 2, 83) * 2.4f - 0.95f);
            float pits = Mathf.SmoothStep(0f, 1f, (Lattice(u * 46f, v * 46f, 46, 97) - 0.74f) * 5f);
            float grain = Lattice(u * 170f, v * 170f, 170, 101) * 0.6f + Lattice(u * 340f, v * 340f, 340, 103) * 0.4f;
            return new Vector2(lumps + ridge * 0.16f - cracks * 0.34f - pits * 0.10f + grain * 0.11f, Fractal(wu, wv, 3, 5, 131));
        });

        /// <summary>布料：柔和的褶皱和压痕，没有裂缝和颗粒。织纹由着色器另外计算。</summary>
        public static Texture2D FabricDetail(string folder) => Bake(folder, "FabricDetail", 512, (u, v) =>
        {
            float wu = u + (Fractal(u, v, 3, 2, 211) - 0.5f) * 0.16f, wv = v + (Fractal(u, v, 3, 2, 223) - 0.5f) * 0.16f;
            // 褶子两侧是缓坡，中间一道圆棱。
            float fold = Mathf.Abs(Fractal(wu, wv, 4, 2, 227) * 2f - 1f), small = Mathf.Abs(Fractal(wu, wv, 9, 2, 229) * 2f - 1f);
            float height = Fractal(u, v, 4, 3, 233) * 1.1f + 0.26f * Mathf.Exp(-fold * fold * 14f) + 0.08f * Mathf.Exp(-small * small * 12f);
            return new Vector2(height, Fractal(wu, wv, 3, 4, 239));
        });

        static Texture2D Bake(string folder, string label, int size, System.Func<float, float, Vector2> sample)
        {
            string path = folder + "/" + label + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing != null) return existing;

            var height = new float[size * size];
            var mottle = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 value = sample(x / (float)size, y / (float)size);
                    height[y * size + x] = value.x;
                    mottle[y * size + x] = value.y;
                }
            }
            Normalize(height, 0.17f);
            Normalize(mottle, 0.17f);

            // 坡度按均方根归一，凹凸强弱交给材质控制。
            double sum = 0;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    sum += Slope(height, size, x, y).sqrMagnitude;
            float scale = 0.30f / Mathf.Max(1e-6f, Mathf.Sqrt((float)(sum / (size * size))));

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 s = Slope(height, size, x, y) * scale;
                    pixels[y * size + x] = new Color(0.5f - 0.5f * Mathf.Clamp(s.x, -1f, 1f), 0.5f - 0.5f * Mathf.Clamp(s.y, -1f, 1f), height[y * size + x], mottle[y * size + x]);
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = label, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 8,
            };
            texture.SetPixels(pixels);
            texture.Apply(true);
            EditorUtility.CompressTexture(texture, TextureFormat.BC7, TextureCompressionQuality.Normal);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        static Vector2 Slope(float[] h, int size, int x, int y)
        {
            int left = (x + size - 1) % size, right = (x + 1) % size, down = (y + size - 1) % size, up = (y + 1) % size;
            return new Vector2(h[y * size + right] - h[y * size + left], h[up * size + x] - h[down * size + x]);
        }

        /// <summary>把数据移到均值 0.5、指定标准差，并限制在 0–1。</summary>
        static void Normalize(float[] data, float deviation)
        {
            double sum = 0, square = 0;
            foreach (float d in data)
            {
                sum += d;
                square += (double)d * d;
            }
            double mean = sum / data.Length;
            float scale = deviation / Mathf.Max(1e-6f, Mathf.Sqrt((float)(square / data.Length - mean * mean)));
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp01(0.5f + (data[i] - (float)mean) * scale);
        }

        static float Fractal(float u, float v, int period, int octaves, int seed)
        {
            float sum = 0f, weight = 0f, gain = 1f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Lattice(u * period, v * period, period, seed + i * 7) * gain;
                weight += gain;
                gain *= 0.52f;
                period *= 2;
            }
            return sum / weight;
        }

        /// <summary>格点值噪声，每 period 格重复一次。</summary>
        static float Lattice(float x, float y, int period, int seed)
        {
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            fy = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, period, seed), Hash(ix + 1, iy, period, seed), fx),
                Mathf.Lerp(Hash(ix, iy + 1, period, seed), Hash(ix + 1, iy + 1, period, seed), fx), fy);
        }

        /// <summary>碎块之间的缝：缝中央为 1，向两侧降到 0。</summary>
        static float Crack(float u, float v, int period, int seed, float width)
        {
            float x = u * period, y = v * period;
            int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y);
            float first = 9f, second = 9f;
            for (int j = -1; j <= 1; j++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    float dx = ix + i + Hash(ix + i, iy + j, period, seed) - x, dy = iy + j + Hash(ix + i, iy + j, period, seed + 1) - y;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < first)
                    {
                        second = first;
                        first = d;
                    }
                    else if (d < second) second = d;
                }
            }
            return 1f - Mathf.SmoothStep(0f, 1f, (second - first) / width);
        }

        static float Hash(int x, int y, int period, int seed)
        {
            x = (x % period + period) % period;
            y = (y % period + period) % period;
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
