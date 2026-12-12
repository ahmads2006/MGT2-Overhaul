namespace MGT2_OverhaulMod.Systems.AIModels
{
    public static class AIModelTrainingProjectKind
    {
        public const string InitialDevelopment = "initial-development";
        public const string Improvement = "improvement";

        public static bool IsKnown(string value)
        {
            return value == InitialDevelopment || value == Improvement;
        }
    }
}
