using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // 0.1.5: contador de combo a la derecha de la pantalla: rombo con el numero de golpes y "COMBO" al lado,
    // linea del margen que queda y cinco rombos pequeños con el tramo (cada 10 golpes). 0.1.6: sin texto del bono.
    public sealed partial class RpgMenu
    {
        private const int ComboMinShown = 3;

        private static readonly Color[] ComboTierColors =
        {
            new Color(0.96f, 0.93f, 0.84f, 1f),   // sin tramo
            new Color(1f, 0.93f, 0.72f, 1f),
            new Color(1f, 0.86f, 0.52f, 1f),
            new Color(1f, 0.74f, 0.42f, 1f),
            new Color(1f, 0.6f, 0.36f, 1f),
            new Color(1f, 0.47f, 0.32f, 1f)       // tramo maximo (50 golpes)
        };

        private RectTransform comboRoot;
        private CanvasGroup comboGroup;
        private RectTransform comboDiamond;
        private Image comboRing;
        private Image comboGlow;
        private Image comboFlash;
        private UiLabel comboNumber;
        private UiLabel comboWord;
        private RectTransform comboTimer;
        private Image comboTimerFill;
        private readonly Image[] comboPips = new Image[RpgMod.ComboMaxTier];

        private int comboShownCount;
        private int comboShownTier;
        private float comboHitTime = -100f;
        private float comboTierUpTime = -100f;
        private float comboEndTime = -100f;
        private bool comboEnding;
        private bool comboBroken;
        private float comboAlpha;

        internal static void OnComboHit(int count, int tier, bool tierUp)
        {
            if (instance == null)
            {
                return;
            }

            if (instance.comboEnding && count < ComboMinShown && instance.comboGroup != null)
            {
                // Empieza un combo nuevo mientras el anterior se iba: el anterior desaparece al instante.
                instance.comboAlpha = 0f;
                instance.comboGroup.alpha = 0f;
            }

            instance.comboShownCount = count;
            instance.comboShownTier = tier;
            instance.comboEnding = false;
            instance.comboBroken = false;
            instance.comboHitTime = Time.unscaledTime;
            if (tierUp)
            {
                instance.comboTierUpTime = Time.unscaledTime;
            }
        }

        internal static void OnComboEnd(int count, bool broken)
        {
            if (instance == null || instance.comboEnding)
            {
                return;
            }

            instance.comboEnding = true;
            instance.comboBroken = broken;
            instance.comboEndTime = Time.unscaledTime;
        }

        private void UpdateCombo()
        {
            if (feedbackRoot == null || !RpgMod.CombosEnabled)
            {
                return;
            }

            float now = Time.unscaledTime;
            bool active = comboShownCount >= ComboMinShown && (!comboEnding || now - comboEndTime < 0.55f);
            bool allowed = HealthBarsAllowed();
            // 0.1.6: aparece de golpe en el tercer golpe y con uno o dos golpes nunca se ve (antes se fundia y
            // con 1-2 golpes justo despues de otro combo se veia a medias, como si llegara tarde).
            if (comboEnding)
            {
                float fade = allowed ? Mathf.Clamp01(1f - (now - comboEndTime - 0.2f) / 0.35f) : 0f;
                comboAlpha = Mathf.Min(comboAlpha, fade);
            }
            else
            {
                comboAlpha = active && allowed ? 1f : 0f;
            }
            if (comboRoot == null)
            {
                if (comboAlpha <= 0f)
                {
                    return;
                }

                CreateComboDisplay();
            }

            comboGroup.alpha = comboAlpha;
            if (comboAlpha <= 0f)
            {
                if (comboEnding)
                {
                    comboShownCount = 0;
                }

                return;
            }

            int tier = comboShownTier;
            Color tierColor = ComboTierColors[Mathf.Clamp(tier, 0, ComboTierColors.Length - 1)];
            Color numberColor = comboBroken ? new Color(0.92f, 0.45f, 0.42f, 1f) : tierColor;
            string countText = comboShownCount.ToString();
            comboNumber.text = countText;
            // 0.1.8: con 3 cifras o mas el numero se encoge para quedar centrado dentro del rombo.
            float digitScale = countText.Length <= 2 ? 1f : countText.Length == 3 ? 0.76f : countText.Length == 4 ? 0.6f : 0.5f;
            comboNumber.rectTransform.localScale = Vector3.one * digitScale;
            comboNumber.color = numberColor;
            comboRing.color = numberColor;
            comboWord.color = comboBroken ? new Color(0.92f, 0.45f, 0.42f, 1f) : new Color(0.96f, 0.93f, 0.84f, 1f);

            // Golpe: el rombo da un saltito. Nuevo tramo: destello y brillo grande.
            float pop = Mathf.Clamp01(1f - (now - comboHitTime) / 0.16f);
            float tierUp = Mathf.Clamp01(1f - (now - comboTierUpTime) / 0.6f);
            comboDiamond.localScale = Vector3.one * (1f + 0.18f * pop * pop + 0.25f * tierUp * tierUp);
            comboFlash.color = new Color(1f, 1f, 1f, 0.85f * tierUp);
            float pulse = tier >= RpgMod.ComboMaxTier ? 0.5f + 0.5f * Mathf.Sin(now * 6f) : 0f;
            comboGlow.color = new Color(tierColor.r, tierColor.g, tierColor.b, 0.12f + 0.07f * tier + 0.35f * tierUp + 0.12f * pulse);
            comboGlow.rectTransform.localScale = Vector3.one * (1f + 0.5f * tierUp);

            // Al cortarse por un golpe recibido, el contador tiembla; al terminar solo, se desliza a la derecha.
            Vector2 offset = Vector2.zero;
            if (comboEnding)
            {
                float t = now - comboEndTime;
                offset = comboBroken
                    ? new Vector2(Mathf.Sin(t * 70f) * 9f * Mathf.Clamp01(1f - t / 0.4f), 0f)
                    : new Vector2(40f * Mathf.Clamp01((t - 0.2f) / 0.35f), 0f);
            }

            comboRoot.anchoredPosition = ComboHome + offset;

            float left = comboEnding ? 0f : RpgMod.ComboTimeLeft01;
            comboTimerFill.rectTransform.anchorMax = new Vector2(left, 1f);
            comboTimerFill.color = new Color(tierColor.r, tierColor.g, tierColor.b, 0.9f);

            int intoTier = comboShownCount % RpgMod.ComboHitsPerTier;
            for (int i = 0; i < comboPips.Length; i++)
            {
                bool lit = i < tier;
                bool next = i == tier && tier < RpgMod.ComboMaxTier;
                comboPips[i].color = lit
                    ? ComboTierColors[i + 1]
                    : next ? new Color(1f, 1f, 1f, 0.2f + 0.45f * intoTier / (float)RpgMod.ComboHitsPerTier)
                    : new Color(1f, 1f, 1f, 0.16f);
            }
        }

        private static readonly Vector2 ComboHome = new Vector2(-70f, 170f);

        private void CreateComboDisplay()
        {
            GameObject holder = new GameObject("HollowKnightRPG Combo", typeof(RectTransform), typeof(CanvasGroup));
            holder.transform.SetParent(feedbackRoot, false);
            comboRoot = holder.GetComponent<RectTransform>();
            comboRoot.anchorMin = new Vector2(1f, 0.5f);
            comboRoot.anchorMax = new Vector2(1f, 0.5f);
            comboRoot.pivot = new Vector2(1f, 0.5f);
            comboRoot.sizeDelta = new Vector2(380f, 120f);
            comboRoot.anchoredPosition = ComboHome;
            comboGroup = holder.GetComponent<CanvasGroup>();
            comboGroup.alpha = 0f;
            comboGroup.interactable = false;
            comboGroup.blocksRaycasts = false;

            // Sombra suave detras de todo para que se lea sobre fondos claros.
            Image shade = CreateDecorativeImage(comboRoot, "Shade", new Vector2(0.12f, -0.15f), new Vector2(1.05f, 1.15f), new Color(0f, 0f, 0f, 0.4f));
            shade.sprite = GlowSprite();

            // Rombo con el numero, a la derecha.
            const float size = 96f;
            comboDiamond = CreateRect("Diamond", comboRoot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            comboDiamond.sizeDelta = new Vector2(size, size);
            comboDiamond.anchoredPosition = new Vector2(-size * 0.5f, 0f);
            comboGlow = CreateDecorativeImage(comboDiamond, "Glow", new Vector2(-0.6f, -0.6f), new Vector2(1.6f, 1.6f), new Color(1f, 1f, 1f, 0.1f));
            comboGlow.sprite = GlowSprite();
            Image fill = CreateDecorativeImage(comboDiamond, "Fill", Vector2.zero, Vector2.one, new Color(0.02f, 0.02f, 0.025f, 0.92f));
            fill.sprite = IconFactory.Get(IconKind.DiamondFill);
            fill.preserveAspect = true;
            comboRing = CreateDecorativeImage(comboDiamond, "Ring", Vector2.zero, Vector2.one, ComboTierColors[0]);
            comboRing.sprite = IconFactory.Get(IconKind.DiamondRing);
            comboRing.preserveAspect = true;
            comboFlash = CreateDecorativeImage(comboDiamond, "Flash", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0f));
            comboFlash.sprite = IconFactory.Get(IconKind.DiamondFill);
            comboFlash.preserveAspect = true;
            comboNumber = CreateAnchoredLabel(comboDiamond, "Count", "0", Vector2.zero, Vector2.one, 36f, TextAnchor.MiddleCenter, LabelFont.Heading);
            comboNumber.rectTransform.offsetMin = new Vector2(-40f, -16f);
            comboNumber.rectTransform.offsetMax = new Vector2(40f, 16f);
            comboNumber.CenterByGeometry();
            comboNumber.AddShadow();

            // "COMBO" a la izquierda del rombo, con la linea del margen y los tramos debajo.
            float textRight = -size - 14f;
            comboWord = Localize(CreateLabel(comboRoot, "Word", string.Empty, 30f, TextAnchor.MiddleRight, LabelFont.Heading), "COMBO", "COMBO");   // 1.0.5: traducido
            comboWord.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            comboWord.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            comboWord.rectTransform.pivot = new Vector2(1f, 0.5f);
            comboWord.rectTransform.sizeDelta = new Vector2(240f, 40f);
            comboWord.rectTransform.anchoredPosition = new Vector2(textRight, 16f);
            comboWord.AddShadow();

            comboTimer = CreateRect("Timer", comboRoot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
            comboTimer.pivot = new Vector2(1f, 0.5f);
            comboTimer.sizeDelta = new Vector2(150f, 3f);
            comboTimer.anchoredPosition = new Vector2(textRight, -6f);
            Image track = CreateDecorativeImage(comboTimer, "Track", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.2f));
            track.sprite = SolidSprite();
            comboTimerFill = CreateDecorativeImage(comboTimer, "Fill", Vector2.zero, Vector2.one, Color.white);
            comboTimerFill.sprite = SolidSprite();
            comboTimerFill.rectTransform.pivot = new Vector2(0f, 0.5f);

            // Cinco rombos pequeños: un tramo cada 10 golpes (alineados a la derecha, bajo la linea).
            for (int i = 0; i < comboPips.Length; i++)
            {
                RectTransform pip = CreateRect("Tier " + (i + 1), comboRoot, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f));
                pip.sizeDelta = new Vector2(13f, 13f);
                pip.anchoredPosition = new Vector2(textRight - 6.5f - (comboPips.Length - 1 - i) * 17f, -20f);
                Image image = pip.gameObject.AddComponent<Image>();
                image.sprite = IconFactory.Get(IconKind.DiamondFill);
                image.preserveAspect = true;
                image.raycastTarget = false;
                comboPips[i] = image;
            }
        }
    }
}
