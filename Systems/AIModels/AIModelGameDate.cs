using System;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public struct AIModelGameDate : IEquatable<AIModelGameDate>
    {
        public int Year { get; }
        public int Month { get; }
        public int Week { get; }

        public AIModelGameDate(int year, int month, int week)
        {
            if (year < 1)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));
            if (week < 0)
                throw new ArgumentOutOfRangeException(nameof(week));

            Year = year;
            Month = month;
            Week = week;
        }

        public bool Equals(AIModelGameDate other)
        {
            return Year == other.Year && Month == other.Month && Week == other.Week;
        }

        public override bool Equals(object obj)
        {
            return obj is AIModelGameDate && Equals((AIModelGameDate)obj);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return ((Year * 397) ^ Month) * 397 ^ Week;
            }
        }

        public static bool operator ==(AIModelGameDate left, AIModelGameDate right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(AIModelGameDate left, AIModelGameDate right)
        {
            return !left.Equals(right);
        }
    }
}
