using System.Collections.Generic;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.20: rombo con el nivel de la zona sobre la vista general del mapa, debajo del nombre de cada zona.
    // El rombo (fondo, borde y numero) se crea como hijo del propio texto del nombre, en el espacio del mapa:
    // misma camara, capa, orden de dibujo y escala que el nombre, y se desvanece con el.
    public sealed partial class RpgMenu
    {
        private sealed class WorldZoneBadge
        {
            internal GameObject Root;
            internal SpriteRenderer Fill;
            internal SpriteRenderer Ring;
            internal TMProOld.TextMeshPro Label;
            internal int ShownLevel = -1;
        }

        // 0.1.24: un solo rombo por zona (clave = zona), hijo de la pieza de la zona y no del texto del nombre.
        // En la 0.1.23 algunas zonas tenian dos rombos (uno por cada texto que el escaneo fue eligiendo): el
        // fondo de uno quedaba en su sitio y el borde y numero del otro salian corridos.
        private readonly Dictionary<string, WorldZoneBadge> worldZoneBadges = new Dictionary<string, WorldZoneBadge>();
        private readonly Dictionary<string, Transform> worldZoneBadgeParents = new Dictionary<string, Transform>();
        private bool loggedWorldBadges;
        private Lang zoneBadgeErrorLanguage = (Lang)(-1);
        private Lang zoneBadgeReasonLanguage = (Lang)(-1);

        private void UpdateWorldZoneBadges(bool show)
        {
            HashSet<string> shown = new HashSet<string>();
            if (show && RpgMod.SaveData != null)
            {
                int playerLevel = RpgMod.SaveData.Level;
                for (int i = 0; i < overviewNames.Count && i < overviewBadges.Count; i++)
                {
                    TMProOld.TMP_Text text = overviewNames[i];
                    MapBadge zone = overviewBadges[i];
                    Transform piece = text != null ? ZonePiece(text.transform) : null;
                    if (text == null || zone == null || piece == null || !text.gameObject.activeInHierarchy || shown.Contains(zone.Name))
                    {
                        continue;
                    }

                    WorldZoneBadge badge;
                    Transform parent;
                    if (worldZoneBadges.TryGetValue(zone.Name, out badge) &&
                        (badge.Root == null || !worldZoneBadgeParents.TryGetValue(zone.Name, out parent) || parent != piece))
                    {
                        if (badge.Root != null)
                        {
                            UnityEngine.Object.Destroy(badge.Root);
                        }

                        worldZoneBadges.Remove(zone.Name);
                        badge = null;
                    }

                    if (badge == null)
                    {
                        try
                        {
                            badge = CreateWorldZoneBadge(text, piece);
                        }
                        catch (System.Exception exception)
                        {
                            badge = null;
                            if (zoneBadgeErrorLanguage != Loc.Current)
                            {
                                zoneBadgeErrorLanguage = Loc.Current;
                                RpgMod.LogError("Mapa: no se pudo crear el rombo de " + zone.Name + " (" + Loc.Current + ").", exception);
                            }
                        }

                        if (badge == null)
                        {
                            continue;
                        }

                        worldZoneBadges[zone.Name] = badge;
                        worldZoneBadgeParents[zone.Name] = piece;
                    }

                    string reason;
                    if (PlaceWorldZoneBadge(text, badge, zone, playerLevel, out reason))
                    {
                        shown.Add(zone.Name);
                    }
                    else if (zoneBadgeReasonLanguage != Loc.Current && reason != null)
                    {
                        zoneBadgeReasonLanguage = Loc.Current;
                        RpgMod.LogInfo("Mapa (" + Loc.Current + "): rombo de " + zone.Name + " sin mostrar: " + reason + ".");
                    }
                }

                if (shown.Count > 0)
                {
                    LogZoneBadgeDiagnostics();
                }

                if (!loggedWorldBadges && shown.Count > 0)
                {
                    loggedWorldBadges = true;
                    RpgMod.LogInfo("Mapa: " + shown.Count + " rombos de nivel sobre la vista general.");
                }
            }

            foreach (KeyValuePair<string, WorldZoneBadge> pair in worldZoneBadges)
            {
                bool active = shown.Contains(pair.Key);
                if (pair.Value.Root != null && pair.Value.Root.activeSelf != active)
                {
                    pair.Value.Root.SetActive(active);
                }
            }
        }

        private WorldZoneBadge CreateWorldZoneBadge(TMProOld.TMP_Text text, Transform piece)
        {
            Renderer textRenderer = text.GetComponent<Renderer>();
            if (textRenderer == null)
            {
                return null;   // solo nombres dibujados en el mundo (TextMeshPro con MeshRenderer)
            }

            GameObject root = new GameObject("HollowKnightRPG Zone Level");
            root.layer = text.gameObject.layer;
            root.transform.SetParent(piece, false);

            WorldZoneBadge badge = new WorldZoneBadge { Root = root };
            badge.Fill = CreateBadgeSprite(root, "Fill", IconKind.DiamondFill, textRenderer, 1);
            badge.Ring = CreateBadgeSprite(root, "Ring", IconKind.DiamondRing, textRenderer, 2);

            GameObject labelObject = new GameObject("Level");
            labelObject.layer = text.gameObject.layer;
            labelObject.transform.SetParent(root.transform, false);
            TMProOld.TextMeshPro label = labelObject.AddComponent<TMProOld.TextMeshPro>();
            // 1.0.3: el numero va con la fuente normal del mapa (la de los idiomas latinos). Las fuentes que el juego
            // pone en ruso, chino, japones y coreano no traen todos los numeros (en ruso faltaba el 9).
            TMProOld.TMP_FontAsset digitFont = text.font;
            Material digitMaterial = text.fontSharedMaterial;
            ChangeFontByLanguage byLanguage = text.GetComponent<ChangeFontByLanguage>();
            if (byLanguage != null && byLanguage.defaultFont != null)
            {
                digitFont = byLanguage.defaultFont;
                digitMaterial = byLanguage.defaultFont.material;
            }

            label.font = digitFont;
            if (digitMaterial != null)
            {
                label.fontSharedMaterial = digitMaterial;
            }
            label.alignment = TMProOld.TextAlignmentOptions.Center;
            label.enableWordWrapping = false;
            label.richText = false;
            label.text = string.Empty;
            Renderer labelRenderer = label.GetComponent<Renderer>();
            if (labelRenderer != null)
            {
                labelRenderer.sortingLayerID = textRenderer.sortingLayerID;
                labelRenderer.sortingOrder = textRenderer.sortingOrder + 3;
            }

            badge.Label = label;
            return badge;
        }

        private static SpriteRenderer CreateBadgeSprite(GameObject parent, string name, IconKind icon, Renderer reference, int orderOffset)
        {
            GameObject go = new GameObject(name);
            go.layer = parent.layer;
            go.transform.SetParent(parent.transform, false);
            SpriteRenderer sprite = go.AddComponent<SpriteRenderer>();
            sprite.sprite = IconFactory.Get(icon);
            sprite.sortingLayerID = reference.sortingLayerID;
            sprite.sortingOrder = reference.sortingOrder + orderOffset;
            return sprite;
        }

        // 0.1.22: el rombo se coloca con coordenadas del mundo usando la pieza de la zona (las imagenes hermanas del
        // nombre dentro de "Wide Map/<Zona>"): en la 0.1.21 se usaba la caja del texto y salia corrido. Si la zona no
        // tiene imagenes, se usa la caja que dibuja el propio texto.
        private static bool PlaceWorldZoneBadge(TMProOld.TMP_Text text, WorldZoneBadge badge, MapBadge zone, int playerLevel, out string reason)
        {
            reason = null;
            Renderer textRenderer = text.GetComponent<Renderer>();
            if (textRenderer == null || badge.Fill == null || badge.Fill.sprite == null)
            {
                reason = "sin renderer o sin sprite";
                return false;
            }

            Bounds nameBounds = textRenderer.bounds;
            bool hasPieceBounds = true;
            if (nameBounds.size.y <= 0.0001f)
            {
                // 1.0.3: en chino y coreano la caja del texto puede medir 0; con la pieza de la zona basta.
                Bounds pieceProbe;
                hasPieceBounds = TryGetZonePieceBounds(text, badge, out pieceProbe);
                if (!hasPieceBounds)
                {
                    reason = "caja del nombre vacia y sin pieza";
                    return false;
                }
            }

            // 0.1.23: tamaño fijo para todos (la caja del texto no es fiable: mide lo mismo en todas las zonas) y
            // posicion elegida a mano para cada zona, como desplazamiento desde el centro de su pieza, en un hueco
            // libre junto al nombre.
            float sizeWorld = ZoneBadgeWorldSize;
            Bounds piece;
            Vector3 world;
            if (TryGetZonePieceBounds(text, badge, out piece))
            {
                Vector2 offset;
                string pieceName = ZonePiece(text.transform) != null ? ZonePiece(text.transform).name : string.Empty;
                ZoneBadgeOffsets.TryGetValue(pieceName, out offset);
                world = new Vector3(piece.center.x + offset.x, piece.center.y + offset.y, text.transform.position.z);
            }
            else
            {
                world = new Vector3(nameBounds.center.x, nameBounds.min.y - sizeWorld * 0.62f, text.transform.position.z);
            }

            badge.Root.transform.position = world;
            badge.Root.transform.rotation = text.transform.rotation;
            badge.Root.transform.localScale = Vector3.one;

            float parentScale = Mathf.Max(0.0001f, Mathf.Abs(badge.Root.transform.lossyScale.x));
            float spriteWidth = Mathf.Max(0.0001f, badge.Fill.sprite.bounds.size.x);
            Vector3 spriteScale = Vector3.one * (sizeWorld / (spriteWidth * parentScale));
            badge.Fill.transform.localScale = spriteScale;
            badge.Ring.transform.localScale = spriteScale;

            if (badge.ShownLevel != zone.Level)
            {
                badge.ShownLevel = zone.Level;
                badge.Label.text = zone.Level.ToString();
            }

            float sizeLocal = sizeWorld / parentScale;
            badge.Label.fontSize = text.fontSize * 1.05f;
            badge.Label.rectTransform.sizeDelta = new Vector2(sizeLocal, sizeLocal * 0.6f);
            badge.Label.transform.localPosition = new Vector3(0f, -sizeLocal * 0.02f, 0f);

            float alpha = Mathf.Clamp01(text.color.a * text.alpha);
            Color ring = BadgeColor(zone.Level, zone.LevelMax, playerLevel);
            badge.Fill.color = new Color(0.02f, 0.02f, 0.025f, 0.9f * alpha);
            badge.Ring.color = new Color(ring.r, ring.g, ring.b, alpha);
            badge.Label.color = new Color(0.96f, 0.93f, 0.84f, alpha);
            if (alpha <= 0.01f)
            {
                reason = "nombre transparente (alfa " + alpha.ToString("0.00") + ")";
            }

            return alpha > 0.01f;
        }

        private const float ZoneBadgeWorldSize = 0.82f;   // 0.1.24: mas grande para que el numero quepa

        // Desplazamiento (unidades del mapa) desde el centro de la pieza de cada zona ("Wide Map/<pieza>").
        // Calculado con la camara del HUD (44 px por unidad a 1366x768) y comprobado sobre una captura.
        private static readonly Dictionary<string, Vector2> ZoneBadgeOffsets = new Dictionary<string, Vector2>
        {
            // 0.1.25: posiciones colocadas a mano por el jugador sobre una captura (centro de cada rombo).
            { "Cliffs", new Vector2(0.41f, -0.24f) },
            { "Town", new Vector2(0.23f, -0.15f) },
            { "Greenpath", new Vector2(-0.41f, 0.23f) },
            { "Crossroads", new Vector2(-0.76f, 0.18f) },
            { "Mines", new Vector2(0.31f, -0.52f) },
            { "Resting Grounds", new Vector2(1.27f, 0.35f) },
            { "Fog Canyon", new Vector2(-0.01f, -0.20f) },
            { "Royal Gardens", new Vector2(0.01f, 0.63f) },
            { "Fungal Wastes", new Vector2(0.60f, -0.86f) },
            { "City", new Vector2(-1.65f, -0.28f) },
            { "Waterways", new Vector2(-0.07f, -0.07f) },
            { "Outskirts", new Vector2(0.03f, 0.63f) },
            { "Hive", new Vector2(0.04f, -0.48f) },
            { "Ancient Basin", new Vector2(0.65f, 0.48f) },
            { "Deepnest", new Vector2(0.40f, -0.59f) }
        };

        private static bool TryGetZonePieceBounds(TMProOld.TMP_Text text, WorldZoneBadge badge, out Bounds bounds)
        {
            bounds = new Bounds();
            Transform zoneRoot = ZonePiece(text.transform);
            if (zoneRoot == null)
            {
                return false;
            }

            bool any = false;
            SpriteRenderer[] sprites = zoneRoot.GetComponentsInChildren<SpriteRenderer>(false);
            for (int i = 0; i < sprites.Length; i++)
            {
                SpriteRenderer sprite = sprites[i];
                if (sprite == null || !sprite.enabled || sprite.sprite == null || sprite.transform.IsChildOf(text.transform) ||
                    sprite.name == "Fill" || sprite.name == "Ring" ||
                    (sprite.transform.parent != null && sprite.transform.parent.name == "HollowKnightRPG Zone Level"))
                {
                    continue;
                }

                if (!any)
                {
                    bounds = sprite.bounds;
                    any = true;
                }
                else
                {
                    bounds.Encapsulate(sprite.bounds);
                }
            }

            return any && bounds.size.x > 0.0001f;
        }

        // Diagnostico (una vez por partida): donde estan nombre, pieza, rombo y el icono del Caballero en el mapa.
        private bool loggedZoneBadgeDiag;

        private void LogZoneBadgeDiagnostics()
        {
            if (loggedZoneBadgeDiag || overviewNames.Count == 0)
            {
                return;
            }

            loggedZoneBadgeDiag = true;
            System.Text.StringBuilder sb = new System.Text.StringBuilder("Mapa (diagnostico de rombos):");
            Transform wide = null;
            for (int i = 0; i < overviewNames.Count; i++)
            {
                TMProOld.TMP_Text text = overviewNames[i];
                if (text == null)
                {
                    continue;
                }

                wide = wide ?? (ZonePiece(text.transform) != null ? ZonePiece(text.transform).parent : null);
                Renderer r = text.GetComponent<Renderer>();
                WorldZoneBadge badge = null;
                for (int b = 0; b < overviewBadges.Count && b < overviewNames.Count; b++)
                {
                    if (overviewNames[b] == text && overviewBadges[b] != null)
                    {
                        worldZoneBadges.TryGetValue(overviewBadges[b].Name, out badge);
                    }
                }
                Bounds piece = new Bounds();
                bool hasPiece = badge != null && TryGetZonePieceBounds(text, badge, out piece);
                sb.Append("\n  ").Append(ZonePiece(text.transform) != null ? ZonePiece(text.transform).name : text.name)
                    .Append(": nombre pos=").Append(V(text.transform.position))
                    .Append(" malla=").Append(r != null ? V(r.bounds.center) + " tam=" + V(r.bounds.size) : "-")
                    .Append(" pieza=").Append(hasPiece ? V(piece.center) + " tam=" + V(piece.size) : "-")
                    .Append(" rombo=").Append(badge != null && badge.Root != null ? V(badge.Root.transform.position) : "-")
                    .Append(" escala=").Append(V(text.transform.lossyScale))
                    .Append(" capa=").Append(text.gameObject.layer)
                    .Append(r != null ? " orden=" + r.sortingLayerName + "/" + r.sortingOrder : string.Empty);
            }

            if (wide != null)
            {
                sb.Append("\n  Hijos de ").Append(wide.name).Append(":");
                for (int i = 0; i < wide.childCount; i++)
                {
                    Transform child = wide.GetChild(i);
                    SpriteRenderer sprite = child.GetComponent<SpriteRenderer>();
                    sb.Append("\n    ").Append(child.name).Append(child.gameObject.activeInHierarchy ? "" : " (apagado)")
                        .Append(" pos=").Append(V(child.position))
                        .Append(sprite != null && sprite.sprite != null ? " sprite=" + V(sprite.bounds.center) + " tam=" + V(sprite.bounds.size) : string.Empty);
                }
            }

            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++)
            {
                Camera cam = cameras[i];
                sb.Append("\n  Camara ").Append(cam.name).Append(" pos=").Append(V(cam.transform.position))
                    .Append(cam.orthographic ? " orto=" + cam.orthographicSize.ToString("0.00") : " fov=" + cam.fieldOfView.ToString("0"))
                    .Append(" mascara=").Append(cam.cullingMask).Append(" profundidad=").Append(cam.depth)
                    .Append(cam.targetTexture != null ? " textura=" + cam.targetTexture.name : string.Empty)
                    .Append(" rect=").Append(cam.rect.ToString());
            }

            RpgMod.LogInfo(sb.ToString());
        }

        private static string V(Vector3 v)
        {
            return "(" + v.x.ToString("0.00") + ", " + v.y.ToString("0.00") + ", " + v.z.ToString("0.00") + ")";
        }
    }
}
