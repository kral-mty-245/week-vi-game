using UnityEngine;

namespace ViceCity
{
    /// <summary>
    /// Turns the raw top-down render of the world into a clean "GPS atlas" look: near-black water, dark grey land
    /// (buildings faintly visible), muted parks and crisp light-grey streets painted from the real road grid.
    /// Runs once on the CPU each time the big map is re-rendered.
    /// </summary>
    public static class MapStyler
    {
        static Texture2D tex;

        public static Texture Stylize(RenderTexture rt, Vector2 center, float half)
        {
            if (rt == null) return null;
            int n = rt.width;
            if (tex == null || tex.width != n)
            {
                tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
                tex.wrapMode = TextureWrapMode.Clamp;
                tex.filterMode = FilterMode.Trilinear;
                tex.anisoLevel = 4;
            }
            RenderTexture prev = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, n, n), 0, 0, false);
            RenderTexture.active = prev;

            Color32[] px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                Color32 c = px[i];
                int r = c.r, g = c.g, b = c.b;
                int mx = Mathf.Max(r, Mathf.Max(g, b)), mn = Mathf.Min(r, Mathf.Min(g, b));
                float lum = (r * 0.3f + g * 0.59f + b * 0.11f) / 255f;
                bool water = b > r + 14 && b >= g - 6 && (mx - mn) > 18;
                bool park = g > r + 14 && g > b + 8;
                byte o;
                if (water) { px[i] = new Color32(13, 16, 20, 255); continue; }
                o = (byte)(30 + Mathf.Clamp01(lum) * 24f);
                if (park) px[i] = new Color32((byte)(o - 6), (byte)(o + 6), (byte)(o - 4), 255);
                else px[i] = new Color32(o, o, (byte)(o + 3), 255);
            }

            // the real Vice street grid, only when the map shows the main world
            if ((center - CityGenerator.MapCenter).sqrMagnitude < 1f && !CityGenerator.UsingNew)
            {
                float mPerPx = half * 2f / n;
                float zLen = 1070f + (GameData.GridMaxZ - 8) * 60f, zMid = (GameData.GridMaxZ - 8) * 30f;
                for (int i = -8; i <= 8; i++) Road(px, n, center, half, mPerPx, new Vector2(i * 60f, zMid - zLen * 0.5f), new Vector2(i * 60f, zMid + zLen * 0.5f));
                for (int j = -8; j <= GameData.GridMaxZ; j++) Road(px, n, center, half, mPerPx, new Vector2(-535f, j * 60f), new Vector2(535f, j * 60f));
            }
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Paints an axis-aligned 14 m street with a soft dark edge.</summary>
        static void Road(Color32[] px, int n, Vector2 center, float half, float mPerPx, Vector2 a, Vector2 b)
        {
            const float w = 4.5f;
            float edge = mPerPx * 1.2f;
            Vector2 lo = Vector2.Min(a, b) - Vector2.one * (w + edge), hi = Vector2.Max(a, b) + Vector2.one * (w + edge);
            int x0 = Px(lo.x, center.x, half, n), x1 = Px(hi.x, center.x, half, n);
            int y0 = Px(lo.y, center.y, half, n), y1 = Px(hi.y, center.y, half, n);
            bool vertical = Mathf.Abs(a.x - b.x) < 0.1f;
            for (int y = Mathf.Max(0, y0); y <= Mathf.Min(n - 1, y1); y++)
                for (int x = Mathf.Max(0, x0); x <= Mathf.Min(n - 1, x1); x++)
                {
                    float wx = center.x - half + (x + 0.5f) * mPerPx, wy = center.y - half + (y + 0.5f) * mPerPx;
                    float d = vertical ? Mathf.Abs(wx - a.x) : Mathf.Abs(wy - a.y);
                    int k = y * n + x;
                    if (d <= w) px[k] = new Color32(168, 170, 174, 255);
                    else if (d <= w + edge && px[k].r < 140) px[k] = new Color32(22, 24, 28, 255);
                }
        }

        static int Px(float v, float c, float half, int n) { return Mathf.FloorToInt((v - (c - half)) / (half * 2f) * n); }
    }
}
