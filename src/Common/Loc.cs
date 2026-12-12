using System.Collections.Generic;
using System.Text.RegularExpressions;
using GlobalEnums;
using UnityEngine;

namespace HollowKnightRPG
{
    // Idiomas del juego que tiene el mod. El orden de FR..KO es el de las columnas de LocTable.
    internal enum Lang
    {
        ES,
        EN,
        FR,
        DE,
        IT,
        PT,
        RU,
        ZH,
        JA,
        KO,
        ZH_TW   // 1.0.3: chino tradicional (el juego lo tiene aparte del simplificado)
    }

    // 0.1.93: textos del mod en el idioma del juego.
    // 1.1.0: todos los idiomas del juego. El texto se escribe en español e inglés en el codigo; para el resto de
    // idiomas se busca el texto inglés en LocTable (dentro del DLL, sin archivos externos). Si no esta, sale en inglés.
    internal static class Loc
    {
        internal const int LangCount = 11;
        private static int checkedFrame = -1;
        private static Lang current = Lang.ES;

        internal static Lang Current
        {
            get
            {
                int frame = Time.frameCount;
                if (frame != checkedFrame)
                {
                    checkedFrame = frame;
                    current = Detect();
                }

                return current;
            }
        }

        internal static bool Spanish
        {
            get { return Current == Lang.ES; }
        }

        // Idiomas que escriben los decimales con coma.
        internal static bool DecimalComma
        {
            get
            {
                Lang lang = Current;
                return lang == Lang.ES || lang == Lang.FR || lang == Lang.DE || lang == Lang.IT ||
                    lang == Lang.PT || lang == Lang.RU;
            }
        }

        // Numero ya formateado con punto ("0.25") -> con coma si el idioma la usa.
        internal static string Decimal(string invariantText)
        {
            return DecimalComma ? invariantText.Replace('.', ',') : invariantText;
        }

        // Texto en el idioma del juego.
        internal static string T(string es, string en)
        {
            return In(Current, es, en);
        }

        internal static string In(Lang lang, string es, string en)
        {
            switch (lang)
            {
                case Lang.ES:
                    return es;
                case Lang.EN:
                    return en;
                default:
                    return Translate(en, lang);
            }
        }

        // Texto con huecos {0}, {1}...
        internal static string F(string es, string en, params object[] args)
        {
            return string.Format(T(es, en), args);
        }

        // Lista traducida elemento a elemento (se guarda por idioma).
        private static readonly Dictionary<string[], string[][]> arrayCache = new Dictionary<string[], string[][]>();

        internal static string[] Array(string[] es, string[] en)
        {
            Lang lang = Current;
            if (lang == Lang.ES)
            {
                return es;
            }

            if (lang == Lang.EN)
            {
                return en;
            }

            string[][] perLang;
            if (!arrayCache.TryGetValue(en, out perLang))
            {
                perLang = new string[LangCount][];
                arrayCache[en] = perLang;
            }

            string[] result = perLang[(int)lang];
            if (result == null)
            {
                result = new string[en.Length];
                for (int i = 0; i < en.Length; i++)
                {
                    result[i] = Translate(en[i], lang);
                }

                perLang[(int)lang] = result;
            }

            return result;
        }

        // Todas las versiones de un texto (para quitar del juego un texto que puso el mod en otro idioma).
        internal static string[] AllVariants(string es, string en)
        {
            List<string> list = new List<string>();
            foreach (Lang lang in (Lang[])System.Enum.GetValues(typeof(Lang)))
            {
                string text = In(lang, es, en);
                if (!list.Contains(text))
                {
                    list.Add(text);
                }
            }

            return list.ToArray();
        }

        // ---------------------------------------------------------------------------------------------------------
        // Traduccion desde el inglés.

        private static Dictionary<string, string[]> exact;
        private static Dictionary<string, string[]> ignoreCase;
        private static List<KeyValuePair<Regex, string[]>> templates;
        private static readonly Dictionary<string, string>[] cache = new Dictionary<string, string>[LangCount];
        private static readonly HashSet<string> missingLogged = new HashSet<string>();

        private static void BuildTable()
        {
            exact = new Dictionary<string, string[]>(System.StringComparer.Ordinal);
            ignoreCase = new Dictionary<string, string[]>(System.StringComparer.OrdinalIgnoreCase);
            templates = new List<KeyValuePair<Regex, string[]>>();
            string[] data = LocTable.Data;
            const int columns = LocTable.Columns;
            for (int i = 0; i + columns <= data.Length; i += columns)
            {
                string key = data[i];
                string[] values = new string[columns - 1];
                System.Array.Copy(data, i + 1, values, 0, columns - 1);
                exact[key] = values;
                if (!ignoreCase.ContainsKey(key))
                {
                    ignoreCase[key] = values;
                }

                if (key.IndexOf("{0}", System.StringComparison.Ordinal) >= 0)
                {
                    string pattern = "^" + Regex.Escape(key) + "$";
                    pattern = Regex.Replace(pattern, @"\\\{(\d)}", "(?<g$1>.+?)");
                    templates.Add(new KeyValuePair<Regex, string[]>(
                        new Regex(pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant), values));
                }
            }

            RpgMod.LogInfo("Traducciones: " + exact.Count + " textos, " + templates.Count + " plantillas.");
        }

        internal static string Translate(string en, Lang lang)
        {
            if (string.IsNullOrEmpty(en) || lang == Lang.EN || lang == Lang.ES)
            {
                return en;
            }

            if (exact == null)
            {
                BuildTable();
            }

            int column = (int)lang - (int)Lang.FR;
            Dictionary<string, string> langCache = cache[(int)lang];
            if (langCache == null)
            {
                langCache = new Dictionary<string, string>(System.StringComparer.Ordinal);
                cache[(int)lang] = langCache;
            }

            string result;
            if (langCache.TryGetValue(en, out result))
            {
                return result;
            }

            result = Lookup(en, column, lang, 0);
            if (langCache.Count < 4000)
            {
                langCache[en] = result;
            }

            return result;
        }

        private static string Lookup(string en, int column, Lang lang, int depth)
        {
            string[] values;
            if (exact.TryGetValue(en, out values))
            {
                return values[column];
            }

            // Textos en mayusculas ("FURIA" / "FURY"): se busca sin distinguir y se pasa a mayusculas.
            if (HasLetters(en) && en == en.ToUpperInvariant() && ignoreCase.TryGetValue(en, out values))
            {
                return values[column].ToUpperInvariant();
            }

            // Plantillas con numeros o nombres ("+8% Geo", "Fury level 2 unlocks at level 20").
            if (depth < 2)
            {
                for (int i = 0; i < templates.Count; i++)
                {
                    Match match = templates[i].Key.Match(en);
                    if (!match.Success)
                    {
                        continue;
                    }

                    object[] args = new object[10];
                    for (int g = 0; g < args.Length; g++)
                    {
                        Group group = match.Groups["g" + g];
                        args[g] = group.Success ? Lookup(group.Value, column, lang, depth + 1) : string.Empty;
                    }

                    try
                    {
                        return string.Format(templates[i].Value[column], args);
                    }
                    catch (System.FormatException)
                    {
                        return en;
                    }
                }
            }

            if (depth == 0 && HasLetters(en) && missingLogged.Count < 200 && missingLogged.Add(en))
            {
                RpgMod.LogInfo("Traduccion pendiente (" + lang + "): \"" + en.Replace("\n", "\\n") + "\"");
            }

            return en;
        }

        private static bool HasLetters(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                if (char.IsLetter(text[i]))
                {
                    return true;
                }
            }

            return false;
        }

        // ---------------------------------------------------------------------------------------------------------
        // Idioma del juego.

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

        private static Lang? FromCode(string code)
        {
            if (string.IsNullOrEmpty(code))
            {
                return null;
            }

            string upper = code.ToUpperInvariant();
            if (upper.StartsWith("ES")) return Lang.ES;
            if (upper.StartsWith("EN")) return Lang.EN;
            if (upper.StartsWith("FR")) return Lang.FR;
            if (upper.StartsWith("DE")) return Lang.DE;
            if (upper.StartsWith("IT")) return Lang.IT;
            if (upper.StartsWith("PT")) return Lang.PT;
            if (upper.StartsWith("RU")) return Lang.RU;
            if (upper.StartsWith("ZH_TW") || upper.StartsWith("ZH-TW") || upper.StartsWith("ZHTW") ||
                upper.StartsWith("ZH_HANT") || upper.StartsWith("ZH_HK")) return Lang.ZH_TW;
            if (upper.StartsWith("ZH")) return Lang.ZH;
            if (upper.StartsWith("JA")) return Lang.JA;
            if (upper.StartsWith("KO")) return Lang.KO;
            return null;
        }

        private static Lang Detect()
        {
            string code = GameLanguageCode();
            if (!string.IsNullOrEmpty(code))
            {
                if (code != lastLoggedLanguage)
                {
                    lastLoggedLanguage = code;
                    RpgMod.LogInfo("Idioma del juego: " + code + ".");
                }

                return FromCode(code) ?? Lang.EN;
            }

            try
            {
                GameManager gm = GameManager.instance;
                if (gm != null && gm.gameSettings != null)
                {
                    Lang? fromSettings = FromCode(gm.gameSettings.gameLanguage.ToString());
                    if (fromSettings.HasValue)
                    {
                        return fromSettings.Value;
                    }
                }
            }
            catch (System.Exception)
            {
            }

            switch (Application.systemLanguage)
            {
                case SystemLanguage.Spanish: return Lang.ES;
                case SystemLanguage.French: return Lang.FR;
                case SystemLanguage.German: return Lang.DE;
                case SystemLanguage.Italian: return Lang.IT;
                case SystemLanguage.Portuguese: return Lang.PT;
                case SystemLanguage.Russian: return Lang.RU;
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified: return Lang.ZH;
                case SystemLanguage.ChineseTraditional: return Lang.ZH_TW;
                case SystemLanguage.Japanese: return Lang.JA;
                case SystemLanguage.Korean: return Lang.KO;
                default: return Lang.EN;
            }
        }
    }

    // 1.1.0: fuente del sistema con los caracteres del idioma (chino, japones, coreano, ruso). No se parece a la del
    // juego, pero se ve bien. En los idiomas latinos se usa la fuente normal del menu.
    internal static class LangFonts
    {
        private static readonly Font[] fonts = new Font[Loc.LangCount];
        private static readonly bool[] tried = new bool[Loc.LangCount];
        private static HashSet<string> installed;

        private static string[] Names(Lang lang)
        {
            switch (lang)
            {
                case Lang.ZH:
                    return new[] { "Microsoft YaHei UI", "Microsoft YaHei", "SimHei", "DengXian", "SimSun", "Noto Sans CJK SC", "Noto Sans SC", "WenQuanYi Micro Hei", "Arial Unicode MS", "Malgun Gothic", "Yu Gothic" };
                case Lang.ZH_TW:
                    return new[] { "Microsoft JhengHei UI", "Microsoft JhengHei", "PMingLiU", "MingLiU", "Noto Sans CJK TC", "Noto Sans TC", "Microsoft YaHei UI", "Microsoft YaHei", "Arial Unicode MS" };
                case Lang.JA:
                    return new[] { "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "MS Gothic", "MS UI Gothic", "Noto Sans CJK JP", "Noto Sans JP", "Arial Unicode MS", "Microsoft YaHei" };
                case Lang.KO:
                    return new[] { "Malgun Gothic", "Gulim", "Dotum", "Batang", "Noto Sans CJK KR", "Noto Sans KR", "Arial Unicode MS", "Microsoft YaHei" };
                case Lang.RU:
                    return new[] { "Georgia", "Times New Roman", "Arial", "Segoe UI", "Tahoma", "DejaVu Sans", "Liberation Sans" };
                default:
                    return null;
            }
        }

        internal static Font For(Font baseFont)
        {
            Lang lang = Loc.Current;
            int index = (int)lang;
            if (!tried[index])
            {
                tried[index] = true;
                fonts[index] = Create(lang, baseFont);
            }

            return fonts[index] ?? baseFont;
        }

        private static Font Create(Lang lang, Font baseFont)
        {
            string[] names = Names(lang);
            if (names == null)
            {
                return null;
            }

            try
            {
                if (installed == null)
                {
                    installed = new HashSet<string>(Font.GetOSInstalledFontNames(), System.StringComparer.OrdinalIgnoreCase);
                }

                List<string> present = new List<string>();
                for (int i = 0; i < names.Length; i++)
                {
                    if (installed.Contains(names[i]))
                    {
                        present.Add(names[i]);
                    }
                }

                if (present.Count == 0)
                {
                    RpgMod.LogWarning("Fuente para " + lang + ": no aparece ninguna en la lista del sistema (" + string.Join(", ", names) +
                        "); se pide igual. Si salen cuadros en vez de letras, falta una fuente con estos caracteres.");
                    present.AddRange(names);
                }

                int size = baseFont != null && baseFont.fontSize > 0 ? baseFont.fontSize : 32;
                Font font = Font.CreateDynamicFontFromOSFont(present.ToArray(), size);
                RpgMod.LogInfo("Fuente para " + lang + ": " + string.Join(", ", present.ToArray()) + ".");
                return font;
            }
            catch (System.Exception exception)
            {
                RpgMod.LogError("No se pudo crear la fuente para " + lang + ".", exception);
                return null;
            }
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
        private Lang lastLanguage;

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
            Lang language = Loc.Current;
            if (languageKnown && language == lastLanguage)
            {
                return;
            }

            bool changed = languageKnown;
            languageKnown = true;
            lastLanguage = language;
            if (!changed)
            {
                return;
            }

            for (int i = localizedLabels.Count - 1; i >= 0; i--)
            {
                LocalizedLabel entry = localizedLabels[i];
                if (entry.Label == null || entry.Label.gameObject == null)
                {
                    localizedLabels.RemoveAt(i);
                    continue;
                }

                entry.Label.text = Loc.T(entry.Es, entry.En);
            }

            if (statsRoot != null)
            {
                SetStatsTab(statsTab);   // titulos de las pestañas y controles
            }

            if (rpgPaneCanvas != null)
            {
                RefreshRpgPaneButtons();
            }

            RpgMod.LogInfo("Idioma del mod: " + language + ".");
        }
    }
}
