using System.Collections.Generic;
using GlobalEnums;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.93: textos del mod en el idioma del juego. En español si el juego esta en español; en cualquier otro idioma,
    // en ingles. Se mira el idioma elegido en las opciones del juego (y, sin partida cargada, el del sistema).
    internal static class Loc
    {
        private static int checkedFrame = -1;
        private static bool spanish = true;

        internal static bool Spanish
        {
            get
            {
                int frame = Time.frameCount;
                if (frame != checkedFrame)
                {
                    checkedFrame = frame;
                    spanish = Detect();
                }

                return spanish;
            }
        }

        // Texto en español o en ingles segun el idioma del juego.
        internal static string T(string es, string en)
        {
            return Spanish ? es : en;
        }

        // 0.1.94: el idioma real del juego lo lleva TeamCherry.Localization.Language.CurrentLanguage(); el de las
        // opciones (gameSettings.gameLanguage) no siempre esta puesto (salia ingles hasta cambiar el idioma a mano).
        private static System.Reflection.MethodInfo currentLanguage;
        private static bool currentLanguageSearched;
        private static string lastLoggedLanguage;

        private static string GameLanguageCode()
        {
            if (!currentLanguageSearched)
            {
                currentLanguageSearched = true;
                foreach (System.Reflection.Assembly assembly in System.AppDomain.CurrentDomain.GetAssemblies())
                {
                    System.Type type = assembly.GetType("TeamCherry.Localization.Language", false) ?? assembly.GetType("Language.Language", false);
                    if (type == null)
                    {
                        continue;
                    }

                    currentLanguage = type.GetMethod("CurrentLanguage", System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.Static, null, System.Type.EmptyTypes, null);
                    if (currentLanguage != null)
                    {
                        break;
                    }
                }

                RpgMod.LogInfo("Idioma: " + (currentLanguage != null
                    ? "se lee de " + currentLanguage.DeclaringType.FullName + ".CurrentLanguage()."
                    : "no se encontro Language.CurrentLanguage(); se usan las opciones del juego."));
            }

            if (currentLanguage == null)
            {
                return null;
            }

            try
            {
                object code = currentLanguage.Invoke(null, null);
                return code != null ? code.ToString() : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        private static bool Detect()
        {
            string code = GameLanguageCode();
            if (!string.IsNullOrEmpty(code))
            {
                if (code != lastLoggedLanguage)
                {
                    lastLoggedLanguage = code;
                    RpgMod.LogInfo("Idioma del juego: " + code + ".");
                }

                return code.Equals("ES", System.StringComparison.OrdinalIgnoreCase) ||
                    code.StartsWith("ES_", System.StringComparison.OrdinalIgnoreCase);
            }

            try
            {
                GameManager gm = GameManager.instance;
                if (gm != null && gm.gameSettings != null)
                {
                    return gm.gameSettings.gameLanguage == SupportedLanguages.ES;
                }
            }
            catch (System.Exception)
            {
            }

            return Application.systemLanguage == SystemLanguage.Spanish;
        }
    }

    public sealed partial class RpgMenu
    {
        // Etiquetas de texto fijo (titulos, nombres...): se guardan los dos textos para cambiarlos si se cambia el
        // idioma del juego con el mod en marcha.
        private sealed class LocalizedLabel
        {
            internal UiLabel Label;
            internal string Es;
            internal string En;
        }

        private readonly List<LocalizedLabel> localizedLabels = new List<LocalizedLabel>();
        private bool languageKnown;
        private bool lastSpanish;

        private UiLabel Localize(UiLabel label, string es, string en)
        {
            if (label != null)
            {
                label.text = Loc.T(es, en);
                localizedLabels.Add(new LocalizedLabel { Label = label, Es = es, En = en });
            }

            return label;
        }

        // Cada frame: si el idioma cambio, se reescriben los textos fijos (los demas se rehacen solos).
        private void UpdateLanguage()
        {
            bool spanish = Loc.Spanish;
            if (languageKnown && spanish == lastSpanish)
            {
                return;
            }

            bool changed = languageKnown;
            languageKnown = true;
            lastSpanish = spanish;
            if (!changed)
            {
                return;
            }

            for (int i = localizedLabels.Count - 1; i >= 0; i--)
            {
                LocalizedLabel entry = localizedLabels[i];
                if (entry.Label == null)
                {
                    localizedLabels.RemoveAt(i);
                    continue;
                }

                entry.Label.text = spanish ? entry.Es : entry.En;
            }

            if (statsRoot != null)
            {
                SetStatsTab(statsTab);   // titulos de las pestañas y controles
            }

            if (rpgPaneCanvas != null)
            {
                RefreshRpgPaneButtons();
            }

            RpgMod.LogInfo("Idioma del mod: " + (spanish ? "español" : "inglés") + ".");
        }
    }
}
