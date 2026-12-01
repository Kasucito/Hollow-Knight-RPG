using System;

namespace HKRPG
{
    [Serializable]
    public sealed class ProgressionData
    {
        public int Level = 1;
        public int Experience;
        public int StatPoints;
        public int AscensionPoints;
        public int AscensionRank;
        public int Power;
        public int Speed;
        public int Vitality;
        public int Arcana;

        public int StatCap => Math.Min(999, 100 + AscensionRank * 100);

        public int ExperienceForNextLevel => 100 + (Level - 1) * 25;

        public void Normalize()
        {
            Level = Clamp(Level, 1, 1000);
            Experience = Math.Max(0, Experience);
            StatPoints = Math.Max(0, StatPoints);
            AscensionPoints = Math.Max(0, AscensionPoints);
            AscensionRank = Clamp(AscensionRank, 0, 9);
            Power = Clamp(Power, 0, StatCap);
            Speed = Clamp(Speed, 0, StatCap);
            Vitality = Clamp(Vitality, 0, StatCap);
            Arcana = Clamp(Arcana, 0, StatCap);
        }

        public void AddExperience(int amount)
        {
            if (amount <= 0 || Level >= 1000)
            {
                return;
            }

            Experience += amount;
            while (Level < 1000 && Experience >= ExperienceForNextLevel)
            {
                Experience -= ExperienceForNextLevel;
                Level++;
                StatPoints++;

                if (Level % 10 == 0)
                {
                    AscensionPoints++;
                }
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

        public bool SpendAscensionPoint()
        {
            if (AscensionPoints <= 0 || StatCap >= 999)
            {
                return false;
            }

            AscensionPoints--;
            AscensionRank++;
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
        Arcana
    }
}
