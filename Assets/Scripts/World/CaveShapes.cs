using System.Collections.Generic;
using UnityEngine;

namespace Fishing.World
{
    /// <summary>
    /// 溶洞和营地用到的有机造型：钟乳石、石柱、石幔、巨石、晶簇、蘑菇、软垫等。
    /// 环形截面首尾共用顶点，法线连续，没有接缝；顶点色 A 为遮蔽程度（0 无遮蔽，1 全暗）。
    /// </summary>
    public static class CaveShapes
    {
        // ---- 噪声 ----

        /// <summary>三维值噪声，0–1，三个方向都平滑。</summary>
        public static float Noise3(float x, float y, float z)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fy = y - yi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            fz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Hash(xi, yi, zi), Hash(xi + 1, yi, zi), fx);
            float b = Mathf.Lerp(Hash(xi, yi + 1, zi), Hash(xi + 1, yi + 1, zi), fx);
            float c = Mathf.Lerp(Hash(xi, yi, zi + 1), Hash(xi + 1, yi, zi + 1), fx);
            float d = Mathf.Lerp(Hash(xi, yi + 1, zi + 1), Hash(xi + 1, yi + 1, zi + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
        }

        public static float Noise3(Vector3 p) => Noise3(p.x, p.y, p.z);

        /// <summary>带棱线的噪声，用于岩石的断裂面，0–1，棱线处最大。</summary>
        public static float Ridge(Vector3 p) => 1f - Mathf.Abs(Noise3(p) * 2f - 1f);

        /// <summary>多层叠加的岩石起伏，大约在 -0.5 到 0.5 之间。</summary>
        public static float Crag(Vector3 p) =>
            (Ridge(p) - 0.5f) * 0.55f + (Noise3(p * 2.3f + new Vector3(7.1f, 3.3f, 1.7f)) - 0.5f) * 0.45f
            + (Ridge(p * 5.1f) - 0.5f) * 0.18f;

        /// <summary>
        /// 与着色器里的 smoothstep 相同：x 从 a 到 b 时，结果从 0 平滑升到 1。
        /// 注意 Mathf.SmoothStep 的参数含义不同，它是在 a 和 b 之间插值。
        /// </summary>
        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.InverseLerp(a, b, x);
            return t * t * (3f - 2f * t);
        }

        static float Hash(int x, int y, int z)
        {
            unchecked
            {
                uint h = (uint)x * 374761393u + (uint)y * 668265263u + (uint)z * 2246822519u + 1274126177u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }

        // ---- 基础网格 ----

        /// <summary>写入一个顶点，返回序号。uv 默认远离车线。</summary>
        public static int Vertex(this MeshBuilder m, Vector3 p, Color color, float shade = 0f, Vector2? uv = null)
        {
            m.Vertices.Add(p);
            m.Uvs.Add(uv ?? new Vector2(0f, 1f));
            m.AddColor(color, shade);
            return m.Vertices.Count - 1;
        }

        /// <summary>
        /// 连接 rows 圈截面，每圈 sides 个顶点，首尾共用。截面按从上方看的逆时针排列、
        /// 圈由下到上排列时，面朝外。
        /// </summary>
        public static void StitchRings(this MeshBuilder m, int start, int rows, int sides, bool inward = false)
        {
            for (int r = 0; r < rows - 1; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = start + r * sides + s, b = start + r * sides + (s + 1) % sides;
                    int c = a + sides, d = b + sides;
                    if (inward)
                    {
                        m.AddTriangle(a, d, c);
                        m.AddTriangle(a, b, d);
                    }
                    else
                    {
                        m.AddTriangle(a, c, d);
                        m.AddTriangle(a, d, b);
                    }
                }
            }
        }

        /// <summary>用一个顶点封住一圈截面。top 为真时朝上。</summary>
        public static void CapRing(this MeshBuilder m, int ringStart, int sides, int center, bool top)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = ringStart + s, b = ringStart + (s + 1) % sides;
                if (top) m.AddTriangle(center, b, a);
                else m.AddTriangle(center, a, b);
            }
        }

        /// <summary>连接行列网格，每行 columns + 1 个顶点。flip 用来翻面。</summary>
        public static void StitchGrid(this MeshBuilder m, int start, int columns, int rows, bool flip = false)
        {
            int stride = columns + 1;
            for (int j = 0; j < rows; j++)
            {
                for (int i = 0; i < columns; i++)
                {
                    int a = start + j * stride + i, up = a + stride;
                    if (flip)
                    {
                        m.AddTriangle(a, up + 1, up);
                        m.AddTriangle(a, a + 1, up + 1);
                    }
                    else
                    {
                        m.AddTriangle(a, up, up + 1);
                        m.AddTriangle(a, up + 1, a + 1);
                    }
                }
            }
        }

        static Vector3 Around(float angle) => new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));

        // ---- 旋转体和软管 ----

        /// <summary>旋转体。profile 的 x 为半径，y 为高度，由下到上。</summary>
        public static void AddLathe(this MeshBuilder m, Vector3 origin, Quaternion rotation, Vector2[] profile, int sides, Color[] colors)
        {
            int start = m.Vertices.Count;
            for (int r = 0; r < profile.Length; r++)
                for (int s = 0; s < sides; s++)
                {
                    Vector3 p = Around(s * Mathf.PI * 2f / sides) * profile[r].x + Vector3.up * profile[r].y;
                    m.Vertex(origin + rotation * p, colors[Mathf.Min(r, colors.Length - 1)]);
                }
            m.StitchRings(start, profile.Length, sides);
        }

        /// <summary>沿折线的软管，用于绳子、背带、藤蔓、水管。半径可沿长度变化。</summary>
        public static void AddCord(this MeshBuilder m, IList<Vector3> path, float fromRadius, float toRadius, int sides, Color color, float flatten = 1f)
        {
            int start = m.Vertices.Count;
            Vector3 side = Vector3.zero;
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 forward = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                if (forward == Vector3.zero) forward = Vector3.up;
                // 沿用上一圈的方向，避免软管自己拧转。
                side = i == 0
                    ? Vector3.Cross(Mathf.Abs(forward.y) > 0.9f ? Vector3.right : Vector3.up, forward).normalized
                    : Vector3.ProjectOnPlane(side, forward).normalized;
                Vector3 up = Vector3.Cross(forward, side);
                float radius = Mathf.Lerp(fromRadius, toRadius, i / (float)Mathf.Max(1, path.Count - 1));
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    m.Vertex(path[i] + (side * Mathf.Cos(a) + up * (Mathf.Sin(a) * flatten)) * radius, color);
                }
            }
            // 截面绕行方向与旋转体相反，所以翻面。
            m.StitchRings(start, path.Count, sides, true);
            m.CapRing(start, sides, m.Vertex(path[0], color), true);
            m.CapRing(start + (path.Count - 1) * sides, sides, m.Vertex(path[path.Count - 1], color), false);
        }

        /// <summary>两点之间自然下垂的曲线。</summary>
        public static Vector3[] Sag(Vector3 from, Vector3 to, float drop, int points)
        {
            var path = new Vector3[points];
            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                path[i] = Vector3.Lerp(from, to, t) + Vector3.down * (drop * 4f * t * (1f - t));
            }
            return path;
        }

        /// <summary>
        /// 圆角方盒，用于背包、垫子、枕头这类软物。round 为圆角指数，2 是椭球，越大越方；
        /// pinch 让四角收薄，像枕头。
        /// </summary>
        public static void AddCushion(this MeshBuilder m, Vector3 center, Quaternion rotation, Vector3 half, float round, float pinch,
            int rings, int sides, Color color, Color seam, System.Func<Vector3, float> bump = null)
        {
            int start = m.Vertices.Count;
            float power = 2f / round;
            for (int r = 0; r <= rings; r++)
            {
                float v = -Mathf.PI * 0.5f + Mathf.PI * r / rings;
                float cv = Mathf.Cos(v), sv = Mathf.Sin(v);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var d = new Vector3(Signed(Mathf.Cos(a), power) * Signed(cv, power), Signed(sv, power), Signed(Mathf.Sin(a), power) * Signed(cv, power));
                    float corner = Mathf.Abs(d.x * d.z);
                    d.y *= 1f - pinch * corner;
                    float swell = bump != null ? bump(d) : 0f;
                    Vector3 p = Vector3.Scale(d, half) + new Vector3(d.x, d.y * 1.4f, d.z).normalized * swell;
                    float edge = Mathf.Exp(-Mathf.Abs(sv) * 14f);
                    m.Vertex(center + rotation * p, Color.Lerp(color, seam, edge * 0.8f), edge * 0.35f);
                }
            }
            m.StitchRings(start, rings + 1, sides);
        }

        static float Signed(float v, float power) => Mathf.Sign(v) * Mathf.Pow(Mathf.Abs(v), power);

        /// <summary>带倒角的方盒，木箱和石板用。</summary>
        public static void AddBevelBox(this MeshBuilder m, Vector3 center, Vector3 size, Quaternion rotation, float bevel, Color color)
        {
            Vector3 h = size * 0.5f;
            bevel = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.9f);
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            for (int axis = 0; axis < 3; axis++)
            {
                Vector3 n = axes[axis], u = axes[(axis + 1) % 3], v = axes[(axis + 2) % 3];
                float hn = h[axis], hu = h[(axis + 1) % 3], hv = h[(axis + 2) % 3];
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    // 正面
                    Quad(m, center, rotation, n * (sign * hn) - u * (hu - bevel) - v * (hv - bevel), n * (sign * hn) + u * (hu - bevel) - v * (hv - bevel),
                        n * (sign * hn) + u * (hu - bevel) + v * (hv - bevel), n * (sign * hn) - u * (hu - bevel) + v * (hv - bevel), n * sign, color, 0f);
                    // 与 u 方向相邻面之间的斜边
                    for (int side = -1; side <= 1; side += 2)
                        Quad(m, center, rotation,
                            n * (sign * hn) + u * (side * (hu - bevel)) - v * (hv - bevel), n * (sign * (hn - bevel)) + u * (side * hu) - v * (hv - bevel),
                            n * (sign * (hn - bevel)) + u * (side * hu) + v * (hv - bevel), n * (sign * hn) + u * (side * (hu - bevel)) + v * (hv - bevel),
                            n * sign + u * side, color * 1.12f, 0f);
                }
            }
            for (int c = 0; c < 8; c++)
            {
                var s = new Vector3((c & 1) * 2 - 1, (c >> 1 & 1) * 2 - 1, (c >> 2 & 1) * 2 - 1);
                Vector3 a = Vector3.Scale(s, new Vector3(h.x, h.y - bevel, h.z - bevel));
                Vector3 b = Vector3.Scale(s, new Vector3(h.x - bevel, h.y, h.z - bevel));
                Vector3 d = Vector3.Scale(s, new Vector3(h.x - bevel, h.y - bevel, h.z));
                Triangle(m, center + rotation * a, center + rotation * b, center + rotation * d, rotation * s, color * 1.12f, 0f);
            }
        }

        static void Quad(MeshBuilder m, Vector3 center, Quaternion q, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 facing, Color color, float shade)
        {
            int start = m.Vertices.Count;
            Vector3[] corners = { a, b, c, d };
            // UV 以米为单位，U 沿较长的一边，木纹才会顺着木板走。
            Vector3 along = (b - a).sqrMagnitude > (d - a).sqrMagnitude ? (b - a).normalized : (d - a).normalized;
            Vector3 across = Vector3.Cross(facing.normalized, along);
            foreach (Vector3 p in corners)
                m.Vertex(center + q * p, color, shade, new Vector2(Vector3.Dot(p, along) + center.x * 1.7f, Vector3.Dot(p, across) + center.z * 2.3f + center.y));
            // 按朝向决定绕序，调用处不必关心。
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) > 0f)
            {
                m.AddTriangle(start, start + 1, start + 2);
                m.AddTriangle(start, start + 2, start + 3);
            }
            else
            {
                m.AddTriangle(start, start + 2, start + 1);
                m.AddTriangle(start, start + 3, start + 2);
            }
        }

        static void Triangle(MeshBuilder m, Vector3 a, Vector3 b, Vector3 c, Vector3 facing, Color color, float shade)
        {
            int start = m.Vertices.Count;
            m.Vertex(a, color, shade);
            m.Vertex(b, color, shade);
            m.Vertex(c, color, shade);
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), facing) > 0f) m.AddTriangle(start, start + 1, start + 2);
            else m.AddTriangle(start, start + 2, start + 1);
        }

        // ---- 岩石 ----

        /// <summary>
        /// 钟乳石或石笋：从 root 长到 tip，沿途有一圈圈的积水鼓节和竖向沟槽，尖端是浅色的湿方解石。
        /// </summary>
        public static void AddDripstone(this MeshBuilder m, Vector3 root, Vector3 tip, float radius, float seed, int sides, int rows,
            Color rootColor, Color tipColor, float blunt = 0.05f)
        {
            int start = m.Vertices.Count;
            Vector3 axis = tip - root;
            float length = axis.magnitude;
            Quaternion q = Quaternion.FromToRotation(Vector3.up, axis);
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                // 根部外展与岩面相接，中段匀称，末端收尖。
                float body = Mathf.Lerp(1f, blunt, Mathf.Pow(t, 0.72f));
                float flare = 0.85f * Mathf.Exp(-t * 11f);
                float node = 1f + 0.13f * Mathf.Sin(t * length * 4.6f + seed * 5f) * (1f - t) + 0.10f * (Noise3(seed, t * length * 2.2f, 3f) - 0.5f);
                Vector3 sway = q * new Vector3(Noise3(seed, t * 3f, 1f) - 0.5f, 0f, Noise3(seed, t * 3f, 9f) - 0.5f) * (radius * 1.1f * Mathf.Sin(t * Mathf.PI));
                Color c = Color.Lerp(rootColor, tipColor, Smooth(0.05f, 0.95f, t));
                c *= 0.86f + 0.28f * Noise3(seed + 4f, t * length * 3f, 5f);
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    Vector3 d = Around(a);
                    float flute = 1f + (Noise3(d.x * 2.6f + seed, t * length * 0.5f, d.z * 2.6f) - 0.5f) * 0.5f * (1f - t * 0.7f);
                    float rr = radius * (body + flare) * node * flute;
                    m.Vertex(root + axis * t + sway + q * (d * rr), c, 0.45f * Mathf.Exp(-t * 9f) + 0.3f * Mathf.Clamp01(1f - flute));
                }
            }
            m.StitchRings(start, rows + 1, sides);
            m.CapRing(start + rows * sides, sides, m.Vertex(tip + axis.normalized * (radius * blunt * 0.8f), tipColor), true);
        }

        /// <summary>连接洞顶与地面的石柱：腰部最细，两端外扩，外面裹着层层流石。</summary>
        public static void AddColumn(this MeshBuilder m, Vector3 foot, Vector3 top, float radius, float seed, int sides, int rows, Color dark, Color pale)
        {
            int start = m.Vertices.Count;
            float height = top.y - foot.y;
            for (int r = 0; r <= rows; r++)
            {
                float t = r / (float)rows;
                float y = t * height;
                // 根部再摊开一圈流石，与地面接得缓一些。
                float waist = 0.62f + 1.05f * Mathf.Exp(-t * 7f) + 1.3f * Mathf.Exp(-(1f - t) * 5.5f) + 0.9f * Mathf.Exp(-y * 1.5f);
                Vector3 centre = Vector3.Lerp(foot, top, t) + new Vector3(Noise3(seed, y * 0.18f, 0f) - 0.5f, 0f, Noise3(seed, y * 0.18f, 8f) - 0.5f) * radius * 0.7f;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    Vector3 d = Around(a);
                    float lobes = Noise3(d.x * 2.1f + seed, y * 0.12f, d.z * 2.1f);
                    float flute = Noise3(d.x * 6.5f + seed, y * 0.22f, d.z * 6.5f + seed);
                    // 流石一层压一层，下缘突然收进去。各个方向高低错开，有的地方没有，免得像竹节。
                    float layer = Mathf.Repeat(y * 0.46f + Noise3(seed, y * 0.4f, 2f) * 1.3f + Noise3(d.x * 1.2f + seed, y * 0.09f, d.z * 1.2f) * 3.2f, 1f);
                    float shelf = 0.20f * (1f - layer) * (1f - layer) * Smooth(0.30f, 0.70f, Noise3(d.x * 1.8f + seed * 2f, y * 0.33f, d.z * 1.8f));
                    float rr = radius * waist * (0.66f + 0.5f * lobes + 0.34f * flute + shelf);
                    Color c = Color.Lerp(dark, pale, Mathf.Clamp01(0.15f + 0.75f * flute + shelf * 1.8f - 0.25f * layer));
                    m.Vertex(centre + d * rr, c, Mathf.Clamp01(0.5f * (1f - flute) * layer + 0.3f * Mathf.Exp(-t * 14f)));
                }
            }
            m.StitchRings(start, rows + 1, sides);
        }

        /// <summary>巨石：球面上叠加断裂棱线，底部压平。</summary>
        public static void AddBoulder(this MeshBuilder m, Vector3 center, Vector3 half, float seed, int rings, int sides, Color color, Color topColor)
        {
            int start = m.Vertices.Count;
            var offset = new Vector3(seed * 1.7f, seed * 0.9f, seed * 2.3f);
            Quaternion turn = Quaternion.Euler(0f, seed * 71f, 0f);
            for (int r = 0; r <= rings; r++)
            {
                float polar = Mathf.PI - r * Mathf.PI / rings;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(polar) * Mathf.Cos(a), Mathf.Cos(polar), Mathf.Sin(polar) * Mathf.Sin(a));
                    // 指数大于 2 的球更接近被劈开的石块，而不是鹅卵石。
                    float box = Mathf.Pow(Mathf.Pow(Mathf.Abs(d.x), 3.4f) + Mathf.Pow(Mathf.Abs(d.y), 3.4f) + Mathf.Pow(Mathf.Abs(d.z), 3.4f), -1f / 3.4f);
                    float crag = Crag(d * 1.5f + offset);
                    float bump = Mathf.Lerp(1f, box, 0.75f) * (0.86f + 0.72f * crag + 0.24f * Crag(d * 3.6f + offset));
                    Vector3 p = Vector3.Scale(d, half) * bump;
                    p.y = Mathf.Max(p.y, -half.y * 0.55f);
                    Color c = Color.Lerp(color, topColor, Smooth(0.15f, 0.95f, d.y)) * (0.84f + 0.34f * Noise3(d * 3.1f + offset));
                    m.Vertex(center + turn * p, c, Mathf.Clamp01(-crag * 0.7f) + 0.55f * Smooth(0.1f, -0.6f, d.y));
                }
            }
            m.StitchRings(start, rings + 1, sides);
        }

        /// <summary>
        /// 石幔：从岩壁或洞顶淌下的波浪形薄石帘，双面。at 给出横向 0–1、下垂若干米处所贴的石面，
        /// 上缘埋进石头里，往下逐渐离开石面。
        /// </summary>
        public static void AddDrapery(this MeshBuilder m, System.Func<float, float, Vector3> at, Vector3 outward, float drop, float seed, int columns, int rows, Color dark, Color pale)
        {
            Vector3 along = at(1f, 0f) - at(0f, 0f);
            for (int face = 0; face < 2; face++)
            {
                int start = m.Vertices.Count;
                for (int r = 0; r <= rows; r++)
                {
                    float t = r / (float)rows;
                    for (int i = 0; i <= columns; i++)
                    {
                        float u = i / (float)columns;
                        // Sin(π) 会得到极小的负数，不夹住的话开方得到 NaN。
                        float edge = Mathf.Max(0f, Mathf.Sin(u * Mathf.PI));
                        float hang = drop * (0.35f + 0.65f * Mathf.Pow(edge, 0.7f)) * (0.72f + 0.56f * Noise3(seed + u * 5f, 0f, 1f));
                        float fold = Mathf.Sin(u * columns * 0.42f + seed + t * 0.6f) * 0.5f + Mathf.Sin(u * columns * 0.23f + seed * 3f) * 0.5f;
                        // 两侧和上缘收进石头里，看不到平直的断边。
                        float lift = Mathf.Lerp(-0.16f, 0.20f, Smooth(0f, 0.40f, t) * Smooth(0f, 0.22f, edge));
                        Vector3 p = at(u, hang * t) + outward * (fold * (0.04f + 0.18f * t) * Smooth(0f, 0.3f, edge) + lift);
                        // 方解石薄片上常见的铁锈色横纹。
                        float band = Smooth(0.55f, 0.85f, Noise3(seed, hang * t * 5.5f, 4f));
                        Color c = Color.Lerp(Color.Lerp(dark, pale, 0.35f + 0.65f * t), new Color(0.50f, 0.30f, 0.18f), band * 0.45f);
                        m.Vertex(p + outward * (face == 0 ? 0.012f : -0.012f), c, 0.4f * (1f - t) + 0.25f * Mathf.Clamp01(-fold));
                    }
                }
                bool facesOut = Vector3.Dot(Vector3.Cross(Vector3.down, along), outward) > 0f;
                m.StitchGrid(start, columns, rows, facesOut != (face == 0));
            }
        }

        // ---- 晶体和生物 ----

        /// <summary>六棱水晶：棱面平直，顶端偏心收尖。每个面单独顶点，保持锐利的棱。</summary>
        public static void AddCrystal(this MeshBuilder m, Vector3 root, Vector3 direction, float length, float radius, float seed, Color rootColor, Color tipColor)
        {
            Quaternion q = Quaternion.FromToRotation(Vector3.up, direction) * Quaternion.Euler(0f, seed * 97f, 0f);
            var low = new Vector3[6];
            var high = new Vector3[6];
            for (int s = 0; s < 6; s++)
            {
                float a = s * Mathf.PI / 3f;
                float r = radius * (0.78f + 0.42f * Noise3(seed, s * 1.7f, 2f));
                low[s] = root + q * (Around(a) * r * 0.86f);
                high[s] = root + q * (Around(a) * r + Vector3.up * (length * (0.68f + 0.12f * Noise3(seed, s * 2.3f, 6f))));
            }
            Vector3 tip = root + q * new Vector3((Noise3(seed, 1f, 1f) - 0.5f) * radius * 0.9f, length, (Noise3(seed, 2f, 2f) - 0.5f) * radius * 0.9f);
            Vector3 core = root + q * (Vector3.up * length * 0.4f);
            Color shoulder = Color.Lerp(rootColor, tipColor, 0.7f);
            for (int s = 0; s < 6; s++)
            {
                int n = (s + 1) % 6, start = m.Vertices.Count;
                float tint = 0.88f + 0.24f * Noise3(seed, s * 3.1f, 8f);
                m.Vertex(low[s], rootColor * tint);
                m.Vertex(high[s], shoulder * tint);
                m.Vertex(high[n], shoulder * tint);
                m.Vertex(low[n], rootColor * tint);
                bool flip = Vector3.Dot(Vector3.Cross(high[s] - low[s], high[n] - low[s]), (low[s] + low[n]) * 0.5f - root) < 0f;
                m.AddTriangle(start, flip ? start + 2 : start + 1, flip ? start + 1 : start + 2);
                m.AddTriangle(start, flip ? start + 3 : start + 2, flip ? start + 2 : start + 3);

                int cap = m.Vertices.Count;
                m.Vertex(high[s], shoulder * tint);
                m.Vertex(tip, tipColor);
                m.Vertex(high[n], shoulder * tint);
                bool flipCap = Vector3.Dot(Vector3.Cross(tip - high[s], high[n] - high[s]), high[s] - core) < 0f;
                m.AddTriangle(cap, flipCap ? cap + 2 : cap + 1, flipCap ? cap + 1 : cap + 2);
            }
        }

        /// <summary>一簇水晶：中间一两根粗长，四周逐渐变短并向外倾倒。</summary>
        public static void AddCrystalCluster(this MeshBuilder m, Vector3 root, Vector3 normal, float size, int count, System.Random rng, Color color)
        {
            Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.8f ? Vector3.right : Vector3.up).normalized;
            Vector3 up = Vector3.Cross(side, normal);
            for (int i = 0; i < count; i++)
            {
                float rank = i / (float)Mathf.Max(1, count - 1);
                float angle = i * 2.399f + (float)rng.NextDouble() * 0.7f;
                float away = Mathf.Sqrt(rank) * size * 0.42f;
                Vector3 across = side * Mathf.Cos(angle) + up * Mathf.Sin(angle);
                float length = size * Mathf.Lerp(1f, 0.26f, rank) * (0.8f + 0.4f * (float)rng.NextDouble());
                Vector3 direction = (normal + across * (rank * 0.95f + 0.08f)).normalized;
                Color c = color * (0.85f + 0.3f * (float)rng.NextDouble());
                m.AddCrystal(root + across * away - normal * (size * 0.07f), direction, length, length * Mathf.Lerp(0.13f, 0.17f, rank), (float)rng.NextDouble() * 50f, c * 0.4f, c);
            }
        }

        /// <summary>荧光蘑菇：弯曲的菌柄、饱满的伞盖、伞下的菌褶。</summary>
        public static void AddMushroom(this MeshBuilder m, Vector3 root, Vector3 lean, float height, float cap, float seed, Color color)
        {
            const int sides = 14;
            Color stem = Color.Lerp(color, new Color(0.85f, 0.90f, 0.86f), 0.45f) * 0.34f;
            int start = m.Vertices.Count;
            const int stemRows = 5;
            for (int r = 0; r <= stemRows; r++)
            {
                float t = r / (float)stemRows;
                Vector3 c = root + Vector3.up * (height * t) + lean * (height * t * t);
                float radius = cap * Mathf.Lerp(0.20f, 0.12f, t) * (1f + 0.5f * Mathf.Exp(-t * 7f));
                for (int s = 0; s < sides; s++) m.Vertex(c + Around(s * Mathf.PI * 2f / sides) * radius, Color.Lerp(stem * 0.7f, stem * 1.5f, t));
            }
            m.StitchRings(start, stemRows + 1, sides);

            Vector3 centre = root + Vector3.up * height + lean * height;
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, (Vector3.up + lean * 0.8f).normalized);
            // 由伞下中心向外、绕过伞缘再到伞顶，一圈圈连续。
            Vector2[] profile =
            {
                new Vector2(0.13f, -0.02f), new Vector2(0.55f, -0.05f), new Vector2(0.92f, -0.13f), new Vector2(1.0f, -0.10f),
                new Vector2(0.97f, 0.06f), new Vector2(0.82f, 0.28f), new Vector2(0.56f, 0.47f), new Vector2(0.27f, 0.57f), new Vector2(0.02f, 0.60f),
            };
            start = m.Vertices.Count;
            for (int r = 0; r < profile.Length; r++)
            {
                bool under = r < 3;
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float wave = 1f + 0.09f * Mathf.Sin(a * 3f + seed) * Mathf.Clamp01(profile[r].x);
                    Vector3 p = Around(a) * (profile[r].x * cap * wave) + Vector3.up * (profile[r].y * cap);
                    // 伞下最亮，像光从菌褶里透出来；伞顶有浅色斑点。
                    Color c = under ? color * (s % 2 == 0 ? 1.25f : 0.8f) : Color.Lerp(color * 0.9f, color * 0.42f, (r - 3) / 5f);
                    if (!under && Noise3(Mathf.Cos(a) * 3f + seed, r * 1.1f, Mathf.Sin(a) * 3f) > 0.72f) c = Color.Lerp(c, Color.white, 0.4f);
                    m.Vertex(centre + tilt * p, c);
                }
            }
            m.StitchRings(start, profile.Length, sides);
        }

        /// <summary>层架菇：贴着岩壁平伸的半圆菌盖，后半边埋在石头里。盖面有一圈圈生长纹，盖底发亮。</summary>
        public static void AddBracket(this MeshBuilder m, Vector3 root, Vector3 outward, float radius, float seed, Color color)
        {
            const int sides = 22;
            Vector2[] profile =
            {
                new Vector2(0.02f, -0.34f), new Vector2(0.55f, -0.27f), new Vector2(0.90f, -0.13f), new Vector2(1.0f, 0.02f),
                new Vector2(0.95f, 0.14f), new Vector2(0.78f, 0.25f), new Vector2(0.58f, 0.36f), new Vector2(0.34f, 0.46f), new Vector2(0.02f, 0.54f),
            };
            Quaternion q = Quaternion.LookRotation(outward, Vector3.up) * Quaternion.Euler(Noise3(seed, 1f, 2f) * 16f - 4f, 0f, Noise3(seed, 5f, 2f) * 16f - 8f);
            int start = m.Vertices.Count;
            for (int r = 0; r < profile.Length; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides;
                    float wave = 1f + 0.16f * (Noise3(Mathf.Cos(a) * 1.7f + seed, Mathf.Sin(a) * 1.7f, seed) - 0.5f) * profile[r].x;
                    Vector3 p = Around(a) * (profile[r].x * radius * wave) + Vector3.up * (profile[r].y * radius);
                    Color c = r < 3 ? color * 0.62f : r < 5 ? color * 0.80f : color * (r % 2 == 0 ? 0.22f : 0.36f);
                    m.Vertex(root + q * p, c);
                }
            }
            m.StitchRings(start, profile.Length, sides);
        }

        /// <summary>蕨叶：一根弯曲的叶轴，两侧羽片由大到小。顶点色 A 为风摆权重，供植物着色器使用。</summary>
        public static void AddFern(this MeshBuilder m, Vector3 root, float yaw, float length, float seed, Color color)
        {
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            const int leaflets = 13;
            for (int i = 1; i <= leaflets; i++)
            {
                float t = i / (float)(leaflets + 1);
                Vector3 on = Stem(t), ahead = (Stem(t + 0.05f) - on).normalized;
                float size = length * 0.30f * Mathf.Sin(Mathf.Pow(t, 0.75f) * Mathf.PI) + length * 0.02f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 across = turn * Vector3.right * side;
                    Vector3 tip = on + (across + ahead * 0.55f + Vector3.down * 0.25f).normalized * size;
                    m.AddColoredBlade(on, tip, ahead * (length * 0.022f), color * 0.55f, color * (0.9f + 0.3f * Noise3(seed, i, side)), 0.02f + t * 0.05f, 0.05f + t * 0.12f);
                }
            }

            Vector3 Stem(float t) => root + turn * new Vector3(Mathf.Sin(seed + t * 2f) * 0.05f * length, Mathf.Sin(t * 2.1f) * 0.62f * length, t * 0.86f * length);
        }
    }
}
