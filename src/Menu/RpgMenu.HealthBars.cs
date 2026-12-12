using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HollowKnightRPG
{
    // Barras de vida del mod:
    //  - Enemigos normales: barra pequena sobre la cabeza con un rombo de nivel (aparece al golpearlos).
    //  - Jefes: barra ancha abajo en el centro, con rombo de nivel y vida "actual / maxima".
    //    Al derrotarlos la barra tiembla y se rompe en pedazos.
    // Los valores son los del mod: vida original x multiplicador del nivel de la zona.
    public sealed partial class RpgMenu
    {
        private const float EnemyBarWidth = 108f;
        private const float EnemyBarHeight = 3f;
        private const float BossBarWidth = 820f;
        private const float BossBarHeight = 8f;
        private const float BossBarBottom = 78f;
        private const float BossBarSpacing = 56f;
        private const float EnemyBarLinger = 4.5f;
        private const float BossBarLinger = 10f;
        private const int MaxBossBars = 3;

        private static readonly Color BarTrackColor = new Color(1f, 1f, 1f, 0.3f);
        private static readonly Color BarFillColor = new Color(0.97f, 0.96f, 0.92f, 1f);
        private static readonly Color BarTrailColor = new Color(0.82f, 0.45f, 0.4f, 0.9f);

        private sealed class EnemyBar
        {
            internal HealthManager Enemy;
            internal EnemyInfo Info;
            internal bool Boss;
            internal RectTransform Root;
            internal CanvasGroup Group;
            internal RectTransform BarArea;
            internal RectTransform Fill;
            internal RectTransform Trail;
            internal RectTransform Badge;
            internal Image BadgeRing;
            internal UiLabel LevelLabel;
            internal UiLabel Numbers;
            internal UiLabel Combo;
            internal HealthManager ShownPart;
            internal float Displayed = 1f;
            internal float TrailValue = 1f;
            internal float TrailHoldUntil;
            internal float LastWanted;
            internal bool Wanted;
            internal int Order;
            // Animacion de ruptura
            internal bool Breaking;
            internal bool Shattered;
            internal float BreakStart;
            internal Image Flash;
            internal Vector2 FrameHome;
            internal RectTransform Track;
            internal readonly List<BarSegment> Segments = new List<BarSegment>();
            internal string SegmentKey = string.Empty;
            // Entrada tras el titulo del jefe (0.0.63)
            internal bool HeldByTitle;
            internal float IntroStart = -1f;
        }

        // Seccion de la barra grande para un jefe concreto en las peleas de varios jefes a la vez.
        private sealed class BarSegment
        {
            internal HealthManager Member;
            internal RectTransform Root;
            internal RectTransform Fill;
            internal RectTransform Trail;
            internal UiLabel Numbers;
            internal UiLabel Combo;          // 0.0.94: daño acumulado de este jefe, a la izquierda de su seccion
            internal float Displayed = 1f;
            internal float TrailValue = 1f;
            internal float TrailHoldUntil;
        }

        private const float SegmentGap = 18f;

        private sealed class BarShard
        {
            internal RectTransform Rect;
            internal Image Image;
            internal Vector2 Position;
            internal Vector2 Velocity;
            internal float Spin;
            internal float Angle;
            internal float Start;
            internal float Duration;
            internal Color Color;
        }

        private readonly Dictionary<HealthManager, EnemyInfo> trackedEnemies =
            new Dictionary<HealthManager, EnemyInfo>();
        private readonly Dictionary<HealthManager, EnemyBar> enemyBars =
            new Dictionary<HealthManager, EnemyBar>();
        private readonly List<EnemyBar> breakingBars = new List<EnemyBar>();
        private readonly List<BarShard> barShards = new List<BarShard>();
        private readonly List<KeyValuePair<HealthManager, EnemyInfo>> trackedScratch =
            new List<KeyValuePair<HealthManager, EnemyInfo>>();
        private readonly List<EnemyBar> barScratch = new List<EnemyBar>();
        private RectTransform barLayer;
        private Camera barCamera;
        private float nextBarCameraLookup;
        private float nextTrackedPrune;
        private int barOrderCounter;

        internal static void TrackEnemy(HealthManager enemy, EnemyInfo info)
        {
            if (instance != null && enemy != null && info != null)
            {
                instance.trackedEnemies[enemy] = info;
            }
        }

        internal static void NotifyEnemyKilled(HealthManager enemy, EnemyInfo info)
        {
            if (instance == null || enemy == null)
            {
                return;
            }

            instance.trackedEnemies.Remove(enemy);
            EnemyBar bar;
            if (instance.enemyBars.TryGetValue(enemy, out bar))
            {
                instance.enemyBars.Remove(enemy);
                instance.StartBarBreak(bar);
            }
        }

        private void ClearHealthBars()
        {
            foreach (EnemyBar bar in enemyBars.Values)
            {
                DestroyBar(bar);
            }

            for (int i = 0; i < breakingBars.Count; i++)
            {
                DestroyBar(breakingBars[i]);
            }

            for (int i = 0; i < barShards.Count; i++)
            {
                if (barShards[i].Rect != null)
                {
                    Destroy(barShards[i].Rect.gameObject);
                }
            }

            enemyBars.Clear();
            breakingBars.Clear();
            barShards.Clear();
            trackedEnemies.Clear();
        }

        private void UpdateHealthBars()
        {
            if (feedbackRoot == null)
            {
                return;
            }

            EnsureBarLayer();
            float now = Time.unscaledTime;
            float delta = Mathf.Min(Time.unscaledDeltaTime, 0.1f);
            bool allowed = HealthBarsAllowed();
            Camera camera = allowed ? ResolveBarCamera() : null;
            PruneTrackedEnemies(now);

            // 1) Decidir que enemigos necesitan barra este frame.
            trackedScratch.Clear();
            trackedScratch.AddRange(trackedEnemies);
            BuildEliteCluster();
            for (int i = 0; i < trackedScratch.Count; i++)
            {
                HealthManager enemy = trackedScratch[i].Key;
                EnemyInfo info = trackedScratch[i].Value;
                if (enemy == null || info == null || info.Killed)
                {
                    continue;
                }

                // Las partes de un jefe agrupado no tienen barra propia: todo va en la barra grande del jefe.
                if (info.Group != null && info.Group.Leader != enemy)
                {
                    continue;
                }

                // Varios elites a la vez (p. ej. los dos Ogros Shrumal de la emboscada): una sola barra partida.
                if (eliteClusterLeader != null && enemy != eliteClusterLeader && eliteCluster.Contains(enemy))
                {
                    continue;
                }

                bool big = info.IsBoss || info.IsElite || info.ColosseumBig;
                bool enabled = big ? RpgMod.ShowBossBars : RpgMod.ShowEnemyBars;
                EnemyBar bar;
                enemyBars.TryGetValue(enemy, out bar);
                bool want = false;
                bool alive = info.Group != null ? !info.Group.Finished : enemy.hp > 0;
                bool present = info.Group != null || enemy.gameObject.activeInHierarchy;
                if (enabled && camera != null && present && alive)
                {
                    float linger = big ? BossBarLinger : EnemyBarLinger;
                    bool hitRecently = now - info.LastDamageTime < linger;
                    // Solo se mide si esta en pantalla cuando hace falta (evita trabajo por cada enemigo y frame).
                    if (info.Group != null)
                    {
                        // Pelea agrupada: la barra se ve si cualquier parte esta activa en pantalla
                        // (p. ej. el primer Senor Mantis se retira y luchan los otros dos).
                        want = (hitRecently || GroupOnScreen(info.Group, camera)) && BossFightStarted(info);
                    }
                    else if (info.IsBoss)
                    {
                        want = (hitRecently || IsOnScreen(enemy, info, camera)) && BossFightStarted(info);
                    }
                    else if (big)
                    {
                        // Elites: solo despues de que les pegues. Algunos estan en la sala escondidos antes de su
                        // pelea o despues de vencerlos (Guerrero del Alma) y su barra se quedaba fija en pantalla.
                        want = info.HitByPlayer && (hitRecently || IsOnScreen(enemy, info, camera));
                    }
                    else if (hitRecently || RpgMod.EnemyBarsAlwaysVisible)
                    {
                        want = IsOnScreen(enemy, info, camera);
                    }
                }

                // 0.1.15: el Caballero Hueco sujeto por Hornet (final con el Corazon del Vacio) no muestra barra.
                if (want && RpgMod.HideBossBar(enemy))
                {
                    want = false;
                }

                if (want && bar == null)
                {
                    bar = CreateEnemyBar(enemy, info);
                    enemyBars[enemy] = bar;
                }

                if (bar != null)
                {
                    bar.Wanted = want;
                    if (want)
                    {
                        bar.LastWanted = now;
                    }
                }
            }

            // Como maximo 3 barras de jefe a la vez (p. ej. los 6 Caballeros Vigia): primero los golpeados hace menos.
            barScratch.Clear();
            foreach (EnemyBar candidate in enemyBars.Values)
            {
                if (candidate.Boss && candidate.Wanted && candidate.Info != null)
                {
                    barScratch.Add(candidate);
                }
            }

            if (barScratch.Count > MaxBossBars)
            {
                barScratch.Sort((a, b) => b.Info.LastDamageTime.CompareTo(a.Info.LastDamageTime));
                for (int i = MaxBossBars; i < barScratch.Count; i++)
                {
                    barScratch[i].Wanted = false;
                }
            }

            // 2) Actualizar las barras existentes.
            barScratch.Clear();
            barScratch.AddRange(enemyBars.Values);
            barScratch.Sort((a, b) => a.Order.CompareTo(b.Order));
            int bossSlot = 0;
            for (int i = 0; i < barScratch.Count; i++)
            {
                EnemyBar bar = barScratch[i];
                if (bar.Enemy == null || bar.Root == null)
                {
                    RemoveBar(bar, false);
                    continue;
                }

                // Jefes cuya muerte la maneja un script sin llamar a Die: si su vida llega a 0, se rompe igual.
                if (bar.Boss && bar.Info.Group == null && bar.Enemy.hp <= 0 && now - bar.Info.LastDamageTime < 2f)
                {
                    RemoveBar(bar, true);
                    continue;
                }

                UpdateBarValues(bar, now, delta);
                float targetAlpha = BossBarIntroAlpha(bar, now, bar.Wanted ? 1f : 0f);
                if (!bar.HeldByTitle && bar.IntroStart < 0f)
                {
                    bar.Group.alpha = Mathf.MoveTowards(bar.Group.alpha, targetAlpha, delta * 6f);
                }
                if (bar.Boss)
                {
                    Vector2 target = new Vector2(0f, BossBarBottom + bossSlot * BossBarSpacing);
                    if (bar.Wanted)
                    {
                        bossSlot++;
                    }

                    bar.Root.anchoredPosition = Vector2.Lerp(
                        bar.Root.anchoredPosition, target, 1f - Mathf.Exp(-delta * 12f));
                }
                else if (camera != null)
                {
                    PositionEnemyBar(bar, camera);
                }

                if (!bar.Wanted && bar.Group.alpha <= 0f && now - bar.LastWanted > 3f)
                {
                    RemoveBar(bar, false);
                }
            }

            UpdateBreakingBars(now);
            UpdateBarShards(now, delta);
        }

        private bool HealthBarsAllowed()
        {
            if (statsPageOpen || inventoryMenuOpen || mapBadgesWanted)
            {
                return false;
            }

            GameManager gameManager = GameManager.instance;
            return gameManager != null && HeroController.instance != null &&
                gameManager.gameState == GlobalEnums.GameState.PLAYING;
        }

        private Camera ResolveBarCamera()
        {
            if (barCamera != null && barCamera.isActiveAndEnabled)
            {
                return barCamera;
            }

            if (Time.unscaledTime < nextBarCameraLookup)
            {
                return null;
            }

            nextBarCameraLookup = Time.unscaledTime + 0.5f;
            barCamera = Camera.main;
            if (barCamera == null)
            {
                Camera[] cameras = Camera.allCameras;
                for (int i = 0; i < cameras.Length; i++)
                {
                    if (cameras[i] != null && cameras[i].isActiveAndEnabled)
                    {
                        barCamera = cameras[i];
                        break;
                    }
                }
            }

            return barCamera;
        }

        private void PruneTrackedEnemies(float now)
        {
            if (now < nextTrackedPrune)
            {
                return;
            }

            nextTrackedPrune = now + 2f;
            trackedScratch.Clear();
            trackedScratch.AddRange(trackedEnemies);
            for (int i = 0; i < trackedScratch.Count; i++)
            {
                if (trackedScratch[i].Key == null || trackedScratch[i].Value == null ||
                    trackedScratch[i].Value.Killed)
                {
                    trackedEnemies.Remove(trackedScratch[i].Key);
                }
            }
        }

        private static void CacheEnemyComponents(HealthManager enemy, EnemyInfo info)
        {
            if (info.ComponentsCached)
            {
                return;
            }

            info.ComponentsCached = true;
            info.Collider = enemy.GetComponent<Collider2D>();
            info.Renderer = enemy.GetComponentInChildren<Renderer>();
        }

        private static bool TryGetEnemyBounds(HealthManager enemy, EnemyInfo info, out Bounds bounds)
        {
            CacheEnemyComponents(enemy, info);
            Collider2D collider = info.Collider;
            if (collider != null && collider.enabled)
            {
                bounds = collider.bounds;
                return true;
            }

            Renderer renderer = info.Renderer;
            if (renderer != null && renderer.enabled)
            {
                bounds = renderer.bounds;
                return true;
            }

            bounds = new Bounds(enemy.transform.position, Vector3.one);
            return false;
        }

        private static bool GroupOnScreen(BossGroup group, Camera camera)
        {
            for (int i = 0; i < group.Members.Count; i++)
            {
                HealthManager member = group.Members[i];
                if (member == null || member.hp <= 0 || !member.gameObject.activeInHierarchy)
                {
                    continue;
                }

                EnemyInfo memberInfo = RpgMod.GetEnemyInfo(member);
                if (memberInfo != null && IsOnScreen(member, memberInfo, camera))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsOnScreen(HealthManager enemy, EnemyInfo info, Camera camera)
        {
            Bounds bounds;
            TryGetEnemyBounds(enemy, info, out bounds);
            Vector3 viewport = camera.WorldToViewportPoint(bounds.center);
            return viewport.z > 0f && viewport.x > -0.05f && viewport.x < 1.05f &&
                viewport.y > -0.05f && viewport.y < 1.1f;
        }

        private void PositionEnemyBar(EnemyBar bar, Camera camera)
        {
            Bounds bounds;
            TryGetEnemyBounds(bar.Enemy, bar.Info, out bounds);
            Vector3 top = new Vector3(bounds.center.x, bounds.max.y + 0.4f, bounds.center.z);
            Vector3 screen = camera.WorldToScreenPoint(top);
            Vector2 local;
            if (screen.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(
                feedbackRoot, screen, null, out local))
            {
                bar.Root.anchoredPosition = local;
            }
            else
            {
                bar.Wanted = false;
            }
        }

        private void UpdateBarValues(EnemyBar bar, float now, float delta)
        {
            EnemyInfo info = bar.Info;
            BossGroup group = info.Group;
            int max;
            int current;
            string partName = null;
            if (group == null && bar.Enemy == eliteClusterLeader && eliteClusterLeader != null &&
                UpdateSegmentedBar(bar, eliteCluster, now, delta))
            {
                UpdateComboAndBadge(bar, info, now);
                return;
            }

            if (group != null && group.Segmented && !group.Finished &&
                UpdateSegmentedBar(bar, group.Members, now, delta))
            {
                UpdateComboAndBadge(bar, info, now);
                return;
            }

            ShowMainLine(bar, true);
            if (group != null && group.Split && group.DisplayMember != null)
            {
                // Falso Caballero: barra de la armadura o del cuerpo, con la vida de ese momento.
                HealthManager shown = group.DisplayMember;
                EnemyInfo shownInfo = RpgMod.GetEnemyInfo(shown);
                max = shownInfo != null ? shownInfo.EffectiveMax : Mathf.Max(1, shown.hp);
                current = shownInfo != null ? shownInfo.EffectiveFromRaw(shown.hp) : Mathf.Max(0, shown.hp);
                partName = shown == group.Leader ? group.Profile.LeaderPartName : group.Profile.OtherPartName;
                // 0.1.93: en el idioma del juego.
                partName = partName == "Armadura" ? Loc.T("Armadura", "Armor") : partName == "Cuerpo" ? Loc.T("Cuerpo", "Body") : partName;
                if (bar.ShownPart != shown)
                {
                    // Cambio de barra: empieza en su valor, sin arrastrar el rastro de la otra parte.
                    bar.ShownPart = shown;
                    float startFraction = Mathf.Clamp01(current / (float)max);
                    bar.Displayed = startFraction;
                    bar.TrailValue = startFraction;
                }
            }
            else
            {
                max = group != null ? group.TotalEffective : info.EffectiveMax;
                current = group != null ? group.CurrentEffective : info.EffectiveCurrent(bar.Enemy);
            }
            float fraction = Mathf.Clamp01(current / (float)max);
            if (fraction < bar.Displayed - 0.0001f)
            {
                bar.TrailHoldUntil = now + 0.45f;
            }

            bar.Displayed = fraction;
            if (fraction > bar.TrailValue)
            {
                bar.TrailValue = fraction;
            }
            else if (now >= bar.TrailHoldUntil)
            {
                bar.TrailValue = Mathf.MoveTowards(bar.TrailValue, fraction, delta * 0.8f);
            }

            SetBarFraction(bar.Fill, fraction);
            SetBarFraction(bar.Trail, bar.TrailValue);
            if (bar.Numbers != null)
            {
                bar.Numbers.text = partName != null
                    ? partName.ToUpperInvariant() + "   " + current + " / " + max
                    : current + " / " + max;
            }

            UpdateComboAndBadge(bar, info, now);
        }

        private static void UpdateComboAndBadge(EnemyBar bar, EnemyInfo info, float now)
        {
            // Barra partida: cada seccion lleva su propio daño acumulado; el general se oculta.
            if (bar.Combo != null && bar.Segments.Count > 0)
            {
                bar.Combo.color = new Color(0.98f, 0.95f, 0.86f, 0f);
            }
            else if (bar.Combo != null)
            {
                float sinceHit = now - info.ComboLastTime;
                float comboAlpha = info.ComboDamage > 0
                    ? Mathf.Clamp01((2f - sinceHit) / 0.4f)
                    : 0f;
                if (comboAlpha > 0f)
                {
                    bar.Combo.text = "-" + info.ComboDamage;
                }

                bar.Combo.color = new Color(0.98f, 0.95f, 0.86f, comboAlpha);
            }

            Color levelColor = LevelColor(info.Level);
            bar.BadgeRing.color = levelColor;
        }

        // ---- Barra partida (varios jefes a la vez) ----

        private static readonly List<HealthManager> engagedScratch = new List<HealthManager>();

        // Jefes de la pelea que estan luchando ahora: activos, con vida y ya golpeados o con su colision activa.
        // Con uno solo la barra entera es suya; con dos o tres se parte en secciones iguales.
        // Devuelve false si no hay ninguno (se usa la barra normal de la pelea).
        private bool UpdateSegmentedBar(EnemyBar bar, List<HealthManager> members, float now, float delta)
        {
            // Un jefe cuenta para partir la barra solo si TU lo golpeaste (las peleas tienen partes de apoyo
            // que se activan y desactivan solas, como el Señor Mantis del trono). Si se va de la pantalla un
            // momento (embestidas, saltos) conserva su seccion 2 segundos para que la barra no parpadee.
            engagedScratch.Clear();
            for (int i = 0; i < members.Count && engagedScratch.Count < 3; i++)
            {
                HealthManager member = members[i];
                EnemyInfo memberInfo = member != null ? RpgMod.GetEnemyInfo(member) : null;
                if (memberInfo == null || !memberInfo.WasHit || member.isDead || member.hp <= 0)
                {
                    continue;
                }

                if (member.gameObject.activeInHierarchy)
                {
                    memberInfo.SegmentSeenTime = now;
                }

                if (now - memberInfo.SegmentSeenTime < 2f)
                {
                    engagedScratch.Add(member);
                }
            }

            // Nadie golpeado aun: la barra entera es del primer jefe que este en pie.
            if (engagedScratch.Count == 0)
            {
                for (int i = 0; i < members.Count; i++)
                {
                    HealthManager member = members[i];
                    if (member != null && !member.isDead && member.hp > 0 && member.gameObject.activeInHierarchy &&
                        RpgMod.GetEnemyInfo(member) != null)
                    {
                        engagedScratch.Add(member);
                        break;
                    }
                }
            }

            if (engagedScratch.Count == 0)
            {
                ClearSegments(bar);
                return false;
            }

            string key = string.Empty;
            for (int i = 0; i < engagedScratch.Count; i++)
            {
                key += engagedScratch[i].GetInstanceID() + ";";
            }

            if (key != bar.SegmentKey)
            {
                RebuildSegments(bar, engagedScratch);
                bar.SegmentKey = key;
                string names = string.Empty;
                for (int i = 0; i < engagedScratch.Count; i++)
                {
                    names += (i > 0 ? ", " : string.Empty) + engagedScratch[i].gameObject.name;
                }

                RpgMod.LogInfo("Barra de jefe partida en " + engagedScratch.Count + ": " + names);
            }

            ShowMainLine(bar, false);
            for (int i = 0; i < bar.Segments.Count; i++)
            {
                BarSegment segment = bar.Segments[i];
                EnemyInfo memberInfo = RpgMod.GetEnemyInfo(segment.Member);
                if (memberInfo == null || segment.Member == null)
                {
                    continue;
                }

                int max = memberInfo.EffectiveMax;
                int current = memberInfo.EffectiveFromRaw(segment.Member.hp);
                float fraction = Mathf.Clamp01(current / (float)Mathf.Max(1, max));
                if (fraction < segment.Displayed - 0.0001f)
                {
                    segment.TrailHoldUntil = now + 0.45f;
                }

                segment.Displayed = fraction;
                if (fraction > segment.TrailValue)
                {
                    segment.TrailValue = fraction;
                }
                else if (now >= segment.TrailHoldUntil)
                {
                    segment.TrailValue = Mathf.MoveTowards(segment.TrailValue, fraction, delta * 0.8f);
                }

                SetBarFraction(segment.Fill, fraction);
                SetBarFraction(segment.Trail, segment.TrailValue);
                segment.Numbers.text = current + " / " + max;
                if (segment.Combo != null)
                {
                    float comboAlpha = memberInfo.OwnComboDamage > 0 ? Mathf.Clamp01((2f - (now - memberInfo.OwnComboTime)) / 0.4f) : 0f;
                    if (comboAlpha > 0f)
                    {
                        segment.Combo.text = "-" + memberInfo.OwnComboDamage;
                    }

                    segment.Combo.color = new Color(0.98f, 0.95f, 0.86f, comboAlpha);
                }
            }

            return true;
        }

        private static void ShowMainLine(EnemyBar bar, bool visible)
        {
            if (bar.BarArea != null && bar.BarArea.gameObject.activeSelf != visible)
            {
                bar.BarArea.gameObject.SetActive(visible);
                if (bar.Track != null)
                {
                    bar.Track.gameObject.SetActive(visible);
                }

                if (bar.Numbers != null)
                {
                    bar.Numbers.gameObject.SetActive(visible);
                }
            }

            if (visible)
            {
                ClearSegments(bar);
            }
        }

        private static void ClearSegments(EnemyBar bar)
        {
            for (int i = 0; i < bar.Segments.Count; i++)
            {
                if (bar.Segments[i].Root != null)
                {
                    Destroy(bar.Segments[i].Root.gameObject);
                }
            }

            bar.Segments.Clear();
            bar.SegmentKey = string.Empty;
        }

        private void RebuildSegments(EnemyBar bar, List<HealthManager> members)
        {
            // Conserva el rastro de los jefes que siguen en la barra.
            Dictionary<HealthManager, BarSegment> previous = new Dictionary<HealthManager, BarSegment>();
            for (int i = 0; i < bar.Segments.Count; i++)
            {
                if (bar.Segments[i].Member != null)
                {
                    previous[bar.Segments[i].Member] = bar.Segments[i];
                }
            }

            ClearSegments(bar);
            RectTransform frame = (RectTransform)bar.BarArea.parent;
            int count = members.Count;
            float width = BossBarWidth;
            float thickness = BossBarHeight;
            float segmentWidth = (width - SegmentGap * (count - 1)) / count;
            for (int i = 0; i < count; i++)
            {
                HealthManager member = members[i];
                EnemyInfo memberInfo = RpgMod.GetEnemyInfo(member);
                float x0 = -width * 0.5f + i * (segmentWidth + SegmentGap);
                RectTransform root = CreateRect("Segment " + i, frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                root.pivot = new Vector2(0f, 0.5f);
                root.sizeDelta = new Vector2(segmentWidth, thickness);
                root.anchoredPosition = new Vector2(x0, 0f);

                RectTransform track = CreateRect("Track", root, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
                track.sizeDelta = new Vector2(0f, Mathf.Max(1.5f, thickness * 0.5f));
                Image trackImage = track.gameObject.AddComponent<Image>();
                trackImage.color = BarTrackColor;
                trackImage.raycastTarget = false;
                MakePill(trackImage, track.sizeDelta.y);

                RectTransform area = CreateRect("Bar", root, Vector2.zero, Vector2.one);
                Image trail = CreateDecorativeImage(area, "Trail", Vector2.zero, Vector2.one, BarTrailColor);
                Image fill = CreateDecorativeImage(area, "Fill", Vector2.zero, Vector2.one, BarFillColor);
                MakePill(trail, thickness);
                MakePill(fill, thickness);

                UiLabel numbers = CreateLabel(root, "Health", string.Empty, 21f, TextAnchor.LowerRight);
                numbers.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                numbers.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                numbers.rectTransform.pivot = new Vector2(1f, 0f);
                numbers.rectTransform.sizeDelta = new Vector2(Mathf.Min(260f, segmentWidth), 28f);
                numbers.rectTransform.anchoredPosition = new Vector2(0f, thickness * 0.5f + 4f);
                numbers.CenterByGeometry();
                numbers.color = new Color(0.94f, 0.92f, 0.86f, 0.92f);
                numbers.AddShadow();

                UiLabel combo = CreateLabel(root, "Combo", string.Empty, 22f, TextAnchor.LowerLeft, LabelFont.Heading);
                combo.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                combo.rectTransform.anchorMax = new Vector2(0f, 0.5f);
                combo.rectTransform.pivot = new Vector2(0f, 0f);
                combo.rectTransform.sizeDelta = new Vector2(Mathf.Min(200f, segmentWidth * 0.5f), 30f);
                combo.rectTransform.anchoredPosition = new Vector2(0f, thickness * 0.5f + 4f);
                combo.CenterByGeometry();
                combo.color = new Color(0.98f, 0.95f, 0.86f, 0f);
                combo.AddShadow();

                BarSegment segment = new BarSegment
                {
                    Member = member,
                    Root = root,
                    Fill = fill.rectTransform,
                    Trail = trail.rectTransform,
                    Numbers = numbers,
                    Combo = combo
                };

                BarSegment old;
                if (previous.TryGetValue(member, out old))
                {
                    segment.Displayed = old.Displayed;
                    segment.TrailValue = old.TrailValue;
                    segment.TrailHoldUntil = old.TrailHoldUntil;
                }
                else if (memberInfo != null)
                {
                    float start = Mathf.Clamp01(memberInfo.EffectiveFromRaw(member.hp) / (float)Mathf.Max(1, memberInfo.EffectiveMax));
                    segment.Displayed = start;
                    segment.TrailValue = start;
                }

                SetBarFraction(segment.Fill, segment.Displayed);
                SetBarFraction(segment.Trail, segment.TrailValue);
                bar.Segments.Add(segment);
            }
        }

        // ---- Elites a la vez ----

        private readonly List<HealthManager> eliteCluster = new List<HealthManager>();
        private HealthManager eliteClusterLeader;

        private void BuildEliteCluster()
        {
            eliteCluster.Clear();
            eliteClusterLeader = null;
            for (int i = 0; i < trackedScratch.Count; i++)
            {
                HealthManager enemy = trackedScratch[i].Key;
                EnemyInfo info = trackedScratch[i].Value;
                if (enemy != null && info != null && (info.IsElite || info.ColosseumBig) && !info.IsBoss && info.Group == null && !info.Killed &&
                    info.HitByPlayer &&
                    !enemy.isDead && enemy.hp > 0 && enemy.gameObject.activeInHierarchy)
                {
                    eliteCluster.Add(enemy);
                }
            }

            if (eliteCluster.Count >= 2)
            {
                eliteCluster.Sort((a, b) => a.GetInstanceID().CompareTo(b.GetInstanceID()));
                // Si alguno ya tiene barra, sigue siendo el lider (la barra no salta de uno a otro).
                for (int i = 0; i < eliteCluster.Count; i++)
                {
                    if (enemyBars.ContainsKey(eliteCluster[i]))
                    {
                        eliteClusterLeader = eliteCluster[i];
                        break;
                    }
                }

                if (eliteClusterLeader == null)
                {
                    eliteClusterLeader = eliteCluster[0];
                }
            }
            else
            {
                eliteCluster.Clear();
            }
        }

        private static readonly Color EliteColor = new Color(0.96f, 0.6f, 0.48f, 1f);

        // Rojizo: el enemigo te supera; dorado: nivel parecido; gris: mucho mas debil que tu.
        private static Color LevelColor(int enemyLevel)
        {
            int playerLevel = RpgMod.SaveData != null ? RpgMod.SaveData.Level : enemyLevel;
            if (enemyLevel > playerLevel + 2)
            {
                return new Color(0.92f, 0.45f, 0.4f, 1f);
            }

            if (enemyLevel < playerLevel - 5)
            {
                return new Color(0.6f, 0.6f, 0.63f, 0.95f);
            }

            return new Color(0.98f, 0.9f, 0.62f, 1f);
        }

        // Capsula con extremos redondos (9-slice): los extremos miden la mitad del grosor, asi la linea
        // queda redondeada con cualquier ancho y, cuando la vida es muy poca, se encoge a un punto ovalado.
        private static readonly Dictionary<int, Sprite> pillSprites = new Dictionary<int, Sprite>();
        private static Texture2D pillTexture;

        private static void MakePill(Image image, float height)
        {
            if (image == null || height <= 0f)
            {
                return;
            }

            image.sprite = PillSprite(height);
            image.type = Image.Type.Sliced;
            image.fillCenter = true;
        }

        private static Sprite PillSprite(float height)
        {
            int key = Mathf.RoundToInt(height * 10f);
            Sprite cached;
            if (pillSprites.TryGetValue(key, out cached) && cached != null)
            {
                return cached;
            }

            // 1.0.6: textura 8 veces mas grande y con mipmaps (antes 64x32 sin mipmaps): al reducirse a una barra de
            // pocos pixeles los extremos se ven redondos y suaves en vez de pixelados.
            const int texWidth = 512;
            const int texHeight = 256;
            const float radius = texHeight * 0.5f;
            if (pillTexture == null)
            {
                Color32[] pixels = new Color32[texWidth * texHeight];
                for (int y = 0; y < texHeight; y++)
                {
                    float py = y + 0.5f;
                    for (int x = 0; x < texWidth; x++)
                    {
                        float px = x + 0.5f;
                        float cx = Mathf.Clamp(px, radius, texWidth - radius);
                        float dx = px - cx;
                        float dy = py - radius;
                        float distance = Mathf.Sqrt(dx * dx + dy * dy);
                        float alpha = Mathf.Clamp01((radius - distance) / 1.5f + 0.5f);
                        pixels[y * texWidth + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                    }
                }

                pillTexture = new Texture2D(texWidth, texHeight, TextureFormat.RGBA32, true);
                pillTexture.name = "HollowKnightRPG Pill";
                pillTexture.wrapMode = TextureWrapMode.Clamp;
                pillTexture.filterMode = FilterMode.Trilinear;
                pillTexture.anisoLevel = 4;
                pillTexture.SetPixels32(pixels);
                pillTexture.Apply(true, true);
            }

            // Unidades de UI por pixel: 32 px de textura = "height" unidades (lienzo de 100 px por unidad).
            float pixelsPerUnit = 100f * texHeight / Mathf.Max(0.5f, height);
            Sprite sprite = Sprite.Create(
                pillTexture,
                new Rect(0f, 0f, texWidth, texHeight),
                new Vector2(0.5f, 0.5f),
                pixelsPerUnit,
                0,
                SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            sprite.name = "HollowKnightRPG Pill " + key;
            pillSprites[key] = sprite;
            return sprite;
        }

        private static void SetBarFraction(RectTransform rect, float fraction)
        {
            rect.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
            rect.offsetMax = Vector2.zero;
        }

        private void EnsureBarLayer()
        {
            if (barLayer != null)
            {
                return;
            }

            barLayer = CreateRect("Health Bars", feedbackRoot, Vector2.zero, Vector2.one);
            barLayer.SetAsFirstSibling();
        }

        // Barra con forma de linea, como los deslizadores de volumen del juego: una linea fina tenue de fondo,
        // la vida en blanco encima y el "rastro" que baja despacio. Sin marco ni caja.
        // A la izquierda, el rombo con el nivel (numero centrado); encima del extremo derecho, "actual / total".
        private RectTransform trackImageForBar;

        private EnemyBar CreateEnemyBar(HealthManager enemy, EnemyInfo info)
        {
            // Jefes y enemigos de elite (los que dan puntos) llevan la barra grande de abajo.
            bool boss = info.IsBoss || info.IsElite || info.ColosseumBig;
            float width = boss ? BossBarWidth : EnemyBarWidth;
            float thickness = boss ? BossBarHeight : EnemyBarHeight;
            float badgeSize = boss ? 64f : 46f;
            float gap = boss ? 16f : 8f;

            RectTransform root = CreateRect(
                boss ? "Boss Bar" : "Enemy Bar",
                barLayer,
                boss ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f),
                boss ? new Vector2(0.5f, 0f) : new Vector2(0.5f, 0.5f));
            root.pivot = new Vector2(0.5f, boss ? 0f : 0.5f);
            root.sizeDelta = new Vector2(width + badgeSize + gap, badgeSize);
            root.anchoredPosition = boss ? new Vector2(0f, BossBarBottom - 30f) : Vector2.zero;
            CanvasGroup group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            // La linea queda a la derecha del rombo; el conjunto se centra sobre el enemigo (o la pantalla).
            float lineCenterX = (badgeSize + gap) * 0.5f;
            float lineLeft = lineCenterX - width * 0.5f;
            float lineRight = lineCenterX + width * 0.5f;

            RectTransform frame = CreateRect("Line", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            frame.sizeDelta = new Vector2(width, thickness);
            frame.anchoredPosition = new Vector2(lineCenterX, 0f);

            // Sombra suave detras de la linea para que se lea sobre fondos claros (se oculta con la linea al romperse).
            Image shade = CreateDecorativeImage(frame, "Shade", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Color(0f, 0f, 0f, 0.5f));
            shade.sprite = GlowSprite();
            shade.rectTransform.sizeDelta = new Vector2(width + 40f, thickness + (boss ? 22f : 14f));

            // Fondo: una linea mas fina y tenue centrada (como la parte vacia del deslizador).
            RectTransform track = CreateRect("Track", frame, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f));
            track.sizeDelta = new Vector2(0f, Mathf.Max(1.5f, thickness * 0.5f));
            Image trackImage = track.gameObject.AddComponent<Image>();
            trackImageForBar = track;
            trackImage.color = BarTrackColor;
            trackImage.raycastTarget = false;
            MakePill(trackImage, track.sizeDelta.y);

            RectTransform area = CreateRect("Bar", frame, Vector2.zero, Vector2.one);
            Image trail = CreateDecorativeImage(area, "Trail", Vector2.zero, Vector2.one, BarTrailColor);
            Image fill = CreateDecorativeImage(area, "Fill", Vector2.zero, Vector2.one, BarFillColor);
            MakePill(trail, thickness);
            MakePill(fill, thickness);

            // Rombo de nivel, centrado verticalmente en la linea, con el numero centrado por su forma.
            RectTransform badge = CreateRect("Level", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            badge.sizeDelta = new Vector2(badgeSize, badgeSize);
            badge.anchoredPosition = new Vector2(lineLeft - gap - badgeSize * 0.5f, 0f);
            Image badgeFill = badge.gameObject.AddComponent<Image>();
            badgeFill.sprite = IconFactory.Get(IconKind.DiamondFill);
            badgeFill.color = new Color(0.02f, 0.02f, 0.025f, 0.94f);
            badgeFill.raycastTarget = false;
            Image ring = CreateDecorativeImage(badge, "Ring", Vector2.zero, Vector2.one, LevelColor(info.Level));
            ring.sprite = IconFactory.Get(IconKind.DiamondRing);
            ring.preserveAspect = true;
            UiLabel level = CreateAnchoredLabel(
                badge, "Number", info.Level.ToString(), Vector2.zero, Vector2.one,
                boss ? (info.Level >= 10 ? 22f : 25f) : (info.Level >= 10 ? 16f : 19f), TextAnchor.MiddleCenter, LabelFont.Heading);
            level.CenterByGeometry();
            level.color = new Color(0.96f, 0.93f, 0.84f, 1f);
            level.AddShadow();

            // Enemigo de elite o jefe menor: calavera a la izquierda del rombo (se mueve con el rombo al romperse).
            if (info.IsElite)
            {
                float skullSize = boss ? 40f : 28f;
                RectTransform skull = CreateRect("Elite", badge, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
                skull.sizeDelta = new Vector2(skullSize, skullSize);
                skull.anchoredPosition = new Vector2(-(badgeSize * 0.5f + skullSize * 0.5f + 1f), 0f);
                Image skullShade = CreateDecorativeImage(skull, "Shade", new Vector2(-0.3f, -0.3f), new Vector2(1.3f, 1.3f), new Color(0f, 0f, 0f, 0.55f));
                skullShade.sprite = GlowSprite();
                Image skullImage = CreateDecorativeImage(skull, "Skull", Vector2.zero, Vector2.one, EliteColor);
                skullImage.sprite = IconFactory.Get(IconKind.Skull);
                skullImage.preserveAspect = true;
            }

            // "actual / total" alineado a la derecha, justo encima del extremo derecho de la linea.
            UiLabel numbers = CreateLabel(root, "Health", string.Empty, boss ? 23f : 19f, TextAnchor.LowerRight);
            numbers.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            numbers.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            numbers.rectTransform.pivot = new Vector2(1f, 0f);
            numbers.rectTransform.sizeDelta = new Vector2(boss ? 320f : 200f, boss ? 30f : 24f);
            numbers.rectTransform.anchoredPosition = new Vector2(lineRight, thickness * 0.5f + (boss ? 4f : 2f));
            numbers.CenterByGeometry();
            numbers.color = new Color(0.94f, 0.92f, 0.86f, 0.92f);
            numbers.AddShadow();

            UiLabel combo = null;
            if (boss)
            {
                // Dano acumulado de la racha actual, encima del extremo izquierdo de la linea.
                combo = CreateLabel(root, "Combo", string.Empty, 22f, TextAnchor.LowerLeft, LabelFont.Heading);
                combo.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                combo.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                combo.rectTransform.pivot = new Vector2(0f, 0f);
                combo.rectTransform.sizeDelta = new Vector2(320f, 30f);
                combo.rectTransform.anchoredPosition = new Vector2(lineLeft, thickness * 0.5f + 4f);
                combo.CenterByGeometry();
                combo.color = new Color(0.98f, 0.95f, 0.86f, 0f);
                combo.AddShadow();
            }

            RectTransform flashRect = CreateRect("Flash", frame, Vector2.zero, Vector2.one);
            flashRect.offsetMin = new Vector2(0f, -2f);
            flashRect.offsetMax = new Vector2(0f, 2f);
            Image flash = flashRect.gameObject.AddComponent<Image>();
            flash.color = new Color(1f, 1f, 1f, 0f);
            flash.raycastTarget = false;
            MakePill(flash, thickness + 4f);

            EnemyBar bar = new EnemyBar
            {
                Enemy = enemy,
                Info = info,
                Boss = boss,
                Root = root,
                Group = group,
                BarArea = area,
                Fill = fill.rectTransform,
                Trail = trail.rectTransform,
                Badge = badge,
                BadgeRing = ring,
                LevelLabel = level,
                Numbers = numbers,
                Combo = combo,
                Order = barOrderCounter++,
                Flash = flash,
                FrameHome = frame.anchoredPosition,
                Track = trackImageForBar
            };
            float startFraction = info.Group != null
                ? Mathf.Clamp01(info.Group.CurrentEffective / (float)info.Group.TotalEffective)
                : Mathf.Clamp01(info.EffectiveCurrent(enemy) / (float)info.EffectiveMax);
            bar.Displayed = startFraction;
            bar.TrailValue = startFraction;
            SetBarFraction(bar.Fill, startFraction);
            SetBarFraction(bar.Trail, startFraction);
            return bar;
        }

        private void RemoveBar(EnemyBar bar, bool breakIt)
        {
            if (bar.Enemy != null)
            {
                enemyBars.Remove(bar.Enemy);
            }
            else
            {
                HealthManager staleKey = null;
                foreach (KeyValuePair<HealthManager, EnemyBar> pair in enemyBars)
                {
                    if (pair.Value == bar)
                    {
                        staleKey = pair.Key;
                        break;
                    }
                }

                enemyBars.Remove(staleKey);
            }

            if (breakIt)
            {
                StartBarBreak(bar);
            }
            else
            {
                DestroyBar(bar);
            }
        }

        private static void DestroyBar(EnemyBar bar)
        {
            if (bar != null && bar.Root != null)
            {
                Destroy(bar.Root.gameObject);
            }
        }

        // ---- Animacion de ruptura ----

        private void StartBarBreak(EnemyBar bar)
        {
            if (bar == null || bar.Root == null || bar.Breaking)
            {
                return;
            }

            // Una barra que nunca se llego a ver no necesita animacion.
            if (bar.Group.alpha <= 0.05f && !bar.Wanted)
            {
                DestroyBar(bar);
                return;
            }

            bar.Breaking = true;
            bar.BreakStart = Time.unscaledTime;
            bar.Group.alpha = 1f;
            SetBarFraction(bar.Fill, 0f);
            // 0.1.14: si el golpe final cierra la pelea antes de actualizar la barra (el jefe muere dentro del
            // propio golpe), el numero se quedaba con la vida anterior (p. ej. "28 / 3125"): se pone a 0.
            if (bar.Numbers != null)
            {
                string text = bar.Numbers.text ?? string.Empty;
                int slash = text.LastIndexOf(" / ", System.StringComparison.Ordinal);
                if (slash > 0)
                {
                    int start = text.LastIndexOf(' ', slash - 1) + 1;
                    bar.Numbers.text = text.Substring(0, start) + "0" + text.Substring(slash);
                }
            }
            breakingBars.Add(bar);
        }

        private void UpdateBreakingBars(float now)
        {
            for (int i = breakingBars.Count - 1; i >= 0; i--)
            {
                EnemyBar bar = breakingBars[i];
                if (bar.Root == null)
                {
                    breakingBars.RemoveAt(i);
                    continue;
                }

                float crackTime = bar.Boss ? 0.2f : 0.06f;
                float elapsed = now - bar.BreakStart;
                if (!bar.Shattered)
                {
                    // Fase 1: la barra tiembla y destella antes de romperse.
                    float shake = bar.Boss ? 5f : 2f;
                    ((RectTransform)bar.BarArea.parent).anchoredPosition =
                        bar.FrameHome + new Vector2(Random.Range(-shake, shake), Random.Range(-shake, shake) * 0.6f);
                    bar.Flash.color = new Color(1f, 1f, 1f, Mathf.Clamp01(elapsed / crackTime) * 0.85f);
                    if (elapsed >= crackTime)
                    {
                        ShatterBar(bar, now);
                    }

                    continue;
                }

                // Fase 2: el rombo de nivel crece y se desvanece.
                float badgeTime = bar.Boss ? 0.7f : 0.35f;
                float t = Mathf.Clamp01((elapsed - crackTime) / badgeTime);
                bar.Badge.localScale = Vector3.one * Mathf.Lerp(1f, bar.Boss ? 1.6f : 1.3f, 1f - Mathf.Pow(1f - t, 3f));
                bar.Group.alpha = 1f - t;
                if (t >= 1f)
                {
                    DestroyBar(bar);
                    breakingBars.RemoveAt(i);
                }
            }
        }

        private void ShatterBar(EnemyBar bar, float now)
        {
            bar.Shattered = true;
            RectTransform frame = (RectTransform)bar.BarArea.parent;
            Vector2 size = frame.rect.size;
            int pieces = bar.Boss ? 22 : 8;
            float pieceWidth = size.x / pieces;
            float speed = bar.Boss ? 1f : 0.45f;
            for (int i = 0; i < pieces; i++)
            {
                float x0 = -size.x * 0.5f + i * pieceWidth;
                Vector3 worldCenter = frame.TransformPoint(new Vector3(x0 + pieceWidth * 0.5f, 0f, 0f));
                Vector2 local = barLayer.InverseTransformPoint(worldCenter);
                float side = (i + 0.5f) / pieces * 2f - 1f;
                // Astillas de la linea: blancas y grises (la parte llena y la vacia).
                bool dim = i % 3 == 1;
                CreateShard(
                    local,
                    new Vector2(pieceWidth - (bar.Boss ? 4f : 2f), Mathf.Max(3f, size.y) * Random.Range(0.8f, 1.3f)),
                    new Vector2(side * 240f + Random.Range(-90f, 90f), Random.Range(160f, 420f)) * speed,
                    Random.Range(-420f, 420f),
                    dim ? new Color(1f, 1f, 1f, 0.5f) : BarFillColor,
                    now,
                    Random.Range(0.9f, 1.3f) * (bar.Boss ? 1f : 0.7f));
            }

            // Chispas pequenas que salen del centro.
            int sparks = bar.Boss ? 10 : 3;
            Vector2 center = barLayer.InverseTransformPoint(frame.TransformPoint(Vector3.zero));
            for (int i = 0; i < sparks; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                CreateShard(
                    center + new Vector2(Random.Range(-size.x * 0.4f, size.x * 0.4f), 0f),
                    new Vector2(5f, 5f),
                    new Vector2(Mathf.Cos(angle), Mathf.Abs(Mathf.Sin(angle))) * Random.Range(180f, 380f) * speed,
                    Random.Range(-720f, 720f),
                    new Color(1f, 0.97f, 0.88f, 1f),
                    now,
                    Random.Range(0.5f, 0.8f));
            }

            frame.gameObject.SetActive(false);
            if (bar.Numbers != null)
            {
                bar.Numbers.gameObject.SetActive(false);
            }

            if (bar.Combo != null)
            {
                bar.Combo.gameObject.SetActive(false);
            }
        }

        private void CreateShard(Vector2 position, Vector2 size, Vector2 velocity, float spin, Color color, float now, float duration)
        {
            RectTransform rect = CreateRect("Shard", barLayer, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            rect.sizeDelta = size;
            rect.anchoredPosition = position;
            Image image = rect.gameObject.AddComponent<Image>();
            image.sprite = SolidSprite();
            image.color = color;
            image.raycastTarget = false;
            barShards.Add(new BarShard
            {
                Rect = rect,
                Image = image,
                Position = position,
                Velocity = velocity,
                Spin = spin,
                Angle = Random.Range(-8f, 8f),
                Start = now,
                Duration = duration,
                Color = color
            });
        }

        private void UpdateBarShards(float now, float delta)
        {
            for (int i = barShards.Count - 1; i >= 0; i--)
            {
                BarShard shard = barShards[i];
                if (shard.Rect == null)
                {
                    barShards.RemoveAt(i);
                    continue;
                }

                float progress = (now - shard.Start) / shard.Duration;
                if (progress >= 1f)
                {
                    Destroy(shard.Rect.gameObject);
                    barShards.RemoveAt(i);
                    continue;
                }

                shard.Velocity += new Vector2(0f, -1300f) * delta;
                shard.Velocity *= 1f - delta * 0.6f;
                shard.Position += shard.Velocity * delta;
                shard.Angle += shard.Spin * delta;
                shard.Rect.anchoredPosition = shard.Position;
                shard.Rect.localRotation = Quaternion.Euler(0f, 0f, shard.Angle);
                Color color = shard.Color;
                color.a *= 1f - progress * progress;
                shard.Image.color = color;
            }
        }
    }
}
