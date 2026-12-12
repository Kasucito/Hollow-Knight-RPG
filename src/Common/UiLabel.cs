using System;
using System.Collections.Generic;
using TMProOld;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    internal enum LabelFont
    {
        Heading,
        Body
    }

    // Busca en tiempo de ejecucion las fuentes TextMeshPro que usa el propio juego
    // (Trajan Pro para titulos, Perpetua para texto). No se redistribuye ninguna fuente.
    internal static class GameFonts
    {
        private static bool resolved;
        private static float nextSearchTime;
        private static TMP_FontAsset headingFont;
        private static TMP_FontAsset bodyFont;

        internal static bool TmpUnavailable;

        internal static TMP_FontAsset Get(LabelFont kind)
        {
            if (!RpgMod.UseGameFonts)
            {
                return null;
            }

            if (!resolved && Time.unscaledTime >= nextSearchTime)
            {
                Search();
            }

            return kind == LabelFont.Heading ? headingFont : bodyFont;
        }

        private static void Search()
        {
            nextSearchTime = Time.unscaledTime + 5f;
            List<TMP_FontAsset> found = new List<TMP_FontAsset>();
            try
            {
                TMP_FontAsset[] loaded = Resources.FindObjectsOfTypeAll<TMP_FontAsset>();
                for (int i = 0; i < loaded.Length; i++)
                {
                    AddUnique(found, loaded[i]);
                }

                ChangeFontByLanguage[] byLanguage = Resources.FindObjectsOfTypeAll<ChangeFontByLanguage>();
                for (int i = 0; i < byLanguage.Length; i++)
                {
                    if (byLanguage[i] != null)
                    {
                        AddUnique(found, byLanguage[i].defaultFont);
                    }
                }
            }
            catch (Exception exception)
            {
                RpgMod.LogError("Could not enumerate the game's fonts.", exception);
                TmpUnavailable = true;
                resolved = true;
                return;
            }

            if (found.Count == 0)
            {
                return;
            }

            List<string> names = new List<string>();
            for (int i = 0; i < found.Count; i++)
            {
                names.Add(found[i].name);
            }

            RpgMod.LogInfo("Game fonts found: " + string.Join(", ", names.ToArray()));
            for (int i = 0; i < found.Count; i++)
            {
                if (IsLatin(found[i]))
                {
                    RpgMod.LogInfo(
                        "Font coverage: " + found[i].name + " " + Coverage(found[i]) + "/" +
                        RequiredCharacters.Length + ", missing: " + Missing(found[i]));
                }
            }

            TMP_FontAsset trajan = Build(found, "trajan");
            TMP_FontAsset perpetua = Build(found, "perpetua");
            headingFont = trajan ?? perpetua;
            bodyFont = perpetua ?? trajan;
            RpgMod.LogInfo(
                "RPG menu fonts: heading=" + (headingFont != null ? headingFont.name : "external/system font") +
                ", body=" + (bodyFont != null ? bodyFont.name : "external/system font"));
            resolved = true;
        }

        private const string RequiredCharacters =
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ\u00C1\u00C9\u00CD\u00D3\u00DA\u00D1\u00DC0123456789%+-/:.,()|";

        private static bool Has(TMP_FontAsset font, char character)
        {
            try
            {
                return font.HasCharacter(character, false);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static int Coverage(TMP_FontAsset font)
        {
            int count = 0;
            for (int i = 0; i < RequiredCharacters.Length; i++)
            {
                if (Has(font, RequiredCharacters[i]))
                {
                    count++;
                }
            }

            return count;
        }

        private static string Missing(TMP_FontAsset font)
        {
            string missing = string.Empty;
            for (int i = 0; i < RequiredCharacters.Length; i++)
            {
                if (!Has(font, RequiredCharacters[i]))
                {
                    missing += RequiredCharacters[i];
                }
            }

            return missing.Length == 0 ? "none" : missing;
        }

        private static bool IsLatin(TMP_FontAsset font)
        {
            string name = font.name.ToLowerInvariant();
            return !name.Contains("japanese") && !name.Contains("chinese") &&
                !name.Contains("russian") && !name.Contains("korean");
        }

        // Devuelve la fuente de la familia que contiene todos los caracteres en su propio
        // atlas. Los respaldos de TextMeshPro del juego no se dibujan bien en este panel,
        // asi que una fuente incompleta se descarta.
        private static TMP_FontAsset Build(List<TMP_FontAsset> list, string family)
        {
            TMP_FontAsset best = null;
            int bestScore = -1;
            for (int i = 0; i < list.Count; i++)
            {
                if (!IsLatin(list[i]) ||
                    list[i].name.IndexOf(family, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                int score = Coverage(list[i]);
                if (score > bestScore)
                {
                    best = list[i];
                    bestScore = score;
                }
            }

            return best != null && bestScore >= RequiredCharacters.Length ? best : null;
        }

        private static Font externalFont;
        private static bool externalSearched;

        // Perpetua.ttf opcional junto al DLL: el usuario aporta su copia, no se redistribuye.
        internal static Font ExternalFont
        {
            get
            {
                if (!externalSearched)
                {
                    externalSearched = true;
                    try
                    {
                        string directory = System.IO.Path.GetDirectoryName(
                            typeof(RpgMod).Assembly.Location);
                        string path = System.IO.Path.Combine(directory, "Perpetua.ttf");
                        if (System.IO.File.Exists(path))
                        {
                            externalFont = new Font(path);
                            RpgMod.LogInfo("Using external font file: " + path);
                        }
                    }
                    catch (Exception exception)
                    {
                        RpgMod.LogError("Could not load Perpetua.ttf.", exception);
                    }
                }

                return externalFont;
            }
        }

        private static void AddUnique(List<TMP_FontAsset> list, TMP_FontAsset font)
        {
            if (font != null && !list.Contains(font))
            {
                list.Add(font);
            }
        }

        private static TMP_FontAsset FindByName(List<TMP_FontAsset> list, string part)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return list[i];
                }
            }

            return null;
        }
    }

    // Texto que usa la fuente TextMeshPro del juego si existe y, si no, la fuente de respaldo.
    internal sealed class UiLabel
    {
        private readonly Text legacy;
        private readonly TextMeshProUGUI tmp;
        private Font baseFont;

        private UiLabel(GameObject gameObject, Text legacy, TextMeshProUGUI tmp)
        {
            this.gameObject = gameObject;
            this.legacy = legacy;
            this.tmp = tmp;
            rectTransform = gameObject.GetComponent<RectTransform>();
        }

        internal GameObject gameObject { get; private set; }

        internal RectTransform rectTransform { get; private set; }

        internal string text
        {
            get { return tmp != null ? tmp.text : legacy.text; }
            set
            {
                if (tmp != null)
                {
                    tmp.text = value;
                }
                else
                {
                    // 1.1.0: en chino, japones, coreano y ruso se cambia a una fuente del sistema con esos caracteres.
                    Font font = LangFonts.For(baseFont);
                    if (font != null && legacy.font != font)
                    {
                        legacy.font = font;
                    }

                    legacy.text = value;
                }
            }
        }

        internal Color color
        {
            get { return tmp != null ? tmp.color : legacy.color; }
            set
            {
                if (tmp != null)
                {
                    tmp.color = value;
                }
                else
                {
                    legacy.color = value;
                }
            }
        }

        // La fuente del juego no usa negrita; solo se aplica a la fuente de respaldo.
        internal FontStyle fontStyle
        {
            get { return legacy != null ? legacy.fontStyle : FontStyle.Normal; }
            set
            {
                if (legacy != null)
                {
                    legacy.fontStyle = value;
                }
            }
        }

        // Centra el texto por la forma real de los caracteres (no por las metricas de la fuente),
        // asi un numero queda en el centro exacto de un rombo o caja.
        internal void CenterByGeometry()
        {
            if (legacy != null)
            {
                legacy.alignByGeometry = true;
                legacy.horizontalOverflow = HorizontalWrapMode.Overflow;
                legacy.verticalOverflow = VerticalWrapMode.Overflow;
            }
        }

        internal void AddShadow()
        {
            if (legacy == null)
            {
                return;
            }

            Shadow shadow = gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0.01f, 0.01f, 0.01f, 0.95f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        internal static UiLabel Create(
            RectTransform parent,
            string name,
            LabelFont kind,
            Font fallbackFont,
            float fontSize,
            TextAnchor anchor,
            FontStyle fallbackStyle)
        {
            TMP_FontAsset asset = GameFonts.TmpUnavailable ? null : GameFonts.Get(kind);
            if (asset != null)
            {
                GameObject tmpObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
                tmpObject.transform.SetParent(parent, false);
                try
                {
                    TextMeshProUGUI label = tmpObject.AddComponent<TextMeshProUGUI>();
                    label.font = asset;
                    label.fontSize = fontSize * (kind == LabelFont.Heading ? 0.9f : 1.08f);
                    label.alignment = ToAlignment(anchor);
                    label.enableWordWrapping = true;
                    label.richText = true;
                    label.raycastTarget = false;
                    label.color = Color.white;
                    return new UiLabel(tmpObject, null, label);
                }
                catch (Exception exception)
                {
                    GameFonts.TmpUnavailable = true;
                    RpgMod.LogError(
                        "The game's TextMeshPro font could not be used; falling back to a system font.",
                        exception);
                    UnityEngine.Object.Destroy(tmpObject);
                }
            }

            GameObject legacyObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer));
            legacyObject.transform.SetParent(parent, false);
            Text text = legacyObject.AddComponent<Text>();
            text.font = fallbackFont;
            bool isExternal = fallbackFont != null && fallbackFont == GameFonts.ExternalFont;
            text.fontSize = Mathf.RoundToInt(fontSize * (isExternal && kind == LabelFont.Body ? 1.1f : 1f));
            text.fontStyle = kind == LabelFont.Heading ? FontStyle.Bold : fallbackStyle;
            text.color = Color.white;
            text.alignment = anchor;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            UiLabel created = new UiLabel(legacyObject, text, null);
            created.baseFont = fallbackFont;
            return created;
        }

        private static TextAlignmentOptions ToAlignment(TextAnchor anchor)
        {
            switch (anchor)
            {
                case TextAnchor.UpperLeft: return TextAlignmentOptions.TopLeft;
                case TextAnchor.UpperCenter: return TextAlignmentOptions.Top;
                case TextAnchor.UpperRight: return TextAlignmentOptions.TopRight;
                case TextAnchor.MiddleLeft: return TextAlignmentOptions.Left;
                case TextAnchor.MiddleRight: return TextAlignmentOptions.Right;
                case TextAnchor.LowerLeft: return TextAlignmentOptions.BottomLeft;
                case TextAnchor.LowerCenter: return TextAlignmentOptions.Bottom;
                case TextAnchor.LowerRight: return TextAlignmentOptions.BottomRight;
                default: return TextAlignmentOptions.Center;
            }
        }
    }
}
