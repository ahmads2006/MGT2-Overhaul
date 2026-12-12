// PluginStub.cs — Test harness shim for the MGT2 Overhaul Mod test runner.
// Provides minimal static members so Core files that reference Plugin.Log and
// Plugin.PluginVersion compile and run without loading the full BepInEx stack.

using BepInEx.Logging;

namespace MGT2_OverhaulMod
{
    /// <summary>
    /// Lightweight stand-in for the BepInEx Plugin class used exclusively in the test harness.
    /// Redirects all log output to Console so test runs produce readable diagnostics.
    /// </summary>
    internal static class Plugin
    {
        public const string PluginVersion = "1.0.0-test";

        /// <summary>Console-backed log source used by Core infrastructure during tests.</summary>
        public static ManualLogSource Log { get; } = new ConsoleLogSource("[MGT2Test]");

        // GameLifecycleCoordinator is accessed from test code but the actual
        // plugin property is not needed in the test harness.
        public static Core.Lifecycle.GameLifecycleCoordinator Lifecycle => null;
        public static Core.ModManager ModManager { get; set; }

        // ─── Console-backed ManualLogSource shim ───────────────────────────
        private sealed class ConsoleLogSource : ManualLogSource
        {
            public ConsoleLogSource(string name) : base(name) { }

            public new void LogInfo(object data)    => System.Console.WriteLine($"[INFO ] {data}");
            public new void LogWarning(object data) => System.Console.WriteLine($"[WARN ] {data}");
            public new void LogError(object data)   => System.Console.WriteLine($"[ERROR] {data}");
            public new void LogDebug(object data)   => System.Console.WriteLine($"[DEBUG] {data}");
        }
    }
}

