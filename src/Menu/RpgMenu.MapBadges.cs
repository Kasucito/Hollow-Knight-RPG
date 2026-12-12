using System;
using System.Collections.Generic;
using System.Reflection;
using GlobalEnums;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Parte del menu dedicada a (1) la franja de pestanas del inventario y
    // (2) las insignias de nivel que se dibujan sobre cada zona del mapa.
    public sealed partial class RpgMenu
    {
        private sealed class MapBadge
        {
            internal string Name;
            internal MapZone Zone;
            internal GameObject Area;
            internal int Level;
            internal int LevelMax;
            internal RectTransform Root;
            internal Image Ring;
            internal Vector3 LocalCenter;
            internal Vector3 WorldExtents;
            internal bool HasCenter;
            internal bool Visible;
        }

        private readonly List<MapBadge> mapBadges = new List<MapBadge>();
        private bool mapBadgesWanted;
        private bool mapBadgesScanned;
        private float nextMapBadgeScan;
        private Camera mapBadgeCamera;
        private float nextMapCameraSearch;

        // ---- Insignias de nivel en el mapa ----

        // 0.0.80: la VISTA GENERAL del mapa del inventario no es el GameMap (sus zonas estan apagadas): son otras
        // imagenes con el nombre de cada zona. Los rombos se colocan debajo de esos nombres, que se reconocen por
        // su texto (en español o en ingles). En la vista cercana y en el mapa rapido no salen.
        private readonly List<TMProOld.TMP_Text> overviewNames = new List<TMProOld.TMP_Text>();
        private readonly List<MapBadge> overviewBadges = new List<MapBadge>();
        private float nextOverviewScan;
        private bool loggedOverview;
        private bool loggedAnchor;
        private int mapDiagLines;

        private void UpdateMapBadges()
        {
            // 0.0.84: en vez de rombos sobre el mapa (los nombres que encuentra el mod no son los que se ven y
            // quedaban desplazados), la vista general muestra una lista a la izquierda con cada zona descubierta
            // y su nivel, ordenada de menor a mayor.
            bool wanted = inventoryMenuOpen && !statsPageOpen && feedbackRoot != null && RpgMod.SaveData != null;
            if (!wanted)
            {
                HideMapBadges();
                SetZoneLegendVisible(false);
                UpdateWorldZoneBadges(false);
                overviewNames.Clear();
                overviewBadges.Clear();
                return;
            }

            if (!mapBadgesScanned || (mapBadges.Count == 0 && Time.unscaledTime >= nextMapBadgeScan))
            {
                ScanMapAreas();
            }

            // Con alguna zona del GameMap encendida estamos en la vista cercana: sin rombos.
            bool gameMapShown = false;
            for (int i = 0; i < mapBadges.Count && !gameMapShown; i++)
            {
                gameMapShown = mapBadges[i].Area != null && mapBadges[i].Area.activeInHierarchy;
            }

            HideMapBadges();
            if (gameMapShown)
            {
                SetZoneLegendVisible(false);
                UpdateWorldZoneBadges(false);
                return;
            }

            float now = Time.unscaledTime;
            if (now >= nextOverviewScan)
            {
                nextOverviewScan = now + 0.75f;
                ScanOverviewNames();
            }

            // Zonas de la vista general que estan en pantalla ahora mismo.
            List<MapBadge> zones = new List<MapBadge>();
            for (int i = 0; i < overviewNames.Count; i++)
            {
                TMProOld.TMP_Text text = overviewNames[i];
                if (text != null && text.gameObject.activeInHierarchy && text.color.a * text.alpha > 0.05f &&
                    overviewBadges[i] != null && !zones.Contains(overviewBadges[i]))
                {
                    zones.Add(overviewBadges[i]);
                }
            }

            // 0.1.20: el nivel vuelve a ir sobre cada zona del mapa (un rombo debajo de su nombre). Esta vez el rombo
            // es un objeto del propio mapa, hijo del texto del nombre: usa su misma camara, capa y escala, asi que no
            // puede desplazarse ni cambiar de tamaño como los intentos anteriores (que se dibujaban en el lienzo del
            // mod y convertian la posicion de pantalla). La lista de la izquierda ya no se muestra.
            bool namesHidden = zones.Count < 2 && overviewNames.Count >= 2;
            if (!namesHidden)
            {
                overviewHiddenSince = -1f;
            }
            else if (overviewHiddenSince < 0f)
            {
                overviewHiddenSince = now;
            }

            if (namesHidden && now - overviewHiddenSince > 2f && overviewHiddenLanguage != Loc.Current)
            {
                overviewHiddenLanguage = Loc.Current;
                TMProOld.TMP_Text sample = overviewNames[0];
                Renderer sampleRenderer = sample != null ? sample.GetComponent<Renderer>() : null;
                RpgMod.LogInfo("Mapa (" + Loc.Current + "): " + overviewNames.Count + " nombres reconocidos pero " + zones.Count +
                    " visibles; ejemplo " + (sample != null ? ParentPath(sample.transform) + " activo=" + sample.gameObject.activeInHierarchy +
                    " color.a=" + sample.color.a.ToString("0.00") + " alpha=" + sample.alpha.ToString("0.00") +
                    " caja=" + (sampleRenderer != null ? sampleRenderer.bounds.size.ToString() : "-") : "-") + ".");
            }

            SetZoneLegendVisible(false);
            UpdateWorldZoneBadges(zones.Count >= 2);
        }

        private Lang overviewHiddenLanguage = (Lang)(-1);
        private float overviewHiddenSince = -1f;

        private RectTransform zoneLegend;
        private UiLabel zoneLegendNames;
        private UiLabel zoneLegendLevels;

        private void EnsureZoneLegend()
        {
            if (zoneLegend != null)
            {
                return;
            }

            zoneLegend = CreateRect("Zone Level Legend", feedbackRoot, new Vector2(0.07f, 0.24f), new Vector2(0.235f, 0.76f));
            Image back = zoneLegend.gameObject.AddComponent<Image>();
            back.sprite = GlowSprite();
            back.color = new Color(0f, 0f, 0f, 0.55f);
            back.raycastTarget = false;
            UiLabel title = CreateAnchoredLabel(zoneLegend, "Title", "", new Vector2(0f, 0.9f), new Vector2(1f, 1f),
                Mathf.Clamp(nativeFontSize * 0.5f, 17f, 21f), TextAnchor.MiddleCenter, LabelFont.Heading);
            Localize(title, "NIVEL DE ZONA", "ZONE LEVEL");
            title.color = new Color(0.96f, 0.93f, 0.84f, 1f);
            title.AddShadow();
            float body = Mathf.Clamp(nativeFontSize * 0.46f, 16f, 19f);
            zoneLegendNames = CreateAnchoredLabel(zoneLegend, "Names", "", new Vector2(0.06f, 0f), new Vector2(0.8f, 0.88f),
                body, TextAnchor.UpperLeft);
            zoneLegendNames.AddShadow();
            zoneLegendLevels = CreateAnchoredLabel(zoneLegend, "Levels", "", new Vector2(0.78f, 0f), new Vector2(0.96f, 0.88f),
                body, TextAnchor.UpperRight, LabelFont.Heading);
            zoneLegendLevels.AddShadow();
            zoneLegend.gameObject.SetActive(false);
        }

        private void SetZoneLegendVisible(bool visible)
        {
            if (zoneLegend != null && zoneLegend.gameObject.activeSelf != visible)
            {
                zoneLegend.gameObject.SetActive(visible);
            }
        }

        private static string ZoneDisplayName(string field)
        {
            switch (field)
            {
                case "areaDirtmouth": return Loc.T("Bocasucia", "Dirtmouth");
                case "areaCrossroads": return Loc.T("Cruces Olvidados", "Forgotten Crossroads");
                case "areaGreenpath": return Loc.T("Sendero Verde", "Greenpath");
                case "areaFogCanyon": return Loc.T("Cañón Nublado", "Fog Canyon");
                case "areaFungalWastes": return Loc.T("Páramos Fúngicos", "Fungal Wastes");
                case "areaCliffs": return Loc.T("Acantilados Aulladores", "Howling Cliffs");   // 0.1.19: nombre del juego en español
                case "areaHive": return Loc.T("La Colmena", "The Hive");
                case "areaCity": return Loc.T("Ciudad de Lágrimas", "City of Tears");
                case "areaCrystalPeak": return Loc.T("Cumbre de Cristal", "Crystal Peak");
                case "areaDeepnest": return Loc.T("Nido Profundo", "Deepnest");
                case "areaRestingGrounds": return Loc.T("Tierras de Reposo", "Resting Grounds");
                case "areaWaterways": return Loc.T("Canales Reales", "Royal Waterways");
                case "areaAncientBasin": return Loc.T("Cuenca Antigua", "Ancient Basin");
                case "areaQueensGardens": return Loc.T("Jardines de la Reina", "Queen's Gardens");
                case "areaKingdomsEdge": return Loc.T("Límite del Reino", "Kingdom's Edge");
                default: return field;
            }
        }

        // Busca los textos con nombre de zona que hay en pantalla (los del propio mod no cuentan).
        private Lang overviewLanguage = (Lang)(-1);

        // 1.0.3: una vez por idioma, lista de los textos de la vista general (tambien los apagados) y de los objetos
        // que el juego cambia segun el idioma, para ver por que no se reconoce algun nombre.
        private void LogWideMapTexts()
        {
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder("Mapa (" + Loc.Current + "): textos de la vista general:");
                int count = 0;
                TMProOld.TMP_Text[] all = UnityEngine.Object.FindObjectsByType<TMProOld.TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < all.Length && count < 60; i++)
                {
                    TMProOld.TMP_Text text = all[i];
                    if (text == null || text.transform.IsChildOf(transform) || ParentPath(text.transform).IndexOf("Wide Map", StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }

                    count++;
                    sb.Append("\n  ").Append(ParentPath(text.transform)).Append(text.gameObject.activeInHierarchy ? "" : " (apagado)")
                        .Append(" = \"").Append((text.text ?? string.Empty).Replace("\n", " ")).Append("\" -> ")
                        .Append(AreaFieldForText(text) ?? "?");
                }

                ActivatePerLanguage[] perLanguage = UnityEngine.Object.FindObjectsByType<ActivatePerLanguage>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                int shownPer = 0;
                for (int i = 0; i < perLanguage.Length && shownPer < 30; i++)
                {
                    ActivatePerLanguage apl = perLanguage[i];
                    if (apl == null || ParentPath(apl.transform).IndexOf("Map", StringComparison.Ordinal) < 0)
                    {
                        continue;
                    }

                    shownPer++;
                    sb.Append("\n  ActivatePerLanguage en ").Append(ParentPath(apl.transform))
                        .Append(": target=").Append(apl.target != null ? ParentPath(apl.target.transform) + (apl.target.activeSelf ? "" : " (apagado)") : "-")
                        .Append(" alt=").Append(apl.alt != null ? ParentPath(apl.alt.transform) + (apl.alt.activeSelf ? "" : " (apagado)") : "-");
                }

                sb.Append("\n  (").Append(count).Append(" textos, ").Append(shownPer).Append(" ActivatePerLanguage)");
                RpgMod.LogInfo(sb.ToString());
            }
            catch (Exception exception)
            {
                RpgMod.LogError("Mapa: no se pudieron listar los textos de la vista general.", exception);
            }
        }

        private void ScanOverviewNames()
        {
            if (overviewLanguage != Loc.Current)
            {
                overviewLanguage = Loc.Current;
                loggedOverview = false;
                mapDiagLines = 0;
                loggedWorldBadges = false;
                LogWideMapTexts();
            }

            overviewNames.Clear();
            overviewBadges.Clear();
            TMProOld.TMP_Text[] texts = UnityEngine.Object.FindObjectsByType<TMProOld.TMP_Text>(FindObjectsSortMode.None);
            List<string> found = new List<string>();

            // 0.1.21: un mismo nombre de zona aparece en varios textos. Los del GameMap (los carteles de "zona
            // vecina" de MapNextAreaDisplay, en los bordes de cada area) no son los nombres de la vista general y
            // estaban desplazados: por eso los rombos salian corridos. Se elige el mejor candidato de cada zona.
            Dictionary<string, TMProOld.TMP_Text> best = new Dictionary<string, TMProOld.TMP_Text>();
            Dictionary<string, int> bestScore = new Dictionary<string, int>();
            for (int i = 0; i < texts.Length; i++)
            {
                TMProOld.TMP_Text text = texts[i];
                if (text == null || !text.gameObject.activeInHierarchy || string.IsNullOrEmpty(text.text) ||
                    text.transform.IsChildOf(transform))
                {
                    continue;
                }

                string field = AreaFieldForText(text);
                if (field == null)
                {
                    continue;
                }

                int score = OverviewNameScore(text);
                int previous;
                if (!bestScore.TryGetValue(field, out previous) || score > previous)
                {
                    best[field] = text;
                    bestScore[field] = score;
                }
            }

            foreach (KeyValuePair<string, TMProOld.TMP_Text> pair in best)
            {
                string field = pair.Key;
                TMProOld.TMP_Text text = pair.Value;
                MapBadge badge = FindBadge(field) ?? VirtualBadge(field);
                if (badge == null || overviewBadges.Contains(badge))
                {
                    continue;
                }

                // 0.1.2: el nivel se recalcula en cada escaneo (p. ej. los Cruces al infectarse) en vez de quedarse
                // con el valor del primer escaneo de la partida.
                badge.Level = RpgMod.GetAreaLevel(badge.Zone, false);
                badge.LevelMax = RpgMod.GetAreaLevel(badge.Zone, true);
                overviewNames.Add(text);
                overviewBadges.Add(badge);
                found.Add(text.text.Replace("\n", " ").Replace("\r", "") + "=" + field + " [" + ParentPath(text.transform) + ", " + bestScore[field] + "]");
            }

            if (found.Count > 0 && !loggedOverview)
            {
                loggedOverview = true;
                RpgMod.LogInfo("Mapa: vista general con " + found.Count + " nombres de zona (" + string.Join(", ", found.ToArray()) + ").");
            }
            else if (found.Count == 0 && mapDiagLines < 3)
            {
                mapDiagLines++;
                RpgMod.LogInfo("Mapa (diagnostico): vista general sin nombres de zona reconocidos (" + texts.Length + " textos en escena).");
            }
        }

        // 0.1.19: zonas con nombre en la vista general pero sin area propia en el GameMap (la Colmena va dentro del
        // Limite del Reino): entrada solo para la lista, sin rombo en el mapa.
        private readonly Dictionary<string, MapBadge> virtualBadges = new Dictionary<string, MapBadge>();

        private MapBadge VirtualBadge(string field)
        {
            MapBadge badge;
            if (virtualBadges.TryGetValue(field, out badge))
            {
                return badge;
            }

            MapZone zone;
            if (!TryGetAreaZone(field, out zone))
            {
                return null;
            }

            badge = new MapBadge { Name = field, Zone = zone };
            virtualBadges[field] = badge;
            return badge;
        }

        // Mas puntos = mas probable que sea el nombre de la vista general.
        private static int OverviewNameScore(TMProOld.TMP_Text text)
        {
            int score = 0;
            // 0.1.24: los nombres de la vista general estan en "Map/World Map/Wide Map/<zona>/Area Name".
            Transform piece = ZonePiece(text.transform);
            if (piece != null && piece.parent != null && piece.parent.name == "Wide Map")
            {
                score += 8;
                if (text.name == "Area Name")
                {
                    score += 1;
                }
            }

            if (text.GetComponentInParent<MapNextAreaDisplay>() == null)
            {
                score += 4;
            }

            if (text.GetComponentInParent<GameMap>() == null)
            {
                score += 2;
            }

            if (text.GetComponent<SetTextMeshProGameText>() != null)
            {
                score += 1;
            }

            return score;
        }

        private static string ParentPath(Transform t)
        {
            string path = t.name;
            for (int i = 0; i < 4 && t.parent != null; i++)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }

            return path;
        }

        private MapBadge FindBadge(string field)
        {
            for (int i = 0; i < mapBadges.Count; i++)
            {
                if (mapBadges[i].Name == field)
                {
                    return mapBadges[i];
                }
            }

            return null;
        }

        // 1.1.0: en cualquier idioma. Los nombres de la vista general se reconocen por su pieza del mapa
        // ("Wide Map/<pieza>/Area Name"); lo que dicen en ese idioma se aprende para reconocerlos en otros sitios
        // (el mapa rapido). Si no, se reconocen por el texto en español o inglés.
        private static readonly Dictionary<string, string> learnedAreaNames = new Dictionary<string, string>();

        private static string AreaFieldForPiece(string piece)
        {
            switch (piece)
            {
                case "Town": return "areaDirtmouth";
                case "Crossroads": return "areaCrossroads";
                case "Greenpath": return "areaGreenpath";
                case "Fog Canyon": return "areaFogCanyon";
                case "Fungal Wastes": return "areaFungalWastes";
                case "Cliffs": return "areaCliffs";
                case "Hive": return "areaHive";
                case "City": return "areaCity";
                case "Mines": return "areaCrystalPeak";
                case "Deepnest": return "areaDeepnest";
                case "Resting Grounds": return "areaRestingGrounds";
                case "Waterways": return "areaWaterways";
                case "Ancient Basin": return "areaAncientBasin";
                case "Royal Gardens": return "areaQueensGardens";
                case "Outskirts": return "areaKingdomsEdge";
                default: return null;
            }
        }

        private static string NormalizedAreaText(string raw)
        {
            string text = System.Text.RegularExpressions.Regex.Replace(raw ?? string.Empty, "<[^>]*>", string.Empty);
            return System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ").Trim().ToLowerInvariant();
        }

        // 1.0.3: pieza de la zona en la vista general ("Wide Map/<pieza>"), aunque el texto este mas adentro: en
        // algunos idiomas (coreano, chino...) el juego enciende otro objeto de texto en lugar del normal.
        internal static Transform ZonePiece(Transform t)
        {
            Transform current = t != null ? t.parent : null;
            for (int depth = 0; depth < 4 && current != null; depth++)
            {
                if (current.parent != null && current.parent.name == "Wide Map")
                {
                    return current;
                }

                current = current.parent;
            }

            return t != null ? t.parent : null;
        }

        private static bool LooksLikeAreaName(Transform t)
        {
            string name = t.name;
            return name.IndexOf("Area", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Name", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Title", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                name.IndexOf("Text", System.StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string AreaFieldForText(TMProOld.TMP_Text text)
        {
            Transform piece = ZonePiece(text.transform);
            if (LooksLikeAreaName(text.transform) && piece != null && piece.parent != null && piece.parent.name == "Wide Map")
            {
                string byPiece = AreaFieldForPiece(piece.name);
                if (byPiece != null)
                {
                    string key = NormalizedAreaText(text.text);
                    if (key.Length > 0 && key.Length <= 40)
                    {
                        learnedAreaNames[key] = byPiece;
                    }

                    return byPiece;
                }
            }

            string learned;
            if (learnedAreaNames.TryGetValue(NormalizedAreaText(text.text), out learned))
            {
                return learned;
            }

            return AreaFieldForName(text.text);
        }

        // Nombre de zona (español o ingles, con o sin tildes y saltos de linea) -> campo areaXxx del GameMap.
        private static string AreaFieldForName(string raw)
        {
            string text = raw.ToLowerInvariant().Replace("\n", " ").Replace("\r", " ");
            text = text.Replace("á", "a").Replace("é", "e").Replace("í", "i").Replace("ó", "o").Replace("ú", "u").Replace("ñ", "n");
            text = System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", string.Empty);
            text = System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ").Trim();
            if (text.Length > 40)
            {
                return null;   // descripciones u otros textos largos
            }

            if (text.Contains("bocasucia") || text.Contains("dirtmouth")) return "areaDirtmouth";
            if (text.Contains("cruces") || text.Contains("crossroads")) return "areaCrossroads";
            if (text.Contains("sendero verde") || text.Contains("greenpath")) return "areaGreenpath";
            // 0.1.2: en español el juego la llama "Cañón Nublado" (antes solo se buscaba "niebla" y no salia en la lista).
            if (text.Contains("nublado") || text.Contains("niebla") || text.Contains("canon") || text.Contains("fog canyon")) return "areaFogCanyon";
            if (text.Contains("paramos") || text.Contains("fungal")) return "areaFungalWastes";
            // 0.1.19: en español el juego dice "Acantilados Aulladores" (antes solo se buscaba "riscos").
            if (text.Contains("acantilados") || text.Contains("aulladores") || text.Contains("riscos") || text.Contains("howling")) return "areaCliffs";
            if (text.Contains("colmena") || text.Contains("hive")) return "areaHive";
            if (text.Contains("lagrimas") || text.Contains("city of tears")) return "areaCity";
            if (text.Contains("cumbre") || text.Contains("crystal peak")) return "areaCrystalPeak";
            if (text.Contains("nido profundo") || text.Contains("deepnest")) return "areaDeepnest";
            if (text.Contains("reposo") || text.Contains("resting")) return "areaRestingGrounds";
            if (text.Contains("canales") || text.Contains("waterways")) return "areaWaterways";
            if (text.Contains("cuenca") || text.Contains("ancient basin")) return "areaAncientBasin";
            if (text.Contains("jardines") || text.Contains("gardens")) return "areaQueensGardens";
            if (text.Contains("limite del reino") || text.Contains("kingdom's edge") || text.Contains("kingdoms edge")) return "areaKingdomsEdge";
            return null;
        }

        // Punto de pantalla justo debajo del nombre (proyectado con la camara que dibuja ese texto).
        private bool NameAnchor(TMProOld.TMP_Text text, out Vector2 local)
        {
            local = Vector2.zero;
            Renderer renderer = text.GetComponent<Renderer>();
            if (renderer == null)
            {
                // Texto de interfaz (TextMeshProUGUI): se proyecta con la camara de su lienzo.
                Canvas canvas = text.canvas;
                if (canvas == null)
                {
                    return false;
                }

                Vector3[] corners = new Vector3[4];
                text.rectTransform.GetWorldCorners(corners);
                Vector3 bottomCenter = (corners[0] + corners[3]) * 0.5f;
                Camera canvasCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
                Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(canvasCamera, bottomCenter);
                screenPoint.y -= 26f;
                return RectTransformUtility.ScreenPointToLocalPointInRectangle(feedbackRoot, screenPoint, null, out local);
            }

            // 0.0.81: el inventario lo dibuja la camara del HUD; con la camara elegida por capa los rombos salian
            // desplazados (unos 100 px a la derecha y 130 hacia abajo).
            Camera camera = GameCameras.instance != null && GameCameras.instance.hudCamera != null
                ? GameCameras.instance.hudCamera
                : ResolveMapCamera(text.gameObject);
            if (camera == null || !renderer.enabled)
            {
                return false;
            }

            Bounds bounds = renderer.bounds;
            Vector3 bottom = camera.WorldToScreenPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            if (bottom.z <= 0f)
            {
                return false;
            }

            bottom.y -= 26f;   // un poco por debajo del texto
            if (!loggedAnchor)
            {
                loggedAnchor = true;
                RpgMod.LogInfo("Mapa: '" + text.text.Replace("\n", " ") + "' en pantalla " + Mathf.RoundToInt(bottom.x) + "," +
                    Mathf.RoundToInt(bottom.y + 26f) + " con la camara " + camera.name + " (pantalla " + Screen.width + "x" + Screen.height + ").");
            }
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(feedbackRoot, bottom, null, out local);
        }

        // Rectangulo de pantalla que ocupa la zona (sus cuatro esquinas proyectadas).
        private static bool ScreenRectOf(MapBadge badge, Camera camera, out Rect rect)
        {
            rect = new Rect();
            Vector3 center = badge.Area.transform.TransformPoint(badge.LocalCenter);
            Vector3 half = badge.WorldExtents;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 world = center + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, 0f);
                Vector3 screen = camera.WorldToScreenPoint(world);
                if (screen.z <= 0f)
                {
                    return false;
                }

                xMin = Mathf.Min(xMin, screen.x);
                yMin = Mathf.Min(yMin, screen.y);
                xMax = Mathf.Max(xMax, screen.x);
                yMax = Mathf.Max(yMax, screen.y);
            }

            rect = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            return true;
        }

        // Mismo criterio que las barras de vida: rojizo si la zona te supera, gris si es mucho mas debil.
        private static Color BadgeColor(int level, int levelMax, int playerLevel)
        {
            if (level > playerLevel + 2)
            {
                return new Color(0.92f, 0.45f, 0.4f, 1f);
            }

            if (playerLevel > levelMax + 5)
            {
                return new Color(0.6f, 0.6f, 0.63f, 0.95f);
            }

            return new Color(0.98f, 0.9f, 0.62f, 1f);
        }

        private static void SetBadgeActive(MapBadge badge, bool active)
        {
            if (badge.Root.gameObject.activeSelf != active)
            {
                badge.Root.gameObject.SetActive(active);
            }
        }

        private void HideMapBadges()
        {
            for (int i = 0; i < mapBadges.Count; i++)
            {
                if (mapBadges[i].Root != null && mapBadges[i].Root.gameObject.activeSelf)
                {
                    mapBadges[i].Root.gameObject.SetActive(false);
                }
            }
        }

        // 0.0.79: en la vista general el juego apaga los dibujos de las salas y muestra otra cosa (las siluetas y
        // los nombres). Por eso el tamaño de la zona se calcula con la forma de cada sala aunque este apagada, y
        // "en pantalla" vale con que se dibuje cualquier cosa de la zona (sala, silueta o nombre).
        private static void RefreshBadgeBounds(MapBadge badge)
        {
            SpriteRenderer[] sprites = badge.Area.GetComponentsInChildren<SpriteRenderer>();
            bool any = false;
            float xMin = float.MaxValue, yMin = float.MaxValue, xMax = float.MinValue, yMax = float.MinValue;
            float z = badge.Area.transform.position.z;
            for (int i = 0; i < sprites.Length; i++)
            {
                SpriteRenderer sprite = sprites[i];
                if (sprite == null || sprite.sprite == null)
                {
                    continue;
                }

                Bounds local = sprite.sprite.bounds;
                for (int c = 0; c < 4; c++)
                {
                    Vector3 corner = new Vector3(
                        (c & 1) == 0 ? local.min.x : local.max.x,
                        (c & 2) == 0 ? local.min.y : local.max.y,
                        0f);
                    Vector3 world = sprite.transform.TransformPoint(corner);
                    xMin = Mathf.Min(xMin, world.x);
                    yMin = Mathf.Min(yMin, world.y);
                    xMax = Mathf.Max(xMax, world.x);
                    yMax = Mathf.Max(yMax, world.y);
                    z = world.z;
                }

                any = true;
            }

            bool visible = false;
            Renderer[] renderers = badge.Area.GetComponentsInChildren<Renderer>();
            for (int i = 0; i < renderers.Length && !visible; i++)
            {
                visible = renderers[i] != null && renderers[i].enabled && renderers[i].isVisible;
            }

            badge.HasCenter = any;
            badge.Visible = visible;
            if (any)
            {
                Vector3 center = new Vector3((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f, z);
                badge.LocalCenter = badge.Area.transform.InverseTransformPoint(center);
                badge.WorldExtents = new Vector3((xMax - xMin) * 0.5f, (yMax - yMin) * 0.5f, 0f);
            }
        }

        // Camara que dibuja la capa del mapa (la camara del HUD); se cachea y se revalida.
        private Camera ResolveMapCamera(GameObject area)
        {
            int mask = 1 << area.layer;
            if (mapBadgeCamera != null && mapBadgeCamera.enabled &&
                mapBadgeCamera.gameObject.activeInHierarchy &&
                (mapBadgeCamera.cullingMask & mask) != 0)
            {
                return mapBadgeCamera;
            }

            if (Time.unscaledTime < nextMapCameraSearch)
            {
                return null;
            }

            nextMapCameraSearch = Time.unscaledTime + 0.5f;
            Camera best = null;
            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera candidate = cameras[i];
                if (candidate == null || !candidate.enabled || (candidate.cullingMask & mask) == 0)
                {
                    continue;
                }

                if (best == null || candidate.depth > best.depth)
                {
                    best = candidate;
                }
            }

            mapBadgeCamera = best;
            return best;
        }

        private void ScanMapAreas()
        {
            nextMapBadgeScan = Time.unscaledTime + 2f;
            GameMap map = null;
            GameMap[] maps = Resources.FindObjectsOfTypeAll<GameMap>();
            for (int i = 0; i < maps.Length; i++)
            {
                if (maps[i] != null && maps[i].gameObject.scene.IsValid())
                {
                    map = maps[i];
                    break;
                }
            }

            if (map == null)
            {
                return;
            }

            mapBadgesScanned = true;
            List<string> created = new List<string>();
            List<string> ignored = new List<string>();
            HashSet<int> used = new HashSet<int>();
            FieldInfo[] fields = typeof(GameMap).GetFields(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            for (int i = 0; i < fields.Length; i++)
            {
                FieldInfo field = fields[i];
                if (field.FieldType != typeof(GameObject) ||
                    !field.Name.StartsWith("area", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                GameObject area = field.GetValue(map) as GameObject;
                if (area == null || !used.Add(area.GetInstanceID()))
                {
                    continue;
                }

                MapZone zone;
                if (!TryGetAreaZone(field.Name, out zone))
                {
                    ignored.Add(field.Name);
                    continue;
                }

                CreateMapBadge(field.Name, area, zone);
                created.Add(field.Name);
            }

            RpgMod.LogInfo(
                "Map level badges: " + created.Count + " areas (" + string.Join(", ", created.ToArray()) +
                "); not recognised: " + (ignored.Count == 0 ? "none" : string.Join(", ", ignored.ToArray())));
            if (created.Count == 0)
            {
                List<string> children = new List<string>();
                for (int i = 0; i < map.transform.childCount; i++)
                {
                    children.Add(map.transform.GetChild(i).name);
                }

                RpgMod.LogWarning(
                    "No GameMap area objects were found. Children of the map object: " +
                    string.Join(", ", children.ToArray()));
            }
        }

        private void CreateMapBadge(string name, GameObject area, MapZone zone)
        {
            int level = RpgMod.GetAreaLevel(zone, false);
            int levelMax = RpgMod.GetAreaLevel(zone, true);
            string text = RpgMod.GetAreaLevelText(zone);
            float size = text.Length > 3 ? 74f : 58f;   // 0.0.77: mas pequeño, va sobre la vista general

            RectTransform root = CreateRect(
                "Map Level " + name, feedbackRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            root.sizeDelta = new Vector2(size, size);
            Image fill = root.gameObject.AddComponent<Image>();
            fill.sprite = IconFactory.Get(IconKind.DiamondFill);
            fill.color = new Color(0.02f, 0.02f, 0.025f, 0.94f);
            fill.raycastTarget = false;
            Image ring = CreateDecorativeImage(
                root, "Ring", Vector2.zero, Vector2.one, new Color(0.98f, 0.9f, 0.62f, 1f));
            ring.sprite = IconFactory.Get(IconKind.DiamondRing);
            ring.preserveAspect = true;

            UiLabel label = CreateAnchoredLabel(
                root, "Level", text, Vector2.zero, Vector2.one,
                Mathf.Clamp(nativeFontSize * 0.5f, 17f, 21f), TextAnchor.MiddleCenter, LabelFont.Heading);
            // Rectangulo mas ancho que el rombo para que el texto nunca se parta en dos lineas.
            label.rectTransform.offsetMin = new Vector2(-50f, -12f);
            label.rectTransform.offsetMax = new Vector2(50f, 12f);
            label.CenterByGeometry();
            label.color = new Color(0.96f, 0.93f, 0.84f, 1f);
            label.AddShadow();

            root.gameObject.SetActive(false);
            mapBadges.Add(new MapBadge
            {
                Name = name,
                Zone = zone,
                Area = area,
                Level = level,
                LevelMax = levelMax,
                Root = root,
                Ring = ring
            });
        }

        // Los campos de GameMap se llaman areaXxx; se asocian por palabras clave con la zona del juego.
        private static bool TryGetAreaZone(string fieldName, out MapZone zone)
        {
            string key = fieldName.ToLowerInvariant().Replace("_", string.Empty).Replace(" ", string.Empty);
            zone = MapZone.NONE;
            if (key.Contains("dirtmouth") || key.Contains("town")) { zone = MapZone.TOWN; }
            else if (key.Contains("crossroads")) { zone = MapZone.CROSSROADS; }
            else if (key.Contains("greenpath")) { zone = MapZone.GREEN_PATH; }
            else if (key.Contains("fog")) { zone = MapZone.FOG_CANYON; }
            else if (key.Contains("fungal") || key.Contains("wastes")) { zone = MapZone.WASTES; }
            else if (key.Contains("cliffs")) { zone = MapZone.CLIFFS; }
            else if (key.Contains("city")) { zone = MapZone.CITY; }
            else if (key.Contains("crystal") || key.Contains("peak") || key.Contains("mines")) { zone = MapZone.PEAK; }
            else if (key.Contains("deepnest")) { zone = MapZone.DEEPNEST; }
            else if (key.Contains("resting")) { zone = MapZone.RESTING_GROUNDS; }
            else if (key.Contains("waterway")) { zone = MapZone.WATERWAYS; }
            else if (key.Contains("basin") || key.Contains("abyss")) { zone = MapZone.ABYSS; }
            else if (key.Contains("garden")) { zone = MapZone.ROYAL_GARDENS; }
            else if (key.Contains("edge") || key.Contains("outskirts")) { zone = MapZone.OUTSKIRTS; }
            else if (key.Contains("palace")) { zone = MapZone.WHITE_PALACE; }
            else if (key.Contains("hive")) { zone = MapZone.HIVE; }
            else if (key.Contains("godhome")) { zone = MapZone.GODS_GLORY; }
            else if (key.Contains("colosseum")) { zone = MapZone.COLOSSEUM; }
            return zone != MapZone.NONE;
        }
    }
}
