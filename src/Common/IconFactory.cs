using System.Collections.Generic;
using UnityEngine;

namespace HollowKnightRPG
{
    internal enum IconKind
    {
        Power,
        Speed,
        Vitality,
        Arcana,
        Luck,
        Geo,
        Ascend,
        DiamondFill,
        DiamondRing,
        TabRing,
        TabSquare,
        TabBars,
        Cursor,
        Cloak,
        MenuStats,
        MenuMilestones,
        MenuAscension,
        MenuSummary,
        Skull
    }

    // Iconos dibujados por codigo (blancos con alfa, se tiñen con Image.color).
    internal static class IconFactory
    {
        // 0.1.0: 256 px con mipmaps y filtro trilineal: los iconos pequeños (calavera, rombos) se ven nitidos.
        private const int Size = 256;
        private static readonly Dictionary<IconKind, Sprite> Cache = new Dictionary<IconKind, Sprite>();

        internal static Sprite Get(IconKind kind)
        {
            Sprite sprite;
            if (Cache.TryGetValue(kind, out sprite) && sprite != null)
            {
                return sprite;
            }

            Texture2D texture = new Texture2D(Size, Size, TextureFormat.RGBA32, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            Color32[] pixels = new Color32[Size * Size];
            for (int y = 0; y < Size; y++)
            {
                for (int x = 0; x < Size; x++)
                {
                    float px = (x + 0.5f) / Size;
                    float py = (y + 0.5f) / Size;
                    float distance = Distance(kind, px, py) * Size;
                    byte alpha = (byte)Mathf.RoundToInt(Mathf.Clamp01(0.5f - distance * 0.9f) * 255f);
                    pixels[y * Size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            sprite = Sprite.Create(texture, new Rect(0f, 0f, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            Cache[kind] = sprite;
            return sprite;
        }

        // Distancia con signo: negativa dentro de la figura.
        private static float Distance(IconKind kind, float x, float y)
        {
            switch (kind)
            {
                case IconKind.Power: return Nail(x, y);
                case IconKind.Speed: return Cloak(x, y);
                case IconKind.Cloak: return Cloak(x, y);
                case IconKind.Cursor: return Cursor(x, y);
                case IconKind.Vitality: return Mask(x, y);
                case IconKind.Arcana: return Soul(x, y);
                case IconKind.Luck: return GeoStone(x, y);
                case IconKind.Geo: return GeoStone(x, y);
                case IconKind.DiamondFill: return RoundedDiamond(x, y, 0.5f, 0.5f, 0.45f, 0.07f);
                case IconKind.DiamondRing: return Mathf.Abs(RoundedDiamond(x, y, 0.5f, 0.5f, 0.42f, 0.06f)) - 0.022f;
                case IconKind.TabRing: return TabRing(x, y);
                case IconKind.TabSquare: return TabSquare(x, y);
                case IconKind.TabBars: return TabBars(x, y);
                case IconKind.Skull: return Skull(x, y);
                case IconKind.MenuStats: return MenuStats(x, y);
                case IconKind.MenuMilestones: return MenuMilestones(x, y);
                case IconKind.MenuAscension: return MenuAscension(x, y);
                case IconKind.MenuSummary: return MenuSummary(x, y);
                default: return Ascend(x, y);
            }
        }

        // Iconos inspirados en el juego (disenados y revisados con un render previo).

        // Fuerza: el Aguijon (hoja larga y fina con canal, guarda pequena, empunadura con vendas y pomo en anillo).
        private static float Nail(float x, float y)
        {
            Vector2 p = Rotate(x - 0.5f, y - 0.5f, 45f);
            float px = p.x + 0.5f;
            float py = p.y + 0.5f;
            float blade = Poly(px, py, new[] { 0.5f, 0.99f, 0.538f, 0.88f, 0.538f, 0.40f, 0.462f, 0.40f, 0.462f, 0.88f });
            float guard = Poly(px, py, new[] { 0.37f, 0.40f, 0.63f, 0.40f, 0.58f, 0.365f, 0.42f, 0.365f });
            float grip = Capsule(px, py, 0.5f, 0.36f, 0.5f, 0.18f, 0.03f);
            float wraps = Mathf.Min(
                Capsule(px, py, 0.46f, 0.31f, 0.54f, 0.295f, 0.01f),
                Capsule(px, py, 0.46f, 0.245f, 0.54f, 0.23f, 0.01f));
            float pommel = Mathf.Abs(Circle(px, py, 0.5f, 0.125f, 0.048f)) - 0.02f;
            float shape = Mathf.Min(Mathf.Min(blade, guard), Mathf.Min(grip, pommel));
            float fuller = Capsule(px, py, 0.5f, 0.85f, 0.5f, 0.45f, 0.007f);
            return Mathf.Max(Mathf.Max(shape, -fuller), -wraps);
        }

        // Agilidad: la capa del Caballero con capucha y bajo dentado, lanzada hacia delante con estelas.
        private static float Cloak(float x, float y)
        {
            Vector2 p = Rotate(x - 0.62f, y - 0.5f, -12f);
            float px = p.x + 0.62f;
            float py = p.y + 0.5f;
            float body = Poly(px, py, new[]
            {
                0.62f, 0.86f, 0.80f, 0.62f, 0.86f, 0.18f, 0.77f, 0.26f, 0.70f, 0.15f, 0.62f, 0.26f,
                0.54f, 0.15f, 0.46f, 0.26f, 0.38f, 0.18f, 0.44f, 0.62f
            });
            float hood = Circle(px, py, 0.62f, 0.74f, 0.13f);
            float face = Ellipse(px, py, 0.62f, 0.71f, 0.075f, 0.07f);
            float shape = Mathf.Max(Mathf.Min(body, hood), -face);
            float s1 = Capsule(x, y, 0.06f, 0.62f, 0.28f, 0.62f, 0.026f);
            float s2 = Capsule(x, y, 0.12f, 0.46f, 0.30f, 0.46f, 0.026f);
            float s3 = Capsule(x, y, 0.06f, 0.30f, 0.28f, 0.30f, 0.026f);
            return Mathf.Min(shape, Mathf.Min(Mathf.Min(s1, s2), s3));
        }

        // Vitalidad (diseno propio): mascara ritual en forma de escudo, cresta de tres hojas,
        // ojos rasgados y un surco central.
        private static float Mask(float x, float y)
        {
            float shield = Poly(x, y, new[]
            {
                0.18f, 0.66f, 0.30f, 0.74f, 0.5f, 0.78f, 0.70f, 0.74f, 0.82f, 0.66f,
                0.80f, 0.40f, 0.66f, 0.18f, 0.5f, 0.08f, 0.34f, 0.18f, 0.20f, 0.40f
            }) - 0.02f;
            Vector2 leafL = Rotate(x - 0.40f, y - 0.82f, 35f);
            Vector2 leafR = Rotate(x - 0.60f, y - 0.82f, -35f);
            float crest = Mathf.Min(
                Ellipse(x, y, 0.5f, 0.86f, 0.05f, 0.11f),
                Mathf.Min(
                    Ellipse(leafL.x, leafL.y, 0f, 0f, 0.035f, 0.085f),
                    Ellipse(leafR.x, leafR.y, 0f, 0f, 0.035f, 0.085f)));
            Vector2 l = Rotate(x - 0.37f, y - 0.50f, -18f);
            Vector2 r = Rotate(x - 0.63f, y - 0.50f, 18f);
            float eyes = Mathf.Min(
                Ellipse(l.x, l.y, 0f, 0f, 0.11f, 0.04f),
                Ellipse(r.x, r.y, 0f, 0f, 0.11f, 0.04f));
            float groove = Capsule(x, y, 0.5f, 0.40f, 0.5f, 0.16f, 0.014f);
            return Mathf.Max(Mathf.Min(shield, crest), -Mathf.Min(eyes, groove));
        }

        // Alma: recipiente de alma (orbe con borde, liquido de superficie ondulada y brillo).
        private static float Soul(float x, float y)
        {
            float rim = Mathf.Abs(Circle(x, y, 0.5f, 0.5f, 0.40f)) - 0.035f;
            float disc = Circle(x, y, 0.5f, 0.5f, 0.31f);
            float surface = y - (0.50f + 0.035f * Mathf.Sin(x * 18f));
            float liquid = Mathf.Max(disc, surface);
            float shine = Ellipse(x, y, 0.37f, 0.66f, 0.05f, 0.08f);
            return Mathf.Min(Mathf.Min(rim, liquid), shine);
        }

        // Suerte: Geo (piedra redondeada con surcos, como la moneda del juego).
        private static float GeoStone(float x, float y)
        {
            float body = Ellipse(x, y, 0.5f, 0.46f, 0.37f, 0.33f);
            float g1 = Mathf.Max(Mathf.Abs(Circle(x, y, 0.5f, -0.05f, 0.46f)) - 0.017f, -(y - 0.2f));
            float g2 = Mathf.Max(Mathf.Abs(Circle(x, y, 0.5f, -0.05f, 0.62f)) - 0.017f, -(y - 0.2f));
            float notch = Capsule(x, y, 0.5f, 0.79f, 0.5f, 0.57f, 0.017f);
            return Mathf.Max(body, -Mathf.Min(Mathf.Min(g1, g2), notch));
        }

        // Ascender: dos chevrones hacia arriba coronados por un rombo.
        private static float Ascend(float x, float y)
        {
            float best = 10f;
            for (int i = 0; i < 2; i++)
            {
                float o = i * 0.2f;
                float a = Capsule(x, y, 0.20f, 0.30f + o, 0.5f, 0.56f + o, 0.045f);
                float b = Capsule(x, y, 0.80f, 0.30f + o, 0.5f, 0.56f + o, 0.045f);
                best = Mathf.Min(best, Mathf.Min(a, b));
            }

            float gem = (Mathf.Abs(x - 0.5f) + Mathf.Abs(y - 0.89f) - 0.085f) * 0.70710678f;
            return Mathf.Min(best, gem);
        }

        // Puntero de seleccion de los menus: punta de lanza con dos hojas y un punto (apunta a la derecha).
        private static float Cursor(float x, float y)
        {
            float tip = Poly(x, y, new[] { 0.96f, 0.5f, 0.62f, 0.60f, 0.68f, 0.5f, 0.62f, 0.40f });
            float stem = Capsule(x, y, 0.66f, 0.5f, 0.36f, 0.5f, 0.02f);
            Vector2 l = Rotate(x - 0.42f, y - 0.60f, 35f);
            Vector2 r = Rotate(x - 0.42f, y - 0.40f, -35f);
            float leaves = Mathf.Min(
                Ellipse(l.x, l.y, 0f, 0f, 0.15f, 0.045f),
                Ellipse(r.x, r.y, 0f, 0f, 0.15f, 0.045f));
            float dot = Circle(x, y, 0.16f, 0.5f, 0.05f);
            return Mathf.Min(Mathf.Min(tip, stem), Mathf.Min(leaves, dot));
        }

        // Rombo de radio "radius" (media diagonal); distancia aproximada con signo.
        // Rombo con esquinas redondeadas (distancia con signo). radius = distancia del centro a la punta
        // (sin redondear); corner = radio de las esquinas. Todos los rombos del mod usan esta forma.
        internal static float RoundedDiamond(float x, float y, float cx, float cy, float radius, float corner)
        {
            // Girado 45 grados, el rombo es un cuadrado de medio lado radius / raiz de 2.
            float dx = x - cx;
            float dy = y - cy;
            float qx = Mathf.Abs((dx + dy) * 0.70710678f);
            float qy = Mathf.Abs((dx - dy) * 0.70710678f);
            float half = radius * 0.70710678f - corner;
            float ox = Mathf.Max(qx - half, 0f);
            float oy = Mathf.Max(qy - half, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx - half, qy - half), 0f) - corner;
        }

        private static float Diamond(float x, float y, float radius)
        {
            return (Mathf.Abs(x - 0.5f) + Mathf.Abs(y - 0.5f) - radius) * 0.70710678f;
        }

        private static float TabRing(float x, float y)
        {
            float ring = Mathf.Abs(Circle(x, y, 0.5f, 0.5f, 0.34f)) - 0.035f;
            float dot = Circle(x, y, 0.5f, 0.5f, 0.1f);
            return Mathf.Min(ring, dot);
        }

        private static float TabSquare(float x, float y)
        {
            float dx = Mathf.Abs(x - 0.5f) - 0.32f;
            float dy = Mathf.Abs(y - 0.5f) - 0.32f;
            float outside = Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f));
            float box = outside + Mathf.Min(Mathf.Max(dx, dy), 0f);
            return Mathf.Abs(box) - 0.035f;
        }

        private static float TabBars(float x, float y)
        {
            float a = Capsule(x, y, 0.22f, 0.7f, 0.78f, 0.7f, 0.04f);
            float b = Capsule(x, y, 0.22f, 0.5f, 0.78f, 0.5f, 0.04f);
            float c = Capsule(x, y, 0.22f, 0.3f, 0.62f, 0.3f, 0.04f);
            return Mathf.Min(a, Mathf.Min(b, c));
        }

        // Elite: calavera sencilla (craneo redondo, mandibula con dientes, cuencas y nariz huecas).
        private static float Skull(float x, float y)
        {
            float cranium = Ellipse(x, y, 0.5f, 0.58f, 0.32f, 0.30f);
            float jaw = Poly(x, y, new[] { 0.32f, 0.40f, 0.68f, 0.40f, 0.64f, 0.16f, 0.36f, 0.16f }) - 0.02f;
            float head = Mathf.Min(cranium, jaw);
            float eyes = Mathf.Min(
                Ellipse(x, y, 0.38f, 0.55f, 0.085f, 0.075f),
                Ellipse(x, y, 0.62f, 0.55f, 0.085f, 0.075f));
            float nose = Poly(x, y, new[] { 0.5f, 0.45f, 0.46f, 0.36f, 0.54f, 0.36f });
            float teeth = Mathf.Min(
                Capsule(x, y, 0.44f, 0.16f, 0.44f, 0.26f, 0.012f),
                Capsule(x, y, 0.56f, 0.16f, 0.56f, 0.26f, 0.012f));
            float gap = Capsule(x, y, 0.5f, 0.16f, 0.5f, 0.26f, 0.012f);
            return Mathf.Max(head, -Mathf.Min(Mathf.Min(eyes, nose), Mathf.Min(teeth, gap)));
        }

        // 0.1.69: iconos de las tarjetas de la pestaña RPG (revisados con un render previo).

        // Estadisticas: grafica de cuatro barras que suben (las cuatro estadisticas) sobre una base.
        private static float MenuStats(float x, float y)
        {
            float d = 10f;
            float[] heights = { 0.26f, 0.40f, 0.54f, 0.68f };
            for (int i = 0; i < heights.Length; i++)
            {
                float cx = 0.24f + i * 0.17f;
                d = Mathf.Min(d, Box(x, y, cx, 0.17f + heights[i] * 0.5f, 0.055f, heights[i] * 0.5f, 0.03f));
            }

            return Mathf.Min(d, Capsule(x, y, 0.12f, 0.12f, 0.88f, 0.12f, 0.022f));
        }

        // Hitos: medalla (anillo con estrella de cuatro puntas) con dos cintas.
        private static float MenuMilestones(float x, float y)
        {
            float ring = Mathf.Abs(Circle(x, y, 0.5f, 0.6f, 0.27f)) - 0.035f;
            float star = Star4(x, y, 0.5f, 0.6f, 0.17f, 0.06f);
            float tails = Mathf.Min(Box(x, y, 0.38f, 0.2f, 0.055f, 0.14f, 0f), Box(x, y, 0.62f, 0.2f, 0.055f, 0.14f, 0f));
            tails = Mathf.Max(tails, -Circle(x, y, 0.5f, 0.6f, 0.31f));
            return Mathf.Min(ring, Mathf.Min(star, tails));
        }

        // Ascension: arbol de habilidades (raiz, dos ramas y un rombo en lo alto, unidos por lineas).
        private static float MenuAscension(float x, float y)
        {
            float d = Mathf.Min(Circle(x, y, 0.5f, 0.18f, 0.08f),
                Mathf.Min(Circle(x, y, 0.26f, 0.48f, 0.075f), Circle(x, y, 0.74f, 0.48f, 0.075f)));
            d = Mathf.Min(d, Capsule(x, y, 0.5f, 0.18f, 0.26f, 0.48f, 0.022f));
            d = Mathf.Min(d, Capsule(x, y, 0.5f, 0.18f, 0.74f, 0.48f, 0.022f));
            d = Mathf.Min(d, Capsule(x, y, 0.26f, 0.48f, 0.5f, 0.80f, 0.022f));
            d = Mathf.Min(d, Capsule(x, y, 0.74f, 0.48f, 0.5f, 0.80f, 0.022f));
            return Mathf.Min(d, RoundedDiamond(x, y, 0.5f, 0.82f, 0.13f, 0.02f));
        }

        // Resumen: hoja con borde y tres renglones.
        private static float MenuSummary(float x, float y)
        {
            float page = Mathf.Abs(Box(x, y, 0.5f, 0.5f, 0.28f, 0.36f, 0.04f)) - 0.03f;
            float lines = Mathf.Min(Capsule(x, y, 0.34f, 0.64f, 0.66f, 0.64f, 0.025f),
                Mathf.Min(Capsule(x, y, 0.34f, 0.5f, 0.66f, 0.5f, 0.025f), Capsule(x, y, 0.34f, 0.36f, 0.56f, 0.36f, 0.025f)));
            return Mathf.Min(page, lines);
        }

        private static float Box(float px, float py, float cx, float cy, float hx, float hy, float r)
        {
            float dx = Mathf.Abs(px - cx) - hx + r;
            float dy = Mathf.Abs(py - cy) - hy + r;
            return Mathf.Sqrt(Mathf.Max(dx, 0f) * Mathf.Max(dx, 0f) + Mathf.Max(dy, 0f) * Mathf.Max(dy, 0f)) +
                Mathf.Min(Mathf.Max(dx, dy), 0f) - r;
        }

        private static float Star4(float px, float py, float cx, float cy, float r, float w)
        {
            float dx = Mathf.Abs(px - cx);
            float dy = Mathf.Abs(py - cy);
            return Mathf.Min(dx / w + dy / r - 1f, dx / r + dy / w - 1f) * w * 0.8f;
        }

        private static Vector2 Rotate(float x, float y, float degrees)
        {
            float rad = degrees * Mathf.Deg2Rad;
            float c = Mathf.Cos(rad);
            float s = Mathf.Sin(rad);
            return new Vector2(x * c - y * s, x * s + y * c);
        }

        private static float Circle(float px, float py, float cx, float cy, float r)
        {
            return Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy)) - r;
        }

        private static float Ellipse(float px, float py, float cx, float cy, float rx, float ry)
        {
            float dx = (px - cx) / rx;
            float dy = (py - cy) / ry;
            return (Mathf.Sqrt(dx * dx + dy * dy) - 1f) * Mathf.Min(rx, ry);
        }

        private static float Capsule(float px, float py, float ax, float ay, float bx, float by, float r)
        {
            float pax = px - ax;
            float pay = py - ay;
            float bax = bx - ax;
            float bay = by - ay;
            float h = Mathf.Clamp01((pax * bax + pay * bay) / (bax * bax + bay * bay));
            float dx = pax - bax * h;
            float dy = pay - bay * h;
            return Mathf.Sqrt(dx * dx + dy * dy) - r;
        }

        private static float Poly(float px, float py, float[] v)
        {
            int n = v.Length / 2;
            float d = (px - v[0]) * (px - v[0]) + (py - v[1]) * (py - v[1]);
            float s = 1f;
            for (int i = 0, j = n - 1; i < n; j = i, i++)
            {
                float ex = v[j * 2] - v[i * 2];
                float ey = v[j * 2 + 1] - v[i * 2 + 1];
                float wx = px - v[i * 2];
                float wy = py - v[i * 2 + 1];
                float t = Mathf.Clamp01((wx * ex + wy * ey) / (ex * ex + ey * ey));
                float bx = wx - ex * t;
                float by = wy - ey * t;
                d = Mathf.Min(d, bx * bx + by * by);
                bool c1 = py >= v[i * 2 + 1];
                bool c2 = py < v[j * 2 + 1];
                bool c3 = ex * wy > ey * wx;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                {
                    s = -s;
                }
            }

            return s * Mathf.Sqrt(d);
        }
    }
}
