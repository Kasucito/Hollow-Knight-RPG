using System.Collections.Generic;
using UnityEngine;

namespace HollowKnightRPG
{
    internal enum DamageKind
    {
        Nail,
        Spell,
        Other,
        Critical
    }

    // Numeros de dano flotantes sobre los enemigos. Muestran el dano en los valores del mod
    // (vida perdida x multiplicador de nivel), los mismos que usan las barras de vida.
    // Los golpes muy seguidos al mismo enemigo (espinas, hechizos de varios impactos) se suman en un solo numero.
    public sealed partial class RpgMenu
    {
        private const float DamagePopupDuration = 0.9f;
        private const float DamagePopupMergeWindow = 0.22f;
        private const int MaxDamagePopups = 40;

        private sealed class DamagePopup
        {
            internal UiLabel Label;
            internal HealthManager Enemy;
            internal DamageKind Kind;
            internal Vector3 WorldAnchor;
            internal Vector2 Jitter;
            internal float Start;
            internal float LastMerge;
            internal int Amount;
            internal bool Big;
            internal int ComboTier;   // 0.1.86: tramo del combo con el que se dio el golpe (0 = sin combo)
        }

        private readonly List<DamagePopup> damagePopups = new List<DamagePopup>();
        private readonly List<UiLabel> freeDamageLabels = new List<UiLabel>();

        internal static void ShowDamage(HealthManager enemy, EnemyInfo info, int amount, DamageKind kind)
        {
            if (instance == null || enemy == null || info == null || amount <= 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            // En un jefe agrupado, la racha se acumula en el jefe (es lo que muestra su barra).
            EnemyInfo comboInfo = info.Group != null && info.Group.LeaderInfo != null ? info.Group.LeaderInfo : info;
            if (now - comboInfo.ComboLastTime > 2f)
            {
                comboInfo.ComboDamage = 0;
            }

            comboInfo.ComboDamage += amount;
            comboInfo.ComboLastTime = now;
            // 0.0.94: y en cada parte por separado (secciones de la barra partida).
            if (now - info.OwnComboTime > 2f)
            {
                info.OwnComboDamage = 0;
            }

            info.OwnComboDamage += amount;
            info.OwnComboTime = now;
            if (RpgMod.ShowDamageNumbers)
            {
                // 0.1.86: golpe potenciado por el combo (los enemigos sin ataque no reciben el bono).
                int tier = RpgMod.CombosEnabled && !info.Harmless ? RpgMod.ComboTier : 0;
                instance.AddDamagePopup(enemy, info, amount, kind, now, tier);
            }
        }

        private void AddDamagePopup(HealthManager enemy, EnemyInfo info, int amount, DamageKind kind, float now, int tier)
        {
            if (feedbackRoot == null)
            {
                return;
            }

            for (int i = damagePopups.Count - 1; i >= 0; i--)
            {
                DamagePopup existing = damagePopups[i];
                if (existing.Enemy == enemy && existing.Kind == kind && existing.ComboTier == tier &&
                    now - existing.LastMerge < DamagePopupMergeWindow)
                {
                    existing.Amount += amount;
                    existing.LastMerge = now;
                    existing.Start = Mathf.Max(existing.Start, now - 0.08f);
                    existing.Big = existing.Big || IsBigHit(existing.Amount, info);
                    StyleDamageLabel(existing);
                    return;
                }
            }

            if (damagePopups.Count >= MaxDamagePopups)
            {
                RecycleDamagePopup(0);
            }

            EnsureBarLayer();
            Bounds bounds;
            TryGetEnemyBounds(enemy, info, out bounds);
            DamagePopup popup = new DamagePopup
            {
                Label = TakeDamageLabel(),
                Enemy = enemy,
                Kind = kind,
                WorldAnchor = new Vector3(bounds.center.x, bounds.max.y + 1.15f, bounds.center.z),
                Jitter = new Vector2(Random.Range(-34f, 34f), Random.Range(-6f, 10f)),
                Start = now,
                LastMerge = now,
                Amount = amount,
                Big = IsBigHit(amount, info),
                ComboTier = tier
            };
            StyleDamageLabel(popup);
            damagePopups.Add(popup);
        }

        // Golpe "fuerte": al menos el 12% de la vida del enemigo (o el 6% si es jefe).
        private static bool IsBigHit(int amount, EnemyInfo info)
        {
            return amount >= info.EffectiveMax * (info.IsBoss ? 0.06f : 0.12f);
        }

        private static void StyleDamageLabel(DamagePopup popup)
        {
            bool critical = popup.Kind == DamageKind.Critical;
            popup.Label.text = critical ? popup.Amount + "!" : popup.Amount.ToString();
            popup.Label.fontStyle = popup.Big || critical ? FontStyle.Bold : FontStyle.Normal;
        }

        // 0.1.86: el daño normal (aguijon y amuletos) potenciado por el combo sale del color del tramo del contador
        // (de dorado palido con 10 golpes a rojo anaranjado con 50); los hechizos siguen azules y los criticos amarillos.
        private static Color DamageColor(DamageKind kind, int comboTier)
        {
            if (comboTier > 0 && (kind == DamageKind.Nail || kind == DamageKind.Other))
            {
                return ComboTierColors[Mathf.Clamp(comboTier, 1, ComboTierColors.Length - 1)];
            }

            return DamageColor(kind);
        }

        private static Color DamageColor(DamageKind kind)
        {
            switch (kind)
            {
                case DamageKind.Spell: return new Color(0.68f, 0.85f, 1f, 1f);
                case DamageKind.Critical: return new Color(1f, 0.72f, 0.22f, 1f);
                case DamageKind.Other: return new Color(0.72f, 0.72f, 0.75f, 1f);
                default: return new Color(0.98f, 0.95f, 0.86f, 1f);
            }
        }

        private UiLabel TakeDamageLabel()
        {
            UiLabel label;
            if (freeDamageLabels.Count > 0)
            {
                label = freeDamageLabels[freeDamageLabels.Count - 1];
                freeDamageLabels.RemoveAt(freeDamageLabels.Count - 1);
                label.gameObject.SetActive(true);
            }
            else
            {
                label = CreateLabel(barLayer, "Damage", string.Empty, 30f, TextAnchor.MiddleCenter, LabelFont.Heading);
                label.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
                label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                label.rectTransform.sizeDelta = new Vector2(180f, 48f);
                label.AddShadow();
            }

            label.rectTransform.SetAsLastSibling();
            return label;
        }

        private void RecycleDamagePopup(int index)
        {
            DamagePopup popup = damagePopups[index];
            damagePopups.RemoveAt(index);
            if (popup.Label != null && popup.Label.gameObject != null)
            {
                popup.Label.gameObject.SetActive(false);
                freeDamageLabels.Add(popup.Label);
            }
        }

        private void UpdateDamagePopups()
        {
            if (damagePopups.Count == 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            bool allowed = HealthBarsAllowed();
            Camera camera = allowed ? ResolveBarCamera() : null;
            for (int i = damagePopups.Count - 1; i >= 0; i--)
            {
                DamagePopup popup = damagePopups[i];
                if (popup.Label == null || popup.Label.gameObject == null)
                {
                    damagePopups.RemoveAt(i);
                    continue;
                }

                float elapsed = now - popup.Start;
                if (elapsed >= DamagePopupDuration)
                {
                    RecycleDamagePopup(i);
                    continue;
                }

                Vector2 local;
                Vector3 screen = camera != null ? camera.WorldToScreenPoint(popup.WorldAnchor) : Vector3.zero;
                if (camera == null || screen.z <= 0f ||
                    !RectTransformUtility.ScreenPointToLocalPointInRectangle(feedbackRoot, screen, null, out local))
                {
                    popup.Label.color = new Color(0f, 0f, 0f, 0f);
                    continue;
                }

                float t = elapsed / DamagePopupDuration;
                float rise = (1f - Mathf.Pow(1f - t, 3f)) * 64f;
                bool critical = popup.Kind == DamageKind.Critical;
                float pop = elapsed < 0.12f ? Mathf.Lerp(critical ? 1.9f : popup.Big ? 1.6f : 1.35f, 1f, elapsed / 0.12f) : 1f;
                float size = critical ? 1.45f : popup.Big ? 1.25f : 1f;
                popup.Label.rectTransform.anchoredPosition = local + popup.Jitter + new Vector2(0f, rise);
                popup.Label.rectTransform.localScale = Vector3.one * (pop * size);
                Color color = DamageColor(popup.Kind, popup.ComboTier);
                color.a = Mathf.Clamp01((DamagePopupDuration - elapsed) / 0.3f);
                popup.Label.color = color;
            }
        }

        private void ClearDamagePopups()
        {
            damagePopups.Clear();
            freeDamageLabels.Clear();
        }
    }
}
