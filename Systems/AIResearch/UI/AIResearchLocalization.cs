using System.Collections.Generic;
using System.Globalization;
using MGT2_OverhaulMod.Systems.AIResearch.Models;

namespace MGT2_OverhaulMod.Systems.AIResearch.UI
{
    internal static class AIResearchLocalization
    {
        private static readonly Dictionary<string, string> English = CreateEnglish();
        private static readonly Dictionary<string, string> German = CreateGerman();

        internal static string Get(string key)
        {
            string language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            Dictionary<string, string> selected = language == "de" ? German : English;
            if (selected.TryGetValue(key, out string value))
                return value;
            return English.TryGetValue(key, out value) ? value : key;
        }

        internal static string Category(AIResearchCategory category)
        {
            return Get("category." + category);
        }

        internal static string ProjectName(ResearchNodeDefinition definition)
        {
            return Get("project." + definition.Id + ".name");
        }

        internal static string ProjectDescription(ResearchNodeDefinition definition)
        {
            return Get("project." + definition.Id + ".description");
        }

        private static Dictionary<string, string> CreateEnglish()
        {
            return new Dictionary<string, string>
            {
                ["title"] = "AI RESEARCH",
                ["department"] = "AI Research Department",
                ["current"] = "Selected for this department:",
                ["categories"] = "CATEGORIES",
                ["projects"] = "PROJECTS",
                ["details"] = "PROJECT DETAILS",
                ["select"] = "Select project",
                ["selected"] = "Selected",
                ["alreadySelected"] = "Selected for this department",
                ["available"] = "Available",
                ["locked"] = "Locked",
                ["completed"] = "Completed",
                ["active"] = "In progress (global)",
                ["prerequisites"] = "Prerequisites",
                ["none"] = "None",
                ["work"] = "Work",
                ["duration"] = "Minimum duration",
                ["weeks"] = "weeks",
                ["availability"] = "Available from",
                ["close"] = "Close",
                ["selectionFailed"] = "Could not select this project:",
                ["invalidIdentity"] = "This AI Research Department is no longer available.",
                ["category.Foundations"] = "Foundations",
                ["category.MachineLearning"] = "Machine Learning",
                ["category.Language"] = "Language",
                ["category.Vision"] = "Vision",
                ["category.DecisionSystems"] = "Decision Systems",
                ["project.ai.foundation.computation.name"] = "Computational Foundations",
                ["project.ai.foundation.computation.description"] = "Establishes core methods for representing and processing computational problems.",
                ["project.ai.foundation.data-analysis.name"] = "Data Analysis",
                ["project.ai.foundation.data-analysis.description"] = "Develops techniques for extracting useful patterns and evidence from data.",
                ["project.ai.learning.statistical-models.name"] = "Statistical Learning",
                ["project.ai.learning.statistical-models.description"] = "Builds models that learn predictive relationships from observed examples.",
                ["project.ai.learning.neural-networks.name"] = "Neural Networks",
                ["project.ai.learning.neural-networks.description"] = "Studies layered networks that learn complex representations from data.",
                ["project.ai.language.text-processing.name"] = "Text Processing",
                ["project.ai.language.text-processing.description"] = "Develops methods for representing, analyzing, and transforming written language.",
                ["project.ai.vision.pattern-recognition.name"] = "Pattern Recognition",
                ["project.ai.vision.pattern-recognition.description"] = "Explores methods for identifying useful structures in visual information.",
                ["project.ai.learning.deep-learning.name"] = "Deep Learning",
                ["project.ai.learning.deep-learning.description"] = "Investigates deep neural architectures for richer learned representations.",
                ["project.ai.decision.reinforcement-learning.name"] = "Reinforcement Learning",
                ["project.ai.decision.reinforcement-learning.description"] = "Studies learning strategies through actions, outcomes, and feedback.",
                ["project.ai.language.conversational-systems.name"] = "Conversational Systems",
                ["project.ai.language.conversational-systems.description"] = "Combines language understanding and generation for interactive systems."
            };
        }

        private static Dictionary<string, string> CreateGerman()
        {
            return new Dictionary<string, string>
            {
                ["title"] = "KI-FORSCHUNG",
                ["department"] = "KI-Forschungsabteilung",
                ["current"] = "Für diese Abteilung ausgewählt:",
                ["categories"] = "KATEGORIEN",
                ["projects"] = "PROJEKTE",
                ["details"] = "PROJEKTDETAILS",
                ["select"] = "Projekt auswählen",
                ["selected"] = "Ausgewählt",
                ["alreadySelected"] = "Für diese Abteilung ausgewählt",
                ["available"] = "Verfügbar",
                ["locked"] = "Gesperrt",
                ["completed"] = "Abgeschlossen",
                ["active"] = "Global in Arbeit",
                ["prerequisites"] = "Voraussetzungen",
                ["none"] = "Keine",
                ["work"] = "Arbeitsaufwand",
                ["duration"] = "Mindestdauer",
                ["weeks"] = "Wochen",
                ["availability"] = "Verfügbar ab",
                ["close"] = "Schließen",
                ["selectionFailed"] = "Projekt konnte nicht ausgewählt werden:",
                ["invalidIdentity"] = "Diese KI-Forschungsabteilung ist nicht mehr verfügbar.",
                ["category.Foundations"] = "Grundlagen",
                ["category.MachineLearning"] = "Maschinelles Lernen",
                ["category.Language"] = "Sprache",
                ["category.Vision"] = "Visuelle Erkennung",
                ["category.DecisionSystems"] = "Entscheidungssysteme",
                ["project.ai.foundation.computation.name"] = "Computationale Grundlagen",
                ["project.ai.foundation.computation.description"] = "Schafft grundlegende Methoden zur Darstellung und Verarbeitung rechnerischer Probleme.",
                ["project.ai.foundation.data-analysis.name"] = "Datenanalyse",
                ["project.ai.foundation.data-analysis.description"] = "Entwickelt Methoden, um nützliche Muster und Erkenntnisse aus Daten zu gewinnen.",
                ["project.ai.learning.statistical-models.name"] = "Statistisches Lernen",
                ["project.ai.learning.statistical-models.description"] = "Erstellt Modelle, die Vorhersagen aus beobachteten Beispielen ableiten.",
                ["project.ai.learning.neural-networks.name"] = "Neuronale Netze",
                ["project.ai.learning.neural-networks.description"] = "Untersucht mehrschichtige Netze, die komplexe Repräsentationen aus Daten lernen.",
                ["project.ai.language.text-processing.name"] = "Textverarbeitung",
                ["project.ai.language.text-processing.description"] = "Entwickelt Methoden zur Darstellung, Analyse und Verarbeitung geschriebener Sprache.",
                ["project.ai.vision.pattern-recognition.name"] = "Mustererkennung",
                ["project.ai.vision.pattern-recognition.description"] = "Untersucht Methoden zum Erkennen nützlicher Strukturen in visuellen Informationen.",
                ["project.ai.learning.deep-learning.name"] = "Tiefes Lernen",
                ["project.ai.learning.deep-learning.description"] = "Untersucht tiefe neuronale Architekturen für komplexere Repräsentationen.",
                ["project.ai.decision.reinforcement-learning.name"] = "Bestärkendes Lernen",
                ["project.ai.decision.reinforcement-learning.description"] = "Untersucht Lernstrategien anhand von Aktionen, Ergebnissen und Rückmeldungen.",
                ["project.ai.language.conversational-systems.name"] = "Dialogsysteme",
                ["project.ai.language.conversational-systems.description"] = "Verbindet Sprachverständnis und -erzeugung für interaktive Systeme."
            };
        }
    }
}
