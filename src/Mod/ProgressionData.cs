using System;
using System.Collections.Generic;

namespace HollowKnightRPG
{
    [Serializable]
    public sealed class ProgressionData
    {
        public const int MaxLevel = 50;
        public const int MaxStatLevel = 50;
        public const int MaxAscensionRank = 4;

        public int Level = 1;
        public int Experience;
        public int StatPoints;
        public int AscensionPoints;
        public int AscensionRank;
        public int Power;
        public int Speed;
        public int Vitality;
        public int Arcana;
        public int Luck;   // 0.0.57: Suerte ya no existe; sus puntos se devuelven al cargar
        // Habilidades del arbol de ascension compradas con puntos de ascenso: id -> nivel.
        public Dictionary<string, int> Skills = new Dictionary<string, int>();
        // 0.0.97: hitos cuyo candado ya se rompio (para animar solo los nuevos).
        public HashSet<string> SeenMilestones = new HashSet<string>();
        public int RespecCount;                             // veces que se reasignaron los puntos

        public int SkillLevel(string id)
        {
            int level;
            return Skills != null && Skills.TryGetValue(id, out level) ? level : 0;
        }

        // Hitos de estadistica (10 / 25 / 50 puntos).
        public bool HasMilestone(StatKind stat, int threshold) => GetStat(stat) >= threshold;

        public int SpentStatPoints => Power + Speed + Vitality + Arcana;

        // Reasignar en un banco: 150 Geo la primera vez, 300 la segunda, 450...
        public int RespecGeoCost => 150 * (RespecCount + 1);

        public int StatCap => MaxStatLevel;

        public int LevelCap => Math.Min(MaxLevel, (AscensionRank + 1) * 10);

        public int AscensionGeoCost => AscensionRank < MaxAscensionRank
            ? (AscensionRank + 1) * 200
            : 0;

        // Ascender (subir el tope de nivel) pide estar en el tope y el Geo. Los puntos de ascenso son para el arbol.
        public bool CanAscend => AscensionRank < MaxAscensionRank && Level >= LevelCap;

        public bool AtLevelCap => AscensionRank < MaxAscensionRank && Level >= LevelCap;

        // 0.0.56: 50 por nivel (antes 35) para compensar que los enemigos ya no dan menos EXP si los superas en nivel.
        public int ExperienceForNextLevel => 150 + (Level - 1) * 50;

        public int WorldLevel => Math.Min(5, 1 + (Level - 1) / 10);

        // 0.0.57 (sin Suerte): Fuerza da dano, retroceso y critico.
        public float PowerDamageBonus => Math.Min(1f, Power * 0.004f);

        public float PowerKnockbackBonus => Math.Min(0.5f, Power * 0.01f);

        public float AttackSpeedBonus => Math.Min(0.4f, Speed * 0.002f) + (Speed >= 50 ? 0.05f : 0f);   // hito 50: Ritmo

        // Concentracion: +0,4% por punto, mas la habilidad Concentracion serena (+12% / +25%).
        public float FocusSpeedBonus => Math.Min(1f, Vitality * 0.004f) + SerenePerLevel * SkillLevel("serena");

        public float VitalityKnockbackResistance => Math.Min(0.5f, Vitality * 0.01f);

        // Regeneracion pasiva desde el primer punto: 1 mascara cada 90 s con 1 punto, bajando hasta 35 s con 50.
        // La habilidad Vigor la acelera un 12% / 25%.
        public float RegenerationInterval => (Vitality <= 0
            ? 90f
            : 90f - 55f * (Math.Min(Vitality, RegenerationFullPoints) - 1) / 49f) * (1f - VigorPerLevel * SkillLevel("vigor")) * (Vitality >= 30 ? 0.9f : 1f);   // hito 30: Recuperacion

        // La regeneracion llega a su minimo (35 s) con 50 puntos.
        public const int RegenerationFullPoints = 50;

        // Alma: +0,6% hechizos y -0,2% coste por punto, mas Hechicero (+8% / +16%).
        public float SpellDamageBonus => Math.Min(1.5f, Arcana * 0.006f) + SorcererPerLevel * SkillLevel("hechicero") + (Arcana >= 30 ? 0.10f : 0f);   // hito 30

        public float SoulCostReduction => Math.Min(0.5f, Arcana * 0.002f);

        // Arbol de ascension: Codicia (+15% de Geo por nivel, hasta 3) y Sabiduria (+25% de EXP).
        public float GeoBonus => GreedPerLevel * SkillLevel("codicia");

        public float ExperienceBonus => 0.10f * SkillLevel("sabiduria");

        // Arbol de ascension (0.0.66): valor de cada nivel (5 niveles por habilidad; Sabiduria 3 de +10%).
        public const float FuryPerLevel = 0.08f;      // aguijon con 2 mascaras o menos
        public const float HunterPerLevel = 0.04f;    // dano a jefes y elites
        public const float CertainPerLevel = 0.02f;   // probabilidad de critico
        public const float ThirstPerLevel = 1f;       // alma por golpe de aguijon
        public const float SorcererPerLevel = 0.05f;  // dano de hechizos
        public const float SerenePerLevel = 0.08f;    // velocidad de concentracion
        public const float VigorPerLevel = 0.06f;     // regeneracion
        public const float GreedPerLevel = 0.10f;     // Geo

        // Critico del aguijon: +0,1% por punto de Fuerza, mas Ojo certero (+3% por nivel). Hace x1,75.
        public const float CriticalMultiplier = 1.75f;

        public float CriticalChance => Math.Min(0.15f, Power * 0.001f) + CertainPerLevel * SkillLevel("certero") + (Power >= 50 ? 0.05f : 0f);   // hito 50: Precision

        public float CriticalMultiplierNow => Power >= 30 ? 2f : CriticalMultiplier;   // hito 30: Golpe brutal

        public float WorldEnemyDamageReduction => 1f - (WorldLevel - 1) * 0.01f;

        public float WorldExperienceBonus => (WorldLevel - 1) * 0.03f;

        public void Normalize()
        {
            Level = Clamp(Level, 1, MaxLevel);
            AscensionRank = Clamp(Math.Max(AscensionRank, (Level - 1) / 10), 0, MaxAscensionRank);
            Experience = Math.Max(0, Experience);
            StatPoints = Math.Max(0, StatPoints);
            AscensionPoints = Math.Max(0, AscensionPoints);
            RespecCount = Math.Max(0, RespecCount);
            if (Skills == null)
            {
                Skills = new Dictionary<string, int>();
            }

            if (Level >= MaxLevel)
            {
                Experience = 0;
            }

            // Suerte ya no existe: sus puntos vuelven a estar disponibles.
            if (Luck > 0)
            {
                StatPoints += Luck;
                Luck = 0;
            }

            StatPoints += Math.Max(0, Power - MaxStatLevel);
            StatPoints += Math.Max(0, Speed - MaxStatLevel);
            StatPoints += Math.Max(0, Vitality - MaxStatLevel);
            StatPoints += Math.Max(0, Arcana - MaxStatLevel);

            ApplyPendingLevelUps();
            Power = Clamp(Power, 0, StatCap);
            Speed = Clamp(Speed, 0, StatCap);
            Vitality = Clamp(Vitality, 0, StatCap);
            Arcana = Clamp(Arcana, 0, StatCap);
        }

        public void AddExperience(int amount)
        {
            if (amount <= 0 || Level >= MaxLevel)
            {
                return;
            }

            Experience = (int)Math.Min(int.MaxValue, (long)Experience + amount);
            ApplyPendingLevelUps();
        }

        private void ApplyPendingLevelUps()
        {
            while (Level < LevelCap && Experience >= ExperienceForNextLevel)
            {
                Experience -= ExperienceForNextLevel;
                Level++;
                StatPoints++;
            }

            // 0.0.96: en el nivel maximo no se guarda EXP (no hay a donde subir).
            if (Level >= MaxLevel)
            {
                Experience = 0;
            }
        }

        public bool SpendStatPoint(StatKind stat)
        {
            if (StatPoints <= 0)
            {
                return false;
            }

            int current = GetStat(stat);
            if (current >= StatCap)
            {
                return false;
            }

            SetStat(stat, current + 1);
            StatPoints--;
            return true;
        }

        public bool Ascend()
        {
            if (!CanAscend)
            {
                return false;
            }

            AscensionRank++;
            ApplyPendingLevelUps();
            return true;
        }

        // Devuelve todos los puntos asignados para repartirlos de nuevo.
        public bool Respec()
        {
            int spent = SpentStatPoints;
            if (spent <= 0)
            {
                return false;
            }

            StatPoints += spent;
            Power = Speed = Vitality = Arcana = 0;
            RespecCount++;
            return true;
        }

        public int GetStat(StatKind stat)
        {
            switch (stat)
            {
                case StatKind.Power: return Power;
                case StatKind.Speed: return Speed;
                case StatKind.Vitality: return Vitality;
                case StatKind.Arcana: return Arcana;
                case StatKind.Luck: return Luck;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        private void SetStat(StatKind stat, int value)
        {
            switch (stat)
            {
                case StatKind.Power: Power = value; break;
                case StatKind.Speed: Speed = value; break;
                case StatKind.Vitality: Vitality = value; break;
                case StatKind.Arcana: Arcana = value; break;
                case StatKind.Luck: Luck = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(stat));
            }
        }

        private static int Clamp(int value, int min, int max)
        {
            return Math.Max(min, Math.Min(max, value));
        }
    }

    public enum StatKind
    {
        Power,
        Speed,
        Vitality,
        Arcana,
        Luck
    }
}
