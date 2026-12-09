using UnityEngine;

using UnityEngine.UI;

namespace HollowKnightRPG
{
    // 0.1.60: en el menu de inicio del juego, la version del mod en la esquina inferior derecha ("RPG versión X").
    public sealed partial class RpgMenu
    {
        private Canvas versionCanvas;
        private UiLabel versionLabel;
        private float versionTitleSince = -1f;

        private void UpdateVersionLabel()
        {
            bool onTitle = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == "Menu_Title";
            if (!onTitle)
            {
                versionTitleSince = -1f;
                if (versionCanvas != null && versionCanvas.gameObject.activeSelf)
                {
                    versionCanvas.gameObject.SetActive(false);
                }

                return;
            }

            if (versionTitleSince < 0f)
            {
                versionTitleSince = Time.unscaledTime;
            }

            // Se espera a que esten las fuentes del juego (o 4 s) para que use la misma letra que el menu.
            if (versionCanvas == null)
            {
                if (GameFonts.Get(LabelFont.Heading) == null && Time.unscaledTime - versionTitleSince < 4f)
                {
                    return;
                }

                CreateVersionLabel();
            }

            if (!versionCanvas.gameObject.activeSelf)
            {
                versionCanvas.gameObject.SetActive(true);
            }

            // Aparece suave al entrar al menu.
            float alpha = Mathf.Clamp01((Time.unscaledTime - versionTitleSince - 0.5f) / 1.2f);
            versionLabel.color = new Color(0.86f, 0.86f, 0.86f, 0.75f * alpha);
            versionLabel.text = Loc.T("RPG  versión ", "RPG  version ") + RpgMod.PluginVersion;   // 0.1.93: sigue el idioma del juego
        }

        private void CreateVersionLabel()
        {
            GameObject canvasObject = new GameObject(
                "HollowKnightRPG Version",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            versionCanvas = canvasObject.GetComponent<Canvas>();
            versionCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            versionCanvas.sortingOrder = 31000;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            CanvasGroup group = canvasObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            RectTransform root = canvasObject.GetComponent<RectTransform>();
            versionLabel = CreateLabel(root, "Version", Loc.T("RPG  versión ", "RPG  version ") + RpgMod.PluginVersion, 26f,
                TextAnchor.LowerRight, LabelFont.Heading);
            RectTransform rect = versionLabel.rectTransform;
            rect.anchorMin = new Vector2(1f, 0f);
            rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.sizeDelta = new Vector2(600f, 48f);
            rect.anchoredPosition = new Vector2(-40f, 30f);
            versionLabel.color = new Color(0.86f, 0.86f, 0.86f, 0f);
        }
    }
}
