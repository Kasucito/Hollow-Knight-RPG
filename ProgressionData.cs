using System;

namespace HollowKnightRPG
{
    [Serializable]
    public sealed class ProgressionData
    {
        public const int MaxLevel = 50;
        public const int MaxStatLevel = 30;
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
        public int Luck;

        public int StatCap => MaxStatLevel;

        public int LevelCap => Math.Min(MaxLevel, (AscensionRank + 1) * 10);

        public int AscensionGeoCost => AscensionRank < MaxAscensionRank
            ? (AscensionRank + 1) * 200
            : 0;

        public bool CanAscend => AscensionRank < MaxAscensionRank && Level >= LevelCap;

        public int ExperienceForNextLevel => 100 + (Level - 1) * 12;

        public int WorldLevel => Math.Min(5, 1 + (Level - 1) / 10);

        public float PowerDamageBonus => Math.Min(0.75f, Power * 0.025f);

        public float PowerKnockbackBonus => Math.Min(0.5f, Power * 0.01f);

        public float AttackSpeedBonus => Math.Min(0.3f, Speed * 0.01f);

        public float FocusSpeedBonus => Math.Min(0.3f, Vitality * 0.01f);

        public float VitalityKnockbackResistance => Math.Min(0.3f, Vitality * 0.01f);

        public float RegenerationInterval => Math.Max(15f, 30f - Vitality * 0.5f);

        public int VitalityBonusMasks => Math.Min(3, Vitality / 10);

        public float SpellDamageBonus => Math.Min(0.9f, Arcana * 0.03f);

        public float SoulCostReduction => Math.Min(0.3f, Arcana * 0.01f);

        public float LuckRewardBonus => Math.Min(0.3f, Luck * 0.01f);

        public float WorldEnemyDamageMultiplier => 1f + (WorldLevel - 1) * 0.02f;

        public float WorldEnemyDamageReduction => 1f - (WorldLevel - 1) * 0.01f;

        public float WorldExperienceBonus => (WorldLevel - 1) * 0.03f;

        public void Normalize()
        {
            Level = Clamp(Level, 1, MaxLevel);
            AscensionRank = Clamp(Math.Max(AscensionRank, (Level - 1) / 10), 0, MaxAscensionRank);
            Experience = Math.Max(0, Experience);
            StatPoints = Math.Max(0, StatPoints);
            AscensionPoints = 0;

            StatPoints += Math.Max(0, Power - MaxStatLevel);
            StatPoints += Math.Max(0, Speed - MaxStatLevel);
            StatPoints += Math.Max(0, Vitality - MaxStatLevel);
            StatPoints += Math.Max(0, Arcana - MaxStatLevel);
            StatPoints += Math.Max(0, Luck - MaxStatLevel);

            ApplyPendingLevelUps();
            Power = Clamp(Power, 0, StatCap);
            Speed = Clamp(Speed, 0, StatCap);
            Vitality = Clamp(Vitality, 0, StatCap);
            Arcana = Clamp(Arcana, 0, StatCap);
            Luck = Clamp(Luck, 0, StatCap);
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
            AscensionPoints = 0;
            ApplyPendingLevelUps();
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
