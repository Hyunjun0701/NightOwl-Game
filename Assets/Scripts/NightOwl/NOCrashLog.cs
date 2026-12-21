using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace NightOwl
{
    // Error reporting for players: every exception / error (any thread) is appended to
    // persistentDataPath/Logs/errors.txt with a session header (version, OS, GPU, quality, game state).
    // Duplicate messages are folded (count kept) so a per-frame error can't flood the disk.
    // The next launch notices a report from the previous session; the pause / settings menu can open the folder.
    public static class NOCrashLog
    {
        public static string Folder => Path.Combine(Application.persistentDataPath, "Logs");
        public static string ReportPath => Path.Combine(Folder, "errors.txt");
        public static string PlayerLogPath => Path.Combine(Application.persistentDataPath, "Player.log");

        // errors recorded during this session (shown in the pause menu)
        public static int SessionErrors { get; private set; }
        // the previous session left a report behind (title screen hint)
        public static bool PreviousSessionHadErrors { get; private set; }

        const int MaxUnique = 200;
        const long MaxBytes = 2 * 1024 * 1024;
        static readonly object gate = new object();
        static readonly Dictionary<string, int> seen = new Dictionary<string, int>();
        static bool headerWritten;
        static string flagPath;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                flagPath = Path.Combine(Folder, "last_session_errors.flag");
                PreviousSessionHadErrors = File.Exists(flagPath);
                if (PreviousSessionHadErrors) File.Delete(flagPath);
                // keep the report bounded: roll it over when it gets large
                if (File.Exists(ReportPath) && new FileInfo(ReportPath).Length > MaxBytes)
                {
                    string old = Path.Combine(Folder, "errors_old.txt");
                    if (File.Exists(old)) File.Delete(old);
                    File.Move(ReportPath, old);
                }
            }
            catch { }
            Application.logMessageReceivedThreaded -= OnLog;
            Application.logMessageReceivedThreaded += OnLog;
        }

        static void OnLog(string message, string stack, LogType type)
        {
            if (type != LogType.Exception && type != LogType.Error && type != LogType.Assert) return;
            try
            {
                lock (gate)
                {
                    string key = type + message;
                    if (seen.TryGetValue(key, out int n)) { seen[key] = n + 1; return; }
                    if (seen.Count >= MaxUnique) return;
                    seen[key] = 1;
                    SessionErrors++;
                    var sb = new StringBuilder();
                    if (!headerWritten)
                    {
                        headerWritten = true;
                        sb.AppendLine();
                        sb.AppendLine("==================================================================");
                        sb.AppendLine($"NightOwl {Application.version}  session {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
                        sb.AppendLine($"OS {SystemInfo.operatingSystem} | CPU {SystemInfo.processorType} x{SystemInfo.processorCount} | RAM {SystemInfo.systemMemorySize} MB");
                        sb.AppendLine($"GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}, {SystemInfo.graphicsMemorySize} MB) | {Screen.width}x{Screen.height} | quality {QualitySettings.GetQualityLevel()}");
                        sb.AppendLine("==================================================================");
                    }
                    sb.AppendLine($"[{DateTime.Now:HH:mm:ss}] {type} {State()}");
                    sb.AppendLine(message);
                    if (!string.IsNullOrEmpty(stack)) sb.AppendLine(stack.TrimEnd());
                    sb.AppendLine();
                    File.AppendAllText(ReportPath, sb.ToString());
                    if (flagPath != null && !File.Exists(flagPath)) File.WriteAllText(flagPath, DateTime.Now.ToString("o"));
                }
            }
            catch { }
        }

        // a short "where in the game" tag; logMessageReceivedThreaded may run off the main thread, so read plain fields only
        static string State()
        {
            try
            {
                var g = NOGame.Instance;
                if (g == null) return "(menu)";
                return $"(state={g.State} wave={g.WaveIndex + 1} alive={g.Alive.Count} lv={g.Level})";
            }
            catch { return ""; }
        }

        public static void OpenFolder()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                Application.OpenURL("file:///" + Folder.Replace('\\', '/'));
            }
            catch { }
        }
    }
}
