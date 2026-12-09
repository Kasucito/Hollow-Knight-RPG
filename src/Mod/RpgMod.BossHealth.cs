using System;
using UnityEngine;

namespace HollowKnightRPG
{
    // Vida original de los jefes segun la wiki (hollowknight.wiki, "Damage Values and Enemy Health").
    // Varios jefes reciben su vida real por script al empezar la pelea, segun las mejoras del aguijon
    // (p. ej. el Defensor del Estiercol aparece con 700 y pasa a 750 con el aguijon afilado). Con esta tabla
    // la barra conoce el maximo correcto desde el primer momento, tambien en jefes que aun no se han probado.
    public sealed partial class RpgMod
    {
        private sealed class BossHealthEntry
        {
            internal string Prefix;   // inicio del nombre del objeto del juego
            internal string Name;
            internal int[] ByNail;    // vida con 0, 1, 2, 3 y 4 mejoras del aguijon (o un solo valor)
            internal bool Apply;      // false: solo se compara en el registro (jefes con fases o variantes)
        }

        private static BossHealthEntry Entry(string prefix, string name, bool apply, params int[] byNail)
        {
            return new BossHealthEntry { Prefix = prefix, Name = name, ByNail = byNail, Apply = apply };
        }

        // Los que dependen del aguijon se aplican; los de un solo valor sirven para comprobar en el registro
        // que la vida real coincide (si no, el registro avisa y se puede corregir la tabla).
        private static readonly BossHealthEntry[] BossHealthTable =
        {
            Entry("Dung Defender", "Defensor del Estiércol", true, 700, 750, 800, 850, 900),
            Entry("Jar Collector", "El Coleccionista", true, 750, 750, 750, 800, 850),
            Entry("Zombie Beam Miner Rematch", "Guardián Enfurecido", true, 450, 450, 500, 550, 600),
            Entry("Black Knight", "Caballero Vigía", true, 220, 220, 220, 240, 260),
            Entry("Hive Knight", "Caballero de la Colmena", true, 800, 800, 800, 850, 920),
            Entry("Grimm Boss", "Grimm", true, 800, 800, 800, 930, 1000),
            Entry("Ghost Warrior Hu", "Anciano Hu", true, 250, 420, 550, 600, 650),
            Entry("Ghost Warrior Galien", "Galien", true, 230, 368, 479, 570, 640),
            Entry("Ghost Warrior Slug", "Gorb", true, 200, 320, 479, 570, 640),
            Entry("Ghost Warrior Markoth", "Markoth", true, 250, 400, 520, 624, 705),
            Entry("Ghost Warrior Marmu", "Marmu", true, 200, 320, 416, 500, 570),
            Entry("Ghost Warrior No Eyes", "Sin Ojos", true, 200, 320, 416, 500, 570),
            Entry("Ghost Warrior Xero", "Xero", true, 200, 320, 416, 500, 570),
            Entry("Mega Zombie Beam Miner", "Guardián de Cristal", false, 280),
            Entry("Infected Knight", "Recipiente Roto", false, 525),
            Entry("Lost Kin", "Pariente Perdido", false, 1200),
            Entry("Dream Mage Lord", "Tirano de Almas", false, 900),
            Entry("Mega Moss Charger", "Cargador Musgoso Masivo", false, 100),
            Entry("Mawlek Body", "Mawlek Melancólico", false, 300),
            Entry("Fluke Mother", "Flukemarm", false, 350),
            Entry("Mimic Spider", "Nosk", false, 680),
            Entry("Mantis Traitor Lord", "Señor Traidor", false, 800),
            Entry("Mega Jellyfish", "Uumuu", false, 300),
            Entry("Hornet Boss 1", "Hornet Protectora", false, 225),
            Entry("Hornet Boss 2", "Hornet Centinela", false, 700),
            Entry("White Defender", "Defensor Blanco", false, 1600),
            Entry("Nightmare Grimm", "Rey de las Pesadillas Grimm", false, 1500)
        };

        private static int NailLevel()
        {
            PlayerData data = PlayerData.instance;
            return data != null ? Mathf.Clamp(data.nailSmithUpgrades, 0, 4) : 0;
        }

        private static BossHealthEntry FindBossHealth(HealthManager enemy)
        {
            string name = enemy != null ? enemy.gameObject.name : null;
            if (string.IsNullOrEmpty(name))
            {
                return null;
            }

            // El mas largo primero: "Mega Zombie Beam Miner" no debe confundirse con el de la revancha, etc.
            BossHealthEntry best = null;
            for (int i = 0; i < BossHealthTable.Length; i++)
            {
                BossHealthEntry entry = BossHealthTable[i];
                if (name.StartsWith(entry.Prefix, StringComparison.OrdinalIgnoreCase) &&
                    (best == null || entry.Prefix.Length > best.Prefix.Length))
                {
                    best = entry;
                }
            }

            return best;
        }

        private static int ExpectedHealth(BossHealthEntry entry)
        {
            return entry.ByNail.Length == 1 ? entry.ByNail[0] : entry.ByNail[Mathf.Min(NailLevel(), entry.ByNail.Length - 1)];
        }

        // Vida original con la que se calcula la barra al registrar el enemigo: la real, o la de la tabla si el
        // juego todavia no se la ha subido. En el Coliseo y en el Hall de los Dioses se usa siempre la real.
        internal static int InitialBaseHealth(HealthManager enemy)
        {
            int real = Mathf.Max(1, enemy.hp);
            BossHealthEntry entry = FindBossHealth(enemy);
            if (entry == null || !entry.Apply || IsGodhomeEncounter() || IsColosseumScene())
            {
                return real;
            }

            return Mathf.Max(real, ExpectedHealth(entry));
        }

        // Para el registro: compara la vida real de cada parte con la de la wiki.
        private static string DescribeExpectedHealth(HealthManager enemy)
        {
            BossHealthEntry entry = FindBossHealth(enemy);
            if (entry == null)
            {
                return string.Empty;
            }

            int expected = ExpectedHealth(entry);
            return " [wiki " + entry.Name + ": " + expected + (entry.ByNail.Length > 1 ? " con aguijón " + NailLevel() : "") +
                (enemy.hp == expected ? ", coincide" : ", real " + enemy.hp + (entry.Apply ? ", se usa la de la wiki" : "")) + "]";
        }

        private static bool IsColosseumScene()
        {
            GameManager gameManager = GameManager.instance;
            return gameManager != null && gameManager.sceneName != null &&
                gameManager.sceneName.StartsWith("Room_Colosseum", StringComparison.OrdinalIgnoreCase);
        }
    }
}
