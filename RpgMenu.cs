using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    public sealed class RpgMenu : MonoBehaviour
    {
        private const KeyCode ToggleKey = KeyCode.F6;
        private static readonly MethodInfo SetGamePausedMethod =
            typeof(GameManager).GetMethod("SetPausedState", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly StatKind[] StatKinds =
        {
            StatKind.Power,
            StatKind.Speed,
            StatKind.Vitality,
            StatKind.Arcana,
            StatKind.Luck
        };
        private static readonly string[] StatNames =
        {
            "FUERZA", "AGILIDAD", "VITALIDAD", "ALMA", "SUERTE"
        };
        private static readonly string[] StatDescriptions =
        {
            "DANO DE AGUJA +2.5% POR PUNTO; RETROCESO +1%",
            "GOLPES DE AGUIJON MAS RAPIDOS, HASTA 50%",
            "1 MASCARA CADA 10 PUNTOS, HASTA 5; MEJORA REGEN Y CONCENTRACION",
            "HECHIZOS +3%; CONSUMO DE ALMA -1% POR PUNTO",
            "EXP Y GEO +1% POR PUNTO, HASTA 50%"
        };

        private static RpgMenu instance;
        private static Sprite solidSprite;
        private static Sprite roundedPanelSprite;
        private static Sprite dialogueOrnamentSprite;

        private readonly List<FloatingToast> experienceToasts = new List<FloatingToast>();
        private readonly List<UpgradeSparkle> upgradeSparkles = new List<UpgradeSparkle>();
        private static bool warnedMissingUiAudio;
        private bool statsPageOpen;
        private bool restoreMenuInputPending;
        private bool pauseInputLockedByStatsMenu;
        private bool navigationLockedByStatsMenu;
        private bool previousPauseAllowed;
        private bool pausedGameForStatsMenu;
        private bool previousNavigationEvents;
        private bool inventoryMenuOpen;
        private GameObject previousSelectedObject;
        private bool submitArmed = true;
        private int lastActivatedFrame = -1;
        private int selectedStatIndex;
        private RectTransform statsRoot;
        private RectTransform statsPanel;
        private Text levelLabel;
        private Text experienceLabel;
        private Text pointsLabel;
        private Text benchNotice;
        private Text summaryLabel;
        private Text[] statLabels;
        private Text[] statDescriptions;
        private Button[] statButtons;
        private Image[] statButtonImages;
        private Image[] statAccents;
        private Text ascensionLabel;
        private Button ascensionButton;
        private RectTransform experienceFill;
        private Canvas feedbackCanvas;
        private RectTransform feedbackRoot;
        private RectTransform levelToastRoot;
        private Text levelToast;
        private Text levelNumberLabel;
        private CanvasGroup levelToastGroup;
        private Vector2 levelToastTargetPosition;
        private float levelToastStarted;
        private float levelToastExpires;
        private RectTransform pointToastRoot;
        private Text pointToast;
        private Text mapZoneLabel;
        private CanvasGroup pointToastGroup;
        private Vector2 pointToastTargetPosition;
        private float pointToastStarted;
        private float pointToastExpires;
        private Font gameFont;
        private float nativeFontSize = 32f;
        private FontStyle nativeFontStyle = FontStyle.Normal;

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
                    PlayUiSound(UiSound.Cancel);
                }
                else if (CanOpenStatsPage())
                {
                    SetStatsPageOpen(true);
                    if (statsPageOpen)
                    {
                        PlayUiSound(UiSound.Submit);
                    }
                }
            }

            if (statsPageOpen && HeroController.instance == null)
            {
                SetStatsPageOpen(false);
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

        internal static bool IsInventoryMenuOpen
        {
            get
            {
                return instance != null && instance.inventoryMenuOpen;
            }
        }

        internal static void SetInventoryMenuOpen(bool isOpen)
        {
            if (instance != null && !IsStatsPageOpen)
            {
                instance.inventoryMenuOpen = isOpen;
            }
        }

        private static bool CanOpenStatsPage()
        {
            GameManager gameManager = GameManager.instance;
            HeroController hero = HeroController.instance;
            InputHandler inputHandler = InputHandler.Instance;
            if (hero == null || PlayerData.instance == null || gameManager == null)
            {
                return false;
            }

            bool atBench = RpgMod.IsAtBench();
            bool gameplayInputAvailable = !gameManager.IsGamePaused() &&
                hero.acceptingInput &&
                inputHandler != null &&
                inputHandler.acceptingInput;
            return gameManager.IsGameplayScene() &&
                gameManager.HasFinishedEnteringScene &&
                !gameManager.IsInSceneTransition &&
                !IsInventoryMenuOpen &&
                (atBench || gameplayInputAvailable);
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
                PlayUiSound(UiSound.Cancel);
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
                PlayUiSound(UiSound.Select);
            }
            else if (moveDown)
            {
                selectedStatIndex =
                    (selectedStatIndex + 1) % (StatKinds.Length + 1);
                RefreshStatsPage();
                PlayUiSound(UiSound.Select);
            }

            bool submit = Input.GetKeyDown(KeyCode.Z) ||
                Input.GetKeyDown(KeyCode.JoystickButton0) ||
                Input.GetKeyDown(KeyCode.Return) ||
                Input.GetKeyDown(KeyCode.Space) ||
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

        internal static void ShowLevelUp(int level, int levelsGained)
        {
            if (instance == null || levelsGained <= 0)
            {
                return;
            }

            instance.CreateLevelToast(level, levelsGained);
        }

        internal static void ShowBossPoint()
        {
            if (instance != null)
            {
                instance.ShowPointToast("+1 PUNTO POR JEFE");
            }
        }

        internal static void ShowMapZoneLevel(bool visible)
        {
            if (instance != null)
            {
                instance.SetMapZoneLevelVisible(visible);
            }
        }

        internal void Close()
        {
            if (statsPageOpen)
            {
                SetStatsPageOpen(false);
            }
            if (pausedGameForStatsMenu)
            {
                SetGamePaused(false);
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

            gameFont = null;
            nativeFontSize = 32f;
            nativeFontStyle = FontStyle.Normal;
            Canvas canvas = CreateStatsCanvas();
            if (canvas == null)
            {
                return;
            }

            GameObject rootObject = new GameObject(
                "HollowKnightRPG Statistics Overlay",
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
            dimmer.color = new Color(0f, 0f, 0f, 0.58f);
            dimmer.raycastTarget = true;

            CreateStatsPanel();
            statsRoot.gameObject.SetActive(false);
            RefreshStatsPage();
        }

        private Canvas CreateStatsCanvas()
        {
            GameObject canvasObject = new GameObject(
                "HollowKnightRPG Statistics Canvas",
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
                "HollowKnightRPG Statistics Page",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            panelObject.transform.SetParent(statsRoot, false);
            statsPanel = panelObject.GetComponent<RectTransform>();
            statsPanel.anchorMin = new Vector2(0.13f, 0.04f);
            statsPanel.anchorMax = new Vector2(0.87f, 0.96f);
            statsPanel.offsetMin = Vector2.zero;
            statsPanel.offsetMax = Vector2.zero;
            Image panelImage = panelObject.GetComponent<Image>();
            panelImage.sprite = RoundedPanelSprite();
            panelImage.type = Image.Type.Sliced;
            panelImage.color = new Color(0.006f, 0.006f, 0.008f, 0.92f);
            panelImage.raycastTarget = true;
            panelObject.SetActive(true);

            Image topOrnament = CreateOrnamentImage(
                statsPanel, "Dialogue Top Ornament", new Vector2(0.29f, 0.935f),
                new Vector2(0.71f, 0.995f), false);
            topOrnament.color = new Color(0.96f, 0.96f, 0.96f, 0.98f);
            Image bottomOrnament = CreateOrnamentImage(
                statsPanel, "Dialogue Bottom Ornament", new Vector2(0.29f, 0.005f),
                new Vector2(0.71f, 0.05f), true);
            bottomOrnament.color = new Color(0.96f, 0.96f, 0.96f, 0.9f);

            float headingSize = Mathf.Clamp(nativeFontSize * 1.4f, 46f, 60f);
            float bodySize = Mathf.Clamp(nativeFontSize * 0.78f, 27f, 34f);
            Text heading = CreateAnchoredLabel(
                statsPanel, "Heading", "ESTADISTICAS", new Vector2(0.04f, 0.865f),
                new Vector2(0.96f, 0.93f), headingSize, TextAnchor.MiddleCenter);
            heading.fontStyle = FontStyle.Bold;
            heading.color = new Color(0.96f, 0.93f, 0.84f, 1f);

            levelLabel = CreateAnchoredLabel(
                statsPanel, "Level", "", new Vector2(0.05f, 0.805f),
                new Vector2(0.45f, 0.855f), bodySize, TextAnchor.MiddleLeft);
            experienceLabel = CreateAnchoredLabel(
                statsPanel, "Experience", "", new Vector2(0.48f, 0.805f),
                new Vector2(0.95f, 0.855f), bodySize, TextAnchor.MiddleRight);

            RectTransform expBarRect = CreateRect(
                "Experience Bar", statsPanel, new Vector2(0.05f, 0.78f), new Vector2(0.95f, 0.795f));
            Image expBar = expBarRect.gameObject.AddComponent<Image>();
            expBar.sprite = SolidSprite();
            expBar.color = new Color(0.2f, 0.2f, 0.21f, 0.9f);
            expBar.raycastTarget = false;
            RectTransform fillRect = CreateRect(
                "Experience Fill", expBarRect, Vector2.zero, Vector2.one);
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            Image fill = fillRect.gameObject.AddComponent<Image>();
            fill.sprite = SolidSprite();
            fill.color = new Color(0.78f, 0.78f, 0.79f, 1f);
            fill.raycastTarget = false;
            experienceFill = fillRect;

            pointsLabel = CreateAnchoredLabel(
                statsPanel, "Points", "", new Vector2(0.05f, 0.735f),
                new Vector2(0.95f, 0.775f), bodySize * 0.82f, TextAnchor.MiddleLeft);
            pointsLabel.fontStyle = FontStyle.Bold;
            benchNotice = CreateAnchoredLabel(
                statsPanel, "Bench Notice", "", new Vector2(0.05f, 0.70f),
                new Vector2(0.95f, 0.73f), bodySize * 0.78f, TextAnchor.MiddleLeft);
            benchNotice.fontStyle = FontStyle.Bold;

            statButtons = new Button[StatKinds.Length];
            statButtonImages = new Image[StatKinds.Length];
            statAccents = new Image[StatKinds.Length];
            statLabels = new Text[StatKinds.Length];
            statDescriptions = new Text[StatKinds.Length];
            for (int i = 0; i < StatKinds.Length; i++)
            {
                float top = 0.68f - i * 0.085f;
                RectTransform row = CreateRect(
                    "Stat " + StatNames[i],
                    statsPanel,
                    new Vector2(0.035f, top - 0.077f),
                    new Vector2(0.965f, top));
                Image image = row.gameObject.AddComponent<Image>();
                image.sprite = SolidSprite();
                image.color = new Color(0.035f, 0.035f, 0.038f, 0.72f);

                statAccents[i] = CreateDecorativeImage(
                    row, "Selection Accent", new Vector2(0.006f, 0.14f),
                    new Vector2(0.011f, 0.86f), new Color(0.78f, 0.78f, 0.8f, 0.95f));
                statAccents[i].enabled = false;

                Button button = row.gameObject.AddComponent<Button>();
                ConfigureButton(button, image);
                int statIndex = i;
                button.onClick.AddListener(delegate { ActivateOption(statIndex); });
                statButtons[i] = button;
                statButtonImages[i] = image;

                statLabels[i] = CreateAnchoredLabel(
                    row, "Value", "", new Vector2(0.025f, 0.43f),
                    new Vector2(0.975f, 0.98f), bodySize, TextAnchor.MiddleLeft);
                statDescriptions[i] = CreateAnchoredLabel(
                    row, "Description", "", new Vector2(0.04f, 0.04f),
                    new Vector2(0.975f, 0.46f),
                    Mathf.Clamp(bodySize * 0.82f, 22f, 28f),
                    TextAnchor.MiddleLeft);
                statDescriptions[i].fontStyle = FontStyle.Bold;
            }

            RectTransform ascendRect = CreateRect(
                "Ascension Option", statsPanel, new Vector2(0.035f, 0.195f), new Vector2(0.965f, 0.245f));
            Image ascendImage = ascendRect.gameObject.AddComponent<Image>();
            ascendImage.sprite = SolidSprite();
            ascendImage.color = new Color(0.035f, 0.035f, 0.038f, 0.72f);
            ascensionButton = ascendRect.gameObject.AddComponent<Button>();
            ConfigureButton(ascensionButton, ascendImage);
            ascensionButton.onClick.AddListener(delegate { ActivateOption(StatKinds.Length); });
            ascensionLabel = CreateAnchoredLabel(
                ascendRect, "Description", "", new Vector2(0.025f, 0.06f),
                new Vector2(0.975f, 0.94f), bodySize * 0.9f, TextAnchor.MiddleLeft);
            ascensionLabel.fontStyle = FontStyle.Bold;

            summaryLabel = CreateAnchoredLabel(
                statsPanel, "Summary", "", new Vector2(0.05f, 0.105f),
                new Vector2(0.95f, 0.18f),
                Mathf.Clamp(bodySize * 0.75f, 20f, 26f),
                TextAnchor.MiddleLeft);
            summaryLabel.fontStyle = FontStyle.Bold;
            summaryLabel.color = new Color(0.87f, 0.87f, 0.87f, 1f);
            Text controls = CreateAnchoredLabel(
                statsPanel, "Controls", "L3 / F6: CERRAR     ARRIBA / ABAJO: ELEGIR     Z / A: ASIGNAR",
                new Vector2(0.04f, 0.058f), new Vector2(0.96f, 0.092f),
                Mathf.Clamp(bodySize * 0.75f, 21f, 26f), TextAnchor.MiddleCenter);
            controls.fontStyle = FontStyle.Bold;
            RefreshStatsPage();
        }

        private void CreateFeedbackCanvas()
        {
            GameObject canvasObject = new GameObject(
                "HollowKnightRPG Feedback",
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

            Text label = CreateLabel(
                feedbackRoot, "Enemy EXP", "+" + amount + " EXP",
                Mathf.Clamp(nativeFontSize * 0.62f, 22f, 38f),
                TextAnchor.MiddleCenter);
            label.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(260f, 56f);
            label.rectTransform.anchoredPosition = localPosition;
            label.fontStyle = FontStyle.Bold;
            label.color = Color.white;

            experienceToasts.Add(new FloatingToast
            {
                Label = label,
                StartPosition = label.rectTransform.anchoredPosition,
                StartTime = Time.unscaledTime,
                Duration = 0.78f
            });
        }

        private void CreateLevelToast(int level, int levels)
        {
            if (feedbackRoot == null)
            {
                return;
            }

            if (levelToastRoot == null)
            {
                GameObject toastObject = new GameObject(
                    "Level Up Ornament",
                    typeof(RectTransform),
                    typeof(CanvasGroup));
                toastObject.transform.SetParent(feedbackRoot, false);
                levelToastRoot = toastObject.GetComponent<RectTransform>();
                levelToastRoot.anchorMin = new Vector2(0.5f, 0.77f);
                levelToastRoot.anchorMax = new Vector2(0.5f, 0.77f);
                levelToastRoot.pivot = new Vector2(0.5f, 0.5f);
                levelToastRoot.sizeDelta = new Vector2(860f, 220f);
                levelToastGroup = toastObject.GetComponent<CanvasGroup>();
                levelToastGroup.interactable = false;
                levelToastGroup.blocksRaycasts = false;

                Color ornamentColor = new Color(0.8f, 0.8f, 0.8f, 0.94f);
                CreateDecorativeImage(
                    levelToastRoot, "Level Left Rule", new Vector2(0.09f, 0.42f),
                    new Vector2(0.29f, 0.432f), ornamentColor);
                CreateDecorativeImage(
                    levelToastRoot, "Level Right Rule", new Vector2(0.71f, 0.42f),
                    new Vector2(0.91f, 0.432f), ornamentColor);
                CreateDecorativeImage(
                    levelToastRoot, "Level Left Detail", new Vector2(0.13f, 0.385f),
                    new Vector2(0.25f, 0.393f), ornamentColor);
                CreateDecorativeImage(
                    levelToastRoot, "Level Right Detail", new Vector2(0.75f, 0.385f),
                    new Vector2(0.87f, 0.393f), ornamentColor);

                levelToast = CreateLabel(
                    levelToastRoot, "Level Up Caption", "",
                    Mathf.Clamp(nativeFontSize * 1.15f, 38f, 46f),
                    TextAnchor.MiddleCenter);
                levelToast.rectTransform.anchorMin = new Vector2(0.08f, 0.72f);
                levelToast.rectTransform.anchorMax = new Vector2(0.92f, 0.98f);
                levelToast.rectTransform.offsetMin = Vector2.zero;
                levelToast.rectTransform.offsetMax = Vector2.zero;
                levelToast.fontStyle = FontStyle.Bold;
                levelToast.color = new Color(0.96f, 0.93f, 0.84f, 1f);
                AddTextShadow(levelToast);

                levelNumberLabel = CreateLabel(
                    levelToastRoot, "Level Number", "",
                    Mathf.Clamp(nativeFontSize * 3.2f, 96f, 112f),
                    TextAnchor.MiddleCenter);
                levelNumberLabel.rectTransform.anchorMin = new Vector2(0.34f, 0.08f);
                levelNumberLabel.rectTransform.anchorMax = new Vector2(0.66f, 0.76f);
                levelNumberLabel.rectTransform.offsetMin = Vector2.zero;
                levelNumberLabel.rectTransform.offsetMax = Vector2.zero;
                levelNumberLabel.fontStyle = FontStyle.Bold;
                levelNumberLabel.color = Color.white;
                AddTextShadow(levelNumberLabel);

                levelToastRoot.gameObject.SetActive(false);
            }

            if (pointToastRoot == null)
            {
                CreatePointToast();
            }

            levelToast.text = levels > 1 ? "NUEVOS NIVELES" : "NUEVO NIVEL";
            levelNumberLabel.text = level.ToString();
            levelToastRoot.gameObject.SetActive(true);
            levelToastStarted = Time.unscaledTime;
            levelToastExpires = levelToastStarted + 3f;
            levelToastTargetPosition = Vector2.zero;
            levelToastRoot.anchoredPosition = levelToastTargetPosition + new Vector2(0f, -28f);
            levelToastRoot.localScale = Vector3.one * 0.82f;
            if (levelToastGroup != null)
            {
                levelToastGroup.alpha = 0f;
            }

            ShowPointToast("+" + levels + (levels == 1
                ? " PUNTO DE ESTADISTICA"
                : " PUNTOS DE ESTADISTICA"));
        }

        private void ShowPointToast(string text)
        {
            if (feedbackRoot == null)
            {
                CreateFeedbackCanvas();
            }

            if (pointToastRoot == null)
            {
                CreatePointToast();
            }

            pointToast.text = text;
            pointToastRoot.gameObject.SetActive(true);
            pointToastStarted = Time.unscaledTime;
            pointToastExpires = pointToastStarted + 3.2f;
            pointToastTargetPosition = Vector2.zero;
            pointToastRoot.anchoredPosition = pointToastTargetPosition + new Vector2(36f, 0f);
            pointToastRoot.localScale = Vector3.one * 0.94f;
            pointToastGroup.alpha = 0f;
        }

        private void SetMapZoneLevelVisible(bool visible)
        {
            if (!visible)
            {
                if (mapZoneLabel != null)
                {
                    mapZoneLabel.gameObject.SetActive(false);
                }

                return;
            }

            if (feedbackRoot == null)
            {
                CreateFeedbackCanvas();
            }

            if (mapZoneLabel == null)
            {
                mapZoneLabel = CreateAnchoredLabel(
                    feedbackRoot,
                    "Map Zone Level",
                    "",
                    new Vector2(0.55f, 0.93f),
                    new Vector2(0.97f, 0.98f),
                    Mathf.Clamp(nativeFontSize * 0.72f, 22f, 28f),
                    TextAnchor.MiddleRight);
                mapZoneLabel.fontStyle = FontStyle.Bold;
                mapZoneLabel.color = new Color(0.96f, 0.93f, 0.84f, 1f);
                AddTextShadow(mapZoneLabel);
            }

            ZoneLevelRange range = RpgMod.GetCurrentMapZoneRange();
            mapZoneLabel.text = "NIVEL DE ZONA: " + range.Minimum + "-" + range.Maximum;
            mapZoneLabel.gameObject.SetActive(true);
        }

        private void CreatePointToast()
        {
            GameObject toastObject = new GameObject(
                "Stat Point Notice",
                typeof(RectTransform),
                typeof(CanvasGroup));
            toastObject.transform.SetParent(feedbackRoot, false);
            pointToastRoot = toastObject.GetComponent<RectTransform>();
            pointToastRoot.anchorMin = new Vector2(0.97f, 0.055f);
            pointToastRoot.anchorMax = new Vector2(0.97f, 0.055f);
            pointToastRoot.pivot = new Vector2(1f, 0f);
            pointToastRoot.sizeDelta = new Vector2(520f, 112f);
            pointToastGroup = toastObject.GetComponent<CanvasGroup>();
            pointToastGroup.interactable = false;
            pointToastGroup.blocksRaycasts = false;
            pointToast = CreateLabel(
                pointToastRoot, "Point Notice Text", "", Mathf.Clamp(nativeFontSize * 0.72f, 24f, 30f),
                TextAnchor.MiddleRight);
            pointToast.rectTransform.anchorMin = new Vector2(0.04f, 0.08f);
            pointToast.rectTransform.anchorMax = new Vector2(0.96f, 0.92f);
            pointToast.rectTransform.offsetMin = Vector2.zero;
            pointToast.rectTransform.offsetMax = Vector2.zero;
            pointToast.fontStyle = FontStyle.Bold;
            pointToast.color = new Color(0.96f, 0.93f, 0.84f, 1f);
            AddTextShadow(pointToast);
            toastObject.SetActive(false);
        }

        private static void AddTextShadow(Text label)
        {
            Shadow shadow = label.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.01f, 0.01f, 0.01f, 0.95f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        private void UpdateFeedback()
        {
            float now = Time.unscaledTime;
            for (int i = upgradeSparkles.Count - 1; i >= 0; i--)
            {
                UpgradeSparkle sparkle = upgradeSparkles[i];
                if (sparkle.Image == null)
                {
                    upgradeSparkles.RemoveAt(i);
                    continue;
                }

                float progress = (now - sparkle.StartTime) / sparkle.Duration;
                if (progress >= 1f)
                {
                    Destroy(sparkle.Image.gameObject);
                    upgradeSparkles.RemoveAt(i);
                    continue;
                }

                float eased = 1f - Mathf.Pow(1f - Mathf.Clamp01(progress), 3f);
                RectTransform rect = sparkle.Image.rectTransform;
                rect.anchoredPosition = sparkle.Direction * Mathf.Lerp(8f, 42f, eased);
                rect.localScale = Vector3.one * Mathf.Lerp(0.9f, 0.1f, progress);
                Color color = sparkle.Color;
                color.a = 1f - progress;
                sparkle.Image.color = color;
            }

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

            if (levelToastRoot != null && levelToastRoot.gameObject.activeSelf)
            {
                float remaining = levelToastExpires - now;
                if (remaining <= 0f)
                {
                    levelToastRoot.gameObject.SetActive(false);
                }
                else
                {
                    float elapsed = now - levelToastStarted;
                    float entrance = Mathf.Clamp01(elapsed / 0.32f);
                    float easedEntrance = 1f - Mathf.Pow(1f - entrance, 3f);
                    float fadeOut = Mathf.Clamp01(remaining / 0.42f);
                    levelToastRoot.anchoredPosition = Vector2.Lerp(
                        levelToastTargetPosition + new Vector2(0f, -22f),
                        levelToastTargetPosition,
                        easedEntrance);
                    levelToastRoot.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, easedEntrance);
                    if (levelToastGroup != null)
                    {
                        levelToastGroup.alpha = Mathf.Min(easedEntrance, fadeOut);
                    }
                }
            }

            if (pointToastRoot != null && pointToastRoot.gameObject.activeSelf)
            {
                float remaining = pointToastExpires - now;
                if (remaining <= 0f)
                {
                    pointToastRoot.gameObject.SetActive(false);
                }
                else
                {
                    float elapsed = now - pointToastStarted;
                    float entrance = Mathf.Clamp01(elapsed / 0.28f);
                    float easedEntrance = 1f - Mathf.Pow(1f - entrance, 3f);
                    float fadeOut = Mathf.Clamp01(remaining / 0.45f);
                    pointToastRoot.anchoredPosition = Vector2.Lerp(
                        pointToastTargetPosition + new Vector2(36f, 0f),
                        pointToastTargetPosition,
                        easedEntrance);
                    pointToastRoot.localScale =
                        Vector3.one * Mathf.Lerp(0.94f, 1f, easedEntrance);
                    pointToastGroup.alpha = Mathf.Min(easedEntrance, fadeOut);
                }
            }
        }

        private void SetStatsPageOpen(bool open)
        {
            if (open)
            {
                if (statsPageOpen || !CanOpenStatsPage())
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
                GameManager gameManager = GameManager.instance;
                if (gameManager != null && !gameManager.IsGamePaused())
                {
                    pausedGameForStatsMenu = SetGamePaused(true);
                }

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
                if (pausedGameForStatsMenu)
                {
                    SetGamePaused(false);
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

        private bool SetGamePaused(bool paused)
        {
            GameManager gameManager = GameManager.instance;
            if (gameManager == null)
            {
                RpgMod.LogError("Cannot change game pause state: GameManager is unavailable.");
                return false;
            }
            if (SetGamePausedMethod == null)
            {
                RpgMod.LogError("Cannot change game pause state: GameManager.SetPausedState was not found.");
                return false;
            }

            try
            {
                SetGamePausedMethod.Invoke(gameManager, new object[] { paused });
                if (paused)
                {
                    pausedGameForStatsMenu = true;
                }

                HeroController hero = HeroController.instance;
                if (hero != null)
                {
                    if (paused)
                    {
                        hero.Pause();
                    }
                    else
                    {
                        hero.UnPause();
                    }
                }
                if (!paused)
                {
                    pausedGameForStatsMenu = false;
                }
                return paused;
            }
            catch (TargetInvocationException exception)
            {
                RpgMod.LogError(
                    "GameManager.SetPausedState failed.",
                    exception.InnerException ?? exception);
                return false;
            }
        }

        private void ActivateSelectedOption()
        {
            ActivateOption(selectedStatIndex);
        }

        private void ActivateOption(int optionIndex)
        {
            if (lastActivatedFrame == Time.frameCount)
            {
                return;
            }
            lastActivatedFrame = Time.frameCount;
            selectedStatIndex = Mathf.Clamp(optionIndex, 0, StatKinds.Length);

            bool succeeded;
            if (selectedStatIndex < StatKinds.Length)
            {
                succeeded = RpgMod.SpendStatPoint(StatKinds[selectedStatIndex]);
                if (succeeded && statButtons != null)
                {
                    CreateUpgradeFlash(statButtons[selectedStatIndex].GetComponent<RectTransform>());
                }
            }
            else
            {
                succeeded = RpgMod.AscendAtBench();
                if (succeeded && ascensionButton != null)
                {
                    CreateUpgradeFlash(ascensionButton.GetComponent<RectTransform>());
                }
            }

            PlayUiSound(succeeded ? UiSound.Submit : UiSound.Cancel);
            RefreshStatsPage();
        }

        private void CreateUpgradeFlash(RectTransform target)
        {
            if (target == null)
            {
                return;
            }

            for (int i = 0; i < 8; i++)
            {
                float angle = i * 45f * Mathf.Deg2Rad;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                RectTransform rect = CreateRect(
                    "Stat Upgrade Sparkle",
                    target,
                    new Vector2(0.5f, 0.5f),
                    new Vector2(0.5f, 0.5f));
                rect.sizeDelta = new Vector2(i % 2 == 0 ? 8f : 5f, i % 2 == 0 ? 8f : 5f);
                rect.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 45f : 0f);
                Image image = rect.gameObject.AddComponent<Image>();
                image.sprite = SolidSprite();
                image.color = i % 2 == 0
                    ? new Color(1f, 0.91f, 0.64f, 1f)
                    : Color.white;
                image.raycastTarget = false;
                upgradeSparkles.Add(new UpgradeSparkle
                {
                    Image = image,
                    Direction = direction,
                    Color = image.color,
                    StartTime = Time.unscaledTime,
                    Duration = 0.42f
                });
            }
        }

        private static void PlayUiSound(UiSound sound)
        {
            UIManager manager = UIManager.instance;
            if (manager == null || manager.uiAudioPlayer == null)
            {
                if (!warnedMissingUiAudio)
                {
                    warnedMissingUiAudio = true;
                    RpgMod.LogWarning("Hollow Knight UI audio is unavailable; RPG menu sounds were skipped.");
                }
                return;
            }

            switch (sound)
            {
                case UiSound.Select:
                    manager.uiAudioPlayer.PlaySelect();
                    break;
                case UiSound.Submit:
                    manager.uiAudioPlayer.PlaySubmit();
                    break;
                case UiSound.Cancel:
                    manager.uiAudioPlayer.PlayCancel();
                    break;
            }
        }

        private void RefreshStatsPage()
        {
            if (statsPanel == null || RpgMod.SaveData == null)
            {
                return;
            }

            levelLabel.text = "NIVEL " + RpgMod.SaveData.Level +
                " / " + RpgMod.SaveData.LevelCap;
            experienceLabel.text = RpgMod.SaveData.Level >= RpgMod.SaveData.LevelCap
                ? "EXP " + RpgMod.SaveData.Experience
                : "EXP " + RpgMod.SaveData.Experience + " / " +
                    RpgMod.SaveData.ExperienceForNextLevel;

            pointsLabel.text = "PUNTOS: " + RpgMod.SaveData.StatPoints;
            bool atBench = RpgMod.IsAtBench();
            benchNotice.text = atBench
                ? "BANCO: PUEDES ASIGNAR PUNTOS"
                : "SIENTATE EN UN BANCO PARA MODIFICAR TUS ESTADISTICAS";
            benchNotice.color = atBench
                ? new Color(0.9f, 0.9f, 0.9f, 1f)
                : new Color(0.82f, 0.82f, 0.83f, 1f);
            int worldEnemyResistance = Mathf.RoundToInt(
                (1f - RpgMod.SaveData.WorldEnemyDamageReduction) * 100f);
            summaryLabel.text =
                "AGUJA +" + FormatPct(RpgMod.SaveData.PowerDamageBonus) +
                "% | AGILIDAD +" + FormatPct(RpgMod.SaveData.AttackSpeedBonus) +
                "% | HECHIZOS +" + FormatPct(RpgMod.SaveData.SpellDamageBonus) +
                "% | ALMA -" + FormatPct(RpgMod.SaveData.SoulCostReduction) +
                "%\nCONCENTRACION +" + FormatPct(RpgMod.SaveData.FocusSpeedBonus) +
                "% | REGEN 1 MASCARA / " +
                Mathf.RoundToInt(RpgMod.SaveData.RegenerationInterval) + " S | MASCARAS +" +
                RpgMod.SaveData.VitalityBonusMasks + " | RETROCESO -" +
                FormatPct(RpgMod.SaveData.VitalityKnockbackResistance) +
                "% | EXP/GEO +" + FormatPct(RpgMod.SaveData.LuckRewardBonus) + "%" +
                "\nENEMIGOS +" +
                FormatPct(RpgMod.SaveData.WorldEnemyDamageMultiplier - 1f) +
                "% DANO / +" + worldEnemyResistance + "% RESISTENCIA";

            float progress = RpgMod.SaveData.Level >= RpgMod.SaveData.LevelCap
                ? 1f
                : Mathf.Clamp01(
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
                statLabels[i].color = selectedStatIndex == i
                    ? new Color(0.96f, 0.96f, 0.96f, 1f)
                    : new Color(0.92f, 0.93f, 0.93f, 1f);
                statDescriptions[i].color = new Color(0.86f, 0.86f, 0.86f, 1f);
                statButtons[i].interactable =
                    atBench && RpgMod.SaveData.StatPoints > 0 && value < RpgMod.SaveData.StatCap;
                statAccents[i].enabled = selectedStatIndex == i;
                statButtonImages[i].color = selectedStatIndex == i
                    ? new Color(0.085f, 0.085f, 0.09f, 0.94f)
                    : new Color(0.035f, 0.035f, 0.038f, 0.72f);
            }

            bool canAscend = RpgMod.CanAffordAscension();
            ascensionButton.interactable = atBench && canAscend;

            string ascensionText = RpgMod.SaveData.AscensionGeoCost > 0
                ? "ASCENDER - " + RpgMod.SaveData.AscensionGeoCost + " GEO"
                : "ASCENSION MAXIMA";
            ascensionLabel.text =
                (selectedStatIndex == StatKinds.Length ? ">  " : "   ") + ascensionText;
            Image ascendImage = ascensionButton.targetGraphic as Image;
            if (ascendImage != null)
            {
                ascendImage.color = selectedStatIndex == StatKinds.Length
                    ? new Color(0.085f, 0.085f, 0.09f, 0.94f)
                    : new Color(0.035f, 0.035f, 0.038f, 0.72f);
            }
            ascensionLabel.color = selectedStatIndex == StatKinds.Length
                ? new Color(0.96f, 0.96f, 0.96f, 1f)
                : new Color(0.84f, 0.84f, 0.84f, 1f);
        }

        private static string FormatPct(float value)
        {
            return Mathf.RoundToInt(value * 100f).ToString();
        }

        private Text CreateAnchoredLabel(
            RectTransform parent,
            string name,
            string text,
            Vector2 anchorMin,
            Vector2 anchorMax,
            float fontSize,
            TextAnchor alignment)
        {
            Text label = CreateLabel(parent, name, text, fontSize, alignment);
            label.rectTransform.anchorMin = anchorMin;
            label.rectTransform.anchorMax = anchorMax;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        private Text CreateLabel(
            RectTransform parent,
            string name,
            string text,
            float fontSize,
            TextAnchor alignment)
        {
            GameObject labelObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            labelObject.transform.SetParent(parent, false);
            Text label = labelObject.AddComponent<Text>();
            label.font = ResolveGameFont();
            label.fontSize = Mathf.RoundToInt(fontSize);
            label.fontStyle = nativeFontStyle;
            label.color = Color.white;
            label.alignment = alignment;
            label.text = text;
            label.supportRichText = true;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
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

        private static Image CreateDecorativeImage(
            RectTransform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Color color,
            float rotation = 0f)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax);
            rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = SolidSprite();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static Image CreateOrnamentImage(
            RectTransform parent,
            string name,
            Vector2 anchorMin,
            Vector2 anchorMax,
            bool flip)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax);
            if (flip)
            {
                rect.localRotation = Quaternion.Euler(0f, 0f, 180f);
            }

            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = DialogueOrnamentSprite();
            image.color = Color.white;
            image.raycastTarget = false;
            return image;
        }

        private static Sprite DialogueOrnamentSprite()
        {
            if (dialogueOrnamentSprite != null)
            {
                return dialogueOrnamentSprite;
            }

            const int width = 512;
            const int height = 64;
            Color[] pixels = new Color[width * height];
            Color ornament = Color.white;
            Vector2[][] curves =
            {
                new[] { new Vector2(256f, 31f), new Vector2(246f, 40f), new Vector2(235f, 43f), new Vector2(226f, 30f) },
                new[] { new Vector2(226f, 30f), new Vector2(212f, 12f), new Vector2(196f, 18f), new Vector2(202f, 32f) },
                new[] { new Vector2(202f, 32f), new Vector2(207f, 45f), new Vector2(222f, 41f), new Vector2(216f, 28f) },
                new[] { new Vector2(226f, 30f), new Vector2(211f, 46f), new Vector2(194f, 48f), new Vector2(178f, 33f) },
                new[] { new Vector2(178f, 33f), new Vector2(162f, 19f), new Vector2(148f, 22f), new Vector2(153f, 34f) },
                new[] { new Vector2(153f, 34f), new Vector2(159f, 46f), new Vector2(174f, 42f), new Vector2(168f, 31f) },
                new[] { new Vector2(178f, 33f), new Vector2(158f, 47f), new Vector2(135f, 47f), new Vector2(117f, 34f) },
                new[] { new Vector2(117f, 34f), new Vector2(102f, 20f), new Vector2(88f, 24f), new Vector2(93f, 36f) },
                new[] { new Vector2(93f, 36f), new Vector2(99f, 47f), new Vector2(112f, 43f), new Vector2(106f, 33f) },
                new[] { new Vector2(117f, 34f), new Vector2(94f, 45f), new Vector2(72f, 45f), new Vector2(52f, 33f) },
                new[] { new Vector2(52f, 33f), new Vector2(39f, 25f), new Vector2(29f, 30f), new Vector2(35f, 38f) },
                new[] { new Vector2(35f, 38f), new Vector2(42f, 46f), new Vector2(52f, 41f), new Vector2(47f, 34f) },
                new[] { new Vector2(52f, 33f), new Vector2(32f, 28f), new Vector2(18f, 30f), new Vector2(8f, 34f) }
            };

            for (int i = 0; i < curves.Length; i++)
            {
                Vector2[] curve = curves[i];
                DrawBezier(pixels, width, height, curve[0], curve[1], curve[2], curve[3], ornament);
                DrawBezier(
                    pixels, width, height,
                    MirrorPoint(curve[0], width), MirrorPoint(curve[1], width),
                    MirrorPoint(curve[2], width), MirrorPoint(curve[3], width), ornament);
            }

            DrawBezier(
                pixels, width, height, new Vector2(256f, 26f), new Vector2(244f, 34f),
                new Vector2(248f, 48f), new Vector2(256f, 56f), ornament);
            DrawBezier(
                pixels, width, height, new Vector2(256f, 26f), new Vector2(268f, 34f),
                new Vector2(264f, 48f), new Vector2(256f, 56f), ornament);
            DrawBezier(
                pixels, width, height, new Vector2(248f, 39f), new Vector2(250f, 31f),
                new Vector2(262f, 31f), new Vector2(264f, 39f), ornament);
            DrawBezier(
                pixels, width, height, new Vector2(248f, 39f), new Vector2(251f, 46f),
                new Vector2(261f, 46f), new Vector2(264f, 39f), ornament);

            Texture2D texture = new Texture2D(width, height, TextureFormat.ARGB32, false);
            texture.name = "HollowKnightRPG Dialogue Ornament";
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            dialogueOrnamentSprite = Sprite.Create(
                texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            dialogueOrnamentSprite.name = "HollowKnightRPG Dialogue Ornament";
            return dialogueOrnamentSprite;
        }

        private static Vector2 MirrorPoint(Vector2 point, int width)
        {
            return new Vector2(width - point.x, point.y);
        }

        private static void DrawBezier(
            Color[] pixels,
            int width,
            int height,
            Vector2 start,
            Vector2 control1,
            Vector2 control2,
            Vector2 end,
            Color color)
        {
            Vector2 previous = start;
            const int steps = 80;
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float inverse = 1f - t;
                Vector2 point =
                    inverse * inverse * inverse * start +
                    3f * inverse * inverse * t * control1 +
                    3f * inverse * t * t * control2 +
                    t * t * t * end;
                DrawLine(pixels, width, height, previous, point, color);
                previous = point;
            }
        }

        private static void DrawLine(
            Color[] pixels,
            int width,
            int height,
            Vector2 start,
            Vector2 end,
            Color color)
        {
            float distance = Vector2.Distance(start, end);
            int steps = Mathf.Max(1, Mathf.CeilToInt(distance * 1.5f));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 point = Vector2.Lerp(start, end, i / (float)steps);
                int centerX = Mathf.RoundToInt(point.x);
                int centerY = Mathf.RoundToInt(point.y);
                for (int y = centerY - 1; y <= centerY + 1; y++)
                {
                    for (int x = centerX - 1; x <= centerX + 1; x++)
                    {
                        if (x >= 0 && x < width && y >= 0 && y < height)
                        {
                            pixels[y * width + x] = color;
                        }
                    }
                }
            }
        }

        private Font ResolveGameFont()
        {
            if (gameFont != null)
            {
                return gameFont;
            }

            gameFont = Font.CreateDynamicFontFromOSFont(
                "Georgia",
                Mathf.RoundToInt(nativeFontSize));
            if (gameFont == null)
            {
                gameFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            if (gameFont == null)
            {
                RpgMod.LogWarning("Georgia and the built-in Arial font could not be loaded for the RPG menu.");
            }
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

        private static Sprite RoundedPanelSprite()
        {
            if (roundedPanelSprite != null)
            {
                return roundedPanelSprite;
            }

            const int textureSize = 128;
            const float cornerRadius = 32f;
            const float featherSize = 12f;
            float halfSize = textureSize * 0.5f;
            Color[] pixels = new Color[textureSize * textureSize];
            for (int y = 0; y < textureSize; y++)
            {
                for (int x = 0; x < textureSize; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - halfSize) - (halfSize - cornerRadius);
                    float qy = Mathf.Abs(y + 0.5f - halfSize) - (halfSize - cornerRadius);
                    float outsideX = Mathf.Max(qx, 0f);
                    float outsideY = Mathf.Max(qy, 0f);
                    float signedDistance =
                        Mathf.Sqrt(outsideX * outsideX + outsideY * outsideY) +
                        Mathf.Min(Mathf.Max(qx, qy), 0f) -
                        cornerRadius;
                    float alpha = 1f - Mathf.SmoothStep(0f, featherSize, signedDistance);
                    pixels[y * textureSize + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            Texture2D texture = new Texture2D(textureSize, textureSize, TextureFormat.ARGB32, false);
            texture.name = "HollowKnightRPG Soft Rounded Panel";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels(pixels);
            texture.Apply(false, true);

            float border = cornerRadius + featherSize;
            roundedPanelSprite = Sprite.Create(
                texture,
                new Rect(0f, 0f, textureSize, textureSize),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
            roundedPanelSprite.name = "HollowKnightRPG Soft Rounded Panel";
            return roundedPanelSprite;
        }

        private enum UiSound
        {
            Select,
            Submit,
            Cancel
        }

        private sealed class UpgradeSparkle
        {
            internal Image Image;
            internal Vector2 Direction;
            internal Color Color;
            internal float StartTime;
            internal float Duration;
        }

        private sealed class FloatingToast
        {
            internal Text Label;
            internal Vector2 StartPosition;
            internal float StartTime;
            internal float Duration;
        }
    }
}
