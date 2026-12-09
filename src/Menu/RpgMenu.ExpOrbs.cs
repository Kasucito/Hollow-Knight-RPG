using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // 0.0.67: orbes de experiencia, como en Minecraft pero blancos. Al derrotar un enemigo salen disparados
    // desde su cuerpo, frenan un instante y vuelan hacia el Caballero, donde se absorben con un pequeño destello.
    // Es solo visual: la EXP ya se sumo al morir el enemigo.
    // La fisica va en coordenadas del mundo con el tiempo del juego (en la camara lenta tambien van lentos)
    // y cada frame se proyecta sobre la capa de interfaz.
    public sealed partial class RpgMenu
    {
        private const int MaxLiveOrbs = 90;
        private readonly List<ExpOrb> expOrbs = new List<ExpOrb>();
        private static Sprite orbSprite;
        private const float OrbTargetHeight = -0.05f;
        private const float AbsorbDuration = 0.28f;
        // Brillo en la cara del Caballero que se enciende con cada orbe absorbido y anillos que se expanden.
        private RectTransform orbGlow;
        private Image orbGlowImage;
        private float orbGlowLevel;
        private float lastOrbRing = -10f;
        private readonly List<OrbRing> orbRings = new List<OrbRing>();

        private sealed class OrbRing
        {
            internal RectTransform Rect;
            internal Image Image;
            internal float Age;
        }
        private string orbScene;

        private sealed class ExpOrb
        {
            internal RectTransform Rect;
            internal Image Core;
            internal Image Halo;
            internal Vector3 Position;
            internal Vector3 Velocity;
            internal float Age;
            internal float HomeAfter;     // segundos de "explosion" antes de buscar al Caballero
            internal float Size;
            internal float Twinkle;
            internal bool Absorbing;
            internal float AbsorbAge;
        }

        internal static void SpawnExperienceOrbs(Vector3 worldPosition, int amount)
        {
            if (instance != null && RpgMod.ShowExperienceOrbs && amount > 0)
            {
                instance.CreateExperienceOrbs(worldPosition, amount);
            }
        }

        private void CreateExperienceOrbs(Vector3 worldPosition, int amount)
        {
            if (feedbackRoot == null || HeroController.instance == null)
            {
                return;
            }

            orbScene = GameManager.instance != null ? GameManager.instance.sceneName : null;

            // Mas EXP, mas orbes: 3 para un bicho pequeño, hasta 10 en enemigos grandes y 18 en jefes.
            int count = amount >= 100 ? Mathf.Clamp(amount / 25, 10, 18) : Mathf.Clamp(Mathf.RoundToInt(2f + amount / 6f), 3, 10);
            count = Mathf.Min(count, MaxLiveOrbs - expOrbs.Count);
            Vector3 origin = worldPosition + Vector3.up * 0.4f;
            origin.z = 0f;
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(20f, 160f) * Mathf.Deg2Rad;
                float speed = Random.Range(4f, 9f);
                ExpOrb orb = new ExpOrb
                {
                    Position = origin + new Vector3(Random.Range(-0.35f, 0.35f), Random.Range(-0.2f, 0.3f), 0f),
                    Velocity = new Vector3(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed, 0f),
                    HomeAfter = Random.Range(0.28f, 0.5f),
                    Size = Random.Range(14f, 21f),
                    Twinkle = Random.Range(0f, 6.28f)
                };

                orb.Rect = CreateRect("EXP Orb", feedbackRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                orb.Rect.sizeDelta = new Vector2(orb.Size * 2.6f, orb.Size * 2.6f);
                orb.Rect.SetAsFirstSibling();   // por debajo de los numeros de EXP
                orb.Halo = orb.Rect.gameObject.AddComponent<Image>();
                orb.Halo.sprite = OrbSprite();
                orb.Halo.raycastTarget = false;
                orb.Halo.color = new Color(0.86f, 0.92f, 1f, 0.35f);

                RectTransform coreRect = CreateRect("Core", orb.Rect, new Vector2(0.3f, 0.3f), new Vector2(0.7f, 0.7f));
                orb.Core = coreRect.gameObject.AddComponent<Image>();
                orb.Core.sprite = OrbSprite();
                orb.Core.raycastTarget = false;
                orb.Core.color = Color.white;
                orb.Rect.gameObject.SetActive(false);
                expOrbs.Add(orb);
            }
        }

        private void UpdateExperienceOrbs()
        {
            if (expOrbs.Count == 0 && orbRings.Count == 0 && orbGlowLevel <= 0f)
            {
                return;
            }

            HeroController hero = HeroController.instance;
            Camera camera = FindWorldCamera();
            if (hero == null || camera == null || feedbackRoot == null)
            {
                ClearExperienceOrbs();
                return;
            }

            // Al cambiar de sala los orbes que quedaban ya no tienen sentido.
            string scene = GameManager.instance != null ? GameManager.instance.sceneName : null;
            if (orbScene != scene)
            {
                orbScene = scene;
                ClearExperienceOrbs();
                return;
            }

            float delta = Mathf.Min(Time.deltaTime, 0.05f);
            // 0.0.68: a la cara del Caballero (antes iban a los cuernos).
            Vector3 target = hero.transform.position + Vector3.up * OrbTargetHeight;
            target.z = 0f;
            for (int i = expOrbs.Count - 1; i >= 0; i--)
            {
                ExpOrb orb = expOrbs[i];
                if (orb.Rect == null)
                {
                    expOrbs.RemoveAt(i);
                    continue;
                }

                orb.Age += delta;
                if (orb.Absorbing)
                {
                    // Destello al tocar al Caballero: el orbe crece mucho y se apaga.
                    orb.AbsorbAge += delta;
                    float t = orb.AbsorbAge / AbsorbDuration;
                    if (t >= 1f)
                    {
                        Destroy(orb.Rect.gameObject);
                        expOrbs.RemoveAt(i);
                        continue;
                    }

                    orb.Position = Vector3.Lerp(orb.Position, target, 0.5f);
                    float grow = 1f - (1f - t) * (1f - t);
                    orb.Rect.localScale = Vector3.one * (1f + 2.2f * grow);
                    orb.Core.color = new Color(1f, 1f, 1f, 1f - t * t);
                    orb.Halo.color = new Color(0.9f, 0.95f, 1f, 0.75f * (1f - t));
                }
                else if (orb.Age < orb.HomeAfter)
                {
                    // Explosion inicial con algo de gravedad y rozamiento.
                    orb.Velocity += Vector3.down * 9f * delta;
                    orb.Velocity *= Mathf.Exp(-3.5f * delta);
                    orb.Position += orb.Velocity * delta;
                }
                else
                {
                    // Busca al Caballero cada vez mas rapido, girando su velocidad hacia el.
                    Vector3 toHero = target - orb.Position;
                    float distance = toHero.magnitude;
                    float homing = orb.Age - orb.HomeAfter;
                    float speed = Mathf.Min(28f, 6f + homing * 30f);
                    Vector3 desired = distance > 0.001f ? toHero / distance * speed : Vector3.zero;
                    orb.Velocity = Vector3.Lerp(orb.Velocity, desired, 1f - Mathf.Exp(-9f * delta));
                    orb.Position += orb.Velocity * delta;
                    if (distance < 0.45f || orb.Age > 3f)
                    {
                        orb.Absorbing = true;
                        OnOrbAbsorbed();
                    }
                }

                Vector3 screen = camera.WorldToScreenPoint(orb.Position);
                Vector2 local = Vector2.zero;
                bool visible = screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(feedbackRoot, screen, null, out local);
                if (!visible)
                {
                    orb.Rect.gameObject.SetActive(false);
                    continue;
                }

                orb.Rect.anchoredPosition = local;
                if (!orb.Rect.gameObject.activeSelf)
                {
                    orb.Rect.gameObject.SetActive(true);
                }

                if (!orb.Absorbing)
                {
                    float twinkle = 0.85f + 0.15f * Mathf.Sin(orb.Age * 18f + orb.Twinkle);
                    float spawnPop = Mathf.Clamp01(orb.Age / 0.08f);
                    orb.Rect.localScale = Vector3.one * twinkle * spawnPop;
                }
            }

            Vector3 heroScreen = camera.WorldToScreenPoint(target);
            Vector2 heroLocal = Vector2.zero;
            bool heroVisible = heroScreen.z > 0f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(feedbackRoot, heroScreen, null, out heroLocal);
            UpdateOrbAbsorbEffects(heroLocal, heroVisible, delta);
        }

        private void OnOrbAbsorbed()
        {
            orbGlowLevel = Mathf.Min(1f, orbGlowLevel + 0.35f);
            float now = Time.unscaledTime;
            if (now - lastOrbRing < 0.06f || orbRings.Count >= 8)
            {
                return;
            }

            lastOrbRing = now;
            // 0.1.60: destello en forma de estrella de 4 puntas (antes un anillo).
            RectTransform rect = CreateRect("EXP Star", feedbackRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rect.SetAsFirstSibling();
            rect.sizeDelta = new Vector2(96f, 96f);
            rect.localEulerAngles = new Vector3(0f, 0f, Random.Range(-12f, 12f));
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = StarSprite();
            image.raycastTarget = false;
            image.color = new Color(1f, 1f, 1f, 0f);
            orbRings.Add(new OrbRing { Rect = rect, Image = image });
        }

        // Brillo y anillos sobre la cara del Caballero (posicion de pantalla ya calculada).
        private void UpdateOrbAbsorbEffects(Vector2 heroLocal, bool heroVisible, float delta)
        {
            if (orbGlow == null && orbGlowLevel > 0f)
            {
                orbGlow = CreateRect("EXP Absorb Glow", feedbackRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                orbGlow.SetAsFirstSibling();
                orbGlow.sizeDelta = new Vector2(150f, 150f);
                orbGlowImage = orbGlow.gameObject.AddComponent<Image>();
                orbGlowImage.sprite = OrbSprite();
                orbGlowImage.raycastTarget = false;
            }

            orbGlowLevel = Mathf.MoveTowards(orbGlowLevel, 0f, delta * 2.2f);
            if (orbGlow != null)
            {
                orbGlow.gameObject.SetActive(heroVisible && orbGlowLevel > 0.01f);
                orbGlow.anchoredPosition = heroLocal;
                orbGlow.localScale = Vector3.one * (0.8f + 0.5f * orbGlowLevel);
                orbGlowImage.color = new Color(1f, 1f, 1f, 0.55f * orbGlowLevel);
            }

            for (int i = orbRings.Count - 1; i >= 0; i--)
            {
                OrbRing ring = orbRings[i];
                ring.Age += delta;
                float t = ring.Age / 0.4f;
                if (ring.Rect == null || t >= 1f)
                {
                    if (ring.Rect != null)
                    {
                        Destroy(ring.Rect.gameObject);
                    }

                    orbRings.RemoveAt(i);
                    continue;
                }

                ring.Rect.gameObject.SetActive(heroVisible);
                ring.Rect.anchoredPosition = heroLocal;
                // Crece rapido, gira un poco y se apaga.
                float grow = 1f - (1f - t) * (1f - t);
                ring.Rect.localScale = Vector3.one * Mathf.Lerp(0.35f, 1.5f, grow);
                ring.Rect.localEulerAngles = new Vector3(0f, 0f, ring.Rect.localEulerAngles.z + delta * 70f);
                ring.Image.color = new Color(1f, 0.97f, 0.88f, 0.95f * (1f - t * t));
            }
        }

        private void ClearExperienceOrbs()
        {
            for (int i = 0; i < expOrbs.Count; i++)
            {
                if (expOrbs[i].Rect != null)
                {
                    Destroy(expOrbs[i].Rect.gameObject);
                }
            }

            expOrbs.Clear();
            for (int i = 0; i < orbRings.Count; i++)
            {
                if (orbRings[i].Rect != null)
                {
                    Destroy(orbRings[i].Rect.gameObject);
                }
            }

            orbRings.Clear();
            orbGlowLevel = 0f;
            if (orbGlow != null)
            {
                orbGlow.gameObject.SetActive(false);
            }
        }

        private static Camera FindWorldCamera()
        {
            Camera camera = Camera.main;
            if (camera != null)
            {
                return camera;
            }

            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].enabled && cameras[i].gameObject.activeInHierarchy)
                {
                    return cameras[i];
                }
            }

            return null;
        }

        // 0.1.60: estrella de 4 puntas (destello al recoger la EXP): rayos finos que se afilan hacia la punta y un
        // pequeno brillo en el centro.
        private static Sprite starSprite;

        private static Sprite StarSprite()
        {
            if (starSprite != null)
            {
                return starSprite;
            }

            const int size = 128;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float alpha = Mathf.Max(StarRay(u, v), StarRay(v, u));
                    float d = Mathf.Sqrt(u * u + v * v);
                    float core = Mathf.Clamp01(1f - d / 0.28f);
                    alpha = Mathf.Max(alpha, core * core * 0.85f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
                }
            }

            starSprite = CreateRuntimeSprite(pixels, size, size, "HollowKnightRPG EXP Star");
            return starSprite;
        }

        // Un rayo a lo largo del eje u: ancho que se afila hacia la punta, con borde suave.
        private static float StarRay(float u, float v)
        {
            float along = Mathf.Abs(u);
            if (along >= 1f)
            {
                return 0f;
            }

            float taper = 1f - along;
            float halfWidth = 0.16f * taper * taper + 0.004f;
            float edge = 1f - Mathf.Abs(v) / halfWidth;
            return Mathf.Clamp01(edge * 1.6f) * Mathf.Clamp01(taper * 4f);
        }

        // Circulo blanco con borde suave (nucleo y halo de los orbes).
        private static Sprite OrbSprite()
        {
            if (orbSprite != null)
            {
                return orbSprite;
            }

            const int size = 64;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float alpha = Mathf.Clamp01(1f - d);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            orbSprite = CreateRuntimeSprite(pixels, size, size, "HollowKnightRPG EXP Orb");
            return orbSprite;
        }
    }
}
