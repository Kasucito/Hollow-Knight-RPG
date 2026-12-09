using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Golpe final con camara lenta (al estilo de Silksong): congelado de un instante, destello blanco, rafaga de
    // rayos y onda desde el enemigo, viñeta oscura, sacudida de camara y un estruendo grave; luego el tiempo
    // va lento ~1 s y vuelve a la normalidad poco a poco.
    // Modo de prueba (config "Efectos" > "CamaraLentaAlDerrotar" = Pruebas): sale con CUALQUIER enemigo.
    internal enum KillCamKind
    {
        Normal,
        Elite,
        Ambush,
        Boss
    }

    public sealed partial class RpgMenu
    {
        private const float KillFreezeEnd = 0.07f;   // casi congelado
        private const float KillSlowEnd = 1.8f;      // camara lenta
        private const float KillRecoverEnd = 2.6f;   // vuelta a velocidad normal
        private const float KillFreezeScale = 0.03f;
        private const float KillSlowScale = 0.22f;

        private RectTransform killCamRoot;
        private Image killFlash;
        private Image killVignette;
        private RectTransform killRays;
        private Image killRaysImage;
        private RectTransform killRing;
        private Image killRingImage;
        private float killCamRotation;
        private float killCamStart = -100f;
        private bool killCamActive;
        private bool killCamOwnsTime;
        private float killCamLastScale = 1f;
        private static object killCamClip;

        private const float KillMusicPitch = 0.55f; // musica mas grave y lenta durante la camara lenta

        private sealed class PitchedSource
        {
            internal Component Source;
            internal float OriginalPitch;
        }

        private readonly List<PitchedSource> killPitched = new List<PitchedSource>();
        private static Type audioSourceType;
        private static PropertyInfo audioPitchProperty;
        private static PropertyInfo audioGroupProperty;
        private static PropertyInfo audioPlayingProperty;
        private static bool audioReflectionFailed;
        private static bool musicSourcesLogged;

        private static Sprite raysSprite;
        private static Sprite ringSprite;
        private static Sprite vignetteSprite;

        internal static bool KillCamRecentlyPlayed(float seconds)
        {
            return instance != null && instance.killCamStart > 0f && Time.unscaledTime - instance.killCamStart < seconds;
        }

        internal static void PlayKillCam(HealthManager enemy, EnemyInfo info, Vector3 fallbackWorld, KillCamKind kind)
        {
            if (instance == null)
            {
                return;
            }

            string mode = RpgMod.KillCamMode;
            bool allowed = mode == "Pruebas" ||
                (mode == "Jefes" && kind == KillCamKind.Boss) ||
                (mode == "Importantes" && kind != KillCamKind.Normal);
            if (!allowed)
            {
                return;
            }

            // El ultimo jefe de una pelea de varios ya tuvo su efecto al caer: el cierre de la pelea no lo repite.
            if (instance.killCamActive && Time.unscaledTime - instance.killCamStart < 0.6f)
            {
                return;
            }

            // Una emboscada que acaba justo con un elite o jefe ya tuvo su efecto: no se repite.
            if (kind == KillCamKind.Ambush && Time.unscaledTime - instance.killCamStart < 2.5f)
            {
                return;
            }

            GameManager gameManager = GameManager.instance;
            if (gameManager == null || gameManager.gameState != GlobalEnums.GameState.PLAYING || gameManager.IsGamePaused())
            {
                return;
            }

            Vector3 world = fallbackWorld;
            Bounds bounds;
            if (enemy != null && info != null && TryGetEnemyBounds(enemy, info, out bounds))
            {
                world = bounds.center;
            }

            instance.StartKillCam(world);
        }

        private void StartKillCam(Vector3 world)
        {
            if (feedbackRoot == null)
            {
                CreateFeedbackCanvas();
            }

            if (killCamRoot == null)
            {
                CreateKillCamUi();
            }

            Vector2 local = Vector2.zero;
            Camera camera = ResolveBarCamera();
            if (camera != null)
            {
                Vector3 screen = camera.WorldToScreenPoint(world);
                if (screen.z > 0f)
                {
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(feedbackRoot, screen, null, out local);
                }
            }

            killRays.anchoredPosition = local;
            killRing.anchoredPosition = local;
            killCamRotation = UnityEngine.Random.Range(0f, 360f);
            killCamStart = Time.unscaledTime;
            killCamActive = true;
            killCamOwnsTime = true;
            killCamRoot.gameObject.SetActive(true);
            // 0.0.89: el anillo que se agranda queda apagado salvo que se active en la configuracion.
            killRing.gameObject.SetActive(RpgMod.KillCamRing);

            // Debajo del resto de la interfaz del mod: la barra de EXP, los "+EXP", los numeros de dano y los
            // avisos siguen viendose durante el efecto (antes la viñeta y el destello los tapaban).
            killCamRoot.SetAsFirstSibling();
            SetKillTimeScale(KillFreezeScale);
            CaptureMusicSources();
            ShakeCamera("BigShake");
            PlayGeneratedClip(UIManager.instance, ref killCamClip, CreateKillCamClip, 0.85f);
        }

        private void UpdateKillCam()
        {
            if (!killCamActive)
            {
                return;
            }

            float t = Time.unscaledTime - killCamStart;
            GameManager gameManager = GameManager.instance;
            bool playing = gameManager != null && gameManager.gameState == GlobalEnums.GameState.PLAYING &&
                !gameManager.IsGamePaused() && HeroController.instance != null;
            if (!playing || t >= KillRecoverEnd)
            {
                // Si el juego se pauso o cambio de estado, el tiempo es suyo: no se toca.
                EndKillCam(playing);
                return;
            }

            float scale;
            if (t < KillFreezeEnd)
            {
                scale = KillFreezeScale;
            }
            else if (t < KillSlowEnd)
            {
                scale = KillSlowScale;
            }
            else
            {
                float k = (t - KillSlowEnd) / (KillRecoverEnd - KillSlowEnd);
                scale = Mathf.Lerp(KillSlowScale, 1f, k * k * (3f - 2f * k));
            }

            SetKillTimeScale(scale);

            // Musica: baja de tono con la camara lenta y vuelve con ella.
            float slow = t < KillSlowEnd ? 1f : 1f - (t - KillSlowEnd) / (KillRecoverEnd - KillSlowEnd);
            float pitchFactor = Mathf.Lerp(1f, KillMusicPitch, Mathf.Clamp01(slow) * Mathf.Clamp01(t / 0.15f));
            ApplyMusicPitch(pitchFactor);

            // Destello: blanco fuerte al instante y se apaga rapido.
            float flash = t < 0.03f ? 0.9f : Mathf.Clamp01(0.9f - (t - 0.03f) / 0.22f);
            killFlash.color = new Color(1f, 1f, 1f, flash * 0.75f);

            // Rayos: se expanden desde el enemigo, giran un poco y se desvanecen. 0.0.91: el dibujo es ahora un
            // rectangulo de 2160 px (el tamaño maximo de antes) con una textura de 1024 px suavizada y con mipmaps,
            // en vez de una de 256 px estirada 8 veces: mismo tamaño e impacto, sin perder calidad al crecer.
            float raysT = Mathf.Clamp01(t / 1.2f);
            float raysScale = Mathf.Lerp(0.45f, 2.4f, 1f - Mathf.Pow(1f - raysT, 3f)) / 2.4f;
            killRays.localScale = Vector3.one * raysScale;
            killRays.localRotation = Quaternion.Euler(0f, 0f, killCamRotation + t * 14f);
            killRaysImage.color = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - raysT) * 0.85f);

            // Onda: anillo que crece rapido.
            float ringT = Mathf.Clamp01(t / 0.7f);
            killRing.localScale = Vector3.one * Mathf.Lerp(0.15f, 3.2f, 1f - Mathf.Pow(1f - ringT, 2f));
            killRingImage.color = new Color(1f, 1f, 1f, (1f - ringT) * 0.9f);

            // Viñeta: oscurece los bordes durante la camara lenta.
            float vignette = t < 0.12f ? t / 0.12f : t < KillSlowEnd ? 1f :
                1f - (t - KillSlowEnd) / (KillRecoverEnd - KillSlowEnd);
            killVignette.color = new Color(0f, 0f, 0f, Mathf.Clamp01(vignette) * 0.62f);
        }

        private void EndKillCam(bool restoreTime)
        {
            killCamActive = false;
            if (restoreTime && killCamOwnsTime && Mathf.Abs(Time.timeScale - killCamLastScale) < 0.001f)
            {
                Time.timeScale = 1f;
            }

            killCamOwnsTime = false;
            RestoreMusicPitch();
            if (killCamRoot != null)
            {
                killCamRoot.gameObject.SetActive(false);
            }
        }

        private void SetKillTimeScale(float scale)
        {
            Time.timeScale = scale;
            killCamLastScale = scale;
        }

        private void ClearKillCam()
        {
            if (killCamActive)
            {
                EndKillCam(true);
            }
        }

        // ---- Musica grave (AudioSource por reflexion: el modulo de audio no se puede referenciar en net472) ----

        private static bool ResolveAudioReflection()
        {
            if (audioReflectionFailed)
            {
                return false;
            }

            if (audioSourceType == null)
            {
                audioSourceType = Type.GetType("UnityEngine.AudioSource, UnityEngine.AudioModule");
                if (audioSourceType != null)
                {
                    audioPitchProperty = audioSourceType.GetProperty("pitch");
                    audioGroupProperty = audioSourceType.GetProperty("outputAudioMixerGroup");
                    audioPlayingProperty = audioSourceType.GetProperty("isPlaying");
                }

                if (audioSourceType == null || audioPitchProperty == null)
                {
                    audioReflectionFailed = true;
                    return false;
                }
            }

            return true;
        }

        // Busca las fuentes de MUSICA que suenan ahora (su grupo o su mezclador se llaman "Music",
        // o cuelgan de un objeto de musica). Los efectos del mod y de la interfaz no se tocan.
        private void CaptureMusicSources()
        {
            RestoreMusicPitch();
            if (!ResolveAudioReflection())
            {
                return;
            }

            try
            {
                UnityEngine.Object[] sources = UnityEngine.Object.FindObjectsByType(audioSourceType, FindObjectsSortMode.None);
                UIManager ui = UIManager.instance;
                for (int i = 0; i < sources.Length; i++)
                {
                    Component source = sources[i] as Component;
                    if (source == null || (ui != null && ui.uiAudioPlayer != null &&
                        source.transform.IsChildOf(ui.uiAudioPlayer.transform)))
                    {
                        continue;
                    }

                    if (audioPlayingProperty != null && !(bool)audioPlayingProperty.GetValue(source, null))
                    {
                        continue;
                    }

                    if (!IsMusicSource(source))
                    {
                        continue;
                    }

                    killPitched.Add(new PitchedSource
                    {
                        Source = source,
                        OriginalPitch = (float)audioPitchProperty.GetValue(source, null)
                    });
                }
            }
            catch (Exception exception)
            {
                audioReflectionFailed = true;
                killPitched.Clear();
                RpgMod.LogWarning("No se pudo bajar el tono de la musica en la camara lenta: " + exception.Message);
            }

            if (!musicSourcesLogged)
            {
                musicSourcesLogged = true;
                RpgMod.LogInfo("Camara lenta: " + killPitched.Count + " fuentes de musica sonando para bajar de tono.");
            }
        }

        private static bool IsMusicSource(Component source)
        {
            if (audioGroupProperty != null)
            {
                UnityEngine.Object group = audioGroupProperty.GetValue(source, null) as UnityEngine.Object;
                if (group != null)
                {
                    if (group.name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }

                    PropertyInfo mixerProperty = group.GetType().GetProperty("audioMixer");
                    UnityEngine.Object mixer = mixerProperty != null ? mixerProperty.GetValue(group, null) as UnityEngine.Object : null;
                    if (mixer != null && mixer.name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }

            for (Transform node = source.transform; node != null; node = node.parent)
            {
                if (node.name.IndexOf("Music", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
            }

            return false;
        }

        private void ApplyMusicPitch(float factor)
        {
            for (int i = killPitched.Count - 1; i >= 0; i--)
            {
                PitchedSource entry = killPitched[i];
                if (entry.Source == null)
                {
                    killPitched.RemoveAt(i);
                    continue;
                }

                try
                {
                    audioPitchProperty.SetValue(entry.Source, entry.OriginalPitch * factor, null);
                }
                catch (Exception)
                {
                    killPitched.RemoveAt(i);
                }
            }
        }

        private void RestoreMusicPitch()
        {
            ApplyMusicPitch(1f);
            killPitched.Clear();
        }

        private static void ShakeCamera(string eventName)
        {
            try
            {
                GameCameras cameras = GameCameras.instance;
                if (cameras != null && cameras.cameraShakeFSM != null)
                {
                    cameras.cameraShakeFSM.SendEvent(eventName);
                }
            }
            catch (Exception)
            {
            }
        }

        private void CreateKillCamUi()
        {
            killCamRoot = CreateRect("HollowKnightRPG Kill Cam", feedbackRoot, Vector2.zero, Vector2.one);

            killVignette = CreateDecorativeImage(killCamRoot, "Vignette", Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0f));
            killVignette.sprite = VignetteSprite();

            killRays = CreateRect("Rays", killCamRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            killRays.sizeDelta = new Vector2(2160f, 2160f);
            killRaysImage = killRays.gameObject.AddComponent<Image>();
            killRaysImage.sprite = RaysSprite();
            killRaysImage.raycastTarget = false;

            killRing = CreateRect("Ring", killCamRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            killRing.sizeDelta = new Vector2(260f, 260f);
            killRingImage = killRing.gameObject.AddComponent<Image>();
            killRingImage.sprite = RingSprite();
            killRingImage.raycastTarget = false;

            killFlash = CreateDecorativeImage(killCamRoot, "Flash", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f));
            killFlash.sprite = SolidSprite();
            killCamRoot.gameObject.SetActive(false);
        }

        // ---- Texturas procedurales ----

        private static Sprite RaysSprite()
        {
            if (raysSprite != null)
            {
                return raysSprite;
            }

            // Mismos 28 rayos de siempre, pero a 1024 px, con bordes suavizados segun su ancho real en pixeles
            // y con mipmaps (nitido al crecer, sin parpadeo cuando es pequeño).
            const int size = 1024;
            const int rays = 28;
            Color32[] pixels = new Color32[size * size];
            float[] widths = new float[rays];
            float[] lengths = new float[rays];
            uint seed = 99173u;
            for (int i = 0; i < rays; i++)
            {
                seed = seed * 1664525u + 1013904223u;
                widths[i] = 0.25f + ((seed >> 8) & 255) / 255f * 0.55f;
                seed = seed * 1664525u + 1013904223u;
                lengths[i] = 0.55f + ((seed >> 8) & 255) / 255f * 0.45f;
            }

            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / half - 1f;
                    float dy = (y + 0.5f) / half - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    if (r >= 1f)
                    {
                        continue;
                    }

                    float angle = (Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 1f) % 1f;
                    float sector = angle * rays;
                    int index = Mathf.FloorToInt(sector) % rays;
                    float across = Mathf.Abs(sector - Mathf.Floor(sector) - 0.5f) * 2f; // 0 en el centro del rayo
                    float width = widths[index] * Mathf.Lerp(1f, 0.25f, r);           // se afilan hacia fuera
                    // Un pixel, medido en "across": el ancho del sector en pixeles a esta distancia.
                    float sectorPixels = Mathf.Max(1f, 2f * Mathf.PI * r * half / rays);
                    float edge = 1.4f / sectorPixels;
                    float ray = Mathf.Clamp01((width - across) / Mathf.Max(edge, width * 0.35f));
                    float radial = Mathf.Clamp01((r - 0.08f) / 0.12f) * Mathf.Clamp01((lengths[index] - r) / 0.25f);
                    float alpha = ray * radial;
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.name = "HollowKnightRPG KillCam Rays";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            raysSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            return raysSprite;
        }

        private static Sprite RingSprite()
        {
            if (ringSprite != null)
            {
                return ringSprite;
            }

            const int size = 256;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float edge = Mathf.Clamp01(1f - Mathf.Abs(r - 0.86f) / 0.07f);
                    float inner = Mathf.Clamp01(1f - Mathf.Abs(r - 0.8f) / 0.2f) * 0.25f;
                    pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Max(edge * edge, inner) * (r < 1f ? 1f : 0f));
                }
            }

            ringSprite = MakeSprite(pixels, size);
            return ringSprite;
        }

        private static Sprite VignetteSprite()
        {
            if (vignetteSprite != null)
            {
                return vignetteSprite;
            }

            const int size = 128;
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx * 0.8f + dy * dy * 1.1f);
                    float a = Mathf.Clamp01((r - 0.45f) / 0.65f);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
                }
            }

            vignetteSprite = MakeSprite(pixels, size);
            return vignetteSprite;
        }

        private static Sprite MakeSprite(Color[] pixels, int size)
        {
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        // Golpe final cinematico: impacto sordo, "braam" grave (tono rico en armonicos que se oscurece),
        // caida sub-grave y una cola larga y oscura. Sin brillos metalicos.
        private static object CreateKillCamClip(Type clipType)
        {
            const int rate = 44100;
            const float length = 2.8f;
            int samples = Mathf.RoundToInt(rate * length);
            float[] dry = new float[samples];
            uint noise = 1357911u;
            float impactLow = 0f;
            float braamLow = 0f;
            float braamLow2 = 0f;
            float braamPhase = 0f;
            float subPhase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                noise = noise * 1664525u + 1013904223u;
                float white = ((noise >> 9) / 8388608f) - 1f;

                // Impacto sordo: ruido con paso bajo, muy corto.
                impactLow += 0.25f * (white - impactLow);
                float impact = impactLow * Mathf.Exp(-t * 45f) * 2.2f;

                // Braam: diente de sierra a 55 Hz con filtro que se cierra (se oscurece) y decae largo.
                braamPhase += 55f / rate;
                if (braamPhase >= 1f)
                {
                    braamPhase -= 1f;
                }

                float saw = braamPhase * 2f - 1f;
                float cutoff = Mathf.Lerp(1400f, 140f, Mathf.Clamp01(t / 1.6f));
                float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / rate);
                braamLow += a * (saw - braamLow);
                braamLow2 += a * (braamLow - braamLow2);
                float braam = braamLow2 * Mathf.Clamp01(t / 0.02f) * Mathf.Exp(-t * 1.3f) * 0.75f;

                // Caida sub-grave.
                subPhase += 2f * Mathf.PI * Mathf.Lerp(75f, 28f, Mathf.Clamp01(t / 0.7f)) / rate;
                float sub = Mathf.Sin(subPhase) * Mathf.Clamp01(t / 0.004f) * Mathf.Exp(-t * 2.2f) * 0.9f;

                dry[i] = impact + braam + sub;
            }

            // Cola oscura: varios ecos difusos con paso bajo.
            float[] data = new float[samples];
            int[] echoes =
            {
                Mathf.RoundToInt(rate * 0.073f), Mathf.RoundToInt(rate * 0.131f), Mathf.RoundToInt(rate * 0.197f),
                Mathf.RoundToInt(rate * 0.283f), Mathf.RoundToInt(rate * 0.41f)
            };
            float[] gains = { 0.32f, 0.26f, 0.2f, 0.14f, 0.09f };
            float tailLow = 0f;
            for (int i = 0; i < samples; i++)
            {
                float wet = 0f;
                for (int e = 0; e < echoes.Length; e++)
                {
                    if (i >= echoes[e])
                    {
                        wet += dry[i - echoes[e]] * gains[e];
                    }
                }

                tailLow += 0.12f * (wet - tailLow);
                float fade = Mathf.Clamp01((length - i / (float)rate) / 0.4f);
                data[i] = (float)Math.Tanh((dry[i] + tailLow) * 1.25f) * 0.9f * fade;
            }

            return CreateClip(clipType, "HollowKnightRPG Kill Cam", data, rate);
        }
    }
}
