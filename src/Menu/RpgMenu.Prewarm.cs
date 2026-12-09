using System;
using System.Collections;
using UnityEngine;

namespace HollowKnightRPG
{
    // Precarga (0.0.44): las texturas, iconos y sonidos que el mod genera por codigo se creaban la primera vez
    // que hacian falta, y eso congelaba el juego un instante (primera barra de vida, primer golpe final con
    // camara lenta). Ahora se generan al entrar en la partida, de uno en uno y repartidos en varios frames,
    // asi ninguno se nota.
    public sealed partial class RpgMenu
    {
        private bool prewarmStarted;

        private void UpdatePrewarm()
        {
            if (prewarmStarted || HeroController.instance == null || GameManager.instance == null ||
                GameManager.instance.gameState != GlobalEnums.GameState.PLAYING)
            {
                return;
            }

            prewarmStarted = true;
            StartCoroutine(Prewarm());
        }

        private IEnumerator Prewarm()
        {
            float started = Time.realtimeSinceStartup;
            Action[] steps =
            {
                () => SolidSprite(),
                () => GlowSprite(),
                () => FadeLineSprite(),
                () => IconFactory.Get(IconKind.DiamondFill),
                () => IconFactory.Get(IconKind.DiamondRing),
                () => GemSprite(true),
                () => OrbSprite(),
                () => GemSprite(false),
                () => IconFactory.Get(IconKind.Skull),
                () => IconFactory.Get(IconKind.Cursor),
                () => RaysSprite(),
                () => RingSprite(),
                () => VignetteSprite(),
                () => PrewarmClip(ref criticalClip, CreateCriticalClip),
                () => PrewarmClip(ref levelUpClip, CreateLevelUpClip),
                () => PrewarmClip(ref killCamClip, CreateKillCamClip),
                () => PrewarmClip(ref errorClip, CreateErrorClip),
                () => { if (feedbackRoot == null) { CreateFeedbackCanvas(); } },
                () => { if (feedbackRoot != null && killCamRoot == null) { CreateKillCamUi(); } },
                () => { if (feedbackRoot != null && expBarRoot == null) { CreateExpBar(); } },
                () => PrewarmFonts()
            };

            // 0.1.80: tambien el menu del mod (pestaña RPG y sus paginas): antes se construia al abrirlo por primera
            // vez y daba un pequeño corte, como pasaba con la camara lenta.
            System.Collections.Generic.List<Action> list = new System.Collections.Generic.List<Action>(steps);
            list.Add(() => FrostSprite());
            list.Add(() => SelectionBoxSprite());
            list.Add(() => StarSprite());
            foreach (IconKind kind in Enum.GetValues(typeof(IconKind)))
            {
                IconKind captured = kind;
                list.Add(() => IconFactory.Get(captured));
            }

            list.Add(() => { if (statsRoot == null) { BuildStatsUi(); } });
            list.Add(() => EnsureRpgPane());
            steps = list.ToArray();

            for (int i = 0; i < steps.Length; i++)
            {
                yield return null;
                try
                {
                    steps[i]();
                }
                catch (Exception exception)
                {
                    RpgMod.LogWarning("Precarga " + i + " fallo: " + exception.Message);
                }
            }

            RpgMod.LogInfo("Precarga de efectos terminada en " +
                Mathf.RoundToInt((Time.realtimeSinceStartup - started) * 1000f) + " ms (repartida en " + steps.Length + " frames).");

            // Se dibuja cada pagina una vez, invisible, para que Unity prepare sus mallas y letras.
            yield return WarmMenuRender();
        }

        private IEnumerator WarmMenuRender()
        {
            // 0.1.81: si el inventario esta abierto se espera a que se cierre (antes se saltaba: "0 paginas").
            float waitStart = Time.realtimeSinceStartup;
            while ((inventoryMenuOpen || statsPageOpen || rpgPaneState != RpgPaneState.Closed) &&
                Time.realtimeSinceStartup - waitStart < 600f)
            {
                yield return null;
            }

            yield return null;
            float started = Time.realtimeSinceStartup;
            int pages = 0;
            if (statsRoot != null && !statsPageOpen && statsGroup != null)
            {
                RectTransform[] contents = { statsContent, milestonesContent, skillsContent, summaryContent };
                bool[] wasActive = new bool[contents.Length];
                for (int i = 0; i < contents.Length; i++)
                {
                    wasActive[i] = contents[i] != null && contents[i].gameObject.activeSelf;
                }

                for (int i = 0; i < contents.Length; i++)
                {
                    if (statsPageOpen || inventoryMenuOpen)
                    {
                        break;   // el jugador abrio el menu: se deja como esta
                    }

                    if (contents[i] == null)
                    {
                        continue;
                    }

                    statsGroup.alpha = 0f;
                    for (int j = 0; j < contents.Length; j++)
                    {
                        if (contents[j] != null)
                        {
                            contents[j].gameObject.SetActive(j == i);
                        }
                    }

                    statsRoot.gameObject.SetActive(true);
                    pages++;
                    yield return null;
                }

                if (!statsPageOpen)
                {
                    statsRoot.gameObject.SetActive(false);
                    for (int i = 0; i < contents.Length; i++)
                    {
                        if (contents[i] != null)
                        {
                            contents[i].gameObject.SetActive(wasActive[i]);
                        }
                    }
                }
            }

            if (rpgPaneCanvas != null && rpgPaneState == RpgPaneState.Closed && !inventoryMenuOpen)
            {
                rpgPaneGroup.alpha = 0f;
                rpgPaneCanvas.gameObject.SetActive(true);
                pages++;
                yield return null;
                if (rpgPaneState == RpgPaneState.Closed)
                {
                    rpgPaneCanvas.gameObject.SetActive(false);
                }
            }

            RpgMod.LogInfo("Precarga del menu RPG: " + pages + " paginas preparadas en " +
                Mathf.RoundToInt((Time.realtimeSinceStartup - started) * 1000f) + " ms.");
        }

        // Carga la fuente y los caracteres que usan las barras y los numeros (invisible, se borra al momento).
        private void PrewarmFonts()
        {
            if (feedbackRoot == null)
            {
                return;
            }

            const string glyphs = "0123456789 /+-!·%:EXPNIVLTOAÉÍÁÓÚ";
            UiLabel normal = CreateLabel(feedbackRoot, "Prewarm", glyphs, 22f, TextAnchor.MiddleCenter);
            UiLabel heading = CreateLabel(feedbackRoot, "Prewarm Heading", glyphs, 22f, TextAnchor.MiddleCenter, LabelFont.Heading);
            normal.color = new Color(1f, 1f, 1f, 0f);
            heading.color = new Color(1f, 1f, 1f, 0f);
            Destroy(normal.gameObject, 0.5f);
            Destroy(heading.gameObject, 0.5f);
        }

        private static void PrewarmClip(ref object clip, Func<Type, object> factory)
        {
            if (clip != null || errorSoundFailed)
            {
                return;
            }

            Type clipType = Type.GetType("UnityEngine.AudioClip, UnityEngine.AudioModule");
            if (clipType != null)
            {
                clip = factory(clipType);
            }
        }
    }
}
