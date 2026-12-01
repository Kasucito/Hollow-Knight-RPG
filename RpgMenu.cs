using System.Collections;
using System.Collections.Generic;
using GlobalEnums;
using TMProOld;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HKRPG
{
    public sealed class RpgMenu : MonoBehaviour
    {
        private const KeyCode ToggleKey = KeyCode.F6;
        private static readonly StatKind[] StatKinds =
        {
            StatKind.Power,
            StatKind.Speed,
            StatKind.Vitality,
            StatKind.Arcana
        };
        private static readonly string[] StatNames = { "FUERZA", "RITMO", "VITALIDAD", "ARCANO" };
        private static readonly string[] StatDescriptions =
        {
            "DANO DE AGUJA Y RETROCESO CAUSADO",
            "VELOCIDAD DE ATAQUE",
            "REGENERACION, CONCENTRACION Y RESISTENCIA AL RETROCESO",
            "DANO DE HECHIZOS Y CONSUMO DE ALMA"
        };

        private static RpgMenu instance;
        private static Sprite solidSprite;

        private readonly List<FloatingToast> experienceToasts = new List<FloatingToast>();
        private bool statsPageOpen;
        private bool restoreMenuInputPending;
        private bool pauseInputLockedByStatsMenu;
        private bool navigationLockedByStatsMenu;
        private bool previousPauseAllowed;
        private bool previousNavigationEvents;
        private GameObject previousSelectedObject;
        private bool submitArmed = true;
        private int lastActivatedFrame = -1;
        private int selectedStatIndex;
        private RectTransform statsRoot;
        private RectTransform statsPanel;
        private TextMeshProUGUI levelLabel;
        private TextMeshProUGUI experienceLabel;
        private TextMeshProUGUI pointsLabel;
        private TextMeshProUGUI benchNotice;
        private TextMeshProUGUI[] statLabels;
        private TextMeshProUGUI[] statDescriptions;
        private Button[] statButtons;
        private Image[] statButtonImages;
        private TextMeshProUGUI ascensionLabel;
        private Button ascensionButton;
        private RectTransform experienceFill;
        private Canvas feedbackCanvas;
        private RectTransform feedbackRoot;
        private TextMeshProUGUI levelToast;
        private CanvasGroup levelToastGroup;
        private Color levelToastColor;
        private Vector2 levelToastTargetPosition;
        private float levelToastStarted;
        private float levelToastExpires;
        private TMP_FontAsset gameFont;
        private float nativeFontSize = 32f;
        private FontStyles nativeFontStyle = FontStyles.Normal;

        private void Awake()
        {
            instance = this;
            CreateFeedbackCanvas();
        }

        private void Update()
        {
            bool togglePressed = Input.GetKeyDown(ToggleKey) ||
                Input.GetKeyDown(KeyCode.JoystickButton8);
            if (togglePressed)
            {
                if (statsPageOpen)
                {
                    SetStatsPageOpen(false);
                }
                else if (GameManager.instance != null &&
                    GameManager.instance.gameState == GameState.PAUSED &&
                    RpgMod.IsInventoryMenuOpen)
                {
                    SetStatsPageOpen(true);
                }
            }

            if (statsPageOpen)
            {
                HandleStatsMenuInput();
                RefreshStatsPage();
            }

            UpdateFeedback();
        }

        internal static bool IsStatsPageOpen
        {
            get
            {
                return instance != null &&
                    (instance.statsPageOpen || instance.restoreMenuInputPending);
            }
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
        }

        private void HandleStatsMenuInput()
        {
            HeroActions actions = InputHandler.Instance != null
                ? InputHandler.Instance.inputActions
                : null;
            bool cancel = actions != null && actions.menuCancel != null && actions.menuCancel.WasPressed;
            if (cancel || Input.GetKeyDown(KeyCode.Escape))
            {
                SetStatsPageOpen(false);
                return;
            }

            bool moveUp = Input.GetKeyDown(KeyCode.UpArrow) ||
                (actions != null && actions.up != null && actions.up.WasPressed);
            bool moveDown = Input.GetKeyDown(KeyCode.DownArrow) ||
                (actions != null && actions.down != null && actions.down.WasPressed);
            if (moveUp)
            {
                selectedStatIndex =
                    (selectedStatIndex + StatKinds.Length) % (StatKinds.Length + 1);
                RefreshStatsPage();
            }
            else if (moveDown)
            {
                selectedStatIndex =
                    (selectedStatIndex + 1) % (StatKinds.Length + 1);
                RefreshStatsPage();
            }

            bool submit = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) ||
                (actions != null && actions.menuSubmit != null && actions.menuSubmit.WasPressed);
            if (!submit)
            {
                submitArmed = true;
            }
            else if (submitArmed)
            {
                ActivateSelectedOption();
                submitArmed = false;
            }
        }

        internal static void ShowEnemyExperiencePopup(Vector3 worldPosition, int amount)
        {
            if (instance != null && amount > 0)
            {
                instance.CreateExperienceToast(worldPosition, amount);
            }
        }

        internal static void ShowLevelUp(int level, int levelsGained, int ascensionsGained)
        {
            if (instance == null || levelsGained <= 0)
            {
                return;
            }

            instance.CreateLevelToast(level, levelsGained, ascensionsGained);
        }

        internal void Close()
        {
            if (statsPageOpen)
            {
                SetStatsPageOpen(false);
            }
            if (restoreMenuInputPending)
            {
                StopAllCoroutines();
                RestorePauseMenuInput();
                restoreMenuInputPending = false;
            }
            if (statsRoot != null)
            {
                Destroy(statsRoot.gameObject);
                statsRoot = null;
            }
            if (feedbackCanvas != null)
            {
                Destroy(feedbackCanvas.gameObject);
                feedbackCanvas = null;
                feedbackRoot = null;
            }
        }

        private void BuildStatsUi()
        {
            if (statsRoot != null)
            {
                return;
            }

            gameFont = TMP_FontAsset.defaultFontAsset;
            nativeFontSize = 32f;
            nativeFontStyle = FontStyles.Normal;
            Canvas canvas = CreateStatsCanvas();
            if (canvas == null)
            {
                return;
            }

            GameObject rootObject = new GameObject(
                "HKRPG Statistics Overlay",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            rootObject.transform.SetParent(canvas.transform, false);
            statsRoot = rootObject.GetComponent<RectTransform>();
            statsRoot.anchorMin = Vector2.zero;
            statsRoot.anchorMax = Vector2.one;
            statsRoot.offsetMin = Vector2.zero;
            statsRoot.offsetMax = Vector2.zero;
            Image dimmer = rootObject.GetComponent<Image>();
            dimmer.sprite = SolidSprite();
            dimmer.color = new Color(0f, 0f, 0f, 0.65f);
            dimmer.raycastTarget = true;

            CreateStatsPanel();
            statsRoot.gameObject.SetActive(false);
            RefreshStatsPage();
        }

        private Canvas CreateStatsCanvas()
        {
            GameObject canvasObject = new GameObject(
                "HKRPG Statistics Canvas",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(GraphicRaycaster));
            canvasObject.transform.SetParent(transform, false);

            Canvas canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;
            canvas.overrideSorting = true;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        private void CreateStatsPanel()
        {
            GameObject panelObject = new GameObject(
                "HKRPG Statistics Page",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            panelObject.transform.SetParent(statsRoot, false);
            statsPanel = panelObject.GetComponent<RectTransform>();
            statsPanel.anchorMin = new Vector2(0.15f, 0.10f);
            statsPanel.anchorMax = new Vector2(0.85f, 0.90f);
            statsPanel.offsetMin = Vector2.zero;
            statsPanel.offsetMax = Vector2.zero;
            Image panelImage = panelObject.GetComponent<Image>();
            panelImage.sprite = SolidSprite();
            panelImage.color = new Color(0.018f, 0.024f, 0.038f, 0.98f);
            panelImage.raycastTarget = true;
            Outline panelOutline = panelObject.AddComponent<Outline>();
            panelOutline.effectColor = new Color(0.62f, 0.49f, 0.28f, 0.9f);
            panelOutline.effectDistance = new Vector2(2f, -2f);
            panelOutline.useGraphicAlpha = false;
            panelObject.SetActive(true);

            float headingSize = Mathf.Clamp(nativeFontSize * 1.25f, 44f, 56f);
            float bodySize = Mathf.Clamp(nativeFontSize * 0.78f, 27f, 34f);
            TextMeshProUGUI heading = CreateAnchoredLabel(
                statsPanel, "Heading", "ESTADISTICAS", new Vector2(0.04f, 0.89f),
                new Vector2(0.96f, 0.98f), headingSize, TextAlignmentOptions.Center);
            heading.fontStyle = FontStyles.Bold;
            heading.characterSpacing = 2f;
            heading.color = new Color(0.96f, 0.93f, 0.84f, 1f);

            levelLabel = CreateAnchoredLabel(
                statsPanel, "Level", "", new Vector2(0.05f, 0.80f),
                new Vector2(0.45f, 0.87f), bodySize, TextAlignmentOptions.MidlineLeft);
            experienceLabel = CreateAnchoredLabel(
                statsPanel, "Experience", "", new Vector2(0.48f, 0.80f),
                new Vector2(0.95f, 0.87f), bodySize, TextAlignmentOptions.MidlineRight);

            RectTransform expBarRect = CreateRect(
                "Experience Bar", statsPanel, new Vector2(0.05f, 0.75f), new Vector2(0.95f, 0.78f));
            Image expBar = expBarRect.gameObject.AddComponent<Image>();
            expBar.sprite = SolidSprite();
            expBar.color = new Color(0.22f, 0.24f, 0.28f, 0.85f);
            expBar.raycastTarget = false;
            RectTransform fillRect = CreateRect(
                "Experience Fill", expBarRect, Vector2.zero, Vector2.one);
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = SolidSprite();
            fill.color = new Color(0.86f, 0.68f, 0.36f, 1f);
            fill.raycastTarget = false;
            experienceFill = fillRect;

            pointsLabel = CreateAnchoredLabel(
                statsPanel, "Points", "", new Vector2(0.05f, 0.68f),
                new Vector2(0.95f, 0.74f), bodySize * 0.86f, TextAlignmentOptions.MidlineLeft);
            benchNotice = CreateAnchoredLabel(
                statsPanel, "Bench Notice", "", new Vector2(0.05f, 0.63f),
                new Vector2(0.95f, 0.68f), bodySize * 0.72f, TextAlignmentOptions.MidlineLeft);

            statButtons = new Button[StatKinds.Length];
            statButtonImages = new Image[StatKinds.Length];
            statLabels = new TextMeshProUGUI[StatKinds.Length];
            statDescriptions = new TextMeshProUGUI[StatKinds.Length];
            for (int i = 0; i < StatKinds.Length; i++)
            {
                float top = 0.60f - i * 0.105f;
                RectTransform row = CreateRect(
                    "Stat " + StatNames[i],
                    statsPanel,
                    new Vector2(0.035f, top - 0.09f),
                    new Vector2(0.965f, top));
                Image image = row.gameObject.AddComponent<Image>();
                image.sprite = SolidSprite();
                image.color = new Color(0.055f, 0.071f, 0.098f, 0.76f);

                Button button = row.gameObject.AddComponent<Button>();
                ConfigureButton(button, image);
                StatKind stat = StatKinds[i];
                button.onClick.AddListener(delegate { RpgMod.SpendStatPoint(stat); });
                statButtons[i] = button;
                statButtonImages[i] = image;

                statLabels[i] = CreateAnchoredLabel(
                    row, "Value", "", new Vector2(0.025f, 0.43f),
                    new Vector2(0.975f, 0.98f), bodySize, TextAlignmentOptions.MidlineLeft);
                statDescriptions[i] = CreateAnchoredLabel(
                    row, "Description", "", new Vector2(0.04f, 0.04f),
                    new Vector2(0.975f, 0.46f), bodySize * 0.62f, TextAlignmentOptions.MidlineLeft);
            }

            RectTransform ascendRect = CreateRect(
                "Ascension Option", statsPanel, new Vector2(0.035f, 0.075f), new Vector2(0.965f, 0.15f));
            Image ascendImage = ascendRect.gameObject.AddComponent<Image>();
            ascendImage.sprite = SolidSprite();
            ascendImage.color = new Color(0.055f, 0.071f, 0.098f, 0.76f);
            ascensionButton = ascendRect.gameObject.AddComponent<Button>();
            ConfigureButton(ascensionButton, ascendImage);
            ascensionButton.onClick.AddListener(delegate { RpgMod.SpendAscensionPoint(); });
            ascensionLabel = CreateAnchoredLabel(
                ascendRect, "Description", "", new Vector2(0.025f, 0.06f),
                new Vector2(0.975f, 0.94f), bodySize * 0.82f, TextAlignmentOptions.MidlineLeft);

            TextMeshProUGUI controls = CreateAnchoredLabel(
                statsPanel, "Controls", "L3 / F6: CERRAR     ARRIBA / ABAJO: ELEGIR     A: ASIGNAR",
                new Vector2(0.04f, 0.015f), new Vector2(0.96f, 0.065f),
                Mathf.Clamp(bodySize * 0.56f, 18f, 23f), TextAlignmentOptions.Center);
            RefreshStatsPage();
        }

        private void CreateFeedbackCanvas()
        {
            GameObject canvasObject = new GameObject(
                "HKRPG Feedback",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            feedbackCanvas = canvasObject.GetComponent<Canvas>();
            feedbackCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            feedbackCanvas.sortingOrder = 32000;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            CanvasGroup group = canvasObject.GetComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;

            feedbackRoot = canvasObject.GetComponent<RectTransform>();
            feedbackRoot.anchorMin = Vector2.zero;
            feedbackRoot.anchorMax = Vector2.one;
            feedbackRoot.offsetMin = Vector2.zero;
            feedbackRoot.offsetMax = Vector2.zero;
        }

        private void CreateExperienceToast(Vector3 worldPosition, int amount)
        {
            if (feedbackRoot == null)
            {
                return;
            }

            Camera camera = Camera.main;
            if (camera == null)
            {
                Camera[] cameras = Camera.allCameras;
                for (int i = 0; i < cameras.Length; i++)
                {
                    if (cameras[i] != null && cameras[i].enabled && cameras[i].gameObject.activeInHierarchy)
                    {
                        camera = cameras[i];
                        break;
                    }
                }
            }
            if (camera == null)
            {
                return;
            }

            Vector3 screenPoint = camera.WorldToScreenPoint(worldPosition + Vector3.up * 0.75f);
            if (screenPoint.z <= 0f)
            {
                return;
            }

            Vector2 localPosition;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                feedbackRoot,
                screenPoint,
                null,
                out localPosition))
            {
                return;
            }

            TextMeshProUGUI label = CreateLabel(
                feedbackRoot, "Enemy EXP", "+" + amount + " EXP",
                Mathf.Clamp(nativeFontSize * 0.62f, 22f, 38f),
                TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(260f, 56f);
            label.rectTransform.anchoredPosition = localPosition;
            label.fontStyle = FontStyles.Bold;
            label.color = Color.white;

            experienceToasts.Add(new FloatingToast
            {
                Label = label,
                StartPosition = label.rectTransform.anchoredPosition,
                StartTime = Time.unscaledTime,
                Duration = 0.78f
            });
        }

        private void CreateLevelToast(int level, int levels, int ascensions)
        {
            if (feedbackRoot == null)
            {
                return;
            }

            if (levelToast == null)
            {
                levelToast = CreateLabel(
                    feedbackRoot, "Level Up", "", Mathf.Clamp(nativeFontSize * 0.98f, 36f, 54f),
                    TextAlignmentOptions.Center);
                levelToast.rectTransform.anchorMin = new Vector2(0.5f, 0.84f);
                levelToast.rectTransform.anchorMax = new Vector2(0.5f, 0.84f);
                levelToast.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                levelToast.rectTransform.sizeDelta = new Vector2(900f, 140f);
                levelToast.fontStyle = nativeFontStyle;
                levelToastGroup = levelToast.gameObject.AddComponent<CanvasGroup>();
            }

            string message = "NIVEL " + level;
            if (levels > 1)
            {
                message += "  +" + levels + " NIVELES";
            }
            message += "\n<size=65%>+" + levels + " PUNTO(S) DE ESTADISTICA";
            if (ascensions > 0)
            {
                message += "  |  +" + ascensions + " DE ASCENSION";
            }
            message += "</size>";
            levelToast.text = message;
            levelToastColor = Color.white;
            levelToast.color = levelToastColor;
            levelToast.gameObject.SetActive(true);
            levelToastStarted = Time.unscaledTime;
            levelToastExpires = levelToastStarted + 2.7f;
            levelToastTargetPosition = Vector2.zero;
            levelToast.rectTransform.anchoredPosition =
                levelToastTargetPosition + new Vector2(0f, -22f);
            levelToast.rectTransform.localScale = Vector3.one * 0.88f;
            if (levelToastGroup != null)
            {
                levelToastGroup.alpha = 0f;
            }
        }

        private void UpdateFeedback()
        {
            float now = Time.unscaledTime;
            for (int i = experienceToasts.Count - 1; i >= 0; i--)
            {
                FloatingToast toast = experienceToasts[i];
                if (toast.Label == null)
                {
                    experienceToasts.RemoveAt(i);
                    continue;
                }

                float elapsed = now - toast.StartTime;
                if (elapsed >= toast.Duration)
                {
                    Destroy(toast.Label.gameObject);
                    experienceToasts.RemoveAt(i);
                    continue;
                }

                float fade = Mathf.Clamp01((toast.Duration - elapsed) / 0.24f);
                toast.Label.color = new Color(1f, 1f, 1f, fade);
                toast.Label.rectTransform.anchoredPosition =
                    toast.StartPosition + Vector2.up * (elapsed * 38f);
            }

            if (levelToast != null && levelToast.gameObject.activeSelf)
            {
                float remaining = levelToastExpires - now;
                if (remaining <= 0f)
                {
                    levelToast.gameObject.SetActive(false);
                }
                else
                {
                    float elapsed = now - levelToastStarted;
                    float entrance = Mathf.Clamp01(elapsed / 0.32f);
                    float easedEntrance = 1f - Mathf.Pow(1f - entrance, 3f);
                    float fadeOut = Mathf.Clamp01(remaining / 0.42f);
                    levelToast.rectTransform.anchoredPosition = Vector2.Lerp(
                        levelToastTargetPosition + new Vector2(0f, -22f),
                        levelToastTargetPosition,
                        easedEntrance);
                    levelToast.rectTransform.localScale =
                        Vector3.one * Mathf.Lerp(0.88f, 1f, easedEntrance);
                    if (levelToastGroup != null)
                    {
                        levelToastGroup.alpha = Mathf.Min(easedEntrance, fadeOut);
                    }
                }
            }
        }

        private void SetStatsPageOpen(bool open)
        {
            if (open)
            {
                if (statsPageOpen || GameManager.instance == null ||
                    GameManager.instance.gameState != GameState.PAUSED ||
                    !RpgMod.IsInventoryMenuOpen)
                {
                    return;
                }

                if (statsRoot == null)
                {
                    BuildStatsUi();
                }
                if (statsRoot == null)
                {
                    return;
                }

                statsPageOpen = true;
                InputHandler handler = InputHandler.Instance;
                if (handler != null)
                {
                    previousPauseAllowed = handler.pauseAllowed;
                    handler.PreventPause();
                    pauseInputLockedByStatsMenu = true;
                }

                EventSystem eventSystem = EventSystem.current;
                if (eventSystem != null)
                {
                    previousNavigationEvents = eventSystem.sendNavigationEvents;
                    previousSelectedObject = eventSystem.currentSelectedGameObject;
                    eventSystem.sendNavigationEvents = false;
                    eventSystem.SetSelectedGameObject(null);
                    navigationLockedByStatsMenu = true;
                }

                statsRoot.gameObject.SetActive(true);
                selectedStatIndex = 0;
                submitArmed = true;
            }
            else
            {
                if (!statsPageOpen)
                {
                    return;
                }

                statsPageOpen = false;
                submitArmed = true;
                if (statsRoot != null)
                {
                    statsRoot.gameObject.SetActive(false);
                }
                if (navigationLockedByStatsMenu || pauseInputLockedByStatsMenu)
                {
                    restoreMenuInputPending = true;
                    StartCoroutine(RestorePauseMenuInputAtEndOfFrame());
                }
            }

            RefreshStatsPage();
        }

        private IEnumerator RestorePauseMenuInputAtEndOfFrame()
        {
            yield return new WaitForEndOfFrame();
            RestorePauseMenuInput();
            restoreMenuInputPending = false;
        }

        private void RestorePauseMenuInput()
        {
            if (pauseInputLockedByStatsMenu && InputHandler.Instance != null)
            {
                if (previousPauseAllowed)
                {
                    InputHandler.Instance.AllowPause();
                }
                else
                {
                    InputHandler.Instance.PreventPause();
                }
            }
            pauseInputLockedByStatsMenu = false;

            if (navigationLockedByStatsMenu && EventSystem.current != null)
            {
                EventSystem.current.sendNavigationEvents = previousNavigationEvents;
                if (previousSelectedObject != null && previousSelectedObject.activeInHierarchy)
                {
                    EventSystem.current.SetSelectedGameObject(previousSelectedObject);
                }
            }
            navigationLockedByStatsMenu = false;
            previousSelectedObject = null;
        }

        private void ActivateSelectedOption()
        {
            if (lastActivatedFrame == Time.frameCount)
            {
                return;
            }
            lastActivatedFrame = Time.frameCount;

            if (selectedStatIndex < StatKinds.Length)
            {
                if (RpgMod.IsAtBench())
                {
                    RpgMod.SpendStatPoint(StatKinds[selectedStatIndex]);
                }
            }
            else if (RpgMod.IsAtBench())
            {
                RpgMod.SpendAscensionPoint();
            }
            RefreshStatsPage();
        }

        private void RefreshStatsPage()
        {
            if (statsPanel == null || RpgMod.SaveData == null)
            {
                return;
            }

            levelLabel.text = "NIVEL " + RpgMod.SaveData.Level;
            experienceLabel.text = "EXP  " + RpgMod.SaveData.Experience +
                " / " + RpgMod.SaveData.ExperienceForNextLevel;
            pointsLabel.text = "PUNTOS DE ESTADISTICA: " + RpgMod.SaveData.StatPoints +
                "    ASCENSION: " + RpgMod.SaveData.AscensionPoints +
                "    LIMITE: " + RpgMod.SaveData.StatCap;
            bool atBench = RpgMod.IsAtBench();
            benchNotice.text = atBench
                ? "BANCO: PUEDES ASIGNAR PUNTOS"
                : "SIENTATE EN UN BANCO PARA MODIFICAR TUS ESTADISTICAS";
            benchNotice.color = atBench
                ? new Color(0.82f, 0.69f, 0.43f, 1f)
                : new Color(0.72f, 0.72f, 0.74f, 0.92f);

            float progress = Mathf.Clamp01(
                (float)RpgMod.SaveData.Experience / RpgMod.SaveData.ExperienceForNextLevel);
            if (experienceFill != null)
            {
                experienceFill.anchorMax = new Vector2(progress, 1f);
            }

            for (int i = 0; i < StatKinds.Length; i++)
            {
                int value = RpgMod.SaveData.GetStat(StatKinds[i]);
                statLabels[i].text =
                    (selectedStatIndex == i ? ">  " : "   ") +
                    StatNames[i] + "    " + value + " / " + RpgMod.SaveData.StatCap + "    +1";
                statDescriptions[i].text = StatDescriptions[i];
                statButtons[i].interactable =
                    atBench && RpgMod.SaveData.StatPoints > 0 && value < RpgMod.SaveData.StatCap;
                statButtonImages[i].color = selectedStatIndex == i
                    ? new Color(0.22f, 0.17f, 0.095f, 0.98f)
                    : new Color(0.055f, 0.071f, 0.098f, 0.76f);
            }

            bool canAscend = RpgMod.SaveData.AscensionPoints > 0 &&
                RpgMod.SaveData.StatCap < 999;
            ascensionButton.interactable = atBench && canAscend;
            ascensionLabel.text =
                (selectedStatIndex == StatKinds.Length ? ">  " : "   ") +
                "ASCENDER: +100 AL LIMITE DE ESTADISTICAS";
            Image ascendImage = ascensionButton.targetGraphic as Image;
            if (ascendImage != null)
            {
                ascendImage.color = selectedStatIndex == StatKinds.Length
                    ? new Color(0.22f, 0.17f, 0.095f, 0.98f)
                    : new Color(0.055f, 0.071f, 0.098f, 0.76f);
            }
        }

        private TextMeshProUGUI CreateAnchoredLabel(
            RectTransform parent,
            string name,
            string text,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            TextMeshProUGUI label = CreateLabel(parent, name, text, fontSize, alignment);
            label.rectTransform.anchorMin = anchorMin;
            label.rectTransform.anchorMax = anchorMax;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        private TextMeshProUGUI CreateLabel(
            RectTransform parent,
            string name,
            string text,
            float fontSize,
            TextAlignmentOptions alignment)
        {
            GameObject labelObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            labelObject.transform.SetParent(parent, false);
            TextMeshProUGUI label = labelObject.AddComponent<TextMeshProUGUI>();
            label.font = ResolveGameFont();
            label.fontSize = fontSize;
            label.fontStyle = nativeFontStyle;
            label.color = Color.white;
            label.alignment = alignment;
            label.text = text;
            label.richText = true;
            label.enableWordWrapping = true;
            label.raycastTarget = false;
            return label;
        }

        private static void ConfigureButton(Button button, Image image)
        {
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            Navigation navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
        }

        private static RectTransform CreateRect(
            string name,
            RectTransform parent,
            Vector2 anchorMin,
            Vector2 anchorMax)
        {
            GameObject rectObject = new GameObject(name, typeof(RectTransform));
            rectObject.transform.SetParent(parent, false);
            RectTransform rect = rectObject.GetComponent<RectTransform>();
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            return rect;
        }

        private TMP_FontAsset ResolveGameFont()
        {
            if (gameFont != null)
            {
                return gameFont;
            }

            gameFont = TMP_FontAsset.defaultFontAsset;
            return gameFont;
        }

        private static Sprite SolidSprite()
        {
            if (solidSprite == null)
            {
                solidSprite = Sprite.Create(
                    Texture2D.whiteTexture,
                    new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height),
                    new Vector2(0.5f, 0.5f));
            }
            return solidSprite;
        }

        private sealed class FloatingToast
        {
            internal TextMeshProUGUI Label;
            internal Vector2 StartPosition;
            internal float StartTime;
            internal float Duration;
        }
    }
}
