using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DWSIM.Validation.Tests.Framework
{
    /// <summary>
    /// Keeps every check of a run with its full precision, for the validation report. When the
    /// environment variable VTEST_JSON names a file, the console runner writes the log to it.
    /// </summary>
    internal static class ResultLog
    {
        private static readonly List<string> Checks = new List<string>();
        private static readonly List<string> Cases = new List<string>();
        private static readonly List<string> Samples = new List<string>();

        /// <summary>The case that is running, set by the console runner.</summary>
        public static string CurrentCase = "";

        public static void Add(string table, string name, bool isRange, double expected, double low, double high,
                               double actual, double relTol, string unit, bool pass)
        {
            var s = new StringBuilder("{");
            Text(s, "case", CurrentCase).Append(',');
            Text(s, "table", table).Append(',');
            Text(s, "check", name).Append(',');
            if (isRange) { Number(s, "low", low).Append(','); Number(s, "high", high).Append(','); }
            else { Number(s, "expected", expected).Append(','); Number(s, "relative_tolerance", relTol).Append(','); }
            Number(s, "computed", actual).Append(',');
            Text(s, "unit", unit).Append(',');
            s.Append("\"passed\":").Append(pass ? "true" : "false").Append('}');
            Checks.Add(s.ToString());
        }

        public static void AddCase(bool passed, double seconds, string message)
        {
            var s = new StringBuilder("{");
            Text(s, "case", CurrentCase).Append(',');
            s.Append("\"passed\":").Append(passed ? "true" : "false").Append(',');
            Number(s, "seconds", Math.Round(seconds, 2)).Append(',');
            Text(s, "message", message).Append('}');
            Cases.Add(s.ToString());
        }

        /// <summary>One sample flowsheet: OK, LOAD-FAIL, SOLVE-FAIL, SOLVE-EX or SKIPPED, with the first message or the reason.</summary>
        public static void AddSample(string file, string status, double seconds, string detail)
        {
            var s = new StringBuilder("{");
            Text(s, "file", file).Append(',');
            Text(s, "status", status).Append(',');
            Number(s, "seconds", Math.Round(seconds, 2)).Append(',');
            Text(s, "detail", detail).Append('}');
            Samples.Add(s.ToString());
        }

        /// <summary>Writes the log to the file of VTEST_JSON, when there is one.</summary>
        public static void Save()
        {
            var path = Environment.GetEnvironmentVariable("VTEST_JSON");
            if (string.IsNullOrEmpty(path)) return;
            var s = new StringBuilder("{\n\"environment\":{");
            Text(s, "date_utc", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append(',');
            Text(s, "os", System.Runtime.InteropServices.RuntimeInformation.OSDescription.Trim()).Append(',');
            Text(s, "runtime", System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription).Append(',');
            Text(s, "architecture", System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture.ToString()).Append(',');
            Text(s, "engine_version", typeof(DWSIM.Thermodynamics.PropertyPackages.PropertyPackage).Assembly.GetName().Version.ToString());
            s.Append("},\n\"cases\":[\n").Append(string.Join(",\n", Cases)).Append("\n],\n\"checks\":[\n");
            s.Append(string.Join(",\n", Checks)).Append("\n],\n\"samples\":[\n");
            s.Append(string.Join(",\n", Samples)).Append("\n]\n}\n");
            File.WriteAllText(path, s.ToString(), new UTF8Encoding(false));
        }

        private static StringBuilder Number(StringBuilder s, string key, double v)
        {
            s.Append('"').Append(key).Append("\":");
            // JSON has no NaN or infinity
            if (double.IsNaN(v) || double.IsInfinity(v)) return s.Append("null");
            return s.Append(v.ToString("R", CultureInfo.InvariantCulture));
        }

        private static StringBuilder Text(StringBuilder s, string key, string v)
        {
            s.Append('"').Append(key).Append("\":\"");
            foreach (var c in v ?? "")
            {
                if (c == '"' || c == '\\') s.Append('\\').Append(c);
                else if (c < ' ') s.Append("\\u").Append(((int)c).ToString("x4"));
                else s.Append(c);
            }
            return s.Append('"');
        }
    }
}
