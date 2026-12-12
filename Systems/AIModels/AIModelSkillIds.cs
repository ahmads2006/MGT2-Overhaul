using System;
using System.Collections.Generic;

namespace MGT2_OverhaulMod.Systems.AIModels
{
    public static class AIModelSkillIds
    {
        public const string Graphics = "s_grafik";
        public const string Programming = "s_programmieren";
        public const string Sound = "s_sound";
        public const string GameDesign = "s_gamedesign";
        public const string GameTesting = "s_gametests";
        public const string Research = "s_forschen";
        public const string PublicRelations = "s_pr";
        public const string Technology = "s_technik";
        public const string Motivation = "s_motivation";

        private static readonly HashSet<string> Supported = new HashSet<string>(
            new[]
            {
                Graphics,
                Programming,
                Sound,
                GameDesign,
                GameTesting,
                Research,
                PublicRelations,
                Technology,
                Motivation
            },
            StringComparer.Ordinal);

        public static bool IsSupported(string skillId)
        {
            return skillId != null && Supported.Contains(skillId);
        }
    }
}
