using UnityEngine;

namespace HollowKnightRPG
{
    // Aviso en la esquina al sentarse en un banco: como abrir las estadisticas sin entrar al inventario.
    // Muestra la tecla segun lo ultimo que se uso: mando (L3) o teclado (F6).
    public sealed partial class RpgMenu
    {
        private UiLabel benchHint;
        private CanvasGroup benchHintGroup;
        private bool usingController;

        private void UpdateInputDevice()
        {
            for (int button = 0; button < 20; button++)
            {
                if (Input.GetKeyDown(KeyCode.JoystickButton0 + button))
                {
                    usingController = true;
                    return;
                }
            }

            if (Input.anyKeyDown)
            {
                usingController = false;
            }
        }

        private string StatsKeyName
        {
            get { return usingController ? "L3" : "F6"; }
        }

        private string StatsHintText()
        {
            string hint = Loc.T("MENÚ RPG   ", "RPG MENU   ") + StatsKeyName;
            if (RpgMod.SaveData != null && RpgMod.SaveData.StatPoints > 0)
            {
                hint += "   +" + RpgMod.SaveData.StatPoints + Loc.T(" PUNTOS", " POINTS");
            }

            return hint;
        }

        private void UpdateBenchHint()
        {
            UpdateInputDevice();
            GameManager gameManager = GameManager.instance;
            bool show = RpgMod.SaveData != null && HeroController.instance != null && gameManager != null &&
                gameManager.gameState == GlobalEnums.GameState.PLAYING && !gameManager.IsGamePaused() &&
                !statsPageOpen && !inventoryMenuOpen && RpgMod.IsSittingAtBench();
            if (!show && benchHint == null)
            {
                return;
            }

            if (benchHint == null)
            {
                if (feedbackRoot == null)
                {
                    CreateFeedbackCanvas();
                }

                GameObject holder = new GameObject("Bench Stats Hint", typeof(RectTransform), typeof(CanvasGroup));
                holder.transform.SetParent(feedbackRoot, false);
                RectTransform rect = holder.GetComponent<RectTransform>();
                rect.anchorMin = new Vector2(0.55f, 0.012f);
                rect.anchorMax = new Vector2(0.985f, 0.06f);
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                benchHintGroup = holder.GetComponent<CanvasGroup>();
                benchHintGroup.alpha = 0f;
                benchHintGroup.interactable = false;
                benchHintGroup.blocksRaycasts = false;
                benchHint = CreateAnchoredLabel(
                    rect, "Text", "", Vector2.zero, Vector2.one, Mathf.Clamp(nativeFontSize * 0.7f, 22f, 28f),
                    TextAnchor.MiddleRight, LabelFont.Heading);
                benchHint.color = new Color(0.96f, 0.93f, 0.84f, 1f);
                benchHint.AddShadow();
            }

            if (show)
            {
                string text = StatsHintText();
                if (benchHint.text != text)
                {
                    benchHint.text = text;
                }
            }

            // Aparece y se va suavemente (0,25 s); con puntos por gastar late un poco.
            float target = show ? 1f : 0f;
            benchHintGroup.alpha = Mathf.MoveTowards(benchHintGroup.alpha, target, Time.unscaledDeltaTime / 0.25f);
            if (show && RpgMod.SaveData.StatPoints > 0)
            {
                float pulse = 0.82f + 0.18f * Mathf.Sin(Time.unscaledTime * 3f);
                benchHint.color = new Color(1f, 0.86f * pulse + 0.1f, 0.52f + 0.3f * pulse, 1f);
            }
            else
            {
                benchHint.color = new Color(0.96f, 0.93f, 0.84f, 1f);
            }

            benchHintGroup.gameObject.SetActive(benchHintGroup.alpha > 0.001f || show);
        }
    }
}
