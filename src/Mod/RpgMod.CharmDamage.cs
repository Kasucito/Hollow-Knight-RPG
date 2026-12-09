using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;

namespace HollowKnightRPG
{
    // 0.1.33: daño de amuletos que no pasa por HealthManager.TakeDamage (la via normal de los golpes).
    // Revisando el codigo del juego, la vida de un enemigo tambien baja por HealthManager.SubtractHealth desde:
    // - HealthManager.ApplyExtraDamage: nubes del Emblema del Defensor y de la Seta de Esporas.
    // - SpellFluke.DoDamage: moscas de Nido de Tremátodos.
    // - La accion de PlayMaker SubtractHP: la usan otras piezas (p. ej. la bola del Grimmchild).
    // Esos golpes ahora cuentan como tuyos: el daño se ajusta a la vida extra del nivel del enemigo (igual que
    // los golpes normales), se muestra el numero, la barra, suma combo y el enemigo da EXP.
    public sealed partial class RpgMod
    {
        private static int takeDamageDepth;
        private static int charmDamageDepth;
        private static readonly HashSet<string> LoggedSubtractOwners = new HashSet<string>();

        private struct CharmDamageState
        {
            internal int HealthBefore;
            internal EnemyInfo Info;
        }

        // Dano de amuleto: se ajusta al nivel y se marca al enemigo como golpeado por el jugador.
        private static void CharmDamagePrefix(HealthManager enemy, ref int damage, out CharmDamageState state)
        {
            state = new CharmDamageState { HealthBefore = -1 };
            if (takeDamageDepth > 0 || charmDamageDepth <= 0 || enemy == null || enemy.isDead || SaveData == null || damage <= 0)
            {
                return;
            }

            EnemyInfo info = RegisterEnemy(enemy);
            if (info == null)
            {
                return;
            }

            if (info.HealthMultiplier > 1f)
            {
                damage = Mathf.Max(1, RoundDamage(damage / info.HealthMultiplier));
            }

            info.HitByPlayer = true;
            info.WasHit = true;
            info.LastDamageTime = Time.unscaledTime;
            state = new CharmDamageState { HealthBefore = enemy.hp, Info = info };
        }

        private static void CharmDamagePostfix(HealthManager enemy, CharmDamageState state)
        {
            if (state.HealthBefore < 0 || state.Info == null || enemy == null)
            {
                return;
            }

            state.Info.KnownHp = enemy.hp;
            int lost = state.HealthBefore - Mathf.Max(0, enemy.hp);
            if (lost <= 0)
            {
                return;
            }

            int shown = Mathf.Max(1, state.Info.EffectiveFromRaw(state.HealthBefore) - state.Info.EffectiveFromRaw(enemy.hp));
            noteGroupDamageFromCharm = true;
            try
            {
                NoteGroupDamage(enemy, state.Info, shown);
            }
            finally
            {
                noteGroupDamageFromCharm = false;
            }

            RpgMenu.ShowDamage(enemy, state.Info, shown, DamageKind.Nail);
            RegisterComboHit(enemy, state.Info);
        }

        [HarmonyPatch]
        private static class SubtractHealthPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "SubtractHealth");
            }

            private static void Prefix(HealthManager __instance, ref int __0, out CharmDamageState __state)
            {
                CharmDamagePrefix(__instance, ref __0, out __state);
            }

            private static void Postfix(HealthManager __instance, CharmDamageState __state)
            {
                CharmDamagePostfix(__instance, __state);
            }
        }

        // Nubes del Emblema del Defensor y de la Seta de Esporas (siempre del jugador).
        [HarmonyPatch]
        private static class ExtraDamagePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(HealthManager), "ApplyExtraDamage");
            }

            private static void Prefix()
            {
                charmDamageDepth++;
            }

            private static void Finalizer()
            {
                charmDamageDepth = Mathf.Max(0, charmDamageDepth - 1);
            }
        }

        // Moscas del Nido de Tremátodos.
        [HarmonyPatch]
        private static class SpellFlukePatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(SpellFluke), "DoDamage");
            }

            private static void Prefix()
            {
                charmDamageDepth++;
            }

            private static void Finalizer()
            {
                charmDamageDepth = Mathf.Max(0, charmDamageDepth - 1);
            }
        }

        // 0.1.52: diagnostico. La accion SetHP de PlayMaker cambia la vida de un enemigo directamente (unica otra
        // via del juego que escribe la vida). En el Grimm del Panteon de Hallownest la vida bajo 4 veces sin golpe
        // del mod (sin el Grimmchild, que alli esta desactivado): se registra quien la usa y con que valor.
        private static readonly HashSet<string> LoggedSetHp = new HashSet<string>();

        [HarmonyPatch]
        private static class SetHpActionPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(SetHP), "OnEnter");
            }

            // 0.1.54: con la vida ya puesta, la Radiancia Absoluta empieza su fase final.
            private static void Postfix(SetHP __instance, CharmDamageState __state)
            {
                try
                {
                    GameObject target = __instance.Fsm != null ? __instance.Fsm.GetOwnerDefaultTarget(__instance.target) : null;
                    HealthManager health = target != null ? target.GetComponent<HealthManager>() : null;
                    if (health != null && __state.Info != null && __state.HealthBefore >= 0)
                    {
                        ApplyCharmSetHp(health, __state);
                    }

                    if (health != null && __instance.hp != null && !__instance.hp.IsNone)
                    {
                        OnSetHpAction(health, __instance.hp.Value);
                    }
                }
                catch (Exception)
                {
                }
            }

            private static void Prefix(SetHP __instance, out CharmDamageState __state)
            {
                __state = new CharmDamageState { HealthBefore = -1 };
                try
                {
                    GameObject charmOwner = __instance.Owner;
                    GameObject charmTarget = __instance.Fsm != null ? __instance.Fsm.GetOwnerDefaultTarget(__instance.target) : null;
                    HealthManager charmHealth = charmTarget != null ? charmTarget.GetComponent<HealthManager>() : null;
                    if (charmHealth != null && !charmHealth.isDead && SaveData != null && __instance.hp != null && !__instance.hp.IsNone &&
                        __instance.hp.Value < charmHealth.hp && IsCharmSetHpSource(charmOwner))
                    {
                        EnemyInfo info = RegisterEnemy(charmHealth);
                        if (info != null)
                        {
                            __state = new CharmDamageState { HealthBefore = charmHealth.hp, Info = info };
                        }
                    }
                }
                catch (Exception)
                {
                }

                try
                {
                    GameObject owner = __instance.Owner;
                    GameObject target = __instance.Fsm != null ? __instance.Fsm.GetOwnerDefaultTarget(__instance.target) : null;
                    HealthManager health = target != null ? target.GetComponent<HealthManager>() : null;
                    int value = __instance.hp != null && !__instance.hp.IsNone ? __instance.hp.Value : -1;
                    string key = (owner != null ? owner.name : "-") + ">" + (target != null ? target.name : "-") + "=" + value;
                    if (health != null && LoggedSetHp.Count < 30 && LoggedSetHp.Add(key))
                    {
                        LogInfo("Accion SetHP: " + (owner != null ? owner.name : "-") + " pone la vida de " + target.name +
                            " en " + value + " (tenia " + health.hp + ", estado " +
                            (__instance.State != null ? __instance.State.Name : "-") + ").");
                    }
                }
                catch (Exception)
                {
                    // Solo diagnostico.
                }
            }
        }

        // 0.1.98: el Escudo Onirico ("Shield") y las tejedoras de la Cancion del Tejedor ("Enemy Damager") quitan vida
        // con la accion SetHP (registro: "Shield pone la vida de Climber 1 en -13"), sin golpe: el enemigo moria sin EXP
        // ni numero. Ahora cuentan como tuyos, con el daño ajustado al nivel del enemigo como los demas amuletos.
        private static int loggedCharmSetHp;

        private static bool IsCharmSetHpSource(GameObject owner)
        {
            if (owner == null)
            {
                return false;
            }

            PlayerData data = PlayerData.instance;
            if (owner.name == "Shield" && data != null && data.GetBool("equippedCharm_38"))
            {
                return true;   // Escudo Onirico
            }

            if (owner.name == "Enemy Damager" && data != null && data.GetBool("equippedCharm_39"))
            {
                return true;   // Cancion del Tejedor
            }

            return IsPlayerObject(owner) && owner.GetComponentInParent<HealthManager>() == null;
        }

        private static void ApplyCharmSetHp(HealthManager enemy, CharmDamageState state)
        {
            EnemyInfo info = state.Info;
            int before = state.HealthBefore;
            int now = enemy.hp;
            int drop = before - now;
            if (drop <= 0)
            {
                return;
            }

            if (info.HealthMultiplier > 1f)
            {
                int scaled = Mathf.Max(1, RoundDamage(drop / info.HealthMultiplier));
                enemy.hp = before - scaled;
                now = enemy.hp;
            }

            info.KnownHp = now;
            info.HitByPlayer = true;
            info.WasHit = true;
            info.LastDamageTime = Time.unscaledTime;
            int shown = Mathf.Max(1, info.EffectiveFromRaw(before) - info.EffectiveFromRaw(now));
            noteGroupDamageFromCharm = true;
            try
            {
                NoteGroupDamage(enemy, info, shown);
            }
            finally
            {
                noteGroupDamageFromCharm = false;
            }

            RpgMenu.ShowDamage(enemy, info, shown, DamageKind.Nail);
            RegisterComboHit(enemy, info);
            if (loggedCharmSetHp++ < 8)
            {
                LogInfo("Golpe de amuleto (SetHP) a " + enemy.gameObject.name + ": " + drop + " de vida del juego -> " + shown + " en la barra.");
            }
        }

        // Accion SubtractHP: cuenta como tuya si quien la ejecuta es un ataque o aliado del jugador.
        [HarmonyPatch]
        private static class SubtractHpActionPatch
        {
            private static MethodBase TargetMethod()
            {
                return AccessTools.Method(typeof(SubtractHP), "OnEnter");
            }

            private static void Prefix(SubtractHP __instance, out bool __state)
            {
                __state = false;
                try
                {
                    GameObject owner = __instance.Owner;
                    bool player = IsPlayerObject(owner);
                    string ownerName = owner != null ? owner.name : "(sin dueño)";
                    if (LoggedSubtractOwners.Count < 15 && LoggedSubtractOwners.Add(ownerName))
                    {
                        LogInfo("Resta de vida por accion SubtractHP desde " + ownerName + " (capa " +
                            (owner != null ? LayerMask.LayerToName(owner.layer) : "-") + ")" +
                            (player ? " [cuenta como tuya]" : " [no cuenta como tuya]") + ".");
                    }

                    if (player)
                    {
                        charmDamageDepth++;
                        __state = true;
                    }
                }
                catch (Exception)
                {
                    // Solo diagnostico.
                }
            }

            private static void Finalizer(bool __state)
            {
                if (__state)
                {
                    charmDamageDepth = Mathf.Max(0, charmDamageDepth - 1);
                }
            }
        }

        // 0.1.34: la bola del Grimmchild no pasa por ninguna de las vias anteriores (no aparece en el log). Si el
        // Grimmchild esta equipado y un enemigo cercano pierde poca vida sin un golpe del mod, se cuenta como golpe
        // del Grimmchild: se ajusta al nivel del enemigo (se le devuelve la parte que sobra), numero, barra, combo
        // y EXP. Bajadas grandes (scripts de jefes) o que lo dejan a 0 no se tocan.
        private const int GrimmchildMaxRawDamage = 20;
        private const float GrimmchildRange = 16f;
        private const float GrimmchildBossRange = 32f;
        private static readonly List<HealthManager> UnexplainedScratch = new List<HealthManager>();
        private static int loggedGrimmchildHits;

        private static void UpdateUnexplainedDamage()
        {
            if (SaveData == null || Enemies.Count == 0)
            {
                return;
            }

            PlayerData data = PlayerData.instance;
            HeroController hero = HeroController.instance;
            bool grimmchild = data != null && hero != null && data.GetBool("equippedCharm_40");
            UnexplainedScratch.Clear();
            UnexplainedScratch.AddRange(Enemies.Keys);
            for (int i = 0; i < UnexplainedScratch.Count; i++)
            {
                HealthManager enemy = UnexplainedScratch[i];
                EnemyInfo info;
                if (enemy == null || !Enemies.TryGetValue(enemy, out info) || info == null)
                {
                    continue;
                }

                int now = enemy.hp;
                int known = info.KnownHp;
                info.KnownHp = now;
                // 0.1.51: tambien si lo deja a 0 o menos (el Grimm del Panteon de Hallownest quedaba a 0 sin morir y la
                // camara lenta salia antes del golpe final de verdad).
                if (known <= 0 || now >= known || enemy.isDead || info.Harmless)
                {
                    continue;
                }

                // Los jefes se teletransportan lejos del Caballero (Grimm): para ellos el alcance es mayor.
                float range = info.IsBoss || info.Group != null ? GrimmchildBossRange : GrimmchildRange;
                int drop = known - now;
                if (!grimmchild || drop > GrimmchildMaxRawDamage ||
                    (enemy.transform.position - hero.transform.position).sqrMagnitude > range * range)
                {
                    continue;
                }

                if (info.HealthMultiplier > 1f)
                {
                    int scaled = Mathf.Max(1, RoundDamage(drop / info.HealthMultiplier));
                    enemy.hp = now + (drop - scaled);
                    now = enemy.hp;
                }

                // El Grimmchild no remata: si el juego no lo mato (sigue sin morir a 0), le queda 1 de vida y el
                // golpe final lo das tu (con la camara lenta en ese golpe).
                if (now <= 0 && !enemy.isDead)
                {
                    enemy.hp = 1;
                    now = 1;
                }

                info.KnownHp = now;

                info.HitByPlayer = true;
                info.WasHit = true;
                info.LastDamageTime = Time.unscaledTime;
                int shown = Mathf.Max(1, info.EffectiveFromRaw(known) - info.EffectiveFromRaw(now));
                noteGroupDamageFromCharm = true;
                try
                {
                    NoteGroupDamage(enemy, info, shown);
                }
                finally
                {
                    noteGroupDamageFromCharm = false;
                }

                RpgMenu.ShowDamage(enemy, info, shown, DamageKind.Nail);
                RegisterComboHit(enemy, info);
                if (loggedGrimmchildHits++ < 5)
                {
                    LogInfo("Golpe del Grimmchild a " + enemy.gameObject.name + ": " + drop + " de vida del juego -> " + shown + " en la barra.");
                }
            }
        }

        private static bool IsPlayerObject(GameObject source)
        {
            if (source == null)
            {
                return false;
            }

            HeroController hero = HeroController.instance;
            if (hero != null && (source == hero.gameObject || source.transform.IsChildOf(hero.transform)))
            {
                return true;
            }

            if (heroAttackLayer == int.MinValue)
            {
                heroAttackLayer = LayerMask.NameToLayer("Hero Attack");
            }

            if (heroAttackLayer >= 0 && source.layer == heroAttackLayer)
            {
                return true;
            }

            for (Transform node = source.transform; node != null; node = node.parent)
            {
                for (int i = 0; i < PlayerAllyNames.Length; i++)
                {
                    if (node.name.IndexOf(PlayerAllyNames[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
