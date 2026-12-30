using System;
using System.IO;

namespace MyAIPet
{
    public static class AppConfig
    {
        public const string DefaultBackendUrl = "http://127.0.0.1:8000";
        public const string DefaultHideHotkey = "Ctrl+Shift+H";
        public const string DefaultHistoryHotkey = "Ctrl+Shift+L";
        public const int DefaultAutoHideMinutes = 10;

        public static string BackendUrl
        {
            get
            {
                var url = Get("BACKEND_URL", DefaultBackendUrl).TrimEnd('/');
                return NormalizeLocalhost(url);
            }
        }

        public static string HideHotkey => Get("HIDE_HOTKEY", DefaultHideHotkey);

        public static string HistoryHotkey => Get("HISTORY_HOTKEY", DefaultHistoryHotkey);

        public static int AutoHideMinutes
        {
            get
            {
                var raw = Get("AUTO_HIDE_MINUTES", DefaultAutoHideMinutes.ToString());
                return int.TryParse(raw, out var minutes) ? minutes : DefaultAutoHideMinutes;
            }
        }

        public static string Get(string key, string fallback)
        {
            var configPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.txt");
            if (!File.Exists(configPath))
            {
                return fallback;
            }

            foreach (var rawLine in File.ReadAllLines(configPath))
            {
                var line = rawLine.Trim();
                if (line.Length == 0 || line.StartsWith("#"))
                {
                    continue;
                }

                var separator = line.IndexOf('=');
                if (separator <= 0)
                {
                    continue;
                }

                if (line[..separator].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    var value = line[(separator + 1)..].Trim();
                    return string.IsNullOrEmpty(value) ? fallback : value;
                }
            }

            return fallback;
        }

        private static string NormalizeLocalhost(string url)
        {
            const string httpLocalhost = "http://localhost";
            const string httpsLocalhost = "https://localhost";

            if (url.StartsWith(httpLocalhost, StringComparison.OrdinalIgnoreCase) &&
                (url.Length == httpLocalhost.Length || url[httpLocalhost.Length] is ':' or '/'))
            {
                return "http://127.0.0.1" + url[httpLocalhost.Length..];
            }

            if (url.StartsWith(httpsLocalhost, StringComparison.OrdinalIgnoreCase) &&
                (url.Length == httpsLocalhost.Length || url[httpsLocalhost.Length] is ':' or '/'))
            {
                return "https://127.0.0.1" + url[httpsLocalhost.Length..];
            }

            return url;
        }
    }
}
