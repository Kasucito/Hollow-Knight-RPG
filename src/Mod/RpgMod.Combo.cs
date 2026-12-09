using System.Collections.Generic;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.5: sistema de combos, como en los juegos de pelea clasicos.
    // - Cada golpe tuyo que quita vida a un enemigo suma 1 al combo (aguijon, hechizos y amuletos).
    // - La racha se corta si pasan unos segundos sin golpear o si recibes daño.
    // - El margen para seguir la racha crece si vas golpeando enemigos distintos (2,5 s con uno solo,
    //   +0,5 s por cada enemigo distinto de la racha, hasta 4 s).
    // - Cada 10 golpes sube un tramo (maximo 5, en 50 golpes): +2% de daño a jefes y +4% de EXP de enemigos
    //   normales por tramo (hasta +10% y +20%). Balance comprobado con simulacion_balance.py.
    // - 0.1.7: +1% de daño a enemigos normales por tramo (hasta +5%).
    // Se usa el tiempo del juego (Time.time): la pausa y la camara lenta no gastan el margen.
    public sealed partial class RpgMod
    {
        internal const int ComboHitsPerTier = 10;
        internal const int ComboMaxTier = 5;
        // 0.1.85: +10% de daño (jefes y enemigos) y +10% de EXP por tramo (hasta +50% con 50 golpes): mantener el combo
        // es dificil (se corta al recibir un golpe o al dejar de golpear) y ahora se recompensa bien.
        // Antes: +2% a jefes, +1% a enemigos y +4% de EXP por tramo.
        internal const float ComboDamagePerTier = 0.10f;
        internal const float ComboEnemyDamagePerTier = 0.10f;
        internal const float ComboCritPerTier = 0.01f;          // 0.1.39: +1% de probabilidad de critico por tramo
        internal const float ComboExperiencePerTier = 0.10f;
        private const float ComboBaseWindow = 2.5f;
        private const float ComboWindowPerEnemy = 0.5f;
        private const float ComboMaxWindow = 4f;

        internal static bool CombosEnabled = true;
        internal static int ComboCount { get; private set; }
        internal static int ComboBest { get; private set; }
        private static float comboLastHit = -100f;
        private static readonly HashSet<int> ComboTargets = new HashSet<int>();

        internal static int ComboTier => Mathf.Min(ComboMaxTier, ComboCount / ComboHitsPerTier);
        internal static float ComboDamageBonus => CombosEnabled ? ComboTier * ComboDamagePerTier : 0f;
        internal static float ComboEnemyDamageBonus => CombosEnabled ? ComboTier * ComboEnemyDamagePerTier : 0f;
        internal static float ComboCritBonus => CombosEnabled ? ComboTier * ComboCritPerTier : 0f;
        internal static float ComboExperienceBonus => CombosEnabled ? ComboTier * ComboExperiencePerTier : 0f;
        internal static int ComboDistinctEnemies => ComboTargets.Count;

        internal static float ComboWindow =>
            Mathf.Min(ComboMaxWindow, ComboBaseWindow + ComboWindowPerEnemy * Mathf.Max(0, ComboTargets.Count - 1));

        // Fraccion del margen que queda (1 = acabas de golpear, 0 = se corta).
        internal static float ComboTimeLeft01 =>
            ComboCount <= 0 ? 0f : Mathf.Clamp01(1f - (Time.time - comboLastHit) / ComboWindow);

        internal static void RegisterComboHit(HealthManager enemy, EnemyInfo info)
        {
            if (!CombosEnabled || enemy == null || info == null || info.Harmless || SaveData == null)
            {
                return;
            }

            if (ComboCount > 0 && Time.time - comboLastHit > ComboWindow)
            {
                EndCombo(false);
            }

            int tierBefore = ComboTier;
            ComboCount++;
            ComboTargets.Add(enemy.GetInstanceID());
            comboLastHit = Time.time;
            if (ComboCount > ComboBest)
            {
                ComboBest = ComboCount;
            }

            RpgMenu.OnComboHit(ComboCount, ComboTier, ComboTier > tierBefore);
        }

        private static void UpdateCombo()
        {
            if (ComboCount > 0 && Time.time - comboLastHit > ComboWindow)
            {
                EndCombo(false);
            }
        }

        // broken = la racha se corta porque te golpearon (la animacion es distinta).
        internal static void EndCombo(bool broken)
        {
            if (ComboCount <= 0)
            {
                return;
            }

            RpgMenu.OnComboEnd(ComboCount, broken);
            ComboCount = 0;
            ComboTargets.Clear();
        }

        private static void ApplyComboDamage(ref HitInstance hit, EnemyInfo info)
        {
            // 0.1.7: tambien a los enemigos normales (y elites), la mitad que a los jefes.
            float bonus = info != null && info.IsBoss ? ComboDamageBonus : ComboEnemyDamageBonus;
            if (info == null || info.Harmless || bonus <= 0f || hit.DamageDealt <= 0)
            {
                return;
            }

            hit.DamageDealt = Mathf.Max(hit.DamageDealt, RoundDamage(hit.DamageDealt * (1f + bonus)));
        }

        private static int ApplyComboExperience(int experience)
        {
            float bonus = ComboExperienceBonus;
            return bonus <= 0f ? experience : Mathf.Max(experience, Mathf.RoundToInt(experience * (1f + bonus)));
        }
    }
}
