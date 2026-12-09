using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Avisos durante el juego con el estilo de los titulos de zona de Hollow Knight:
    // ornamento arriba, texto en mayusculas, numero grande y ornamento abajo.
    public sealed partial class RpgMenu
    {
        private UiLabel pointPlusLabel;
        private int pointToastCount;
        private UiLabel pointSubLabel;
        private Image levelGlow;
        private static object errorClip;
        private static bool errorSoundFailed;

        private void CreateLevelToast(int level, int levels)
        {
            if (feedbackRoot == null)
            {
                return;
            }

            PlayGeneratedClip(UIManager.instance, ref levelUpClip, CreateLevelUpClip, 0.5f);

            if (levelToastRoot == null)
            {
                GameObject toastObject = new GameObject("Level Up Title", typeof(RectTransform), typeof(CanvasGroup));
                toastObject.transform.SetParent(feedbackRoot, false);
                levelToastRoot = toastObject.GetComponent<RectTransform>();
                levelToastRoot.anchorMin = new Vector2(0.5f, 0.74f);
                levelToastRoot.anchorMax = new Vector2(0.5f, 0.74f);
                levelToastRoot.pivot = new Vector2(0.5f, 0.5f);
                levelToastRoot.sizeDelta = new Vector2(1060f, 330f);
                levelToastGroup = toastObject.GetComponent<CanvasGroup>();
                levelToastGroup.interactable = false;
                levelToastGroup.blocksRaycasts = false;

                levelGlow = CreateDecorativeImage(
                    levelToastRoot, "Glow", new Vector2(0.15f, 0.04f), new Vector2(0.85f, 0.96f), new Color(1f, 1f, 1f, 0.06f));
                levelGlow.sprite = GlowSprite();

                Image top = CreateOrnamentImage(levelToastRoot, "Top Ornament", new Vector2(0.3f, 0.8f), new Vector2(0.7f, 0.98f), false);
                top.color = new Color(0.96f, 0.96f, 0.96f, 0.95f);

                levelToast = CreateLabel(
                    levelToastRoot, "Caption", "", Mathf.Clamp(nativeFontSize * 1.15f, 37f, 46f),
                    TextAnchor.MiddleCenter, LabelFont.Heading);
                levelToast.rectTransform.anchorMin = new Vector2(0.05f, 0.62f);
                levelToast.rectTransform.anchorMax = new Vector2(0.95f, 0.8f);
                levelToast.rectTransform.offsetMin = Vector2.zero;
                levelToast.rectTransform.offsetMax = Vector2.zero;
                levelToast.color = new Color(0.94f, 0.92f, 0.86f, 1f);
                AddTextShadow(levelToast);

                levelNumberLabel = CreateLabel(
                    levelToastRoot, "Number", "", Mathf.Clamp(nativeFontSize * 3.6f, 112f, 130f),
                    TextAnchor.MiddleCenter, LabelFont.Heading);
                levelNumberLabel.rectTransform.anchorMin = new Vector2(0.3f, 0.19f);
                levelNumberLabel.rectTransform.anchorMax = new Vector2(0.7f, 0.65f);
                levelNumberLabel.rectTransform.offsetMin = Vector2.zero;
                levelNumberLabel.rectTransform.offsetMax = Vector2.zero;
                levelNumberLabel.color = Color.white;
                AddTextShadow(levelNumberLabel);

                Image bottom = CreateOrnamentImage(levelToastRoot, "Bottom Ornament", new Vector2(0.36f, 0.04f), new Vector2(0.64f, 0.17f), true);
                bottom.color = new Color(0.96f, 0.96f, 0.96f, 0.85f);

                levelToastRoot.gameObject.SetActive(false);
            }

            levelToast.text = levels > 1 ? Loc.T("NUEVOS NIVELES", "NEW LEVELS") : Loc.T("NUEVO NIVEL", "LEVEL UP");
            levelNumberLabel.text = level.ToString();
            // Los puntos salen aparte, en el aviso de la esquina, con el mismo tamano de texto de antes.
            ShowPointToast(levels);

            levelToastRoot.gameObject.SetActive(true);
            levelToastStarted = Time.unscaledTime;
            levelToastExpires = levelToastStarted + 3.2f;
            levelToastTargetPosition = Vector2.zero;
            levelToastRoot.anchoredPosition = levelToastTargetPosition + new Vector2(0f, -28f);
            levelToastRoot.localScale = Vector3.one * 0.82f;
            levelToastGroup.alpha = 0f;
        }

        // Aviso de la esquina: siempre "+N punto(s) de estadística", venga de subir de nivel o de un jefe.
        // Si llega otro punto mientras sigue en pantalla, se suman en el mismo aviso.
        private int pointToastAscension;

        private void ShowPointToast(int points, bool ascension = false)
        {
            if (points <= 0)
            {
                return;
            }

            if (feedbackRoot == null)
            {
                CreateFeedbackCanvas();
            }

            if (pointToastRoot == null)
            {
                CreatePointToast();
            }

            bool stillVisible = pointToastRoot.gameObject.activeSelf && Time.unscaledTime < pointToastExpires;
            pointToastCount = stillVisible ? pointToastCount + points : points;
            pointToastAscension = (stillVisible ? pointToastAscension : 0) + (ascension ? 1 : 0);
            pointToast.text = pointToastCount == 1
                ? Loc.T("+1 punto de estadística", "+1 stat point")
                : "+" + pointToastCount + Loc.T(" puntos de estadística", " stat points");
            pointPlusLabel.text = "+" + pointToastCount;

            ProgressionData data = RpgMod.SaveData;
            bool atCap = data != null && data.AtLevelCap;
            string sub = pointToastAscension > 0
                ? "+" + pointToastAscension + (pointToastAscension == 1 ? Loc.T(" punto de ascenso", " ascension point") : Loc.T(" puntos de ascenso", " ascension points"))
                : atCap ? Loc.T("Tope alcanzado, asciende en un banco", "Level cap reached, ascend at a bench") : string.Empty;
            bool twoLines = sub.Length > 0;
            pointSubLabel.text = sub;
            pointSubLabel.color = pointToastAscension > 0 ? new Color(1f, 0.86f, 0.52f, 1f) : new Color(0.86f, 0.84f, 0.8f, 0.9f);
            pointToast.rectTransform.anchorMin = new Vector2(0.02f, twoLines ? 0.48f : 0.2f);
            pointToast.rectTransform.anchorMax = new Vector2(0.81f, twoLines ? 0.92f : 0.8f);

            pointToastRoot.gameObject.SetActive(true);
            pointToastStarted = Time.unscaledTime;
            pointToastExpires = pointToastStarted + 3.4f;
            pointToastTargetPosition = Vector2.zero;
            if (!stillVisible)
            {
                pointToastRoot.anchoredPosition = pointToastTargetPosition + new Vector2(36f, 0f);
                pointToastRoot.localScale = Vector3.one * 0.94f;
                pointToastGroup.alpha = 0f;
            }
        }

        // Aviso pequeno abajo a la derecha: rombo con un punto, titulo y linea que se desvanece.
        private void CreatePointToast()
        {
            GameObject toastObject = new GameObject("Stat Point Notice", typeof(RectTransform), typeof(CanvasGroup));
            toastObject.transform.SetParent(feedbackRoot, false);
            pointToastRoot = toastObject.GetComponent<RectTransform>();
            pointToastRoot.anchorMin = new Vector2(0.97f, 0.06f);
            pointToastRoot.anchorMax = new Vector2(0.97f, 0.06f);
            pointToastRoot.pivot = new Vector2(1f, 0f);
            pointToastRoot.sizeDelta = new Vector2(560f, 110f);
            pointToastGroup = toastObject.GetComponent<CanvasGroup>();
            pointToastGroup.interactable = false;
            pointToastGroup.blocksRaycasts = false;

            Image glow = CreateDecorativeImage(pointToastRoot, "Glow", new Vector2(0.05f, 0f), new Vector2(1.05f, 1f), new Color(0f, 0f, 0f, 0.55f));
            glow.sprite = GlowSprite();

            // Rombo cuadrado de 72 px con su centro fijo, asi el "+N" queda justo en medio.
            RectTransform badge = CreateRect("Badge", pointToastRoot, new Vector2(0.91f, 0.5f), new Vector2(0.91f, 0.5f));
            badge.sizeDelta = new Vector2(72f, 72f);
            Image badgeFill = CreateDecorativeImage(badge, "Fill", Vector2.zero, Vector2.one, new Color(0.02f, 0.02f, 0.025f, 0.95f));
            badgeFill.sprite = IconFactory.Get(IconKind.DiamondFill);
            badgeFill.preserveAspect = true;
            Image ring = CreateDecorativeImage(badge, "Ring", Vector2.zero, Vector2.one, new Color(1f, 0.9f, 0.66f, 1f));
            ring.sprite = IconFactory.Get(IconKind.DiamondRing);
            ring.preserveAspect = true;
            pointPlusLabel = CreateAnchoredLabel(badge, "Plus", "+1", Vector2.zero, Vector2.one, 24f, TextAnchor.MiddleCenter, LabelFont.Heading);
            // Centrado por la forma de las letras (como el nivel de las barras) y sin partirse en dos lineas.
            pointPlusLabel.rectTransform.offsetMin = new Vector2(-30f, -10f);
            pointPlusLabel.rectTransform.offsetMax = new Vector2(30f, 10f);
            pointPlusLabel.CenterByGeometry();
            pointPlusLabel.color = new Color(0.98f, 0.96f, 0.9f, 1f);

            pointToast = CreateLabel(
                pointToastRoot, "Title", "", Mathf.Clamp(nativeFontSize * 0.8f, 25f, 30f),
                TextAnchor.MiddleRight);
            pointToast.rectTransform.anchorMin = new Vector2(0.02f, 0.5f);
            pointToast.rectTransform.anchorMax = new Vector2(0.81f, 0.92f);
            pointToast.rectTransform.offsetMin = Vector2.zero;
            pointToast.rectTransform.offsetMax = Vector2.zero;
            pointToast.color = new Color(1f, 0.9f, 0.66f, 1f);
            AddTextShadow(pointToast);

            pointSubLabel = CreateLabel(
                pointToastRoot, "Subtitle", "", Mathf.Clamp(nativeFontSize * 0.6f, 19f, 22f),
                TextAnchor.UpperRight);
            pointSubLabel.rectTransform.anchorMin = new Vector2(0.02f, 0.06f);
            pointSubLabel.rectTransform.anchorMax = new Vector2(0.81f, 0.44f);
            pointSubLabel.rectTransform.offsetMin = Vector2.zero;
            pointSubLabel.rectTransform.offsetMax = Vector2.zero;
            pointSubLabel.color = new Color(0.86f, 0.84f, 0.8f, 0.9f);
            AddTextShadow(pointSubLabel);
            toastObject.SetActive(false);
        }

        private static object criticalClip;
        private static object levelUpClip;

        // Subida de nivel, al estilo cinematico del juego: un soplo grave que crece (ruido filtrado que se abre)
        // y se resuelve en un acorde calido y profundo con un golpe suave y un aire tenue. Sin campanas.
        private static object CreateLevelUpClip(Type clipType)
        {
            const int rate = 44100;
            const float length = 2.2f;
            const float hit = 0.42f;
            int samples = Mathf.RoundToInt(rate * length);
            float[] dry = new float[samples];
            uint noise = 271828u;
            float swellLow = 0f;
            float swellBand = 0f;
            float airLow = 0f;
            float pinkState = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                noise = noise * 1664525u + 1013904223u;
                float white = ((noise >> 9) / 8388608f) - 1f;
                pinkState = pinkState * 0.97f + white * 0.03f;
                float pink = pinkState * 6f;

                // 1) Soplo que crece hasta el golpe.
                float swell = 0f;
                if (t < hit)
                {
                    float k = t / hit;
                    float cutoff = Mathf.Lerp(250f, 2600f, k * k);
                    float f = 2f * Mathf.Sin(Mathf.PI * cutoff / rate);
                    swellLow += f * swellBand;
                    float high = white - swellLow - 1.1f * swellBand;
                    swellBand += f * high;
                    swell = swellLow * k * k * k * 0.55f;
                }

                // 2) Acorde grave y calido (La, Mi, La) con un leve desafinado.
                float pad = 0f;
                if (t >= hit)
                {
                    float local = t - hit;
                    float envelope = Mathf.Clamp01(local / 0.025f) * Mathf.Exp(-local * 1.9f);
                    float[] freqs = { 110f, 164.81f, 220f, 330f };
                    float[] gains = { 0.5f, 0.32f, 0.26f, 0.08f };
                    for (int n = 0; n < freqs.Length; n++)
                    {
                        float phase = 2f * Mathf.PI * freqs[n] * local;
                        pad += (Mathf.Sin(phase) + Mathf.Sin(phase * 1.004f)) * 0.5f * gains[n];
                    }

                    pad *= envelope * 0.55f;
                }

                // 3) Golpe suave de graves.
                float thump = 0f;
                if (t >= hit)
                {
                    float local = t - hit;
                    thump = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(90f, 50f, Mathf.Clamp01(local / 0.15f)) * local) *
                        Mathf.Exp(-local * 9f) * 0.6f;
                }

                // 4) Aire tenue que se apaga.
                float air = 0f;
                if (t >= hit)
                {
                    float local = t - hit;
                    airLow += 0.08f * (pink - airLow);
                    air = (pink - airLow) * Mathf.Exp(-local * 3.5f) * 0.12f;
                }

                dry[i] = swell + pad + thump + air;
            }

            float[] data = new float[samples];
            int[] echoes = { Mathf.RoundToInt(rate * 0.11f), Mathf.RoundToInt(rate * 0.23f) };
            float[] echoGains = { 0.25f, 0.12f };
            for (int i = 0; i < samples; i++)
            {
                float sample = dry[i];
                for (int e = 0; e < echoes.Length; e++)
                {
                    if (i >= echoes[e])
                    {
                        sample += dry[i - echoes[e]] * echoGains[e];
                    }
                }

                float fade = Mathf.Clamp01((length - i / (float)rate) / 0.3f);
                data[i] = (float)Math.Tanh(sample * 1.2f) * 0.85f * fade;
            }

            return CreateClip(clipType, "HollowKnightRPG Level Up", data, rate);
        }
        private static float nextCriticalSound;

        // Sonido de error: un golpe sordo y corto, distinto del de confirmar.
        // Se reproduce por la misma fuente de audio de la interfaz del juego, asi respeta su volumen.
        // El modulo de audio de Unity 6 no se puede referenciar desde net472 (error CS1705), por eso
        // AudioClip y AudioSource se usan por reflexion. Si algo falla, simplemente no suena.
        private static void PlayErrorSound(UIManager manager)
        {
            PlayGeneratedClip(manager, ref errorClip, CreateErrorClip, 0.6f);
        }

        // Golpe critico: impacto fuerte encima del sonido normal del golpe.
        internal static void PlayCriticalSound()
        {
            float now = Time.unscaledTime;
            if (now < nextCriticalSound)
            {
                return;
            }

            nextCriticalSound = now + 0.07f;
            PlayGeneratedClip(UIManager.instance, ref criticalClip, CreateCriticalClip, 0.9f);
        }

        private static object glassClip;

        // 0.0.99: cristal rompiendose (candado de los hitos).
        internal static void PlayGlassBreakSound()
        {
            PlayGeneratedClip(UIManager.instance, ref glassClip, CreateGlassClip, 0.8f);
        }

        // 0.1.31: cristal rompiendose, cinematico: impacto grave con cola larga, golpe medio, estallido de cristal
        // (ruido agudo denso), unos 70 trozos repartidos en casi un segundo, grietas al inicio, una resonancia
        // metalica grave y una reverberacion oscura (filtros peine). Sin campanas.
        private static object CreateGlassClip(Type clipType)
        {
            const int rate = 44100;
            const float length = 2.4f;
            int samples = Mathf.RoundToInt(rate * length);
            float[] dry = new float[samples];
            System.Random random = new System.Random(3);
            float[] white = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                white[i] = (float)(random.NextDouble() * 2.0 - 1.0);
            }

            // 1) Impacto grave: seno de 90 a 32 Hz con cola larga.
            double phase = 0.0;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                phase += 2.0 * Math.PI * (32f + 58f * Mathf.Exp(-t * 6f)) / rate;
                dry[i] += (float)Math.Sin(phase) * Mathf.Exp(-t * 2.2f) * Mathf.Clamp01(t / 0.003f);
            }

            // Golpe medio: ruido paso bajo muy corto.
            float low = 0f;
            int thumpEnd = Mathf.Min(samples, Mathf.RoundToInt(rate * 0.3f));
            for (int i = 0; i < thumpEnd; i++)
            {
                low += 0.045f * (white[i] - low);
                dry[i] += low * Mathf.Exp(-(i / (float)rate) * 18f) * 5f;
            }

            // 2) Estallido de cristal: ruido paso alto denso.
            float high = 0f;
            float lastWhite = 0f;
            int hissEnd = Mathf.Min(samples, Mathf.RoundToInt(rate * 1.2f));
            for (int i = 0; i < hissEnd; i++)
            {
                float t = i / (float)rate;
                high = 0.97f * (high + white[i] - lastWhite);
                lastWhite = white[i];
                float env = Mathf.Clamp01(t / 0.001f) * (Mathf.Exp(-t * 9f) * 0.9f + Mathf.Exp(-t * 2.5f) * 0.12f);
                dry[i] += high * env * 0.55f;
            }

            // 3) Trozos: tonos agudos inarmonicos repartidos en 0,85 s.
            for (int k = 0; k < 70; k++)
            {
                float start = Mathf.Pow((float)random.NextDouble(), 2.2f) * 0.85f;
                float freq = 1800f + (float)random.NextDouble() * 7500f;
                float amp = (0.05f + (float)random.NextDouble() * 0.12f) * Mathf.Exp(-start * 2.2f);
                float decay = 25f + (float)random.NextDouble() * 60f;
                int begin = Mathf.RoundToInt(start * rate);
                int end = Mathf.Min(samples, begin + Mathf.RoundToInt(rate * 0.18f));
                for (int i = begin; i < end; i++)
                {
                    float t = (i - begin) / (float)rate;
                    float tone = Mathf.Sin(2f * Mathf.PI * freq * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * freq * 2.71f * t) +
                        0.25f * Mathf.Sin(2f * Mathf.PI * freq * 5.4f * t);
                    dry[i] += tone * Mathf.Clamp01(t / 0.0005f) * Mathf.Exp(-t * decay) * amp;
                }
            }

            // 4) Grietas: chasquidos secos en los primeros 60 ms.
            for (int k = 0; k < 10; k++)
            {
                int begin = Mathf.RoundToInt((float)random.NextDouble() * 0.06f * rate);
                int end = Mathf.Min(samples, begin + Mathf.RoundToInt(rate * 0.015f));
                for (int i = begin; i < end; i++)
                {
                    float t = (i - begin) / (float)rate;
                    dry[i] += (float)(random.NextDouble() * 2.0 - 1.0) * Mathf.Exp(-t * 300f) * 0.6f;
                }
            }

            // 5) Resonancia metalica grave.
            float[] bodyFreq = { 55f, 166.1f, 255.2f };
            float[] bodyAmp = { 0.25f, 0.08f, 0.05f };
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 2.8f) * Mathf.Clamp01(t / 0.01f);
                for (int b = 0; b < bodyFreq.Length; b++)
                {
                    dry[i] += Mathf.Sin(2f * Mathf.PI * bodyFreq[b] * t) * env * bodyAmp[b];
                }
            }

            // Reverberacion: cuatro filtros peine en paralelo y un paso bajo para oscurecerla.
            float[] wet = new float[samples];
            float[] combDelay = { 0.0297f, 0.0371f, 0.0411f, 0.0437f };
            float[] combGain = { 0.78f, 0.76f, 0.74f, 0.72f };
            float[] comb = new float[samples];
            for (int c = 0; c < combDelay.Length; c++)
            {
                int delay = Mathf.RoundToInt(combDelay[c] * rate);
                for (int i = 0; i < samples; i++)
                {
                    comb[i] = dry[i] * 0.25f + (i >= delay ? combGain[c] * comb[i - delay] : 0f);
                    wet[i] += comb[i];
                }
            }

            float[] data = new float[samples];
            float dark = 0f;
            for (int i = 0; i < samples; i++)
            {
                dark += 0.35f * (wet[i] - dark);
                data[i] = (float)Math.Tanh((dry[i] + dark * 0.55f) * 1.15f) * 0.92f;
            }

            return CreateClip(clipType, "HollowKnightRPG Shatter", data, rate);
        }

        private static void PlayGeneratedClip(UIManager manager, ref object clip, Func<Type, object> factory, float volume)
        {
            if (errorSoundFailed || manager == null || manager.uiAudioPlayer == null)
            {
                return;
            }

            try
            {
                Type clipType = Type.GetType("UnityEngine.AudioClip, UnityEngine.AudioModule");
                Type sourceType = Type.GetType("UnityEngine.AudioSource, UnityEngine.AudioModule");
                if (clipType == null || sourceType == null)
                {
                    throw new InvalidOperationException("No se encontro el modulo de audio de Unity.");
                }

                Component source = manager.uiAudioPlayer.GetComponent(sourceType);
                if (source == null)
                {
                    source = manager.uiAudioPlayer.GetComponentInChildren(sourceType);
                }

                if (source == null)
                {
                    return;
                }

                if (clip == null)
                {
                    clip = factory(clipType);
                }

                MethodInfo playOneShot = sourceType.GetMethod("PlayOneShot", new[] { clipType, typeof(float) });
                playOneShot.Invoke(source, new object[] { clip, volume });
            }
            catch (Exception exception)
            {
                errorSoundFailed = true;
                RpgMod.LogWarning("No se pudieron reproducir los sonidos del mod; se omitiran. " + exception.Message);
            }
        }

        // Golpe critico con mucho impacto, en capas:
        //  1) chasquido seco de ataque (el "crack" del aguijon al conectar),
        //  2) tajo: ruido filtrado que baja de agudo a medio,
        //  3) crujido medio saturado (cuerpo del golpe),
        //  4) golpe sub-grave largo que cae de 120 a 38 Hz (el "boom" que se siente),
        //  5) pequeno eco a los 60 ms.
        // Todo pasa por una saturacion suave para que suene fuerte sin distorsionar.
        private static object CreateCriticalClip(Type clipType)
        {
            const int rate = 44100;
            const float length = 0.42f;
            int samples = Mathf.RoundToInt(rate * length);
            float[] dry = new float[samples];
            uint noise = 424242u;
            float low = 0f;
            float band = 0f;
            float crunchLow = 0f;
            float boomPhase = 0f;
            float bodyPhase = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                noise = noise * 1664525u + 1013904223u;
                float white = ((noise >> 9) / 8388608f) - 1f;

                float crack = white * Mathf.Exp(-t * 650f) * 1.1f;

                float cutoff = Mathf.Lerp(6500f, 1200f, Mathf.Clamp01(t / 0.1f));
                float f = 2f * Mathf.Sin(Mathf.PI * cutoff / rate);
                low += f * band;
                float high = white - low - 0.8f * band;
                band += f * high;
                float slash = band * Mathf.Clamp01(t / 0.002f) * Mathf.Exp(-t * 30f) * 1.0f;

                crunchLow += 0.18f * (white - crunchLow);
                bodyPhase += 2f * Mathf.PI * Mathf.Lerp(420f, 180f, Mathf.Clamp01(t / 0.06f)) / rate;
                float crunch = (float)Math.Tanh((crunchLow * 3f + Mathf.Sin(bodyPhase) * 0.8f) * 2.2f) *
                    Mathf.Exp(-t * 34f) * 0.55f;

                float boomPitch = Mathf.Lerp(120f, 38f, Mathf.Clamp01(t / 0.16f));
                boomPhase += 2f * Mathf.PI * boomPitch / rate;
                float boom = Mathf.Sin(boomPhase) * Mathf.Clamp01(t / 0.003f) * Mathf.Exp(-t * 9f) * 1.15f;

                dry[i] = crack + slash + crunch + boom;
            }

            float[] data = new float[samples];
            int echo = Mathf.RoundToInt(rate * 0.06f);
            for (int i = 0; i < samples; i++)
            {
                float sample = dry[i] + (i >= echo ? dry[i - echo] * 0.22f : 0f);
                data[i] = (float)Math.Tanh(sample * 1.4f) * 0.92f;
            }

            return CreateClip(clipType, "HollowKnightRPG Critical", data, rate);
        }

        private static object CreateClip(Type clipType, string name, float[] data, int rate)
        {
            MethodInfo create = clipType.GetMethod(
                "Create", new[] { typeof(string), typeof(int), typeof(int), typeof(int), typeof(bool) });
            object clip = create.Invoke(null, new object[] { name, data.Length, 1, rate, false });
            MethodInfo setData = clipType.GetMethod("SetData", new[] { typeof(float[]), typeof(int) });
            setData.Invoke(clip, new object[] { data, 0 });
            return clip;
        }

        private static object CreateErrorClip(Type clipType)
        {
            const int rate = 44100;
            int samples = Mathf.RoundToInt(rate * 0.16f);
            float[] data = new float[samples];
            float phase = 0f;
            uint noise = 22222u;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float frequency = Mathf.Lerp(170f, 95f, t / 0.16f);
                phase += frequency * 2f * Mathf.PI / rate;
                noise = noise * 1664525u + 1013904223u;
                float white = ((noise >> 9) / 8388608f) - 1f;
                float envelope = Mathf.Exp(-t * 32f);
                float click = Mathf.Exp(-t * 400f) * white * 0.35f;
                data[i] = (Mathf.Sin(phase) * 0.7f + Mathf.Sin(phase * 2f) * 0.15f) * envelope + click;
            }

            MethodInfo create = clipType.GetMethod(
                "Create", new[] { typeof(string), typeof(int), typeof(int), typeof(int), typeof(bool) });
            object clip = create.Invoke(null, new object[] { "HollowKnightRPG Error", samples, 1, rate, false });
            MethodInfo setData = clipType.GetMethod("SetData", new[] { typeof(float[]), typeof(int) });
            setData.Invoke(clip, new object[] { data, 0 });
            return clip;
        }
    }
}
