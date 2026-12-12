using System;

namespace MGT2_OverhaulMod.Systems.AIResearch.Models
{
    public struct ResearchDate : IComparable<ResearchDate>, IEquatable<ResearchDate>
    {
        public int Year { get; }
        public int Month { get; }

        public ResearchDate(int year, int month)
        {
            if (year < 1)
                throw new ArgumentOutOfRangeException(nameof(year));
            if (month < 1 || month > 12)
                throw new ArgumentOutOfRangeException(nameof(month));

            Year = year;
            Month = month;
        }

        public int CompareTo(ResearchDate other)
        {
            int yearComparison = Year.CompareTo(other.Year);
            return yearComparison != 0 ? yearComparison : Month.CompareTo(other.Month);
        }

        public bool Equals(ResearchDate other)
        {
            return Year == other.Year && Month == other.Month;
        }

        public override bool Equals(object obj)
        {
            return obj is ResearchDate other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (Year * 397) ^ Month;
            }
        }

        public override string ToString()
        {
            return $"{Year}/{Month:D2}";
        }

        public static bool operator <(ResearchDate left, ResearchDate right) => left.CompareTo(right) < 0;
        public static bool operator >(ResearchDate left, ResearchDate right) => left.CompareTo(right) > 0;
        public static bool operator <=(ResearchDate left, ResearchDate right) => left.CompareTo(right) <= 0;
        public static bool operator >=(ResearchDate left, ResearchDate right) => left.CompareTo(right) >= 0;
        public static bool operator ==(ResearchDate left, ResearchDate right) => left.Equals(right);
        public static bool operator !=(ResearchDate left, ResearchDate right) => !left.Equals(right);
    }
}
