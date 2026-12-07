namespace G6Tool
{
    // UI language: Thai (default) or English. Chosen once at start-up from AppConfig.Language;
    // switching restarts the program, so every text is simply picked when it is created.
    internal static class L
    {
        public const string AppName = "G6 by GAYRAY";
        public static string Version { get { return typeof(L).Assembly.GetName().Version.ToString(3); } }
        public static string AppTitle { get { return AppName + " v" + Version; } }

        public static bool En;

        public static string T(string th, string en) { return En ? en : th; }
    }
}
