using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Pestañas HITOS y ASCENSION (0.0.57).
    //  - HITOS: los tres hitos de cada estadistica con su descripcion y lo que falta para cada uno.
    //  - ASCENSION: arbol de habilidades permanentes que se compran con puntos de ascenso en un banco.
    public sealed partial class RpgMenu
    {
        private const int TabStats = 0;
        private const int TabMilestones = 1;
        private const int TabSkills = 2;
        private const int TabSummary = 3;
        private const int TabCount = 4;
        private static readonly string[] TabNamesEs = { "ESTADÍSTICAS", "HITOS", "ASCENSIÓN", "RESUMEN" };
        private static readonly string[] TabNamesEn = { "STATS", "MILESTONES", "ASCENSION", "SUMMARY" };
        private static string[] TabNames { get { return Loc.Spanish ? TabNamesEs : TabNamesEn; } }

        private RectTransform milestonesContent;
        private readonly List<MilestoneLine> milestoneLines = new List<MilestoneLine>();
        private UiLabel[] milestoneHeaders;

        private RectTransform skillsContent;
        private UiLabel skillPointsLabel;
        private UiLabel skillNoticeLabel;
        private UiLabel skillDetailLabel;
        private readonly List<SkillRow> skillRows = new List<SkillRow>();
        private int selectedSkill;

        private sealed class MilestoneLine
        {
            internal Milestone Milestone;
            internal Image Gem;
            internal GemFx Fx;           // 0.1.91: estrella detras del rombo cuando esta activo
            internal UiLabel Name;
            internal UiLabel Description;
            // 0.0.97: cuadro con candado que tapa el hito hasta alcanzarlo; al alcanzarlo se rompe.
            internal RectTransform Cover;
            internal Image CoverImage;
            internal Image Lock;
            internal UiLabel CoverText;
            internal float UnlockStart = -1f;
            internal bool Broken;
        }

        private sealed class Shard
        {
            internal RectTransform Rect;
            internal Image Image;
            internal Vector2 Velocity;
            internal float Spin;
            internal float Start;
        }

        private readonly List<Shard> milestoneShards = new List<Shard>();
        private const float UnlockShakeTime = 0.45f;
        private const float UnlockRevealTime = 0.5f;
        private static Sprite lockSprite;

        private sealed class SkillRow
        {
            internal Skill Skill;
            internal RectTransform Rect;
            internal Image Glow;
            internal UiLabel Name;
            internal UiLabel Effect;
            internal UiLabel Cost;
            internal Image[] Pips;
            internal GemFx[] PipFx;       // 0.1.91: estrella detras de cada nivel comprado
            internal Image CursorLeft;
            internal Image CursorRight;
        }

        // ---------- HITOS ----------

        // 0.1.90: todo cabe por encima del adorno de abajo del inventario (en la 0.1.89 el ultimo hito lo pisaba).
        private const float MilestoneGroupStep = 0.315f;
        private const float MilestoneEntryStep = 0.05f;

        private void CreateMilestonesPage(float bodySize, float smallSize)
        {
            milestonesContent = CreateRect("Milestones Content", statsPanel, Vector2.zero, Vector2.one);
            UiLabel intro = CreateAnchoredLabel(
                milestonesContent, "Intro", "",
                new Vector2(0.07f, 0.805f), new Vector2(0.93f, 0.845f), smallSize * 0.95f, TextAnchor.MiddleCenter);
            Localize(intro, "Cada 10 puntos en una estadística se activa un efecto permanente. Si reasignas tus puntos, los hitos se recalculan.",
                "Every 10 points in a stat unlock a permanent effect. If you respec your points, milestones are recalculated.");
            intro.color = TextDim;

            milestoneHeaders = new UiLabel[StatKinds.Length];
            for (int i = 0; i < StatKinds.Length; i++)
            {
                int column = i % 2;
                int row = i / 2;
                float x0 = column == 0 ? 0.06f : 0.53f;
                float x1 = column == 0 ? 0.47f : 0.94f;
                // 0.1.89: mas aire entre hitos y entre grupos (aprovecha el hueco de abajo).
                float top = 0.795f - row * MilestoneGroupStep;

                UiLabel header = CreateAnchoredLabel(
                    milestonesContent, "Header " + StatNames[i], StatNames[i], new Vector2(x0, top - 0.045f),
                    new Vector2(x1, top), bodySize * 0.9f, TextAnchor.MiddleLeft, LabelFont.Heading);
                header.AddShadow();
                milestoneHeaders[i] = header;
                CreateDivider(milestonesContent, "Header Line " + StatNames[i], top - 0.048f, x0, x1, false);

                int entry = 0;
                for (int m = 0; m < RpgMod.Milestones.Length; m++)
                {
                    Milestone milestone = RpgMod.Milestones[m];
                    if (milestone.Stat != StatKinds[i])
                    {
                        continue;
                    }

                    float y = top - 0.05f - entry * MilestoneEntryStep;
                    GemFx gemFx = CreateGemFx(milestonesContent, "Gem", new Vector2(x0 + 0.012f, y - 0.012f), 17f, 2.6f);
                    Image gem = gemFx.Gem;

                    UiLabel name = CreateAnchoredLabel(
                        milestonesContent, "Milestone " + milestone.Name, "", new Vector2(x0 + 0.03f, y - 0.024f),
                        new Vector2(x1, y), smallSize * 0.98f, TextAnchor.MiddleLeft, LabelFont.Heading);
                    UiLabel description = CreateAnchoredLabel(
                        milestonesContent, "Milestone Text " + milestone.Name, milestone.Description,
                        new Vector2(x0 + 0.03f, y - 0.048f), new Vector2(x1, y - 0.024f), smallSize * 0.88f, TextAnchor.UpperLeft);
                    // Cuadro bloqueado encima: oscuro, con candado y solo el umbral a la vista.
                    RectTransform cover = CreateRect("Lock " + milestone.Name, milestonesContent,
                        new Vector2(x0 - 0.004f, y - 0.046f), new Vector2(x1, y - 0.001f));
                    Image coverImage = cover.gameObject.AddComponent<Image>();
                    // 0.1.68: cristal esmerilado translucido con bordes difuminados.
                    coverImage.sprite = FrostSprite();
                    coverImage.type = Image.Type.Sliced;
                    coverImage.pixelsPerUnitMultiplier = 1.6f;
                    coverImage.color = LockedCoverColor;
                    coverImage.raycastTarget = false;
                    RectTransform lockRect = CreateRect("Lock Icon", cover, new Vector2(0.035f, 0.5f), new Vector2(0.035f, 0.5f));
                    lockRect.sizeDelta = new Vector2(22f, 22f);
                    Image lockImage = lockRect.gameObject.AddComponent<Image>();
                    lockImage.sprite = LockSprite();
                    lockImage.color = new Color(0.78f, 0.74f, 0.66f, 0.9f);
                    lockImage.raycastTarget = false;
                    UiLabel coverText = CreateAnchoredLabel(cover, "Locked", "", new Vector2(0.075f, 0f), new Vector2(1f, 1f),
                        smallSize * 0.95f, TextAnchor.MiddleLeft, LabelFont.Heading);
                    coverText.color = new Color(0.62f, 0.6f, 0.55f, 1f);

                    milestoneLines.Add(new MilestoneLine
                    {
                        Milestone = milestone, Gem = gem, Fx = gemFx, Name = name, Description = description,
                        Cover = cover, CoverImage = coverImage, Lock = lockImage, CoverText = coverText
                    });
                    entry++;
                }
            }
        }

        private void RefreshMilestonesPage()
        {
            ProgressionData data = RpgMod.SaveData;
            if (milestonesContent == null || data == null)
            {
                return;
            }

            for (int i = 0; i < StatKinds.Length; i++)
            {
                int value = data.GetStat(StatKinds[i]);
                int reached = RpgMod.MilestonesReached(data, StatKinds[i]);
                milestoneHeaders[i].text = StatNames[i] + "   <color=#9C978C>" + value + Loc.T(" puntos  ·  ", " points  ·  ") + reached +
                    Loc.T(" / 5 hitos</color>", " / 5 milestones</color>");
                milestoneHeaders[i].color = reached >= 5 ? AscendGold : TextBright;
            }

            float now = Time.unscaledTime;
            float nextStart = now;
            for (int i = 0; i < milestoneLines.Count; i++)
            {
                MilestoneLine line = milestoneLines[i];
                int value = data.GetStat(line.Milestone.Stat);
                bool has = value >= line.Milestone.Threshold;
                string id = RpgMod.MilestoneId(line.Milestone);
                bool seen = data.SeenMilestones.Contains(id);

                if (!has)
                {
                    // Bloqueado (o perdido al reasignar: se vuelve a tapar y se rompera otra vez al recuperarlo).
                    if (seen)
                    {
                        data.SeenMilestones.Remove(id);
                        RpgMod.MarkProgressDirtyPublic();
                    }

                    line.UnlockStart = -1f;
                    line.Broken = false;
                    ShowCover(line, true);
                    line.Cover.anchoredPosition = Vector2.zero;
                    line.CoverImage.color = LockedCoverColor;
                    line.Lock.rectTransform.localScale = Vector3.one;
                    line.Lock.color = new Color(0.78f, 0.74f, 0.66f, 0.9f);
                    line.Name.text = string.Empty;   // 0.1.92: el "ACTIVO" (con color propio) se veia a traves del bloqueo
                    line.CoverText.text = line.Milestone.Threshold + Loc.T("  ·  BLOQUEADO   <color=#6E6A62>faltan ", "  ·  LOCKED   <color=#6E6A62>") +
                        (line.Milestone.Threshold - value) + Loc.T(" puntos</color>", " points to go</color>");
                    SetMilestoneText(line, false, 0f);
                    continue;
                }

                if (!seen)
                {
                    // Recien alcanzado: se rompe el candado (varios a la vez, uno detras de otro).
                    line.UnlockStart = Mathf.Max(nextStart, now);
                    line.Broken = false;   // 0.1.92: tras reasignar, la rotura se vuelve a ver siempre
                    nextStart = line.UnlockStart + 0.35f;
                    data.SeenMilestones.Add(id);
                    RpgMod.MarkProgressDirtyPublic();
                }

                // 0.0.99: un hito que ya estaba abierto (al cargar la partida) se muestra abierto sin romper nada.
                // Antes contaba como "rotura pendiente" y repetia la animacion cada vez que se abria el juego.
                if (line.UnlockStart < 0f)
                {
                    line.Broken = true;
                }

                float t = line.UnlockStart >= 0f ? now - line.UnlockStart : 99f;
                if (t < 0f)
                {
                    ShowCover(line, true);
                    line.Name.text = string.Empty;
                    SetMilestoneText(line, false, 0f);
                    continue;
                }

                if (t < UnlockShakeTime)
                {
                    // Tiembla y se agrieta (brilla cada vez mas).
                    float k = t / UnlockShakeTime;
                    ShowCover(line, true);
                    float amplitude = 2f + 7f * k;
                    line.Cover.anchoredPosition = new Vector2(Mathf.Sin(t * 70f) * amplitude, Mathf.Cos(t * 53f) * amplitude * 0.4f);
                    line.CoverImage.color = Color.Lerp(LockedCoverColor, UnlockingCoverColor, k * k);
                    line.Lock.rectTransform.localScale = Vector3.one * (1f + 0.35f * k);
                    line.Lock.color = Color.Lerp(new Color(0.78f, 0.74f, 0.66f, 0.9f), AscendGold, k);
                    line.Name.text = string.Empty;
                    SetMilestoneText(line, false, 0f);
                    continue;
                }

                if (!line.Broken)
                {
                    line.Broken = true;
                    BreakCover(line, now);
                }

                ShowCover(line, false);
                float reveal = Mathf.Clamp01((t - UnlockShakeTime) / UnlockRevealTime);
                SetMilestoneText(line, true, reveal);
                // 0.1.92: el "ACTIVO" aparece con el mismo fundido que el resto del hito.
                string activeAlpha = Mathf.RoundToInt(reveal * 255f).ToString("X2");
                line.Name.text = line.Milestone.Threshold + "  ·  " + line.Milestone.Name.ToUpperInvariant() +
                    "   <color=#FFDB85" + activeAlpha + ">" + Loc.T("ACTIVO", "ACTIVE") + "</color>";
            }

            UpdateMilestoneShards(now);
        }

        private static readonly Color LockedCoverColor = new Color(0.16f, 0.16f, 0.2f, 0.42f);
        private static readonly Color UnlockingCoverColor = new Color(0.55f, 0.46f, 0.24f, 0.7f);

        private static void ShowCover(MilestoneLine line, bool visible)
        {
            if (line.Cover.gameObject.activeSelf != visible)
            {
                line.Cover.gameObject.SetActive(visible);
            }
        }

        private void SetMilestoneText(MilestoneLine line, bool unlocked, float alpha)
        {
            Color gold = AscendGold;
            gold.a = alpha;
            Color body = TextNormal;
            body.a = alpha;
            line.Name.color = gold;
            line.Description.color = body;
            line.Description.text = line.Milestone.Description;   // 0.1.93: en el idioma del juego
            line.Gem.sprite = GemSprite(unlocked);
            line.Gem.color = unlocked ? new Color(AscendGold.r, AscendGold.g, AscendGold.b, alpha) : new Color(1f, 1f, 1f, 0f);
            // 0.1.91: la estrella sale (con su pulso) cuando el hito termina de aparecer tras romperse el bloqueo.
            AnimateGemFx(line.Fx, unlocked && alpha > 0.6f, Time.unscaledTime, alpha);
        }

        // Rotura: trozos del cuadro salen despedidos, destello y sonido.
        private void BreakCover(MilestoneLine line, float now)
        {
            BreakCoverRect(line.Cover, milestonesContent, now);
        }

        private void BreakCoverRect(RectTransform cover, RectTransform content, float now)
        {
            Vector2 anchor = (cover.anchorMin + cover.anchorMax) * 0.5f;
            Vector2 size = cover.rect.size;
            Color color = new Color(0.42f, 0.36f, 0.22f, 1f);
            for (int i = 0; i < 16; i++)
            {
                RectTransform rect = CreateRect("Shard", content, anchor, anchor);
                Vector2 offset = new Vector2(Random.Range(-0.48f, 0.48f) * size.x, Random.Range(-0.4f, 0.4f) * size.y);
                rect.anchoredPosition = offset;
                float side = Random.Range(6f, 16f);
                rect.sizeDelta = new Vector2(side, side * Random.Range(0.5f, 1f));
                rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
                Image image = rect.gameObject.AddComponent<Image>();
                image.sprite = SolidSprite();
                image.color = i % 4 == 0 ? AscendGold : color;
                image.raycastTarget = false;
                Vector2 direction = offset.sqrMagnitude > 1f ? offset.normalized : Random.insideUnitCircle.normalized;
                milestoneShards.Add(new Shard
                {
                    Rect = rect,
                    Image = image,
                    Velocity = direction * Random.Range(120f, 320f) + new Vector2(0f, Random.Range(60f, 220f)),
                    Spin = Random.Range(-720f, 720f),
                    Start = now
                });
            }

            // Destello sobre todo el hito y sonido de rotura.
            RectTransform flashArea = CreateRect("Unlock Flash", content, cover.anchorMin, cover.anchorMax);
            flashArea.sizeDelta = cover.sizeDelta;
            CreateUpgradeFlash(flashArea, 2f);   // 0.1.91: mas fuerte que al confirmar, para que llame la atencion
            Destroy(flashArea.gameObject, 1.4f);
            PlayGlassBreakSound();
        }

        private void UpdateMilestoneShards(float now)
        {
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (int i = milestoneShards.Count - 1; i >= 0; i--)
            {
                Shard shard = milestoneShards[i];
                float age = now - shard.Start;
                if (shard.Rect == null || age > 0.8f)
                {
                    if (shard.Rect != null)
                    {
                        Destroy(shard.Rect.gameObject);
                    }

                    milestoneShards.RemoveAt(i);
                    continue;
                }

                shard.Velocity += new Vector2(0f, -900f) * delta;
                shard.Rect.anchoredPosition += shard.Velocity * delta;
                shard.Rect.localRotation = Quaternion.Euler(0f, 0f, shard.Rect.localEulerAngles.z + shard.Spin * delta);
                Color c = shard.Image.color;
                c.a = 1f - age / 0.8f;
                shard.Image.color = c;
            }
        }

        // Hay algun hito alcanzado cuyo candado aun no se rompio (para saltar a la pestaña HITOS).
        private static bool HasPendingMilestoneUnlock(ProgressionData data)
        {
            for (int i = 0; i < RpgMod.Milestones.Length; i++)
            {
                Milestone milestone = RpgMod.Milestones[i];
                if (data.GetStat(milestone.Stat) >= milestone.Threshold && !data.SeenMilestones.Contains(RpgMod.MilestoneId(milestone)))
                {
                    return true;
                }
            }

            return false;
        }

        private static Sprite roundedRectSprite;

        // Rectangulo de esquinas redondeadas (radio 12 px, bordes suaves) que se estira sin deformar las esquinas.
        // 0.1.68: cuadro "esmerilado" de los bloqueos: rectangulo redondeado con un degradado suave hacia los bordes
        // (difuminado) y un brillo tenue arriba, translucido.
        private static Sprite frostSprite;

        private static Sprite FrostSprite()
        {
            if (frostSprite != null)
            {
                return frostSprite;
            }

            const int size = 96;
            const float radius = 18f;
            const float feather = 14f;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float cx = Mathf.Clamp(px, radius, size - radius);
                    float cy = Mathf.Clamp(py, radius, size - radius);
                    float distance = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    float inside = radius - distance;                  // >0 dentro
                    float alpha = Mathf.Clamp01(inside / feather);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    // Un poco mas claro arriba: parece cristal.
                    float top = Mathf.Clamp01((py - size * 0.55f) / (size * 0.45f));
                    byte light = (byte)Mathf.RoundToInt(Mathf.Lerp(200f, 255f, top));
                    pixels[y * size + x] = new Color32(light, light, light, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "HollowKnightRPG Frost";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            frostSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(32f, 32f, 32f, 32f));
            frostSprite.name = texture.name;
            return frostSprite;
        }

        private static Sprite RoundedRectSprite()
        {
            if (roundedRectSprite != null)
            {
                return roundedRectSprite;
            }

            const int size = 64;
            const float radius = 12f;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = x + 0.5f;
                    float py = y + 0.5f;
                    float cx = Mathf.Clamp(px, radius, size - radius);
                    float cy = Mathf.Clamp(py, radius, size - radius);
                    float distance = Mathf.Sqrt((px - cx) * (px - cx) + (py - cy) * (py - cy));
                    float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "HollowKnightRPG Rounded";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            roundedRectSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(16f, 16f, 16f, 16f));
            roundedRectSprite.name = texture.name;
            return roundedRectSprite;
        }

        // Candado dibujado con distancias (bordes suaves) a 128 px con mipmaps: cuerpo redondeado, arco y ojo
        // de cerradura.
        private static Sprite LockSprite()
        {
            if (lockSprite != null)
            {
                return lockSprite;
            }

            const int size = 128;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float v = (y + 0.5f) / size;
                    // Cuerpo: rectangulo redondeado.
                    float bx = Mathf.Abs(u - 0.5f) - 0.31f + 0.07f;
                    float by = Mathf.Abs(v - 0.31f) - 0.23f + 0.07f;
                    float body = Mathf.Sqrt(Mathf.Max(bx, 0f) * Mathf.Max(bx, 0f) + Mathf.Max(by, 0f) * Mathf.Max(by, 0f)) +
                        Mathf.Min(Mathf.Max(bx, by), 0f) - 0.07f;
                    // Arco: media circunferencia gruesa y sus dos patas.
                    float dx = u - 0.5f;
                    float dy = v - 0.6f;
                    float arc = v >= 0.6f
                        ? Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - 0.19f) - 0.05f
                        : Mathf.Max(Mathf.Abs(Mathf.Abs(dx) - 0.19f) - 0.05f, v < 0.5f ? 0.5f - v : 0f);
                    float shape = Mathf.Min(body, arc);
                    // Ojo de cerradura.
                    float hole = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.35f) * (v - 0.35f)) - 0.065f;
                    float slotY = Mathf.Clamp(v, 0.19f, 0.35f);
                    float slot = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - slotY) * (v - slotY)) - 0.03f;
                    shape = Mathf.Max(shape, -Mathf.Min(hole, slot));
                    float alpha = Mathf.Clamp01(0.5f - shape * size);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, true);
            texture.name = "HollowKnightRPG Lock";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            lockSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            lockSprite.name = texture.name;
            return lockSprite;
        }

        // ---------- ASCENSION (arbol de habilidades) ----------

        private void CreateSkillsPage(float bodySize, float smallSize)
        {
            skillsContent = CreateRect("Skills Content", statsPanel, Vector2.zero, Vector2.one);
            skillPointsLabel = CreateAnchoredLabel(
                skillsContent, "Points", "", new Vector2(0.1f, 0.785f), new Vector2(0.9f, 0.835f),
                bodySize * 0.95f, TextAnchor.MiddleCenter, LabelFont.Heading);
            skillPointsLabel.AddShadow();
            skillNoticeLabel = CreateAnchoredLabel(
                skillsContent, "Notice", "", new Vector2(0.1f, 0.752f), new Vector2(0.9f, 0.787f),
                smallSize * 0.95f, TextAnchor.MiddleCenter);

            const float rowHeight = 0.041f;
            const float headerHeight = 0.034f;
            float y = 0.742f;
            // 0.1.68: las columnas de bloqueo van por grupo (Combate, Magia y vida, Fortuna) para no tapar los titulos
            // ni las lineas de cada grupo.
            List<Vector2> segments = new List<Vector2>();      // x = arriba, y = abajo
            float segmentTop = -1f;
            float segmentBottom = 0f;
            string branch = null;
            for (int i = 0; i < RpgMod.Skills.Length; i++)
            {
                Skill skill = RpgMod.Skills[i];
                if (skill.Branch != branch)
                {
                    if (segmentTop >= 0f)
                    {
                        segments.Add(new Vector2(segmentTop, segmentBottom));
                        segmentTop = -1f;
                    }

                    branch = skill.Branch;
                    UiLabel title = CreateAnchoredLabel(
                        skillsContent, "Branch " + branch, "", new Vector2(0.08f, y - headerHeight),
                        new Vector2(0.92f, y), smallSize, TextAnchor.LowerLeft, LabelFont.Heading);
                    Localize(title, skill.BranchEs, skill.BranchEn);
                    title.color = AscendGold;
                    CreateDivider(skillsContent, "Branch Line " + branch, y - headerHeight - 0.003f, 0.08f, 0.92f, false);
                    y -= headerHeight + 0.008f;
                }

                RectTransform rowRect = CreateRect("Skill " + skill.Id, skillsContent,
                    new Vector2(0.08f, y - rowHeight), new Vector2(0.92f, y));
                Image hit = rowRect.gameObject.AddComponent<Image>();
                hit.sprite = SolidSprite();
                hit.color = new Color(0f, 0f, 0f, 0f);
                Button button = rowRect.gameObject.AddComponent<Button>();
                ConfigureButton(button, hit);
                int index = i;
                button.onClick.AddListener(delegate { selectedSkill = index; TryBuySelectedSkill(); });

                Image glow = CreateDecorativeImage(rowRect, "Glow", new Vector2(0.02f, -0.05f), new Vector2(0.98f, 1.05f), new Color(1f, 1f, 1f, 0f));
                glow.sprite = GlowSprite();
                Image cursorLeft = CreateDecorativeImage(rowRect, "Cursor Left", new Vector2(-0.04f, 0.2f), new Vector2(-0.005f, 0.8f), TextBright);
                cursorLeft.sprite = IconFactory.Get(IconKind.Cursor);
                cursorLeft.preserveAspect = true;
                Image cursorRight = CreateDecorativeImage(rowRect, "Cursor Right", new Vector2(1.005f, 0.2f), new Vector2(1.04f, 0.8f), TextBright, 180f);
                cursorRight.sprite = IconFactory.Get(IconKind.Cursor);
                cursorRight.preserveAspect = true;

                UiLabel name = CreateAnchoredLabel(rowRect, "Name", "", new Vector2(0.02f, 0f),
                    new Vector2(0.33f, 1f), smallSize * 1.12f, TextAnchor.MiddleLeft, LabelFont.Heading);
                Localize(name, skill.NameEs.ToUpperInvariant(), skill.NameEn.ToUpperInvariant());
                Image[] pips = new Image[skill.MaxLevel];
                GemFx[] pipFx = new GemFx[skill.MaxLevel];
                for (int p = 0; p < pips.Length; p++)
                {
                    float x = 0.345f + p * 0.022f;
                    pipFx[p] = CreateGemFx(rowRect, "Pip " + p, new Vector2(x, 0.5f), 17f, 2.5f);
                    pips[p] = pipFx[p].Gem;
                }

                UiLabel effect = CreateAnchoredLabel(rowRect, "Effect", "", new Vector2(0.46f, 0f),
                    new Vector2(0.82f, 1f), smallSize * 0.95f, TextAnchor.MiddleLeft);
                UiLabel cost = CreateAnchoredLabel(rowRect, "Cost", "", new Vector2(0.8f, 0f),
                    new Vector2(0.985f, 1f), smallSize, TextAnchor.MiddleRight, LabelFont.Heading);
                skillRows.Add(new SkillRow
                {
                    Skill = skill, Rect = rowRect, Glow = glow, Name = name, Effect = effect, Cost = cost,
                    Pips = pips, PipFx = pipFx, CursorLeft = cursorLeft, CursorRight = cursorRight
                });
                if (skill.MaxLevel == 5)
                {
                    if (segmentTop < 0f)
                    {
                        segmentTop = y;
                    }

                    segmentBottom = y - rowHeight;
                }
                else
                {
                    // Sabiduria (3 niveles con otros desbloqueos): candados pequeños sobre cada rombo.
                    for (int p = 0; p < skill.MaxLevel; p++)
                    {
                        float px = 0.08f + 0.84f * (0.345f + p * 0.022f);
                        float py = y - rowHeight * 0.5f;
                        TierLock small = CreateTierLock("Wis" + skill.Unlocks[p], skill.Unlocks[p],
                            new Vector2(px, py), new Vector2(px, py), new Vector2(24f, 24f), false);
                        tierLocks.Add(small);
                    }
                }

                y -= rowHeight;
            }

            // 0.1.0: columnas de niveles bloqueados (10, 20, 30, 40, 50), de izquierda a derecha, con un candado
            // arriba. Al llegar al nivel, la columna se rompe la primera vez que entras en la pestaña.
            if (segmentTop >= 0f)
            {
                segments.Add(new Vector2(segmentTop, segmentBottom));
            }

            for (int p = 0; p < 5; p++)
            {
                float px = 0.08f + 0.84f * (0.345f + p * 0.022f);
                TierLock column = null;
                for (int g = 0; g < segments.Count; g++)
                {
                    Vector2 anchorMin = new Vector2(px, segments[g].y + 0.003f);
                    Vector2 anchorMax = new Vector2(px, segments[g].x - 0.003f);
                    if (column == null)
                    {
                        column = CreateTierLock("Tier" + ((p + 1) * 10), (p + 1) * 10, anchorMin, anchorMax, new Vector2(24f, 0f), true);
                        tierLocks.Add(column);
                    }
                    else
                    {
                        RectTransform extra = CreateRect("Tier Lock Tier" + ((p + 1) * 10) + " " + g, skillsContent, anchorMin, anchorMax);
                        extra.sizeDelta = new Vector2(24f, 0f);
                        Image image = extra.gameObject.AddComponent<Image>();
                        image.sprite = FrostSprite();
                        image.type = Image.Type.Sliced;
                        image.pixelsPerUnitMultiplier = 3f;
                        image.color = TierCoverColor;
                        image.raycastTarget = false;
                        column.ExtraCovers.Add(extra);
                        column.ExtraImages.Add(image);
                    }
                }
            }

            skillDetailLabel = CreateAnchoredLabel(
                skillsContent, "Detail", "", new Vector2(0.08f, 0.172f), new Vector2(0.92f, y - 0.004f),
                smallSize, TextAnchor.MiddleCenter);
        }

        private sealed class TierLock
        {
            internal string Id;
            internal int Level;
            internal RectTransform Cover;
            internal Image CoverImage;
            internal Image Lock;
            internal float UnlockStart = -1f;
            internal bool Broken;
            // 0.1.68: trozos extra de la misma columna (uno por grupo de habilidades) y cuanto se ve lo de debajo.
            internal readonly List<RectTransform> ExtraCovers = new List<RectTransform>();
            internal readonly List<Image> ExtraImages = new List<Image>();
            internal float Reveal;
        }

        private readonly Dictionary<string, TierLock> tierLocksById = new Dictionary<string, TierLock>();

        private float TierReveal(string id)
        {
            TierLock tier;
            return tierLocksById.TryGetValue(id, out tier) ? tier.Reveal : 1f;
        }

        private readonly List<TierLock> tierLocks = new List<TierLock>();

        private TierLock CreateTierLock(string id, int level, Vector2 anchorMin, Vector2 anchorMax, Vector2 size, bool lockAbove)
        {
            RectTransform cover = CreateRect("Tier Lock " + id, skillsContent, anchorMin, anchorMax);
            cover.sizeDelta = size;
            Image image = cover.gameObject.AddComponent<Image>();
            image.sprite = FrostSprite();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 3f;   // esquinas y difuminado mas pequeños para una columna estrecha
            image.color = TierCoverColor;
            image.raycastTarget = false;
            RectTransform lockRect = CreateRect("Lock", cover, lockAbove ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f),
                lockAbove ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f));
            lockRect.sizeDelta = lockAbove ? new Vector2(20f, 20f) : new Vector2(14f, 14f);
            lockRect.anchoredPosition = lockAbove ? new Vector2(0f, 14f) : Vector2.zero;
            Image lockImage = lockRect.gameObject.AddComponent<Image>();
            lockImage.sprite = LockSprite();
            lockImage.color = new Color(0.78f, 0.74f, 0.66f, 0.95f);
            lockImage.raycastTarget = false;
            TierLock created = new TierLock { Id = id, Level = level, Cover = cover, CoverImage = image, Lock = lockImage };
            tierLocksById[id] = created;
            return created;
        }

        private static readonly Color TierCoverColor = new Color(0.16f, 0.16f, 0.2f, 0.45f);

        private static void SetTierCovers(TierLock tier, bool active, Vector2 offset, Color color)
        {
            SetActive(tier.Cover, active);
            tier.Cover.anchoredPosition = offset;
            tier.CoverImage.color = color;
            for (int i = 0; i < tier.ExtraCovers.Count; i++)
            {
                SetActive(tier.ExtraCovers[i], active);
                tier.ExtraCovers[i].anchoredPosition = offset;
                tier.ExtraImages[i].color = color;
            }
        }

        private void UpdateTierLocks(ProgressionData data, float now)
        {
            float nextStart = now;
            for (int i = 0; i < tierLocks.Count; i++)
            {
                TierLock tier = tierLocks[i];
                bool unlocked = data.Level >= tier.Level;
                bool seen = data.SeenMilestones.Contains(tier.Id);
                if (!unlocked)
                {
                    tier.UnlockStart = -1f;
                    tier.Broken = false;
                    tier.Reveal = 0f;
                    SetTierCovers(tier, true, Vector2.zero, TierCoverColor);
                    tier.Lock.rectTransform.localScale = Vector3.one;
                    tier.Lock.color = new Color(0.78f, 0.74f, 0.66f, 0.95f);
                    continue;
                }

                if (!seen && tier.UnlockStart < 0f)
                {
                    tier.UnlockStart = Mathf.Max(nextStart, now);
                    nextStart = tier.UnlockStart + 0.3f;
                    data.SeenMilestones.Add(tier.Id);
                    RpgMod.MarkProgressDirtyPublic();
                }

                if (tier.UnlockStart < 0f)
                {
                    tier.Broken = true;   // ya estaba abierto al cargar: sin animacion
                }

                float t = tier.UnlockStart >= 0f ? now - tier.UnlockStart : 99f;
                if (t < 0f)
                {
                    tier.Reveal = 0f;
                    SetTierCovers(tier, true, Vector2.zero, TierCoverColor);
                    continue;
                }

                if (t < UnlockShakeTime)
                {
                    float k = t / UnlockShakeTime;
                    float amplitude = 1.5f + 5f * k;
                    tier.Reveal = 0f;
                    SetTierCovers(tier, true, new Vector2(Mathf.Sin(t * 70f) * amplitude, Mathf.Cos(t * 53f) * amplitude * 0.4f),
                        Color.Lerp(TierCoverColor, UnlockingCoverColor, k * k));
                    tier.Lock.rectTransform.localScale = Vector3.one * (1f + 0.35f * k);
                    tier.Lock.color = Color.Lerp(new Color(0.78f, 0.74f, 0.66f, 0.95f), AscendGold, k);
                    continue;
                }

                if (!tier.Broken)
                {
                    tier.Broken = true;
                    SetTierCovers(tier, true, Vector2.zero, TierCoverColor);
                    BreakCoverRect(tier.Cover, skillsContent, now);
                    for (int e = 0; e < tier.ExtraCovers.Count; e++)
                    {
                        BreakCoverRect(tier.ExtraCovers[e], skillsContent, now);
                    }
                }

                // Lo de debajo (los rombos) aparece despues de romperse, con un fundido.
                tier.Reveal = Mathf.Clamp01((t - UnlockShakeTime) / UnlockRevealTime);
                SetTierCovers(tier, false, Vector2.zero, TierCoverColor);
            }

            UpdateMilestoneShards(now);
        }

        private static void SetActive(RectTransform rect, bool active)
        {
            if (rect.gameObject.activeSelf != active)
            {
                rect.gameObject.SetActive(active);
            }
        }

        private void RefreshSkillsPage()
        {
            ProgressionData data = RpgMod.SaveData;
            if (skillsContent == null || data == null)
            {
                return;
            }

            UpdateTierLocks(data, Time.unscaledTime);

            float now = Time.unscaledTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 4.2f);
            float cursorOffset = Mathf.Sin(now * 5f) * 4f;
            bool atBench = RpgMod.IsAtBench();
            int points = data.AscensionPoints;
            selectedSkill = Mathf.Clamp(selectedSkill, 0, skillRows.Count - 1);

            skillPointsLabel.text = Loc.T("PUNTOS DE ASCENSO   ", "ASCENSION POINTS   ") + points;
            skillPointsLabel.color = points > 0 ? (atBench ? Color.Lerp(TextBright, AscendGold, pulse * 0.7f) : TextBright) : TextDim;
            string notice = RespecNoticeOverride();
            skillNoticeLabel.text = notice ?? (atBench
                ? Loc.T("Descansando en un banco: elige una habilidad para comprarla o mejorarla", "Resting at a bench: choose a skill to buy or upgrade it")
                : Loc.T("Los puntos de ascenso los dan los jefes principales. Cómpralas sentado en un banco", "Ascension points come from main bosses. Buy skills while resting at a bench"));
            skillNoticeLabel.color = notice != null ? AscendGold : atBench ? TextNormal : TextDim;

            for (int i = 0; i < skillRows.Count; i++)
            {
                SkillRow row = skillRows[i];
                Skill skill = row.Skill;
                int level = data.SkillLevel(skill.Id);
                bool maxed = level >= skill.MaxLevel;
                bool selected = i == selectedSkill;
                bool affordable = !maxed && points >= skill.Costs[level];
                bool locked = !maxed && data.Level < skill.Unlocks[level];

                row.Effect.text = level > 0 ? skill.Levels[level - 1] : "<color=#6E6A62>" + skill.Levels[0] + "</color>";
                row.Effect.color = level > 0 ? (selected ? TextBright : TextNormal) : TextDim;
                row.Cost.text = maxed ? Loc.T("MÁXIMO", "MAXED") : locked ? Loc.T("NIVEL ", "LEVEL ") + skill.Unlocks[level] :
                    (level == 0 ? Loc.T("COMPRAR ", "BUY ") : Loc.T("MEJORAR ", "UPGRADE ")) + skill.Costs[level];
                row.Cost.color = maxed ? AscendGold : locked ? TextDim :
                    affordable ? (selected && atBench ? Color.Lerp(TextBright, AscendGold, pulse) : TextNormal) : WarnRed;
                row.Name.color = level > 0 ? (selected ? Color.Lerp(AscendGold, Color.white, 0.25f) : AscendGold) : selected ? TextBright : TextNormal;
                row.Glow.color = new Color(1f, 1f, 1f, selected ? 0.07f : 0f);
                for (int p = 0; p < row.Pips.Length; p++)
                {
                    // De izquierda a derecha: comprados (dorados), disponibles (contorno) y bloqueados por nivel (apagados).
                    bool filled = p < level;
                    bool pipLocked = !filled && data.Level < skill.Unlocks[p];
                    row.Pips[p].sprite = GemSprite(filled);
                    Color pipColor = filled ? AscendGold : pipLocked ? new Color(0.55f, 0.5f, 0.5f, 0.22f) : new Color(1f, 1f, 1f, 0.55f);
                    // 0.1.68: bajo un bloqueo no se ve; al romperse aparece con un fundido.
                    string tierId = skill.MaxLevel == 5 ? "Tier" + ((p + 1) * 10) : "Wis" + skill.Unlocks[p];
                    pipColor.a *= TierReveal(tierId);
                    row.Pips[p].color = pipColor;
                    row.Pips[p].rectTransform.localScale = Vector3.one * (pipLocked ? 0.7f : 1f);
                    // 0.1.91: los niveles comprados brillan con la estrella y hacen un pulso al comprarse.
                    AnimateGemFx(row.PipFx[p], filled, Time.unscaledTime, TierReveal(tierId));
                }

                SetCursor(row.CursorLeft, row.CursorRight, selected, cursorOffset);
            }

            Skill current = skillRows[selectedSkill].Skill;
            int currentLevel = data.SkillLevel(current.Id);
            string next;
            if (currentLevel >= current.MaxLevel)
            {
                next = Loc.T("<color=#FFDB85>Nivel máximo</color>", "<color=#FFDB85>Max level</color>");
            }
            else
            {
                int cost = current.Costs[currentLevel];
                int unlock = current.Unlocks[currentLevel];
                next = Loc.T("Nivel ", "Level ") + (currentLevel + 1) + ": " + current.Levels[currentLevel] + "   <color=#9C978C>(" +
                    cost + (cost == 1 ? Loc.T(" punto", " point") : Loc.T(" puntos", " points")) + ")</color>" +
                    (data.Level < unlock ? Loc.T("   <color=#E07A6A>se desbloquea al nivel ", "   <color=#E07A6A>unlocks at level ") + unlock + "</color>" : "");
            }
            skillDetailLabel.text = current.Name.ToUpperInvariant() + Loc.T("  ·  nivel ", "  ·  level ") + currentLevel + " / " + current.MaxLevel +
                "\n" + next;
            skillDetailLabel.color = TextNormal;
        }

        private void HandleSkillsInput(HeroActions actions)
        {
            bool moveUp = Input.GetKeyDown(KeyCode.UpArrow) || (actions != null && actions.up != null && actions.up.WasPressed);
            bool moveDown = Input.GetKeyDown(KeyCode.DownArrow) || (actions != null && actions.down != null && actions.down.WasPressed);
            if (moveUp || moveDown)
            {
                selectedSkill = (selectedSkill + (moveUp ? skillRows.Count - 1 : 1)) % skillRows.Count;
                PlayUiSound(UiSound.Select);
            }

            bool submit = Input.GetKeyDown(KeyCode.Z) || Input.GetKeyDown(KeyCode.JoystickButton0) ||
                Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space) ||
                (actions != null && actions.menuSubmit != null && actions.menuSubmit.WasPressed);
            if (!submit)
            {
                submitArmed = true;
            }
            else if (submitArmed)
            {
                submitArmed = false;
                TryBuySelectedSkill();
            }
        }

        private void TryBuySelectedSkill()
        {
            if (lastActivatedFrame == Time.frameCount || skillRows.Count == 0)
            {
                return;
            }

            lastActivatedFrame = Time.frameCount;
            ProgressionData data = RpgMod.SaveData;
            SkillRow row = skillRows[Mathf.Clamp(selectedSkill, 0, skillRows.Count - 1)];
            if (data == null)
            {
                return;
            }

            int level = data.SkillLevel(row.Skill.Id);
            if (!RpgMod.IsAtBench())
            {
                ShowRespecMessage(Loc.T("Siéntate en un banco para comprar habilidades", "Rest at a bench to buy skills"));
            }
            else if (level >= row.Skill.MaxLevel)
            {
                ShowRespecMessage(row.Skill.Name + Loc.T(" ya está al máximo", " is already maxed"));
            }
            else if (data.Level < row.Skill.Unlocks[level])
            {
                ShowRespecMessage(Loc.Spanish
                    ? "El nivel " + (level + 1) + " de " + row.Skill.Name + " se desbloquea al nivel " + row.Skill.Unlocks[level]
                    : row.Skill.Name + " level " + (level + 1) + " unlocks at level " + row.Skill.Unlocks[level]);
            }
            else if (data.AscensionPoints < row.Skill.Costs[level])
            {
                ShowRespecMessage(Loc.T("Necesitas ", "You need ") + row.Skill.Costs[level] + Loc.T(" punto(s) de ascenso", " ascension point(s)"));
            }

            bool bought = RpgMod.BuySkill(row.Skill.Id);
            PlayUiSound(bought ? UiSound.Submit : UiSound.Error);
            if (bought)
            {
                CreateUpgradeFlash(row.Rect);
            }

            RefreshSkillsPage();
        }
    }
}
