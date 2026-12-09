using System.Collections.Generic;
using System;
using HutongGames.PlayMaker;
using TMProOld;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // 0.1.61: prototipo de una pestaña "RPG" dentro del inventario del juego, entre Amuletos y Mapa, a la que se
    // llega con LT / RT como a las demas y que entra y sale deslizandose. Por ahora tiene 4 botones que suenan al
    // pulsarse; mas adelante se le pasara el contenido del menu del mod.
    //
    // El juego cambia de pestaña con su maquina de estados "Inventory Control" (acciones ListenForPaneRight /
    // ListenForPaneLeft). El mod no la modifica: cuando vas a pasar de Amuletos a Mapa (RT) o de Mapa a Amuletos
    // (LT), retiene ese evento y muestra la pestaña RPG encima; al seguir en la misma direccion le devuelve el
    // evento al juego, y al volver atras solo la quita.
    public sealed partial class RpgMenu
    {
        private enum RpgPaneState
        {
            Closed,
            Opening,
            Open,
            Closing
        }

        private static string[] RpgPaneButtonTitles { get { return TabNames; } }
        private static readonly string[] RpgPaneButtonHintsEs =
        {
            "Reparte tus puntos", "Logros y recompensas", "Árbol de habilidades", "Tu partida en cifras"
        };
        private static readonly string[] RpgPaneButtonHintsEn =
        {
            "Spend your points", "Achievements and rewards", "Skill tree", "Your run in numbers"
        };
        private static string[] RpgPaneButtonHints { get { return Loc.Spanish ? RpgPaneButtonHintsEs : RpgPaneButtonHintsEn; } }

        // 0.1.64: mismo ritmo que las pestañas del juego (unos 0,4 s y la pantalla entera).
        private const float RpgPaneSlideTime = 0.4f;
        private const float RpgPaneSlideDistance = 1920f;

        private RpgPaneState rpgPaneState = RpgPaneState.Closed;
        private float rpgPaneStateTime;
        private int rpgPaneDirection;              // +1: entra desde la derecha (con RT); -1: desde la izquierda (LT)
        private Fsm rpgPaneFsm;
        // 0.1.67: que hace RT / LT desde la pestaña RPG: el evento del juego para ir a la pestaña de ese lado, o
        // null = volver a la pestaña que estaba debajo.
        private FsmEvent rpgPaneOnRight;
        private FsmEvent rpgPaneOnLeft;
        private bool rpgPaneExitRight;              // al salir se pulso RT
        private bool rpgPaneForwardOnClose;         // al salir, el juego pasa a otra pestaña
        private int rpgPaneSelected;
        private int rpgPaneOpenedFrame = -1;

        // 0.1.63: la pestaña del juego que estaba en el centro se desliza fuera (como hace el juego, 31 unidades)
        // y se oculta; los nombres de arriba (centro y esquinas) dicen RPG y sus vecinas.
        private GameObject rpgHiddenPane;
        private Vector3 rpgHiddenPaneHome;
        private Vector3 rpgHiddenPaneExit;
        private GameObject rpgHiddenMapKey;
        private bool rpgHiddenExitsLeft;
        // 0.1.65: el mapa del juego se recoloca solo cada frame (GameMap) y no se dejaba deslizar: se pausa mientras.
        private Behaviour[] rpgPausedMapScripts;
        private readonly GameObject[] rpgPaneNameObjects = new GameObject[3];
        private readonly string[] rpgPaneNameOriginal = new string[3];
        private const float GamePaneSlideWorld = 31f;

        private Canvas rpgPaneCanvas;
        private CanvasGroup rpgPaneGroup;
        private RectTransform rpgPaneContent;
        private readonly Image[] rpgPaneButtonBacks = new Image[4];
        private readonly RectTransform[] rpgPaneButtonRects = new RectTransform[4];
        private readonly UiLabel[] rpgPaneButtonLabels = new UiLabel[4];
        private readonly float[] rpgPaneButtonFlash = new float[4];
        // 0.1.79: pulsacion suave: el brillo sube y baja con curva (antes saltaba de golpe al maximo) y la parte del
        // menu se abre un instante despues, con las tarjetas desvaneciendose.
        private readonly float[] rpgPaneButtonPressAt = { -1f, -1f, -1f, -1f };
        private int rpgPanePendingOpen = -1;
        private bool rpgPaneStatsWasOpen;
        private float rpgPanePendingAt;
        private const float RpgPressRise = 0.09f;
        private const float RpgPressFall = 0.22f;
        private const float RpgPressOpenDelay = 0.13f;
        private readonly Image[] rpgPaneButtonIcons = new Image[4];
        private readonly UiLabel[] rpgPaneButtonInfo = new UiLabel[4];
        private RectTransform rpgPaneSelectBox;
        private Image rpgPaneSelectBoxImage;

        internal static bool IsRpgPaneOpen
        {
            get { return instance != null && instance.rpgPaneState != RpgPaneState.Closed; }
        }

        // 0.1.80: el inventario del juego esta quieto en "Opened" (ni abriendose, ni cambiando de pestaña, ni cerrandose).
        internal static bool InventoryControlOpened
        {
            get
            {
                PlayMakerFSM control = instance != null ? instance.inventoryControl : null;
                return control == null || control.Fsm == null || control.Fsm.ActiveStateName == "Opened";
            }
        }

        // 0.1.80: la pestaña de debajo sigue siendo la pestaña actual del juego (si el juego cambio de pestaña por su
        // cuenta, no se vuelve a poner en el centro: antes aparecia encima de otra pestaña o en la pantalla del juego).
        private bool HiddenPaneStillCurrent()
        {
            PlayMakerFSM control = inventoryControl;
            if (rpgHiddenPane == null || control == null || control.Fsm == null)
            {
                return true;
            }

            GameObject current = FsmObject(control.Fsm, "Current Pane");
            return current == null || current == rpgHiddenPane;
        }

        // 0.1.76: la pestaña RPG se esta deslizando (al entrar o salir) o el juego pasa por debajo a Amuletos.
        internal static bool IsRpgPaneAnimating
        {
            get
            {
                return instance != null && (instance.rpgPaneState == RpgPaneState.Opening ||
                    instance.rpgPaneState == RpgPaneState.Closing || instance.rpgRerouteStep != 0);
            }
        }

        // Llamado desde los parches de ListenForPaneRight / ListenForPaneLeft. Devuelve true si el mod se queda con
        // la pulsacion (el juego no cambia de pestaña).
        internal static bool TryInterceptPane(Fsm fsm, FsmEvent pressedEvent, bool right)
        {
            if (instance == null || fsm == null || pressedEvent == null || !instance.inventoryMenuOpen || IsStatsPageOpen)
            {
                return false;
            }

            // 0.1.101: abriendo con LT / RT (sin pasar por F6) el mod no tenia aun la maquina del inventario.
            if (instance.inventoryControl == null && fsm.Owner is PlayMakerFSM controlOwner)
            {
                instance.inventoryControl = controlOwner;
            }

            if (instance.rpgPaneState != RpgPaneState.Closed)
            {
                return true;   // con la pestaña RPG puesta, el juego no cambia de pestaña
            }

            HeroActions actions = InputHandler.Instance != null ? InputHandler.Instance.inputActions : null;
            if (actions == null)
            {
                return false;
            }

            bool pressed = right
                ? actions.paneRight != null && actions.paneRight.WasPressed
                : actions.paneLeft != null && actions.paneLeft.WasPressed;
            if (!pressed)
            {
                return false;
            }

            string current = fsm.ActiveStateName ?? string.Empty;
            string target = TransitionTarget(fsm, pressedEvent);
            // 0.1.62: el juego tiene todas las pestañas cargadas una al lado de otra y las gira (el estado es siempre
            // "Opened" -> "Set R/L Increment"): la pestaña actual es la que esta en el centro.
            GameObject currentPane = FsmObject(fsm, "Current Pane");
            string pane = currentPane != null ? currentPane.name : CurrentPaneName(fsm);
            LogPanePress(fsm, current, target, right, pane);

            // RT en Amuletos (la siguiente es el Mapa) o LT en el Mapa: ahi va la pestaña RPG.
            bool insert = right ? IsLeftOfRpg(fsm, pane) : IsRightOfRpg(fsm, pane) || IsSingleGamePane(fsm);
            if (!insert)
            {
                return false;
            }

            // 0.1.79: con el mapa acercado (u otro submenu) no se pasa a la pestaña RPG ni a ninguna otra.
            if (PaneBusyLogged(currentPane))
            {
                return true;
            }

            // 0.1.103: con solo el Inventario no se guarda el evento del juego (RT desde la RPG lo mandaba y el juego
            // movia el Inventario fuera de la pantalla); LT / RT desde la RPG vuelven al Inventario.
            if (IsSingleGamePane(fsm))
            {
                instance.OpenRpgPane(fsm, null, null, right, false);
            }
            else if (right)
            {
                instance.OpenRpgPane(fsm, pressedEvent, null, true, false);
            }
            else
            {
                instance.OpenRpgPane(fsm, null, pressedEvent, false, false);
            }

            PlayArrowAnim(right);
            return true;
        }

        private static GameObject FsmObject(Fsm fsm, string name)
        {
            try
            {
                FsmGameObject variable = fsm.Variables.FindFsmGameObject(name);
                return variable != null ? variable.Value : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool ContainsWord(string text, string word)
        {
            return !string.IsNullOrEmpty(text) && text.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // 0.1.100: la pestaña RPG va siempre justo despues del Inventario (Inventario > RPG > Amuletos > Diario >
        // Mapa), la unica pestaña que existe desde el principio. Con solo el Inventario (inicio del juego) el juego no
        // cambia de pestaña: el mod pone igualmente las flechas y "RPG" a los lados y lleva LT / RT a la RPG.
        // Numeros de pestaña del juego: 0 Inventario, 1 Amuletos, 2 Diario, 3 Mapa ("Current Pane Num",
        // "L/R Pane Number"; con una sola pestaña, las dos vecinas son ella misma).
        private const int InvPaneNumber = 0;
        private const int MapPaneNumber = 3;
        private static readonly string[] GamePaneNames = { "Inv", "Charms", "Journal", "Map" };

        private static int FsmIntValue(Fsm fsm, string name)
        {
            try
            {
                FsmInt variable = fsm != null ? fsm.Variables.FindFsmInt(name) : null;
                return variable != null ? variable.Value : -1;
            }
            catch (Exception)
            {
                return -1;
            }
        }

        // La pestaña del centro es la que queda a la izquierda de la RPG: el Inventario.
        private static bool IsLeftOfRpg(Fsm fsm, string pane)
        {
            int current = FsmIntValue(fsm, "Current Pane Num");
            return current >= 0 ? current == InvPaneNumber : ContainsWord(pane, "inv");
        }

        // La de la derecha de la RPG: la que tiene al Inventario a su izquierda (Amuletos, o la siguiente que haya).
        private static bool IsRightOfRpg(Fsm fsm, string pane)
        {
            int current = FsmIntValue(fsm, "Current Pane Num");
            int left = FsmIntValue(fsm, "L Pane Number");
            if (current >= 0 && left >= 0)
            {
                return current != InvPaneNumber && left == InvPaneNumber;
            }

            return ContainsWord(pane, "charm");
        }

        // Solo existe el Inventario (inicio del juego): sus dos vecinas son el mismo.
        private static bool IsSingleGamePane(Fsm fsm)
        {
            int current = FsmIntValue(fsm, "Current Pane Num");
            return current == InvPaneNumber && FsmIntValue(fsm, "L Pane Number") == current &&
                FsmIntValue(fsm, "R Pane Number") == current;
        }

        private static string TransitionTarget(Fsm fsm, FsmEvent fsmEvent)
        {
            FsmState state = fsm.ActiveState;
            FsmTransition[] transitions = state != null ? state.Transitions : null;
            for (int i = 0; transitions != null && i < transitions.Length; i++)
            {
                if (transitions[i] != null && transitions[i].EventName == fsmEvent.Name)
                {
                    return transitions[i].ToState ?? string.Empty;
                }
            }

            // 0.1.70: tambien las transiciones globales (eventos que llegan desde otras maquinas).
            FsmTransition[] globals = fsm.GlobalTransitions;
            for (int i = 0; globals != null && i < globals.Length; i++)
            {
                if (globals[i] != null && globals[i].EventName == fsmEvent.Name)
                {
                    return globals[i].ToState ?? string.Empty;
                }
            }

            return string.Empty;
        }

        // ---- 0.1.70: cambiar de pestaña con las flechas / la cruceta (el cursor llega a la flecha del borde y
        // la pestaña manda su propio evento a "Inventory Control", sin pasar por RT / LT). Se mira cualquier evento
        // de "Inventory Control" que lleve a cambiar de pestaña. ----
        private static bool paneEventBypass;
        private static int loggedInventoryEvents;
        private static readonly HashSet<string> loggedInventoryEventKeys = new HashSet<string>();

        // +1: a la pestaña de la derecha; -1: a la de la izquierda; 0: no cambia de pestaña.
        private static int PaneChangeDirection(Fsm fsm, FsmEvent fsmEvent, string target)
        {
            FsmEvent right = ListenerEvent(fsm, "Opened", "ListenForPaneRight");
            FsmEvent left = ListenerEvent(fsm, "Opened", "ListenForPaneLeft");
            string rightTarget = right != null ? TransitionTargetFrom(fsm, "Opened", right) : string.Empty;
            string leftTarget = left != null ? TransitionTargetFrom(fsm, "Opened", left) : string.Empty;
            if (!string.IsNullOrEmpty(target))
            {
                if (target == rightTarget)
                {
                    return 1;
                }

                if (target == leftTarget)
                {
                    return -1;
                }
            }

            string name = (fsmEvent.Name ?? string.Empty).ToUpperInvariant();
            string state = (target ?? string.Empty).ToUpperInvariant();
            bool paneWord = name.Contains("PANE") || state.Contains("PANE") || state.Contains("INCREMENT");
            if (!paneWord)
            {
                return 0;
            }

            if (name.EndsWith(" R") || name.Contains("RIGHT") || state.Contains("SET R ") || state.EndsWith(" R") || state.Contains("RIGHT"))
            {
                return 1;
            }

            if (name.EndsWith(" L") || name.Contains("LEFT") || state.Contains("SET L ") || state.EndsWith(" L") || state.Contains("LEFT"))
            {
                return -1;
            }

            return 0;
        }

        private static string TransitionTargetFrom(Fsm fsm, string stateName, FsmEvent fsmEvent)
        {
            FsmState[] states = fsm.States;
            for (int s = 0; states != null && s < states.Length; s++)
            {
                if (states[s] == null || states[s].Name != stateName)
                {
                    continue;
                }

                FsmTransition[] transitions = states[s].Transitions;
                for (int i = 0; transitions != null && i < transitions.Length; i++)
                {
                    if (transitions[i] != null && transitions[i].EventName == fsmEvent.Name)
                    {
                        return transitions[i].ToState ?? string.Empty;
                    }
                }
            }

            return string.Empty;
        }

        // Llamado antes de que "Inventory Control" procese un evento. Devuelve false si el mod se queda con el.
        internal static bool FilterInventoryEvent(Fsm fsm, FsmEvent fsmEvent, FsmEventData eventData)
        {
            if (paneEventBypass || instance == null || fsm == null || fsmEvent == null || !instance.inventoryMenuOpen)
            {
                return true;
            }

            if (fsm.Name != "Inventory Control")
            {
                return true;
            }

            string target;
            int direction;
            try
            {
                target = TransitionTarget(fsm, fsmEvent);
                direction = PaneChangeDirection(fsm, fsmEvent, target);
            }
            catch (Exception)
            {
                return true;
            }

            string key = fsm.ActiveStateName + "|" + fsmEvent.Name;
            if (loggedInventoryEvents < 40 && loggedInventoryEventKeys.Add(key))
            {
                loggedInventoryEvents++;
                RpgMod.LogInfo("Inventario: evento \"" + fsmEvent.Name + "\" en el estado \"" + fsm.ActiveStateName +
                    "\" -> \"" + target + "\" (cambio de pestaña: " + (direction > 0 ? "derecha" : direction < 0 ? "izquierda" : "no") + ").");
            }

            if (direction == 0)
            {
                return true;
            }

            if (IsStatsPageOpen || instance.rpgPaneState != RpgPaneState.Closed)
            {
                return false;   // con la pestaña RPG puesta, el juego no cambia de pestaña por su cuenta
            }

            if (fsm.Owner is PlayMakerFSM owner)
            {
                instance.inventoryControl = owner;
            }

            GameObject currentPane = FsmObject(fsm, "Current Pane");
            string pane = currentPane != null ? currentPane.name : CurrentPaneName(fsm);
            bool insert = direction > 0 ? IsLeftOfRpg(fsm, pane) : IsRightOfRpg(fsm, pane) || IsSingleGamePane(fsm);
            if (!insert)
            {
                return true;
            }

            // 0.1.71: quien manda el evento (la pestaña cuyo cursor llego a la flecha). Si no es la pestaña del
            // centro, el evento se deja pasar como en el juego.
            Fsm sender = FsmExecutionStack.ExecutingFsm;
            if (sender == null && eventData != null)
            {
                sender = eventData.SentByFsm;
            }

            if (sender == fsm)
            {
                sender = null;
            }

            GameObject senderPane = sender != null ? PaneOf(fsm, sender.GameObject) : null;
            if (senderPane != null && currentPane != null && senderPane != currentPane)
            {
                RpgMod.LogInfo("Inventario: \"" + fsmEvent.Name + "\" de la pestaña \"" + senderPane.name +
                    "\", que no es la del centro (\"" + pane + "\"); se deja pasar.");
                return true;
            }

            RpgMod.LogInfo("Inventario: pestaña RPG desde \"" + pane + "\" con el evento \"" + fsmEvent.Name + "\"" +
                (sender != null ? " (de " + sender.GameObject.name + "/" + sender.Name + ", estado \"" + sender.ActiveStateName + "\")" : "") + ".");
            if (IsSingleGamePane(fsm))
            {
                instance.OpenRpgPane(fsm, null, null, direction > 0, false);
            }
            else if (direction > 0)
            {
                instance.OpenRpgPane(fsm, fsmEvent, null, true, false);
            }
            else
            {
                instance.OpenRpgPane(fsm, null, fsmEvent, false, false);
            }

            instance.RememberPaneSender(sender);
            PlayArrowAnim(direction > 0);
            return false;
        }

        // 0.1.79: la pestaña del juego esta en un submenu (mapa acercado, menu de marcas...): sus maquinas "UI ..."
        // estan en un estado que se cierra con cancelar. Ahi no se pasa a la pestaña RPG.
        private static bool IsGamePaneBusy(GameObject pane, out string reason)
        {
            reason = null;
            if (pane == null)
            {
                return false;
            }

            PlayMakerFSM[] fsms = pane.GetComponentsInChildren<PlayMakerFSM>(false);
            for (int i = 0; i < fsms.Length; i++)
            {
                PlayMakerFSM component = fsms[i];
                if (component == null || !component.enabled || component.FsmName == null ||
                    !component.FsmName.StartsWith("UI ", StringComparison.Ordinal))
                {
                    continue;
                }

                FsmState state = component.Fsm != null ? component.Fsm.ActiveState : null;
                FsmTransition[] transitions = state != null ? state.Transitions : null;
                for (int t = 0; transitions != null && t < transitions.Length; t++)
                {
                    string eventName = transitions[t] != null ? transitions[t].EventName : null;
                    if (eventName == "UI CANCEL" || eventName == "INVENTORY CANCEL")
                    {
                        reason = component.gameObject.name + "/" + component.FsmName + " en \"" + state.Name + "\"";
                        return true;
                    }
                }

                string name = state != null ? state.Name : string.Empty;
                if (name.IndexOf("Zoom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    name.IndexOf("Marker", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    reason = component.gameObject.name + "/" + component.FsmName + " en \"" + name + "\"";
                    return true;
                }
            }

            return false;
        }

        private static float lastBusyLogAt = -10f;

        private static bool PaneBusyLogged(GameObject pane)
        {
            string reason;
            if (!IsGamePaneBusy(pane, out reason))
            {
                return false;
            }

            if (Time.unscaledTime - lastBusyLogAt > 2f)
            {
                lastBusyLogAt = Time.unscaledTime;
                RpgMod.LogInfo("Inventario: la pestaña \"" + pane.name + "\" esta en un submenu (" + reason + "); no se pasa a la pestaña RPG.");
            }

            return true;
        }

        // La pestaña (hijo directo del inventario) a la que pertenece un objeto.
        private static GameObject PaneOf(Fsm control, GameObject target)
        {
            Transform root = control != null && control.GameObject != null ? control.GameObject.transform : null;
            Transform current = target != null ? target.transform : null;
            while (current != null && root != null)
            {
                if (current.parent == root)
                {
                    return current.gameObject;
                }

                current = current.parent;
            }

            return null;
        }

        // ---- 0.1.71: la pestaña que mando "MOVE PANE" se queda esperando el cambio de pestaña; si se vuelve a ella
        // desde la RPG, su cursor se devuelve a la flecha (antes las flechas dejaban de responder). ----
        private Fsm rpgPaneSender;
        private string rpgPaneSenderReturn;
        private static int loggedSenderDumps;

        private void RememberPaneSender(Fsm sender)
        {
            rpgPaneSender = sender;
            rpgPaneSenderReturn = null;
            if (sender == null)
            {
                return;
            }

            try
            {
                string sending = sender.ActiveStateName;
                rpgPaneSenderReturn = InputStateBefore(sender, sending);
                if (string.IsNullOrEmpty(rpgPaneSenderReturn) && sender.PreviousActiveState != null)
                {
                    rpgPaneSenderReturn = sender.PreviousActiveState.Name;
                }

                RpgMod.LogInfo("Inventario: la pestaña volverá al estado \"" + rpgPaneSenderReturn + "\" de " + sender.Name +
                    " (manda el evento en \"" + sending + "\", antes \"" +
                    (sender.PreviousActiveState != null ? sender.PreviousActiveState.Name : "") + "\").");
                if (loggedSenderDumps < 2)
                {
                    loggedSenderDumps++;
                    DumpFsm(sender);
                }
            }
            catch (Exception exception)
            {
                RpgMod.LogWarning("Inventario: no se pudo leer la pestaña que cambia: " + exception.Message);
            }
        }

        // El estado donde la pestaña espera la pulsacion antes de mandar el evento: subiendo por las transiciones
        // que llevan al estado que lo manda, la primera que no es FINISHED (una tecla / boton).
        private static string InputStateBefore(Fsm fsm, string stateName)
        {
            string target = stateName;
            for (int step = 0; step < 5 && !string.IsNullOrEmpty(target); step++)
            {
                string finishedFrom = null;
                FsmState[] states = fsm.States;
                for (int s = 0; states != null && s < states.Length; s++)
                {
                    FsmTransition[] transitions = states[s] != null ? states[s].Transitions : null;
                    for (int i = 0; transitions != null && i < transitions.Length; i++)
                    {
                        if (transitions[i] == null || transitions[i].ToState != target)
                        {
                            continue;
                        }

                        if (transitions[i].EventName != "FINISHED")
                        {
                            return states[s].Name;
                        }

                        if (finishedFrom == null)
                        {
                            finishedFrom = states[s].Name;
                        }
                    }
                }

                target = finishedFrom;
            }

            return null;
        }

        private static void DumpFsm(Fsm fsm)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            text.Append("Inventario: maquina ").Append(fsm.GameObject != null ? fsm.GameObject.name : "?").Append('/').Append(fsm.Name).Append(':');
            FsmState[] states = fsm.States;
            for (int s = 0; states != null && s < states.Length; s++)
            {
                if (states[s] == null)
                {
                    continue;
                }

                text.Append("\n  ").Append(states[s].Name).Append(':');
                FsmTransition[] transitions = states[s].Transitions;
                for (int i = 0; transitions != null && i < transitions.Length; i++)
                {
                    if (transitions[i] != null)
                    {
                        text.Append(' ').Append(transitions[i].EventName).Append("->").Append(transitions[i].ToState).Append(';');
                    }
                }
            }

            RpgMod.LogInfo(text.ToString());
        }

        // Al volver a la pestaña de debajo (no hacia delante), su cursor vuelve a donde estaba.
        private void ReleasePaneSender(bool restore)
        {
            Fsm sender = rpgPaneSender;
            string state = rpgPaneSenderReturn;
            rpgPaneSender = null;
            rpgPaneSenderReturn = null;
            if (!restore || sender == null || string.IsNullOrEmpty(state))
            {
                return;
            }

            try
            {
                if (sender.ActiveStateName != state)
                {
                    RpgMod.LogInfo("Inventario: " + sender.Name + " vuelve de \"" + sender.ActiveStateName + "\" a \"" + state + "\".");
                    paneEventBypass = false;
                    sender.SetState(state);
                }
            }
            catch (Exception exception)
            {
                RpgMod.LogWarning("Inventario: no se pudo devolver la pestaña a su estado: " + exception.Message);
            }
        }

        private static int loggedPanePresses;
        private static int loggedPaneLayouts;
        private static readonly string[] PaneWords = { "inv", "charm", "map", "journal" };

        // Pestaña del centro: entre los hijos del objeto del inventario cuyo nombre parece una pestaña, la mas
        // cercana al centro en horizontal.
        private static string CurrentPaneName(Fsm fsm)
        {
            GameObject inventory = fsm != null ? fsm.GameObject : null;
            if (inventory == null)
            {
                return string.Empty;
            }

            Transform root = inventory.transform;
            string best = string.Empty;
            float bestDistance = float.MaxValue;
            System.Text.StringBuilder layout = loggedPaneLayouts >= 6 ? null : new System.Text.StringBuilder();
            // Hijos y nietos (por si las pestañas van dentro de un contenedor que se mueve); distancia en el mundo
            // respecto al centro del inventario.
            for (int i = 0; i < root.childCount; i++)
            {
                Transform child = root.GetChild(i);
                ConsiderPane(root, child, layout, ref best, ref bestDistance);
                for (int j = 0; j < child.childCount && child.gameObject.activeSelf; j++)
                {
                    Transform grandChild = child.GetChild(j);
                    if (LooksLikePane(grandChild.name))
                    {
                        ConsiderPane(root, grandChild, layout, ref best, ref bestDistance);
                    }
                }
            }

            if (layout != null)
            {
                if (loggedPaneLayouts++ == 0)
                {
                    LogFsmVariables(fsm);
                }

                RpgMod.LogInfo("Inventario, pestañas: " + layout);
            }

            return best;
        }

        private static void ConsiderPane(Transform root, Transform pane, System.Text.StringBuilder layout, ref string best,
            ref float bestDistance)
        {
            float x = pane.position.x - root.position.x;
            if (layout != null)
            {
                layout.Append(pane.parent == root ? string.Empty : pane.parent.name + "/").Append(pane.name)
                    .Append(pane.gameObject.activeInHierarchy ? string.Empty : " (oculto)")
                    .Append(" x=").Append(x.ToString("0.0")).Append("; ");
            }

            if (!pane.gameObject.activeInHierarchy || !LooksLikePane(pane.name))
            {
                return;
            }

            float distance = Mathf.Abs(x);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = pane.name;
            }
        }

        private static bool LooksLikePane(string name)
        {
            for (int i = 0; i < PaneWords.Length; i++)
            {
                if (ContainsWord(name, PaneWords[i]))
                {
                    return true;
                }
            }

            return false;
        }

        private static void LogFsmVariables(Fsm fsm)
        {
            try
            {
                System.Text.StringBuilder text = new System.Text.StringBuilder();
                FsmVariables variables = fsm.Variables;
                foreach (FsmInt v in variables.IntVariables)
                {
                    text.Append(v.Name).Append('=').Append(v.Value).Append("; ");
                }

                foreach (FsmGameObject v in variables.GameObjectVariables)
                {
                    text.Append(v.Name).Append('=').Append(v.Value != null ? v.Value.name : "-").Append("; ");
                }

                foreach (FsmString v in variables.StringVariables)
                {
                    text.Append(v.Name).Append("=\"").Append(v.Value).Append("\"; ");
                }

                RpgMod.LogInfo("Inventario, variables: " + text);
            }
            catch (Exception exception)
            {
                RpgMod.LogInfo("Inventario, variables: no se pudieron leer (" + exception.Message + ").");
            }
        }

        private static void LogPanePress(Fsm fsm, string current, string target, bool right, string pane)
        {
            if (loggedPanePresses++ >= 40)
            {
                return;
            }

            string ints = string.Empty;
            try
            {
                foreach (FsmInt v in fsm.Variables.IntVariables)
                {
                    ints += v.Name + "=" + v.Value + " ";
                }
            }
            catch (Exception)
            {
            }

            RpgMod.LogInfo("Inventario: " + (right ? "RT" : "LT") + " en la pestaña \"" + pane + "\" (" + fsm.Name +
                ", estado \"" + current + "\" -> \"" + target + "\"; " + ints.Trim() + ").");
        }

        private void OpenRpgPane(Fsm fsm, FsmEvent onRight, FsmEvent onLeft, bool right, bool instant)
        {
            if (rpgPaneRestoreAt >= 0f)
            {
                FinishDeferredRestore();
            }

            EnsureRpgPane();
            RestoreSideLabel();
            ReleasePaneSender(false);
            rpgPaneFsm = fsm;
            rpgPaneOnRight = onRight;
            rpgPaneOnLeft = onLeft;
            rpgPaneDirection = right ? 1 : -1;
            rpgPaneForwardOnClose = false;
            rpgPaneState = instant ? RpgPaneState.Open : RpgPaneState.Opening;
            rpgPaneStateTime = Time.unscaledTime;
            rpgPaneOpenedFrame = Time.frameCount;
            // 0.1.72: el cursor empieza en el lado por el que se entra (desde el Mapa, en la columna derecha), como en
            // las pestañas del juego; antes empezaba siempre arriba a la izquierda y LT / flecha izquierda sacaba enseguida.
            rpgPaneSelected = right ? 0 : 1;
            rpgPanePendingOpen = -1;
            for (int i = 0; i < 4; i++)
            {
                rpgPaneButtonFlash[i] = i == rpgPaneSelected ? 1f : 0f;
                rpgPaneButtonPressAt[i] = -1f;
            }
            CancelReroute();
            BeginHideGamePane(fsm, right);
            // 0.1.65: sin el parpadeo del primer frame (antes se veia un instante con la posicion y opacidad viejas).
            rpgPaneGroup.alpha = 0f;
            rpgPaneContent.anchoredPosition = instant ? Vector2.zero : new Vector2(rpgPaneDirection * RpgPaneSlideDistance, 0f);
            if (instant && rpgHiddenPane != null)
            {
                rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit;
            }

            rpgPaneCanvas.gameObject.SetActive(true);
            RefreshRpgPaneButtons();
            if (rpgPaneSelectBox != null)
            {
                Vector2 position;
                Vector2 size;
                SelectionTarget(rpgPaneSelected, out position, out size);
                rpgPaneSelectBox.anchoredPosition = position;
                rpgPaneSelectBox.sizeDelta = size + new Vector2(22f, 22f);
            }

            // 0.1.77: abriendo desde el juego con F6 / L3 ya suena el inventario al abrirse (antes sonaba doble).
            if (!instant)
            {
                PlayUiSound(UiSound.Select);
            }
        }

        // 0.1.69: despues de que el juego actualice sus pestañas (LateUpdate), la de debajo sigue fuera de la
        // pantalla mientras la RPG esta puesta o se esta cerrando con el inventario.
        private void KeepGamePaneHidden()
        {
            if (rpgHiddenPane == null)
            {
                return;
            }

            bool hold = rpgPaneState == RpgPaneState.Open || (rpgPaneState == RpgPaneState.Closed && rpgPaneFadingOut) ||
                (rpgPaneState == RpgPaneState.Closing && rpgPaneForwardOnClose);
            if (hold)
            {
                rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit;
            }

            HoldReroutePanes();
        }

        // ---- 0.1.73: animacion de la flecha del lateral (el juego la manda a todas sus maquinas al cambiar de
        // pestaña) y el cursor del juego, que se quedaba sobre la flecha con la pestaña RPG puesta. ----
        private static void PlayArrowAnim(bool right)
        {
            paneEventBypass = true;
            try
            {
                PlayMakerFSM.BroadcastEvent(right ? "ARROW R ANIM START" : "ARROW L ANIM START");
            }
            catch (Exception exception)
            {
                RpgMod.LogWarning("Inventario: no se pudo animar la flecha: " + exception.Message);
            }
            finally
            {
                paneEventBypass = false;
            }
        }

        private readonly List<Renderer> rpgHiddenCursorRenderers = new List<Renderer>();
        private readonly List<GameObject> rpgCursorObjects = new List<GameObject>();
        private bool rpgCursorSearched;

        private void HideGameCursor()
        {
            if (rpgPaneState != RpgPaneState.Opening && rpgPaneState != RpgPaneState.Open &&
                !(rpgPaneState == RpgPaneState.Closing && rpgPaneForwardOnClose))
            {
                return;
            }

            if (!rpgCursorSearched || rpgCursorPane != rpgHiddenPane || rpgCursorPane2 != rpgRerouteTo)
            {
                FindGameCursors();
            }

            for (int i = 0; i < rpgCursorObjects.Count; i++)
            {
                GameObject cursor = rpgCursorObjects[i];
                if (cursor == null)
                {
                    continue;
                }

                Renderer[] renderers = cursor.GetComponentsInChildren<Renderer>(true);
                for (int r = 0; r < renderers.Length; r++)
                {
                    if (renderers[r] != null && renderers[r].enabled)
                    {
                        renderers[r].enabled = false;
                        rpgHiddenCursorRenderers.Add(renderers[r]);
                    }
                }
            }
        }

        private void ShowGameCursor()
        {
            for (int i = 0; i < rpgHiddenCursorRenderers.Count; i++)
            {
                if (rpgHiddenCursorRenderers[i] != null)
                {
                    rpgHiddenCursorRenderers[i].enabled = true;
                }
            }

            rpgHiddenCursorRenderers.Clear();
        }

        // 0.1.74: el cursor del juego va dentro de cada pestaña (el inventario no tiene uno propio) y se coloca en el
        // mundo sobre la flecha del marco, asi que no se iba con la pestaña: objetos con "Cursor" en el nombre dentro
        // de la pestaña de debajo (y de Amuletos al pasar por debajo desde Inventario).
        private GameObject rpgCursorPane;
        private GameObject rpgCursorPane2;
        private static readonly HashSet<string> loggedCursorPanes = new HashSet<string>();

        private void FindGameCursors()
        {
            rpgCursorSearched = true;
            rpgCursorPane = rpgHiddenPane;
            rpgCursorPane2 = rpgRerouteTo;
            rpgCursorObjects.Clear();
            AddCursorsIn(rpgHiddenPane);
            AddCursorsIn(rpgRerouteTo);
        }

        private void AddCursorsIn(GameObject pane)
        {
            if (pane == null)
            {
                return;
            }

            System.Text.StringBuilder found = new System.Text.StringBuilder();
            Transform[] all = pane.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] == null || !ContainsWord(all[i].name, "cursor"))
                {
                    continue;
                }

                // Solo el de mas arriba (sus hijos ya van con el).
                bool nested = false;
                for (Transform parent = all[i].parent; parent != null && parent != pane.transform; parent = parent.parent)
                {
                    if (ContainsWord(parent.name, "cursor"))
                    {
                        nested = true;
                        break;
                    }
                }

                if (nested)
                {
                    continue;
                }

                rpgCursorObjects.Add(all[i].gameObject);
                found.Append(all[i].parent != null ? all[i].parent.name + "/" : "").Append(all[i].name).Append(", ");
            }

            if (loggedCursorPanes.Add(pane.name))
            {
                RpgMod.LogInfo("Inventario: cursores del juego en la pestaña \"" + pane.name + "\": " +
                    (found.Length > 0 ? found.ToString().TrimEnd(',', ' ') : "ninguno") + ".");
            }
        }

        // Sale de la pestaña con RT o LT: hacia la pestaña del juego de ese lado, o de vuelta a la de debajo.
        private void CloseRpgPane(bool pressedRight)
        {
            FsmEvent next = pressedRight ? rpgPaneOnRight : rpgPaneOnLeft;
            bool forward = next != null;
            // 0.1.102: de vuelta, la pestaña del juego entra por el lado hacia el que se pulsa (con solo el Inventario,
            // RT desde la RPG lo traia desde la izquierda mientras la RPG se iba a la izquierda).
            if (!forward && pressedRight == rpgHiddenExitsLeft)
            {
                rpgHiddenPaneExit = -rpgHiddenPaneExit;
                rpgHiddenExitsLeft = !rpgHiddenExitsLeft;
            }
            rpgPaneExitRight = pressedRight;
            rpgPaneForwardOnClose = forward;
            rpgPaneState = RpgPaneState.Closing;
            rpgPaneStateTime = Time.unscaledTime;
            RestorePaneNames();
            if (rpgHiddenPane != null)
            {
                // Hacia delante: la pestaña del juego espera fuera de la pantalla y el juego la mueve; de vuelta:
                // entra deslizandose a su sitio.
                rpgHiddenPane.SetActive(true);
                rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit;
            }

            if (rpgHiddenMapKey != null)
            {
                rpgHiddenMapKey.SetActive(true);
            }

            // 0.1.71: de vuelta, la pestaña que mando el cambio con las flechas vuelve a esperar en su flecha.
            ReleasePaneSender(!forward);
            if (!forward)
            {
                // 0.1.73: hacia delante la animacion de la flecha la hace el juego; de vuelta, el mod.
                PlayArrowAnim(pressedRight);
                ShowGameCursor();
            }

            // Sigue hacia delante: el juego pasa a la pestaña siguiente a la vez que la RPG se va.
            if (forward && rpgPaneFsm != null)
            {
                paneEventBypass = true;
                try
                {
                    rpgPaneFsm.Event(next);
                }
                catch (Exception exception)
                {
                    RpgMod.LogWarning("No se pudo pasar a la pestaña siguiente: " + exception.Message);
                }
                finally
                {
                    paneEventBypass = false;
                }
            }

            PlayUiSound(UiSound.Select);
        }

        private void CloseRpgPaneInstant()
        {
            if (rpgPaneState == RpgPaneState.Opening || rpgPaneState == RpgPaneState.Open)
            {
                RestorePaneNames();
                if (rpgHiddenPane != null && HiddenPaneStillCurrent())
                {
                    rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome;
                    rpgHiddenPane.SetActive(true);
                }

                if (rpgHiddenMapKey != null)
                {
                    rpgHiddenMapKey.SetActive(true);
                }
            }
            else if (rpgPaneState == RpgPaneState.Closing && !rpgPaneForwardOnClose && rpgHiddenPane != null)
            {
                rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome;
            }

            ReleasePaneSender(true);
            CancelReroute();
            ShowGameCursor();
            ResumeMapScripts();
            rpgHiddenPane = null;
            rpgHiddenMapKey = null;
            rpgPaneState = RpgPaneState.Closed;
            rpgPaneFsm = null;
            rpgPaneOnRight = null;
            rpgPaneOnLeft = null;
            if (rpgPaneCanvas != null)
            {
                rpgPaneCanvas.gameObject.SetActive(false);
            }
        }

        // ---- 0.1.68: al cerrar el inventario estando en la pestaña RPG, la pestaña del juego sigue escondida hasta
        // que el inventario termina de cerrarse (antes asomaba un instante al cerrar). ----
        private bool rpgPaneFadingOut;
        private bool rpgPaneSawInventoryClosed;
        private float rpgPaneClosedSeenAt;
        private float rpgPaneRestoreAt = -1f;
        private float rpgShortcutGraceUntil = -1f;

        private void BeginCloseWithInventory()
        {
            if (rpgPaneState == RpgPaneState.Closed)
            {
                return;
            }

            ReleasePaneSender(true);
            CancelReroute();
            ShowGameCursor();
            rpgPaneState = RpgPaneState.Closed;
            rpgPaneFadingOut = true;
            // 0.1.69: el juego avisa de que el inventario se cerro al terminar su animacion; hasta entonces la
            // pestaña de debajo sigue escondida (antes se restauraba enseguida y asomaba al cerrar). 3 s de seguridad.
            rpgPaneSawInventoryClosed = false;
            rpgPaneRestoreAt = Time.unscaledTime + 3f;
            rpgPaneFsm = null;
            rpgPaneOnRight = null;
            rpgPaneOnLeft = null;
        }

        private void FinishDeferredRestore()
        {
            rpgPaneRestoreAt = -1f;
            rpgPaneFadingOut = false;
            RestorePaneNames();
            if (rpgHiddenPane != null && HiddenPaneStillCurrent())
            {
                rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome;
                rpgHiddenPane.SetActive(true);
            }
            else if (rpgHiddenPane != null)
            {
                RpgMod.LogInfo("Inventario: \"" + rpgHiddenPane.name + "\" ya no es la pestaña actual; se deja fuera de la pantalla.");
            }

            if (rpgHiddenMapKey != null)
            {
                rpgHiddenMapKey.SetActive(true);
            }

            ResumeMapScripts();
            rpgHiddenPane = null;
            rpgHiddenMapKey = null;
            if (rpgPaneCanvas != null)
            {
                rpgPaneCanvas.gameObject.SetActive(false);
            }
        }

        private void UpdateRpgPane()
        {
            if (rpgPaneState == RpgPaneState.Closed)
            {
                if (rpgPaneFadingOut && rpgPaneGroup != null)
                {
                    rpgPaneGroup.alpha = Mathf.MoveTowards(rpgPaneGroup.alpha, 0f, Time.unscaledDeltaTime * 3.5f);
                    if (rpgHiddenPane != null)
                    {
                        rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit;
                    }
                }

                // Se restaura en cuanto el inventario termina de cerrarse (o al volver a abrirlo).
                if (rpgPaneRestoreAt >= 0f)
                {
                    if (!inventoryMenuOpen && !rpgPaneSawInventoryClosed)
                    {
                        rpgPaneSawInventoryClosed = true;
                        rpgPaneClosedSeenAt = Time.unscaledTime;
                    }

                    // 0.1.75: con el inventario cerrado, la pestaña de debajo sigue fuera de la pantalla y vuelve a su
                    // sitio al abrirlo otra vez (antes volvia al cerrarse y a veces se quedaban cosas de Amuletos, como
                    // "Equipado" y las muescas, en la pantalla del juego). Los 3 s de seguridad, solo si el inventario
                    // no llego a cerrarse.
                    if ((rpgPaneSawInventoryClosed && inventoryMenuOpen) ||
                        (!rpgPaneSawInventoryClosed && Time.unscaledTime >= rpgPaneRestoreAt))
                    {
                        FinishDeferredRestore();
                    }
                }

                return;
            }

            // 0.1.80: la espera de F6 termina en cuanto el inventario se abre (antes duraba 1,5 s aunque se cerrara
            // enseguida, y las tarjetas se quedaban sobre el juego).
            if (inventoryMenuOpen)
            {
                rpgShortcutGraceUntil = -1f;
            }

            bool inGrace = Time.unscaledTime < rpgShortcutGraceUntil;
            if (HeroController.instance == null)
            {
                CloseRpgPaneInstant();
                return;
            }

            if (!inventoryMenuOpen && !inGrace)
            {
                BeginCloseWithInventory();
                return;
            }

            UpdateReroute();
            float t = Mathf.Clamp01((Time.unscaledTime - rpgPaneStateTime) / RpgPaneSlideTime);
            // 0.1.65: entrada y salida suaves por igual (antes la salida arrancaba de golpe y parecia mas rapida).
            float ease = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI);
            if (rpgPaneState == RpgPaneState.Opening)
            {
                rpgPaneContent.anchoredPosition = new Vector2(rpgPaneDirection * RpgPaneSlideDistance * (1f - ease), 0f);
                rpgPaneGroup.alpha = ease;
                if (rpgHiddenPane != null)
                {
                    rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit * ease;
                }

                if (t >= 1f)
                {
                    // 0.1.66: se queda activa fuera de la pantalla (al apagarla, el mapa no volvia a dibujarse).
                    rpgPaneState = RpgPaneState.Open;
                }
            }
            else if (rpgPaneState == RpgPaneState.Closing)
            {
                // Con RT se va hacia la izquierda; con LT, hacia la derecha.
                int exitSide = rpgPaneExitRight ? -1 : 1;
                rpgPaneContent.anchoredPosition = new Vector2(exitSide * RpgPaneSlideDistance * ease, 0f);
                rpgPaneGroup.alpha = 1f - ease;
                if (!rpgPaneForwardOnClose && rpgHiddenPane != null)
                {
                    rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit * (1f - ease);
                }
                if (t >= 1f)
                {
                    CloseRpgPaneInstant();
                    return;
                }
            }
            else
            {
                rpgPaneContent.anchoredPosition = Vector2.zero;
                // El juego puede recolocar su pestaña al terminar de abrirse: se mantiene fuera de la pantalla.
                if (rpgHiddenPane != null)
                {
                    rpgHiddenPane.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit;
                }

                if (IsStatsPageOpen)
                {
                    // 0.1.79: las tarjetas se desvanecen mientras aparece el menu (antes desaparecian de golpe).
                    rpgPaneGroup.alpha = Mathf.MoveTowards(rpgPaneGroup.alpha, 0f, Time.unscaledDeltaTime * 7f);
                    UpdateRpgPaneButtonAnimations();
                    rpgPaneStatsWasOpen = true;
                    return;
                }

                // 0.1.87: al volver de una pagina del menu, los datos de las tarjetas se actualizan (antes la tarjeta
                // elegida seguia diciendo "1 punto sin gastar" hasta moverse a otra).
                if (rpgPaneStatsWasOpen)
                {
                    rpgPaneStatsWasOpen = false;
                    RefreshRpgPaneButtons();
                }

                rpgPaneGroup.alpha = Mathf.MoveTowards(rpgPaneGroup.alpha, 1f, Time.unscaledDeltaTime * 6f);
                // 0.1.88: si el juego cambio de pestaña por debajo (pulsando RT, LT, L3 y B a la vez), la pestaña RPG se
                // quita al instante y queda la del juego, en vez de verse las dos mezcladas.
                if (rpgRerouteStep == 0 && rpgPanePendingOpen < 0 && !HiddenPaneStillCurrent())
                {
                    GameObject current = rpgPaneFsm != null ? FsmObject(rpgPaneFsm, "Current Pane") : null;
                    RpgMod.LogInfo("Inventario: el juego cambio de pestaña por debajo de la RPG (\"" +
                        (rpgHiddenPane != null ? rpgHiddenPane.name : "?") + "\" -> \"" + (current != null ? current.name : "?") +
                        "\"); se quita la pestaña RPG.");
                    CaptureGamePaneNames();
                    CloseRpgPaneInstant();
                    return;
                }

                HandleRpgPaneInput();
            }

            UpdateRpgPaneButtonAnimations();
        }

        private void BeginHideGamePane(Fsm fsm, bool right)
        {
            rpgHiddenPane = FsmObject(fsm, "Current Pane");
            if (rpgHiddenPane == null && IsSingleGamePane(fsm) && fsm.GameObject != null)
            {
                Transform inv = fsm.GameObject.transform.Find("Inv");
                rpgHiddenPane = inv != null ? inv.gameObject : null;
            }
            rpgHiddenMapKey = null;
            if (rpgHiddenPane != null)
            {
                Transform pane = rpgHiddenPane.transform;
                rpgHiddenPaneHome = pane.localPosition;
                // 0.1.101: si ya se sabe donde va la pestaña del centro, se usa ese sitio (no donde este ahora).
                Vector3 rpgPaneHome;
                if (rpgPaneHomes.TryGetValue(rpgHiddenPane.name, out rpgPaneHome) && Mathf.Abs(pane.localPosition.x - rpgPaneHome.x) > 0.05f)
                {
                    RpgMod.LogInfo("Inventario: \"" + rpgHiddenPane.name + "\" no estaba en su sitio al poner la RPG (x " +
                        pane.localPosition.x.ToString("0.00") + "); se usa " + rpgPaneHome.x.ToString("0.00") + ".");
                    rpgHiddenPaneHome = rpgPaneHome;
                }
                Vector3 worldExit = new Vector3(right ? -GamePaneSlideWorld : GamePaneSlideWorld, 0f, 0f);
                rpgHiddenExitsLeft = right;
                rpgHiddenPaneExit = pane.parent != null ? pane.parent.InverseTransformVector(worldExit) : worldExit;
                rpgPausedMapScripts = rpgHiddenPane.GetComponentsInChildren<GameMap>(true);
                for (int i = 0; i < rpgPausedMapScripts.Length; i++)
                {
                    if (rpgPausedMapScripts[i] != null && rpgPausedMapScripts[i].enabled)
                    {
                        rpgPausedMapScripts[i].enabled = false;
                    }
                    else
                    {
                        rpgPausedMapScripts[i] = null;
                    }
                }

                if (ContainsWord(rpgHiddenPane.name, "map") && pane.parent != null)
                {
                    Transform key = pane.parent.Find("Map Key");
                    if (key != null && key.gameObject.activeSelf)
                    {
                        rpgHiddenMapKey = key.gameObject;
                        rpgHiddenMapKey.SetActive(false);
                    }
                }
            }

            // Nombres: centro "RPG"; a la izquierda y derecha, las pestañas vecinas.
            rpgPaneNameObjects[0] = FsmObject(fsm, "Pane Name Obj");
            rpgPaneNameObjects[1] = FsmObject(fsm, "Pane Name L Obj");
            rpgPaneNameObjects[2] = FsmObject(fsm, "Pane Name R Obj");
            for (int i = 0; i < 3; i++)
            {
                rpgPaneNameOriginal[i] = GetObjectText(rpgPaneNameObjects[i]);
            }

            for (int i = 0; i < 3; i++)
            {
                rpgPaneNameSet[i] = rpgPaneNameOriginal[i];
            }

            string center = rpgPaneNameOriginal[0];
            SetObjectText(rpgPaneNameObjects[0], "RPG");
            rpgPaneNameSet[0] = "RPG";
            if (right)
            {
                SetObjectText(rpgPaneNameObjects[1], center);       // vienes de Amuletos: a la izquierda
                rpgPaneNameSet[1] = center;
            }
            else
            {
                SetObjectText(rpgPaneNameObjects[2], center);       // vienes del Mapa: a la derecha
                rpgPaneNameSet[2] = center;
            }
        }

        // ---- 0.1.71: con la pestaña RPG cerrada, el nombre de la pestaña vecina dice "RPG" (a la derecha en
        // Amuletos, a la izquierda en el Mapa). ----
        private GameObject rpgSideLabel;
        private string rpgSideLabelOriginal;

        private void UpdateSideLabel()
        {
            Fsm fsm = null;
            if (inventoryMenuOpen && rpgPaneState == RpgPaneState.Closed && !rpgPaneFadingOut)
            {
                PlayMakerFSM control = inventoryControl != null ? inventoryControl : null;
                fsm = control != null ? control.Fsm : null;
            }

            GameObject target = null;
            if (fsm != null)
            {
                GameObject currentPane = FsmObject(fsm, "Current Pane");
                string pane = currentPane != null ? currentPane.name : string.Empty;
                if (IsLeftOfRpg(fsm, pane))
                {
                    target = FsmObject(fsm, "Pane Name R Obj");
                }
                else if (IsRightOfRpg(fsm, pane))
                {
                    target = FsmObject(fsm, "Pane Name L Obj");
                }
            }

            if (target != rpgSideLabel)
            {
                RestoreSideLabel();
            }

            if (target == null)
            {
                return;
            }

            string current = GetObjectText(target);
            if (current == null)
            {
                return;
            }

            if (current != "RPG")
            {
                rpgSideLabel = target;
                rpgSideLabelOriginal = current;   // el juego (re)escribio el nombre: se guarda y se cambia
                SetObjectText(target, "RPG");
            }
        }

        private void RestoreSideLabel()
        {
            if (rpgSideLabel != null && rpgSideLabelOriginal != null && GetObjectText(rpgSideLabel) == "RPG")
            {
                SetObjectText(rpgSideLabel, rpgSideLabelOriginal);
            }

            rpgSideLabel = null;
            rpgSideLabelOriginal = null;
        }

        private void ResumeMapScripts()
        {
            if (rpgPausedMapScripts == null)
            {
                return;
            }

            for (int i = 0; i < rpgPausedMapScripts.Length; i++)
            {
                if (rpgPausedMapScripts[i] != null)
                {
                    rpgPausedMapScripts[i].enabled = true;
                }
            }

            rpgPausedMapScripts = null;
        }

        private void RestorePaneNames()
        {
            for (int i = 0; i < 3; i++)
            {
                if (rpgPaneNameObjects[i] != null && rpgPaneNameOriginal[i] != null)
                {
                    SetObjectText(rpgPaneNameObjects[i], rpgPaneNameOriginal[i]);
                }

                rpgPaneNameObjects[i] = null;
                rpgPaneNameOriginal[i] = null;
            }
        }

        private static string GetObjectText(GameObject target)
        {
            if (target == null)
            {
                return null;
            }

            TMP_Text tmp = target.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                return tmp.text;
            }

            Text text = target.GetComponentInChildren<Text>(true);
            return text != null ? text.text : null;
        }

        private static void SetObjectText(GameObject target, string value)
        {
            if (target == null || value == null)
            {
                return;
            }

            TMP_Text tmp = target.GetComponentInChildren<TMP_Text>(true);
            if (tmp != null)
            {
                tmp.text = value;
                return;
            }

            Text text = target.GetComponentInChildren<Text>(true);
            if (text != null)
            {
                text.text = value;
            }
        }

        private void HandleRpgPaneInput()
        {
            if (rpgPanePendingOpen >= 0)
            {
                if (Time.unscaledTime >= rpgPanePendingAt)
                {
                    int tab = rpgPanePendingOpen;
                    rpgPanePendingOpen = -1;
                    OpenEmbeddedStats(tab);
                }

                return;
            }

            if (Time.frameCount == rpgPaneOpenedFrame || StatsJustClosed)
            {
                return;
            }

            HeroActions actions = InputHandler.Instance != null ? InputHandler.Instance.inputActions : null;
            // ESC / B: el juego cierra el inventario; la pestaña RPG se quita a la vez y deja todo como estaba.
            if ((actions != null && actions.menuCancel != null && actions.menuCancel.WasPressed) ||
                Input.GetKeyDown(KeyCode.Escape))
            {
                // 0.1.76: solo si el juego tambien puede cerrar (no mientras pasa a Amuletos por debajo).
                if (rpgRerouteStep == 0 && (rpgPaneFsm == null || rpgPaneFsm.ActiveStateName == "Opened"))
                {
                    BeginCloseWithInventory();
                }

                return;
            }

            bool paneRight = actions != null && actions.paneRight != null && actions.paneRight.WasPressed;
            bool paneLeft = actions != null && actions.paneLeft != null && actions.paneLeft.WasPressed;
            if (paneRight || paneLeft)
            {
                if (rpgRerouteStep == 0)
                {
                    CloseRpgPane(paneRight);
                }

                return;
            }

            bool up = Input.GetKeyDown(KeyCode.UpArrow) || (actions != null && actions.up != null && actions.up.WasPressed);
            bool down = Input.GetKeyDown(KeyCode.DownArrow) || (actions != null && actions.down != null && actions.down.WasPressed);
            bool left = Input.GetKeyDown(KeyCode.LeftArrow) || (actions != null && actions.left != null && actions.left.WasPressed);
            bool right = Input.GetKeyDown(KeyCode.RightArrow) || (actions != null && actions.right != null && actions.right.WasPressed);
            bool submit = Input.GetKeyDown(KeyCode.Return) ||
                (actions != null && actions.menuSubmit != null && actions.menuSubmit.WasPressed);

            int previous = rpgPaneSelected;
            int column = rpgPaneSelected % 2;
            int row = rpgPaneSelected / 2;
            if (up || down)
            {
                row = 1 - row;
            }

            // 0.1.73: pasar del borde de las tarjetas cambia de pestaña (sin cuadro en la flecha); el cursor empieza en
            // el lado por el que se entra, asi que no se sale sin querer.
            if (rpgRerouteStep == 0 && ((right && column == 1) || (left && column == 0)))
            {
                CloseRpgPane(right);
                return;
            }

            if (left || right)
            {
                column = 1 - column;
            }

            rpgPaneSelected = row * 2 + column;
            if (rpgPaneSelected != previous)
            {
                PlayUiSound(UiSound.Select);
                RefreshRpgPaneButtons();
                submit = false;
            }

            if (submit)
            {
                rpgPaneButtonPressAt[rpgPaneSelected] = Time.unscaledTime;
                PlayUiSound(UiSound.Submit);
                // 0.1.66: abre esa parte del menu del mod dentro de la pestaña (0.1.79: tras la pulsacion).
                rpgPanePendingOpen = rpgPaneSelected;
                rpgPanePendingAt = Time.unscaledTime + RpgPressOpenDelay;
            }
        }

        private void RefreshRpgPaneButtons()
        {
            ProgressionData data = RpgMod.SaveData;
            if (data != null)
            {
                SetInfo(0, Loc.T("Nivel ", "Level ") + data.Level + (data.StatPoints > 0
                    ? "  ·  " + data.StatPoints + (data.StatPoints == 1 ? Loc.T(" punto sin gastar", " unspent point") : Loc.T(" puntos sin gastar", " unspent points"))
                    : ""));
                SetInfo(1, RpgPaneButtonHints[1]);
                SetInfo(2, data.AscensionPoints > 0
                    ? data.AscensionPoints + (data.AscensionPoints == 1 ? Loc.T(" punto de ascenso", " ascension point") : Loc.T(" puntos de ascenso", " ascension points"))
                    : RpgPaneButtonHints[2]);
                SetInfo(3, RpgPaneButtonHints[3]);
            }

            for (int i = 0; i < 4; i++)
            {
                bool selected = i == rpgPaneSelected;
                if (rpgPaneButtonLabels[i] != null)
                {
                    rpgPaneButtonLabels[i].color = selected ? Color.white : new Color(0.8f, 0.8f, 0.82f, 1f);
                }

                if (rpgPaneButtonIcons[i] != null)
                {
                    rpgPaneButtonIcons[i].color = selected ? Color.white : new Color(0.75f, 0.75f, 0.78f, 0.85f);
                }

                if (rpgPaneButtonInfo[i] != null)
                {
                    rpgPaneButtonInfo[i].color = selected ? new Color(0.86f, 0.84f, 0.76f, 1f) : new Color(0.62f, 0.62f, 0.66f, 1f);
                }
            }
        }

        private void SetInfo(int index, string text)
        {
            if (rpgPaneButtonInfo[index] != null)
            {
                rpgPaneButtonInfo[index].text = text;
            }
        }

        private const float RpgPaneViewportInset = 95f;
        private const int RpgPaneViewportSoftness = 170;

        // Brillo de la pulsacion: sube suave en RpgPressRise segundos y se apaga suave en RpgPressFall.
        private static float PressCurve(float pressedAt)
        {
            if (pressedAt < 0f)
            {
                return 0f;
            }

            float elapsed = Time.unscaledTime - pressedAt;
            if (elapsed < RpgPressRise)
            {
                return Mathf.SmoothStep(0f, 1f, elapsed / RpgPressRise);
            }

            float fall = (elapsed - RpgPressRise) / RpgPressFall;
            return fall >= 1f ? 0f : Mathf.SmoothStep(1f, 0f, fall);
        }

        private void UpdateRpgPaneButtonAnimations()
        {
            float delta = Time.unscaledDeltaTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 3f);
            for (int i = 0; i < 4; i++)
            {
                if (rpgPaneButtonRects[i] == null)
                {
                    continue;
                }

                bool selected = i == rpgPaneSelected;
                float flash = PressCurve(rpgPaneButtonPressAt[i]);
                float scale = 1f - flash * 0.018f;
                rpgPaneButtonRects[i].localScale = new Vector3(scale, scale, 1f);
                Color rest = selected ? new Color(0.3f, 0.3f, 0.36f, 0.5f) : new Color(0.18f, 0.18f, 0.22f, 0.34f);
                // Color de reposo que cambia suave al moverse entre tarjetas.
                rpgPaneButtonFlash[i] = Mathf.MoveTowards(rpgPaneButtonFlash[i], selected ? 1f : 0f, delta * 7f);
                rest = Color.Lerp(new Color(0.18f, 0.18f, 0.22f, 0.34f), new Color(0.3f, 0.3f, 0.36f, 0.5f),
                    Mathf.SmoothStep(0f, 1f, rpgPaneButtonFlash[i]));
                rpgPaneButtonBacks[i].color = Color.Lerp(rest, new Color(0.62f, 0.6f, 0.56f, 0.58f), flash);
            }

            // El cuadro de seleccion se desliza hasta la tarjeta elegida y late suave.
            if (rpgPaneSelectBox != null)
            {
                Vector2 targetPosition;
                Vector2 targetSize;
                SelectionTarget(rpgPaneSelected, out targetPosition, out targetSize);
                Vector2 size = targetSize + new Vector2(22f, 22f) + Vector2.one * (3f * pulse);
                float follow = 1f - Mathf.Exp(-delta * 18f);
                rpgPaneSelectBox.anchoredPosition = Vector2.Lerp(rpgPaneSelectBox.anchoredPosition, targetPosition, follow);
                rpgPaneSelectBox.sizeDelta = Vector2.Lerp(rpgPaneSelectBox.sizeDelta, size, follow);
                rpgPaneSelectBoxImage.color = new Color(1f, 1f, 1f, 0.75f + 0.25f * pulse);
            }
        }


        // Donde va el cuadro de seleccion: una tarjeta o una de las flechas del lateral (los rombos del marco del
        // inventario, a la altura del centro de la pantalla).
        private void SelectionTarget(int index, out Vector2 position, out Vector2 size)
        {
            RectTransform rect = rpgPaneButtonRects[index];
            position = rect != null ? rect.anchoredPosition : Vector2.zero;
            size = rect != null ? rect.sizeDelta : new Vector2(600f, 190f);
        }

        // ---- 0.1.72: con F6 / L3 desde Inventario, el juego pasa sin que se vea a Amuletos (la pestaña de al lado
        // de la RPG); asi, al salir hacia Amuletos o el Mapa, el juego desliza su pestaña desde el lado correcto
        // (antes desde Inventario el Mapa entraba por la izquierda). ----
        private int rpgRerouteStep;          // 0 nada; 1 esperando a que el inventario termine de abrirse; 2 pasando
        private float rpgRerouteSince;
        private GameObject rpgRerouteFrom;
        private GameObject rpgRerouteTo;
        private string rpgRerouteFromName;
        private bool rpgRerouteRight;

        private bool IsRightOfRpgMap()
        {
            return rpgRerouteTo != null && ContainsWord(rpgRerouteTo.name, "map") && !ContainsWord(rpgRerouteTo.name, "key");
        }

        // 0.1.99: pasa por debajo a la pestaña vecina de la RPG que este a un paso: a la derecha (Amuletos -> Diario)
        // o a la izquierda (Inventario -> Mapa).
        private void BeginReroute(Fsm fsm, bool right, int targetNumber)
        {
            rpgRerouteStep = 1;
            rpgRerouteSince = Time.unscaledTime;
            rpgRerouteFrom = rpgHiddenPane;
            rpgRerouteFromName = rpgPaneNameOriginal[0];
            rpgRerouteRight = right;
            rpgRerouteTo = null;
            string targetName = targetNumber >= 0 && targetNumber < GamePaneNames.Length ? GamePaneNames[targetNumber] : null;
            Transform root = fsm != null && fsm.GameObject != null ? fsm.GameObject.transform : null;
            for (int i = 0; root != null && targetName != null && i < root.childCount; i++)
            {
                if (string.Equals(root.GetChild(i).name, targetName, StringComparison.OrdinalIgnoreCase))
                {
                    rpgRerouteTo = root.GetChild(i).gameObject;
                    break;
                }
            }

            if (rpgRerouteTo == null || rpgRerouteFrom == null)
            {
                rpgRerouteStep = 0;
            }
        }

        private void CancelReroute()
        {
            rpgRerouteStep = 0;
            rpgRerouteFrom = null;
            rpgRerouteTo = null;
        }

        private void UpdateReroute()
        {
            if (rpgRerouteStep == 0)
            {
                return;
            }

            Fsm fsm = rpgPaneFsm;
            if (fsm == null || rpgPaneState == RpgPaneState.Closed || rpgPaneState == RpgPaneState.Closing ||
                Time.unscaledTime - rpgRerouteSince > 4f)
            {
                if (rpgRerouteStep != 0 && fsm != null && rpgPaneState != RpgPaneState.Closed)
                {
                    RpgMod.LogInfo("Inventario: no se pudo pasar por debajo de la pestaña RPG a la pestaña vecina.");
                }

                CancelReroute();
                return;
            }

            if (rpgRerouteStep == 1)
            {
                if (fsm.ActiveStateName != "Opened")
                {
                    return;
                }

                // 0.1.88: solo si el juego sigue en Inventario (pulsando varios botones a la vez podia haber cambiado).
                if (FsmObject(fsm, "Current Pane") != rpgRerouteFrom)
                {
                    RpgMod.LogInfo("Inventario: el juego ya cambio de pestaña; no se pasa por debajo a la vecina de la RPG.");
                    CancelReroute();
                    return;
                }

                FsmEvent toCharms = ListenerEvent(fsm, "Opened", rpgRerouteRight ? "ListenForPaneRight" : "ListenForPaneLeft");
                if (toCharms == null)
                {
                    CancelReroute();
                    return;
                }

                rpgRerouteStep = 2;
                paneEventBypass = true;
                try
                {
                    fsm.Event(toCharms);
                }
                finally
                {
                    paneEventBypass = false;
                }

                return;
            }

            GameObject current = FsmObject(fsm, "Current Pane");
            if (fsm.ActiveStateName != "Opened" || current != rpgRerouteTo)
            {
                return;
            }

            // Ya en Amuletos: la pestaña de debajo es Amuletos (en el sitio del centro) y la RPG queda como si se
            // hubiera entrado desde Amuletos.
            ResumeMapScripts();
            rpgHiddenPane = rpgRerouteTo;
            if (IsRightOfRpgMap())
            {
                // Igual que al entrar desde el Mapa: sus scripts quietos mientras esta debajo.
                rpgPausedMapScripts = rpgHiddenPane.GetComponentsInChildren<GameMap>(true);
                for (int i = 0; i < rpgPausedMapScripts.Length; i++)
                {
                    if (rpgPausedMapScripts[i] != null && rpgPausedMapScripts[i].enabled)
                    {
                        rpgPausedMapScripts[i].enabled = false;
                    }
                    else
                    {
                        rpgPausedMapScripts[i] = null;
                    }
                }

                Transform mapKey = rpgHiddenPane.transform.parent != null ? rpgHiddenPane.transform.parent.Find("Map Key") : null;
                if (mapKey != null && mapKey.gameObject.activeSelf)
                {
                    rpgHiddenMapKey = mapKey.gameObject;
                    rpgHiddenMapKey.SetActive(false);
                }
            }

            if (rpgRerouteRight)
            {
                rpgPaneOnRight = ListenerEvent(fsm, "Opened", "ListenForPaneRight");
                rpgPaneOnLeft = null;
                rpgPaneDirection = 1;
            }
            else
            {
                rpgPaneOnLeft = ListenerEvent(fsm, "Opened", "ListenForPaneLeft");
                rpgPaneOnRight = null;
                rpgPaneDirection = -1;
            }

            // La pestaña de la que se venia queda al otro lado de la nueva de debajo.
            if (rpgRerouteFromName != null)
            {
                rpgPaneNameOriginal[rpgRerouteRight ? 1 : 2] = rpgRerouteFromName;
            }

            RpgMod.LogInfo("Inventario: \"" + rpgRerouteTo.name + "\" queda debajo de la pestaña RPG (abierta desde \"" +
                (rpgRerouteFrom != null ? rpgRerouteFrom.name : "?") + "\").");
            CancelReroute();
        }

        // 0.1.77: el paso a Amuletos por debajo no suena (sonaba ademas del sonido de la pestaña RPG).
        internal static bool ShouldMuteInventoryAction(FsmStateAction action)
        {
            if (instance == null || instance.rpgRerouteStep != 2 || action == null || instance.inventoryControl == null)
            {
                return false;
            }

            Fsm fsm = action.Fsm;
            GameObject owner = fsm != null ? fsm.GameObject : null;
            return owner != null && owner.transform.IsChildOf(instance.inventoryControl.transform);
        }

        // Mientras pasa a Amuletos, las dos pestañas del juego siguen fuera de la pantalla.
        private void HoldReroutePanes()
        {
            if (rpgRerouteStep == 0)
            {
                return;
            }

            Vector3 away = rpgHiddenPaneHome + rpgHiddenPaneExit;
            float k = 1f;
            if (rpgPaneState == RpgPaneState.Opening)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - rpgPaneStateTime) / RpgPaneSlideTime);
                k = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI);
            }

            if (rpgRerouteFrom != null)
            {
                rpgRerouteFrom.transform.localPosition = rpgHiddenPaneHome + rpgHiddenPaneExit * k;
            }

            if (rpgRerouteTo != null)
            {
                rpgRerouteTo.transform.localPosition = away;
                // 0.1.99: pasando por debajo al Mapa, su leyenda ("Map Key") no se ve hasta salir de la RPG.
                if (IsRightOfRpgMap() && rpgHiddenMapKey == null && rpgRerouteTo.transform.parent != null)
                {
                    Transform key = rpgRerouteTo.transform.parent.Find("Map Key");
                    if (key != null && key.gameObject.activeSelf)
                    {
                        rpgHiddenMapKey = key.gameObject;
                        rpgHiddenMapKey.SetActive(false);
                    }
                }
            }
        }

        // ---- 0.1.72: nombres de arriba con la pestaña RPG puesta. Si el juego los reescribe (al pasar a Amuletos por
        // debajo), se toman sus nombres nuevos y se vuelve a poner "RPG" en el centro y la vecina en su lado. ----
        private readonly string[] rpgPaneNameSet = new string[3];

        private void KeepRpgPaneNames()
        {
            if (inventoryMenuOpen)
            {
                quickMapOpen = false;   // con el inventario abierto, el mapa rapido ya no esta
            }

            if (rpgPaneState != RpgPaneState.Opening && rpgPaneState != RpgPaneState.Open)
            {
                return;
            }

            for (int i = 0; i < 3; i++)
            {
                string current = GetObjectText(rpgPaneNameObjects[i]);
                if (current != null && current != rpgPaneNameSet[i])
                {
                    rpgPaneNameOriginal[i] = current;
                }
            }

            bool fromLeft = rpgPaneDirection > 0;
            SetRpgName(0, "RPG");
            // 0.1.100: con solo el Inventario, a los dos lados de la RPG esta el Inventario.
            if (rpgPaneFsm != null && IsSingleGamePane(rpgPaneFsm))
            {
                SetRpgName(1, rpgPaneNameOriginal[0]);
                SetRpgName(2, rpgPaneNameOriginal[0]);
                return;
            }

            SetRpgName(1, fromLeft ? rpgPaneNameOriginal[0] : rpgPaneNameOriginal[1]);
            SetRpgName(2, fromLeft ? rpgPaneNameOriginal[2] : rpgPaneNameOriginal[0]);
        }

        // Toma los nombres que el juego haya escrito de nuevo (para no volver a poner los viejos al quitar la RPG).
        private void CaptureGamePaneNames()
        {
            for (int i = 0; i < 3; i++)
            {
                string current = GetObjectText(rpgPaneNameObjects[i]);
                if (current != null && current != rpgPaneNameSet[i])
                {
                    rpgPaneNameOriginal[i] = current;
                }
            }
        }

        private void SetRpgName(int index, string value)
        {
            if (rpgPaneNameObjects[index] == null || value == null)
            {
                return;
            }

            if (GetObjectText(rpgPaneNameObjects[index]) != value)
            {
                SetObjectText(rpgPaneNameObjects[index], value);
            }

            rpgPaneNameSet[index] = value;
        }

        // Marco de seleccion: borde fino redondeado con las cuatro esquinas mas marcadas (como los marcos del juego).
        private static Sprite selectionBoxSprite;

        private static Sprite SelectionBoxSprite()
        {
            if (selectionBoxSprite != null)
            {
                return selectionBoxSprite;
            }

            const int size = 96;
            const float radius = 14f;
            const float half = size * 0.5f;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float qx = Mathf.Abs(x + 0.5f - half) - (half - radius - 2f);
                    float qy = Mathf.Abs(y + 0.5f - half) - (half - radius - 2f);
                    float outside = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) +
                        Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    float stroke = Mathf.Clamp01(1.6f - Mathf.Abs(outside + 1f));                 // borde fino
                    bool corner = qx > -radius - 10f && qy > -radius - 10f;                        // zona de esquina
                    float thick = corner ? Mathf.Clamp01(3.2f - Mathf.Abs(outside + 2f)) : 0f;   // esquina gruesa
                    float alpha = Mathf.Max(stroke * 0.7f, thick);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "HollowKnightRPG Selection Box";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            selectionBoxSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(40f, 40f, 40f, 40f));
            selectionBoxSprite.name = texture.name;
            return selectionBoxSprite;
        }

        // ---- 0.1.67: F6 / L3 llevan a la pestaña RPG (el menu aparte ya no existe) ----

        private PlayMakerFSM inventoryControl;

        private PlayMakerFSM FindInventoryControl()
        {
            if (inventoryControl != null)
            {
                return inventoryControl;
            }

            if (rpgPaneFsm != null && rpgPaneFsm.Owner is PlayMakerFSM owned)
            {
                inventoryControl = owned;
                return inventoryControl;
            }

            PlayMakerFSM[] all = Resources.FindObjectsOfTypeAll<PlayMakerFSM>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].FsmName == "Inventory Control" && all[i].gameObject.scene.IsValid())
                {
                    inventoryControl = all[i];
                    break;
                }
            }

            return inventoryControl;
        }

        // Evento de la accion "ListenFor..." (campo wasPressed) de un estado del inventario.
        private static FsmEvent ListenerEvent(Fsm fsm, string stateName, string actionType)
        {
            FsmState state = fsm != null ? fsm.GetState(stateName) : null;
            FsmStateAction[] actions = state != null ? state.Actions : null;
            for (int i = 0; actions != null && i < actions.Length; i++)
            {
                if (actions[i] != null && actions[i].GetType().Name == actionType)
                {
                    System.Reflection.FieldInfo field = actions[i].GetType().GetField("wasPressed");
                    return field != null ? field.GetValue(actions[i]) as FsmEvent : null;
                }
            }

            return null;
        }

        // ---- 0.1.78: mapa rapido abierto (TAB / boton del mapa). Se marca al abrirse y se quita al cerrarse; por
        // si el juego lo cierra por otro camino, caduca al abrirse el inventario, al cambiar de sala o a los 2 minutos. ----
        private static bool quickMapOpen;
        private static float quickMapOpenedAt;

        internal static void SetQuickMapOpen(bool open)
        {
            quickMapOpen = open;
            quickMapOpenedAt = Time.unscaledTime;
        }

        private static bool IsQuickMapOpen()
        {
            if (!quickMapOpen)
            {
                return false;
            }

            if (Time.unscaledTime - quickMapOpenedAt > 120f ||
                (GameManager.instance != null && GameManager.instance.IsInSceneTransition))
            {
                quickMapOpen = false;
            }

            return quickMapOpen;
        }

        private void HandleRpgShortcut()
        {
            if (IsQuickMapOpen() && !inventoryMenuOpen)
            {
                RpgMod.LogInfo("F6: el mapa rapido esta abierto; no se abre el inventario.");
                return;
            }

            PlayMakerFSM control = FindInventoryControl();
            if (statsPageOpen)
            {
                SetStatsPageOpen(false);
            }

            if (inventoryMenuOpen)
            {
                // 0.1.76: como en el juego, mientras una pestaña se desliza no se puede cerrar ni cambiar.
                if (IsRpgPaneAnimating || (control != null && control.Fsm.ActiveStateName != "Opened"))
                {
                    return;
                }

                if (rpgPaneState != RpgPaneState.Closed)
                {
                    // Ya en la pestaña RPG: F6 / L3 cierran el inventario, como el boton del inventario.
                    FsmEvent close = control != null ? ListenerEvent(control.Fsm, control.Fsm.ActiveStateName, "ListenForInventory") : null;
                    if (close != null)
                    {
                        BeginCloseWithInventory();
                        control.Fsm.Event(close);
                    }
                    else
                    {
                        RpgMod.LogInfo("F6: no se encontro el evento para cerrar el inventario.");
                    }
                }
                else if (control != null && control.Fsm.ActiveStateName == "Opened" &&
                    !PaneBusyLogged(FsmObject(control.Fsm, "Current Pane")))
                {
                    OpenRpgPaneFromShortcut(control.Fsm, false);
                }

                return;
            }

            // 0.1.80: no se vuelve a abrir mientras el inventario aun se esta cerrando (ni justo despues).
            if (rpgPaneFadingOut && (!rpgPaneSawInventoryClosed || Time.unscaledTime - rpgPaneClosedSeenAt < 0.3f))
            {
                return;
            }

            if (control == null || !CanOpenStatsPage())
            {
                RpgMod.LogInfo("F6: no se puede abrir el inventario ahora" + (control == null ? " (no se encontro)." : "."));
                return;
            }

            FsmEvent open = ListenerEvent(control.Fsm, control.Fsm.ActiveStateName, "ListenForInventory");
            if (open == null)
            {
                RpgMod.LogInfo("F6: el inventario no escucha ahora (estado \"" + control.Fsm.ActiveStateName + "\").");
                return;
            }

            string before = control.Fsm.ActiveStateName;
            control.Fsm.Event(open);
            // 0.1.83: si el juego no empezo a abrir el inventario (no cambio de estado), no se pone la pestaña RPG
            // (antes las tarjetas salian 1,5 s sobre el juego).
            if (control.Fsm.ActiveStateName == before)
            {
                RpgMod.LogInfo("F6: el juego no abrio el inventario (estado \"" + before + "\").");
                return;
            }

            // 0.1.68: la pestaña RPG se pone ya, antes de que el inventario aparezca (antes asomaba la ultima
            // pestaña un instante).
            rpgShortcutGraceUntil = Time.unscaledTime + 1.5f;
            OpenRpgPaneFromShortcut(control.Fsm, true);
        }

        // 0.1.100: con solo el Inventario el juego no escucha LT / RT: el mod lleva la pulsacion a la pestaña RPG.
        private float rpgControlSearchAt = -10f;
        private bool rpgControlWasOpened;
        private readonly Dictionary<string, Vector3> rpgPaneHomes = new Dictionary<string, Vector3>();
        private int rpgPaneSnapLogs;

        private void UpdateRpgShortcut()
        {
            if (inventoryMenuOpen && inventoryControl == null && Time.unscaledTime - rpgControlSearchAt > 1f)
            {
                rpgControlSearchAt = Time.unscaledTime;
                FindInventoryControl();
            }

            UpdatePaneHome();
            UpdateSinglePaneExtras();
            if (!inventoryMenuOpen || IsStatsPageOpen || rpgPaneState != RpgPaneState.Closed || rpgPaneFadingOut)
            {
                return;
            }

            PlayMakerFSM control = inventoryControl;
            Fsm fsm = control != null ? control.Fsm : null;
            if (fsm == null || fsm.ActiveStateName != "Opened" || !IsSingleGamePane(fsm))
            {
                return;
            }

            HeroActions actions = InputHandler.Instance != null ? InputHandler.Instance.inputActions : null;
            bool right = actions != null && actions.paneRight != null && actions.paneRight.WasPressed;
            bool left = actions != null && actions.paneLeft != null && actions.paneLeft.WasPressed;
            if (!right && !left)
            {
                // 0.1.103: con las flechas / la cruceta, en el juego el cursor pasa a la flecha del borde al no poder
                // ir mas alla. Con solo el Inventario el juego no lo hace: si tras pulsar a un lado el cursor no se
                // movio (o quedo sobre la flecha), se pasa a la pestaña RPG por ese lado.
                if (!CheckDpadEdge(control, fsm, actions, out right))
                {
                    return;
                }

                left = !right;
            }
            else
            {
                rpgDpadPending = 0;
            }

            if (PaneBusyLogged(FsmObject(fsm, "Current Pane")))
            {
                return;
            }

            RpgMod.LogInfo("Inventario: solo existe el Inventario; " + (right ? "derecha" : "izquierda") + " lleva a la pestaña RPG.");
            OpenRpgPane(fsm, null, null, right, false);
            PlayArrowAnim(right);
        }

        // 0.1.101: sitio de la pestaña del centro. Al llegar el inventario a "Opened" (abierto o tras cambiar de
        // pestaña) con la RPG quitada, la pestaña actual esta en su sitio: se apunta. Si despues, en ese mismo estado,
        // la pestaña actual esta fuera de su sitio (se quedo escondida), se devuelve. Antes, si una vez se quedaba
        // fuera, el mod tomaba esa posicion como su sitio y el Inventario se quedaba vacio.
        private void UpdatePaneHome()
        {
            PlayMakerFSM control = inventoryControl;
            Fsm fsm = control != null ? control.Fsm : null;
            bool opened = inventoryMenuOpen && fsm != null && fsm.ActiveStateName == "Opened";
            bool calm = opened && rpgPaneState == RpgPaneState.Closed && !rpgPaneFadingOut && rpgPaneRestoreAt < 0f &&
                rpgRerouteStep == 0;
            GameObject current = calm ? FsmObject(fsm, "Current Pane") : null;
            if (current == null && calm && IsSingleGamePane(fsm))
            {
                Transform inv = control.transform.Find("Inv");
                current = inv != null ? inv.gameObject : null;
            }

            if (calm && current != null)
            {
                Vector3 rpgPaneHome;
                if (!rpgControlWasOpened)
                {
                    rpgPaneHomes[current.name] = current.transform.localPosition;
                }
                else if (rpgPaneHomes.TryGetValue(current.name, out rpgPaneHome) &&
                    Mathf.Abs(current.transform.localPosition.x - rpgPaneHome.x) > 0.05f && IsSingleGamePane(fsm))
                {
                    if (rpgPaneSnapLogs++ < 5)
                    {
                        RpgMod.LogInfo("Inventario: \"" + current.name + "\" estaba fuera de su sitio (x " +
                            current.transform.localPosition.x.ToString("0.00") + " en vez de " + rpgPaneHome.x.ToString("0.00") + "); se devuelve.");
                    }

                    current.transform.localPosition = rpgPaneHome;
                    current.SetActive(true);
                }
            }

            rpgControlWasOpened = opened;
        }

        private int rpgDpadPending;
        private float rpgDpadAt;
        private Vector3 rpgDpadCursorPos;

        private bool CheckDpadEdge(PlayMakerFSM control, Fsm fsm, HeroActions actions, out bool right)
        {
            right = false;
            Transform cursor = control != null ? control.transform.Find("Inv/Cursor") : null;
            if (cursor == null || actions == null)
            {
                rpgDpadPending = 0;
                return false;
            }

            bool pressRight = Input.GetKeyDown(KeyCode.RightArrow) || (actions.right != null && actions.right.WasPressed);
            bool pressLeft = Input.GetKeyDown(KeyCode.LeftArrow) || (actions.left != null && actions.left.WasPressed);
            if (pressRight || pressLeft)
            {
                rpgDpadPending = pressRight ? 1 : -1;
                rpgDpadAt = Time.unscaledTime;
                rpgDpadCursorPos = cursor.position;
                return false;
            }

            if (rpgDpadPending == 0 || Time.unscaledTime - rpgDpadAt < 0.12f)
            {
                return false;
            }

            int direction = rpgDpadPending;
            rpgDpadPending = 0;
            bool moved = (cursor.position - rpgDpadCursorPos).sqrMagnitude > 0.0025f;
            bool onArrow = false;
            Transform arrow = null;
            string arrowName = direction > 0 ? "Arrow Right" : "Arrow Left";
            Transform[] all = control.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length && arrow == null; i++)
            {
                if (all[i] != null && all[i].name == arrowName && PaneOf(fsm, all[i].gameObject) != null &&
                    Array.IndexOf(GamePaneNames, PaneOf(fsm, all[i].gameObject).name) < 0)
                {
                    arrow = all[i];
                }
            }

            if (arrow != null)
            {
                Vector3 delta = cursor.position - arrow.position;
                onArrow = Mathf.Abs(delta.x) < 1.5f && Mathf.Abs(delta.y) < 1.5f;
            }

            if (moved && !onArrow)
            {
                return false;
            }

            right = direction > 0;
            return true;
        }

        // ---- 0.1.100: con solo el Inventario, el juego oculta las flechas y los nombres de los lados. El mod los
        // enseña (con "RPG" en los dos lados) mientras el inventario esta abierto. ----
        private readonly List<GameObject> rpgForcedObjects = new List<GameObject>();
        private readonly Dictionary<GameObject, string> rpgForcedTexts = new Dictionary<GameObject, string>();
        private bool rpgArrowsLogged;

        private void UpdateSinglePaneExtras()
        {
            PlayMakerFSM control = inventoryControl;
            Fsm fsm = control != null ? control.Fsm : null;
            bool single = inventoryMenuOpen && fsm != null && IsSingleGamePane(fsm);
            if (!single)
            {
                RestoreSinglePaneExtras();
                return;
            }

            if (rpgForcedObjects.Count > 0)
            {
                // Ya puestas: el juego podria volver a esconderlas.
                for (int i = 0; i < rpgForcedObjects.Count; i++)
                {
                    if (rpgForcedObjects[i] != null && !rpgForcedObjects[i].activeSelf)
                    {
                        rpgForcedObjects[i].SetActive(true);
                    }
                }

                ForceSideNames(fsm);
                return;
            }

            // Flechas: las piezas del marco que responden a "ARROW L/R ANIM START".
            PlayMakerFSM[] all = control.GetComponentsInChildren<PlayMakerFSM>(true);
            System.Text.StringBuilder found = new System.Text.StringBuilder();
            for (int i = 0; i < all.Length; i++)
            {
                PlayMakerFSM arrow = all[i];
                if (arrow == null || arrow == control || arrow.Fsm == null || !ListensToArrowAnim(arrow.Fsm))
                {
                    continue;
                }

                // Solo las del marco (no las de dentro de cada pestaña).
                GameObject ownerPane = PaneOf(fsm, arrow.gameObject);
                if (ownerPane != null && Array.IndexOf(GamePaneNames, ownerPane.name) >= 0)
                {
                    continue;
                }

                for (Transform node = arrow.transform; node != null && node != control.transform; node = node.parent)
                {
                    if (!node.gameObject.activeSelf)
                    {
                        node.gameObject.SetActive(true);
                        rpgForcedObjects.Add(node.gameObject);
                    }
                }

                found.Append(found.Length > 0 ? ", " : string.Empty).Append(arrow.gameObject.name);
            }

            // 0.1.102: iconos del mando (LT / RT) de los nombres de los lados.
            int icons = 0;
            ActionButtonIcon[] buttonIcons = control.GetComponentsInChildren<ActionButtonIcon>(true);
            for (int i = 0; i < buttonIcons.Length; i++)
            {
                ActionButtonIcon icon = buttonIcons[i];
                if (icon == null || (icon.Action != GlobalEnums.HeroActionButton.MENU_PANE_LEFT &&
                    icon.Action != GlobalEnums.HeroActionButton.MENU_PANE_RIGHT))
                {
                    continue;
                }

                GameObject ownerPane = PaneOf(fsm, icon.gameObject);
                if (ownerPane != null && Array.IndexOf(GamePaneNames, ownerPane.name) >= 0)
                {
                    continue;
                }

                icons++;
                for (Transform node = icon.transform; node != null && node != control.transform; node = node.parent)
                {
                    if (!node.gameObject.activeSelf)
                    {
                        node.gameObject.SetActive(true);
                        rpgForcedObjects.Add(node.gameObject);
                    }
                }
            }

            ForceSideNames(fsm);
            if (!rpgArrowsLogged)
            {
                rpgArrowsLogged = true;
                RpgMod.LogInfo("Inventario: solo el Inventario; iconos LT / RT encontrados: " + icons + ".");
                RpgMod.LogInfo("Inventario: solo el Inventario; flechas del marco: " + (found.Length > 0 ? found.ToString() : "ninguna") +
                    "; piezas que el mod enciende: " + rpgForcedObjects.Count + ".");
            }
        }

        private void ForceSideNames(Fsm fsm)
        {
            string[] names = { "Pane Name L Obj", "Pane Name R Obj" };
            for (int i = 0; i < names.Length; i++)
            {
                GameObject label = FsmObject(fsm, names[i]);
                if (label == null)
                {
                    continue;
                }

                if (!rpgForcedTexts.ContainsKey(label))
                {
                    rpgForcedTexts[label] = GetObjectText(label);
                }

                for (Transform node = label.transform; node != null && node != inventoryControl.transform; node = node.parent)
                {
                    if (!node.gameObject.activeSelf)
                    {
                        node.gameObject.SetActive(true);
                        if (!rpgForcedObjects.Contains(node.gameObject))
                        {
                            rpgForcedObjects.Add(node.gameObject);
                        }
                    }
                }

                // Con la pestaña RPG puesta, sus nombres los lleva KeepRpgPaneNames.
                if (rpgPaneState == RpgPaneState.Closed && GetObjectText(label) != "RPG")
                {
                    SetObjectText(label, "RPG");
                }
            }
        }

        private static bool ListensToArrowAnim(Fsm fsm)
        {
            FsmTransition[] global = fsm.GlobalTransitions;
            for (int i = 0; global != null && i < global.Length; i++)
            {
                string name = global[i] != null ? global[i].EventName : null;
                if (name == "ARROW L ANIM START" || name == "ARROW R ANIM START")
                {
                    return true;
                }
            }

            FsmState[] states = fsm.States;
            for (int s = 0; states != null && s < states.Length; s++)
            {
                FsmTransition[] transitions = states[s] != null ? states[s].Transitions : null;
                for (int t = 0; transitions != null && t < transitions.Length; t++)
                {
                    string name = transitions[t] != null ? transitions[t].EventName : null;
                    if (name == "ARROW L ANIM START" || name == "ARROW R ANIM START")
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private void RestoreSinglePaneExtras()
        {
            if (rpgForcedObjects.Count == 0 && rpgForcedTexts.Count == 0)
            {
                return;
            }

            foreach (KeyValuePair<GameObject, string> pair in rpgForcedTexts)
            {
                if (pair.Key != null && pair.Value != null)
                {
                    SetObjectText(pair.Key, pair.Value);
                }
            }

            for (int i = 0; i < rpgForcedObjects.Count; i++)
            {
                if (rpgForcedObjects[i] != null)
                {
                    rpgForcedObjects[i].SetActive(false);
                }
            }

            rpgForcedObjects.Clear();
            rpgForcedTexts.Clear();
        }

        // La pestaña RPG va entre Amuletos y Mapa: segun la pestaña de debajo, RT / LT siguen a la que toca.
        private void OpenRpgPaneFromShortcut(Fsm fsm, bool instant)
        {
            if (rpgPaneState != RpgPaneState.Closed || fsm == null)
            {
                return;
            }

            FsmEvent right = ListenerEvent(fsm, "Opened", "ListenForPaneRight");
            FsmEvent left = ListenerEvent(fsm, "Opened", "ListenForPaneLeft");
            GameObject current = FsmObject(fsm, "Current Pane");
            string pane = current != null ? current.name : string.Empty;
            int paneLeft = FsmIntValue(fsm, "L Pane Number");
            int paneRight = FsmIntValue(fsm, "R Pane Number");
            if (IsSingleGamePane(fsm))
            {
                OpenRpgPane(fsm, null, null, true, instant);             // solo el Inventario: LT / RT vuelven a el
            }
            else if (IsLeftOfRpg(fsm, pane))
            {
                OpenRpgPane(fsm, right, null, true, instant);            // Inventario: RT sigue; LT vuelve
            }
            else if (IsRightOfRpg(fsm, pane))
            {
                OpenRpgPane(fsm, null, left, false, instant);            // LT: Inventario; RT: vuelve a la de debajo
            }
            else if (paneRight == InvPaneNumber)
            {
                OpenRpgPane(fsm, null, null, true, instant);             // 0.1.100: desde la ultima (Mapa), por debajo
                BeginReroute(fsm, true, InvPaneNumber);                  // pasa al Inventario (un paso a la derecha)
            }
            else if (paneLeft >= 0)
            {
                OpenRpgPane(fsm, null, null, false, instant);            // 0.1.100: desde el Diario, por debajo pasa
                BeginReroute(fsm, false, paneLeft);                      // a Amuletos (un paso a la izquierda)
            }
            else
            {
                OpenRpgPane(fsm, null, null, true, instant);             // otras: vuelve a la de debajo
            }
        }

        private void EnsureRpgPane()
        {
            if (rpgPaneCanvas != null)
            {
                return;
            }

            GameObject canvasObject = new GameObject(
                "HollowKnightRPG Pane",
                typeof(RectTransform),
                typeof(Canvas),
                typeof(CanvasScaler),
                typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            rpgPaneCanvas = canvasObject.GetComponent<Canvas>();
            rpgPaneCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            rpgPaneCanvas.sortingOrder = 31500;
            CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            rpgPaneGroup = canvasObject.GetComponent<CanvasGroup>();
            rpgPaneGroup.interactable = false;
            rpgPaneGroup.blocksRaycasts = false;
            RectTransform root = canvasObject.GetComponent<RectTransform>();

            // Contenido de la pestaña (lo que se desliza).
            // 0.1.81: las tarjetas solo se dibujan dentro del marco del inventario y se funden al llegar a la viñeta
            // negra de los lados (antes pasaban por encima de la viñeta al deslizarse), como las pestañas del juego.
            RectTransform viewport = CreateRect("Viewport", root, Vector2.zero, Vector2.one);
            viewport.offsetMin = new Vector2(RpgPaneViewportInset, 0f);
            viewport.offsetMax = new Vector2(-RpgPaneViewportInset, 0f);
            RectMask2D mask = viewport.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(RpgPaneViewportSoftness, 0);
            rpgPaneContent = CreateRect("Content", viewport, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rpgPaneContent.sizeDelta = new Vector2(1420f, 700f);
            // Sin fondo propio: el inventario ya tiene el suyo (0.1.63).

            // 0.1.69: tarjetas de cristal esmerilado (como los bloqueos de Hitos y Ascension), icono propio de cada
            // parte y un cuadro de seleccion que se desliza hasta la tarjeta elegida.
            IconKind[] icons = { IconKind.MenuStats, IconKind.MenuMilestones, IconKind.MenuAscension, IconKind.MenuSummary };
            for (int i = 0; i < 4; i++)
            {
                int column = i % 2;
                int row = i / 2;
                RectTransform button = CreateRect("Card " + (i + 1), rpgPaneContent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                button.sizeDelta = new Vector2(600f, 190f);
                button.anchoredPosition = new Vector2(column == 0 ? -330f : 330f, row == 0 ? 115f : -115f);
                rpgPaneButtonRects[i] = button;

                Image frost = button.gameObject.AddComponent<Image>();
                frost.sprite = FrostSprite();
                frost.type = Image.Type.Sliced;
                frost.pixelsPerUnitMultiplier = 0.8f;
                frost.raycastTarget = false;
                rpgPaneButtonBacks[i] = frost;

                Image ring = CreateDecorativeImage(button, "Icon Ring", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Color(1f, 1f, 1f, 0.3f));
                ring.sprite = IconFactory.Get(IconKind.DiamondRing);
                ring.rectTransform.sizeDelta = new Vector2(112f, 112f);
                ring.rectTransform.anchoredPosition = new Vector2(88f, 0f);
                Image icon = CreateDecorativeImage(button, "Icon", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Color.white);
                icon.sprite = IconFactory.Get(icons[i]);
                icon.preserveAspect = true;
                icon.rectTransform.sizeDelta = new Vector2(58f, 58f);
                icon.rectTransform.anchoredPosition = new Vector2(88f, 0f);
                rpgPaneButtonIcons[i] = icon;

                UiLabel label = CreateLabel(button, "Title", RpgPaneButtonTitles[i], 34f, TextAnchor.MiddleLeft, LabelFont.Heading);
                Localize(label, TabNamesEs[i], TabNamesEn[i]);
                label.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                label.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                label.rectTransform.pivot = new Vector2(0f, 0.5f);
                label.rectTransform.sizeDelta = new Vector2(-190f, 50f);
                label.rectTransform.anchoredPosition = new Vector2(168f, 28f);
                label.AddShadow();
                rpgPaneButtonLabels[i] = label;

                Image line = CreateDecorativeImage(button, "Line", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Color(1f, 1f, 1f, 0.2f));
                line.rectTransform.sizeDelta = new Vector2(370f, 1.5f);
                line.rectTransform.pivot = new Vector2(0f, 0.5f);
                line.rectTransform.anchoredPosition = new Vector2(168f, 0f);

                UiLabel info = CreateLabel(button, "Info", RpgPaneButtonHints[i], 24f, TextAnchor.MiddleLeft, LabelFont.Body);
                info.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                info.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                info.rectTransform.pivot = new Vector2(0f, 0.5f);
                info.rectTransform.sizeDelta = new Vector2(-190f, 40f);
                info.rectTransform.anchoredPosition = new Vector2(168f, -30f);
                rpgPaneButtonInfo[i] = info;
            }

            // Cuadro de seleccion (marco fino con esquinas marcadas), uno solo que se mueve de tarjeta en tarjeta.
            rpgPaneSelectBox = CreateRect("Selection Box", rpgPaneContent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            Image boxImage = rpgPaneSelectBox.gameObject.AddComponent<Image>();
            boxImage.sprite = SelectionBoxSprite();
            boxImage.type = Image.Type.Sliced;
            boxImage.raycastTarget = false;
            rpgPaneSelectBoxImage = boxImage;

            UiLabel footer = CreateLabel(rpgPaneContent, "Footer", "", 21f,
                TextAnchor.MiddleCenter, LabelFont.Body);
            Localize(footer, "Aceptar: abrir    ·    LT / RT: otras pestañas", "Confirm: open    ·    LT / RT: other tabs");
            footer.rectTransform.anchorMin = new Vector2(0f, 0f);
            footer.rectTransform.anchorMax = new Vector2(1f, 0f);
            footer.rectTransform.pivot = new Vector2(0.5f, 0f);
            footer.rectTransform.sizeDelta = new Vector2(0f, 40f);
            footer.rectTransform.anchoredPosition = new Vector2(0f, 60f);
            footer.color = new Color(0.6f, 0.6f, 0.64f, 1f);

            canvasObject.SetActive(false);
        }

        private static void StretchRect(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
