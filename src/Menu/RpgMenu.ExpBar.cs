using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Barra de experiencia en tiempo real (experimental): aparece abajo en el centro cada vez que ganas EXP,
    // se llena con animacion (dorado = lo recien ganado, blanco = lo que ya se ve lleno), suma la EXP de los
    // enemigos seguidos y, si subes de nivel, se llena, destella y vuelve a empezar. Se va sola a los 3 s.
    public sealed partial class RpgMenu
    {
        private const float ExpBarWidth = 520f;
        private const float ExpBarHeight = 5f;   // 1.0.6: un poco mas gruesa, con extremos redondos
        private const float ExpBarBottom = 26f;
        private const float ExpBarHold = 3f;

        private RectTransform expBarRoot;
        private CanvasGroup expBarGroup;
        private RectTransform expBarFill;
        private RectTransform expBarGain;
        private Image expBarFlash;
        private UiLabel expBarLevel;
        private UiLabel expBarGainLabel;
        private UiLabel expBarNumbers;
        private RectTransform expBarBadge;
        private int expShownLevel = -1;
        private float expShownFraction;
        private int expSessionGain;
        private float expLastGain = -100f;
        private float expGainPop;
        private float expFlashTime = -100f;

        internal static void NotifyExperienceGained(int amount)
        {
            if (instance != null && amount > 0)
            {
                instance.OnExperienceGained(amount);
            }
        }

        private void OnExperienceGained(int amount)
        {
            ProgressionData data = RpgMod.SaveData;
            if (data == null)
            {
                return;
            }

            if (expBarRoot == null)
            {
                CreateExpBar();
            }

            float now = Time.unscaledTime;
            bool wasHidden = expBarGroup.alpha < 0.05f;
            if (wasHidden || expShownLevel < 0)
            {
                // Empieza desde donde estaba antes de esta ganancia.
                expSessionGain = 0;
                if (expShownLevel < 0 || wasHidden)
                {
                    int previousExperience = data.Experience - amount;
                    int level = data.Level;
                    while (previousExperience < 0 && level > 1)
                    {
                        level--;
                        previousExperience += NextLevelCost(level);
                    }

                    expShownLevel = level;
                    expShownFraction = Mathf.Clamp01(Mathf.Max(0, previousExperience) / (float)NextLevelCost(level));
                }
            }

            expSessionGain += amount;
            expLastGain = now;
            expGainPop = 1f;
        }

        private static int NextLevelCost(int level)
        {
            return 150 + (level - 1) * 50;
        }

        private void UpdateExpBar()
        {
            if (expBarRoot == null)
            {
                return;
            }

            ProgressionData data = RpgMod.SaveData;
            float now = Time.unscaledTime;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            bool allowed = data != null && HealthBarsAllowed() && RpgMod.ShowExperienceBar;
            if (!allowed)
            {
                expBarGroup.alpha = 0f;
                expBarRoot.gameObject.SetActive(false);
                return;
            }

            // Objetivo: nivel y fraccion reales. Si el nivel mostrado va por detras, primero se llena hasta el final.
            int targetLevel = data.Level;
            float targetFraction = Mathf.Clamp01(data.Experience / (float)Mathf.Max(1, data.ExperienceForNextLevel));
            if (expShownLevel < 0 || expShownLevel > targetLevel)
            {
                expShownLevel = targetLevel;
                expShownFraction = targetFraction;
            }

            float goal = expShownLevel < targetLevel ? 1f : targetFraction;
            float speed = Mathf.Max(0.35f, Mathf.Abs(goal - expShownFraction) * 3.2f);
            expShownFraction = Mathf.MoveTowards(expShownFraction, goal, speed * delta);
            if (expShownLevel < targetLevel && expShownFraction >= 0.999f)
            {
                expShownLevel++;
                expShownFraction = 0f;
                expFlashTime = now;
            }

            bool animating = Mathf.Abs(expShownFraction - targetFraction) > 0.001f || expShownLevel != targetLevel;
            float sinceGain = now - expLastGain;
            float target = (sinceGain < ExpBarHold || animating) ? 1f : 0f;
            expBarGroup.alpha = Mathf.MoveTowards(expBarGroup.alpha, target, delta / (target > 0f ? 0.2f : 0.45f));
            expBarRoot.gameObject.SetActive(expBarGroup.alpha > 0.001f);
            if (expBarGroup.alpha <= 0.001f)
            {
                return;
            }

            SetBarFraction(expBarFill, expShownFraction);
            SetBarFraction(expBarGain, expShownLevel < targetLevel ? 1f : targetFraction);

            bool atCap = data.Level >= data.LevelCap && data.Level < ProgressionData.MaxLevel;
            expBarLevel.text = expShownLevel.ToString();
            expBarNumbers.text = atCap && expShownLevel == targetLevel
                ? Loc.T("TOPE · ASCIENDE EN UN BANCO", "CAP · ASCEND AT A BENCH")
                : Mathf.RoundToInt(expShownFraction * NextLevelCost(expShownLevel)) + " / " + NextLevelCost(expShownLevel);
            expBarGainLabel.text = "+" + expSessionGain + " EXP";

            // Pequeño salto del "+EXP" con cada enemigo y destello al subir de nivel.
            expGainPop = Mathf.MoveTowards(expGainPop, 0f, delta / 0.25f);
            expBarGainLabel.rectTransform.localScale = Vector3.one * (1f + 0.25f * expGainPop * expGainPop);
            float flash = Mathf.Clamp01(1f - (now - expFlashTime) / 0.45f);
            expBarFlash.color = new Color(1f, 0.95f, 0.8f, flash * 0.9f);
            expBarBadge.localScale = Vector3.one * (1f + 0.35f * flash);
        }

        private void CreateExpBar()
        {
            if (feedbackRoot == null)
            {
                CreateFeedbackCanvas();
            }

            GameObject holder = new GameObject("HollowKnightRPG Experience Bar", typeof(RectTransform), typeof(CanvasGroup));
            holder.transform.SetParent(feedbackRoot, false);
            expBarRoot = holder.GetComponent<RectTransform>();
            expBarRoot.anchorMin = new Vector2(0.5f, 0f);
            expBarRoot.anchorMax = new Vector2(0.5f, 0f);
            expBarRoot.pivot = new Vector2(0.5f, 0f);
            expBarRoot.sizeDelta = new Vector2(ExpBarWidth, 40f);
            expBarRoot.anchoredPosition = new Vector2(0f, ExpBarBottom);
            expBarGroup = holder.GetComponent<CanvasGroup>();
            expBarGroup.alpha = 0f;
            expBarGroup.interactable = false;
            expBarGroup.blocksRaycasts = false;

            RectTransform line = CreateRect("Line", expBarRoot, new Vector2(0f, 0f), new Vector2(1f, 0f));
            line.pivot = new Vector2(0.5f, 0f);
            line.sizeDelta = new Vector2(0f, ExpBarHeight);
            line.anchoredPosition = new Vector2(0f, 6f);
            Image shade = CreateDecorativeImage(line, "Shade", new Vector2(-0.02f, -2f), new Vector2(1.02f, 3f), new Color(0f, 0f, 0f, 0.45f));
            shade.sprite = GlowSprite();
            // 1.0.6: fondo, ganancia y relleno con extremos redondos, como las demas barras.
            Image track = CreateDecorativeImage(line, "Track", Vector2.zero, Vector2.one, new Color(1f, 1f, 1f, 0.16f));
            MakePill(track, ExpBarHeight);
            Image gain = CreateDecorativeImage(line, "Gain", Vector2.zero, Vector2.one, new Color(1f, 0.82f, 0.45f, 1f));
            MakePill(gain, ExpBarHeight);
            expBarGain = gain.rectTransform;
            Image fill = CreateDecorativeImage(line, "Fill", Vector2.zero, Vector2.one, new Color(0.98f, 0.96f, 0.9f, 1f));
            MakePill(fill, ExpBarHeight);
            expBarFill = fill.rectTransform;
            expBarFlash = CreateDecorativeImage(line, "Flash", new Vector2(-0.01f, -1.5f), new Vector2(1.01f, 2.5f), new Color(1f, 1f, 1f, 0f));
            expBarFlash.sprite = GlowSprite();

            // Rombo con el nivel a la izquierda.
            expBarBadge = CreateRect("Badge", expBarRoot, new Vector2(0f, 0f), new Vector2(0f, 0f));
            // 1.0.6: rombo mas grande (antes 34).
            expBarBadge.sizeDelta = new Vector2(48f, 48f);
            expBarBadge.anchoredPosition = new Vector2(-32f, 6f + ExpBarHeight * 0.5f);
            Image badgeBack = CreateDecorativeImage(expBarBadge, "Back", Vector2.zero, Vector2.one, new Color(0f, 0f, 0f, 0.7f));
            badgeBack.sprite = IconFactory.Get(IconKind.DiamondFill);
            badgeBack.preserveAspect = true;
            Image badgeRing = CreateDecorativeImage(expBarBadge, "Ring", Vector2.zero, Vector2.one, new Color(1f, 0.86f, 0.52f, 1f));
            badgeRing.sprite = IconFactory.Get(IconKind.DiamondRing);
            badgeRing.preserveAspect = true;
            expBarLevel = CreateAnchoredLabel(expBarBadge, "Level", "", Vector2.zero, Vector2.one, 22f, TextAnchor.MiddleCenter, LabelFont.Heading);
            expBarLevel.rectTransform.offsetMin = new Vector2(-24f, -12f);
            expBarLevel.rectTransform.offsetMax = new Vector2(24f, 12f);
            expBarLevel.CenterByGeometry();
            expBarLevel.color = new Color(0.98f, 0.96f, 0.9f, 1f);

            expBarGainLabel = CreateAnchoredLabel(expBarRoot, "Gain", "", new Vector2(0f, 0f), new Vector2(0.5f, 0f), 20f,
                TextAnchor.LowerLeft, LabelFont.Heading);
            expBarGainLabel.rectTransform.pivot = new Vector2(0f, 0f);
            expBarGainLabel.rectTransform.sizeDelta = new Vector2(0f, 26f);
            expBarGainLabel.rectTransform.anchoredPosition = new Vector2(4f, 20f);   // 0.0.66: por encima de la linea
            expBarGainLabel.color = new Color(1f, 0.86f, 0.52f, 1f);
            expBarGainLabel.AddShadow();

            expBarNumbers = CreateAnchoredLabel(expBarRoot, "Numbers", "", new Vector2(0.5f, 0f), new Vector2(1f, 0f), 18f,
                TextAnchor.LowerRight);
            expBarNumbers.rectTransform.pivot = new Vector2(1f, 0f);
            expBarNumbers.rectTransform.sizeDelta = new Vector2(0f, 24f);
            expBarNumbers.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            expBarNumbers.color = new Color(0.9f, 0.88f, 0.84f, 0.95f);
            expBarNumbers.AddShadow();
            expBarRoot.gameObject.SetActive(false);
        }

        private void ClearExpBar()
        {
            if (expBarGroup != null)
            {
                expBarGroup.alpha = 0f;
                expBarRoot.gameObject.SetActive(false);
            }

            expShownLevel = -1;
        }
    }
}
