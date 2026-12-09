using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // 0.1.91: rombos dorados con una estrella de 4 puntas que brilla detras cuando estan conseguidos, y un pulso al
    // conseguirse (hitos en ESTADISTICAS y en HITOS, niveles de las habilidades de ASCENSION, rombo de nivel de cada
    // estadistica al llegar al maximo).
    public sealed partial class RpgMenu
    {
        private sealed class GemFx
        {
            internal RectTransform Root;
            internal Image Gem;
            internal Image Star;
            internal bool Known;
            internal bool Active;
            internal float PulseAt = -10f;
            internal float PulseStrength = 1f;
            internal float Phase;
            internal float StarSize = 1f;     // tamaño de la estrella respecto al rombo
        }

        private static readonly Color StarColor = new Color(1f, 0.93f, 0.68f, 1f);
        private const float GemPulseTime = 0.55f;

        // Rombo con su estrella detras. "starSize" = cuantas veces el rombo mide la estrella.
        private GemFx CreateGemFx(RectTransform parent, string name, Vector2 anchor, float size, float starSize)
        {
            RectTransform root = CreateRect(name, parent, anchor, anchor);
            root.sizeDelta = new Vector2(size, size);
            float half = starSize * 0.5f;
            Image star = CreateDecorativeImage(
                root, "Star", new Vector2(0.5f - half, 0.5f - half), new Vector2(0.5f + half, 0.5f + half), new Color(1f, 1f, 1f, 0f));
            star.sprite = StarSprite();
            star.preserveAspect = true;
            RectTransform gemRect = CreateRect("Gem", root, Vector2.zero, Vector2.one);
            Image gem = gemRect.gameObject.AddComponent<Image>();
            gem.sprite = GemSprite(false);
            gem.raycastTarget = false;
            return new GemFx
            {
                Root = root,
                Gem = gem,
                Star = star,
                StarSize = starSize,
                Phase = Random.Range(0f, 6.28f)
            };
        }

        // Cada frame: "active" = conseguido. Al pasar de no conseguido a conseguido hace el pulso (la primera vez que se
        // ve la pagina no, para no pulsar todo al abrir el menu). "alpha" atenua la estrella (por ejemplo, durante la
        // aparicion tras romperse un bloqueo).
        private static void AnimateGemFx(GemFx fx, bool active, float now, float alpha = 1f, float strength = 1f)
        {
            if (fx == null || fx.Root == null)
            {
                return;
            }

            if (!fx.Known)
            {
                fx.Known = true;
                fx.Active = active;
            }
            else if (active && !fx.Active)
            {
                Pulse(fx, now, strength);
            }

            fx.Active = active;
            float bump = PulseBump(fx, now);
            fx.Root.localScale = Vector3.one * (1f + 0.6f * bump * fx.PulseStrength);
            if (fx.Star == null)
            {
                return;
            }

            if (!active && bump <= 0f)
            {
                if (fx.Star.color.a != 0f)
                {
                    fx.Star.color = new Color(1f, 1f, 1f, 0f);
                }

                return;
            }

            float twinkle = 0.5f + 0.5f * Mathf.Sin(now * 2.4f + fx.Phase);
            float a = (active ? 0.32f + 0.38f * twinkle : 0f) + 0.7f * bump * fx.PulseStrength;
            Color color = StarColor;
            color.a = Mathf.Clamp01(a) * alpha;
            fx.Star.color = color;
            float scale = (active ? 0.82f + 0.22f * twinkle : 0.6f) + 0.9f * bump * fx.PulseStrength;
            fx.Star.rectTransform.localScale = Vector3.one * scale;
            fx.Star.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 0.7f + fx.Phase) * 12f);
        }

        private static void Pulse(GemFx fx, float now, float strength)
        {
            if (fx != null)
            {
                fx.PulseAt = now;
                fx.PulseStrength = strength;
            }
        }

        // Sube rapido y baja suave en GemPulseTime segundos.
        private static float PulseBump(GemFx fx, float now)
        {
            float elapsed = now - fx.PulseAt;
            if (elapsed < 0f || elapsed >= GemPulseTime)
            {
                return 0f;
            }

            float t = elapsed / GemPulseTime;
            return t < 0.25f ? Mathf.SmoothStep(0f, 1f, t / 0.25f) : Mathf.SmoothStep(1f, 0f, (t - 0.25f) / 0.75f);
        }
    }
}
