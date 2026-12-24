using DWSIM.Automation.FluentAPI;
using DWSIM.Validation.Tests.Framework;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;

namespace DWSIM.Validation.Tests.Samples
{
    /// <summary>S01 - Suite-wide smoke test: loads every <c>.dwxml</c> / <c>.dwxmz</c> in the
    /// <c>samples/</c> directory next to the test executable, attempts to solve, and reports
    /// per-file status plus aggregate counts.
    /// Many shipped samples rely on Plus features (Cantera, Reaktoro, dynamic mode, custom scripts,
    /// Excel UOs) that are not available in this headless harness - those are expected to fail with
    /// a recoverable message rather than crash the suite.</summary>
    internal static class S01_AllSamples
    {
        /// <summary>Samples that need a plug-in that DWSIM doesn't install. The test doesn't open them, and the
        /// report lists them with the reason.</summary>
        private static readonly System.Collections.Generic.Dictionary<string, string> NotTested =
            new System.Collections.Generic.Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "Air Separation Unit (AI4Tech Multi-Stream Exchanger).dwxmz", "needs the AI4Tech multi-stream exchanger plug-in" },
            };

        public static void Run()
        {
            var baseDir = Path.GetDirectoryName(System.Reflection.Assembly.GetExecutingAssembly().Location);
            var samplesDir = Path.Combine(baseDir, "samples");
            if (!Directory.Exists(samplesDir))
            {
                Console.WriteLine($"  [SKIP] Samples directory not found: {samplesDir}");
                return;
            }

            var files = Directory.GetFiles(samplesDir)
                .Where(f => f.EndsWith(".dwxml", StringComparison.OrdinalIgnoreCase)
                         || f.EndsWith(".dwxmz", StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .ToList();

            int loaded = 0, loadFail = 0, solved = 0, solveFail = 0;
            double totalSec = 0.0;

            Console.WriteLine($"  Scanning {files.Count} flowsheet sample(s) in {samplesDir}");
            Console.WriteLine();
            Console.WriteLine($"  {"File",-78} {"Status",-12} {"Time",10}  Detail");
            Console.WriteLine($"  {new string('-', 78)} {new string('-', 12)} {new string('-', 10)}  {new string('-', 50)}");

            foreach (var path in files.Where(f => NotTested.ContainsKey(Path.GetFileName(f))).ToList())
            {
                var file = Path.GetFileName(path);
                ResultLog.AddSample(file, "SKIPPED", 0, NotTested[file]);
                Console.WriteLine($"  [SKIP] {file}: {NotTested[file]}");
                files.Remove(path);
            }

            foreach (var path in files)
            {
                var name = Path.GetFileName(path);
                if (name.Length > 76) name = name.Substring(0, 73) + "...";

                Flowsheet fs = null;
                var sw = Stopwatch.StartNew();
                string status, detail = "";
                double dt;

                try
                {
                    fs = Flowsheet.Load(path);
                    sw.Stop();
                    dt = sw.Elapsed.TotalSeconds;
                    loaded++;

                    sw.Restart();
                    System.Collections.Generic.IReadOnlyList<Exception> errs;
                    try { errs = fs.TrySolve(); }
                    catch (Exception ex)
                    {
                        sw.Stop();
                        solveFail++;
                        dt += sw.Elapsed.TotalSeconds;
                        totalSec += dt;
                        status = "SOLVE-EX";
                        detail = ex.GetType().Name + ": " + Truncate(ex.Message, 160);
                        ResultLog.AddSample(Path.GetFileName(path), status, dt, detail);
                        Console.WriteLine($"  {name,-78} {status,-12} {dt,9:F2}s  {detail}");
                        continue;
                    }
                    sw.Stop();
                    dt += sw.Elapsed.TotalSeconds;
                    totalSec += dt;

                    if (errs.Count == 0)
                    {
                        solved++;
                        status = "OK";
                        detail = $"{fs.Inner.SimulationObjects.Count} objects";
                    }
                    else
                    {
                        solveFail++;
                        status = "SOLVE-FAIL";
                        detail = $"{errs.Count} solver errors; first: " + Truncate(errs[0].Message, 160);
                    }
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    dt = sw.Elapsed.TotalSeconds;
                    totalSec += dt;
                    loadFail++;
                    status = "LOAD-FAIL";
                    detail = ex.GetType().Name + ": " + Truncate(ex.Message, 160);
                }

                ResultLog.AddSample(Path.GetFileName(path), status, dt, detail);
                Console.WriteLine($"  {name,-78} {status,-12} {dt,9:F2}s  {detail}");
            }

            Console.WriteLine();
            Console.WriteLine($"  Totals: {files.Count} sample(s)  |  Loaded: {loaded}  |  Solved: {solved}  "
                            + $"|  Load-fail: {loadFail}  |  Solve-fail: {solveFail}  |  Wall: {totalSec:F1}s");

            // The samples that need another program (Python with Cantera) and the dynamic ones, which need the
            // integrator, may fail to solve here; every sample has to load.
            double loadRate = files.Count > 0 ? (double)loaded / files.Count : 0;
            double solveRate = files.Count > 0 ? (double)solved / files.Count : 0;

            new ResultTable("S01 - Sample suite load+solve report")
                .RowInRange("Samples discovered > 20", 20, 1000, files.Count, "")
                .RowInRange("Every sample loads", 1.0, 1.0, loadRate, "")
                .RowInRange("Solve success rate >= 90 %", 0.90, 1.0, solveRate, "")
                .PrintAndThrowIfFailed();
        }

        private static string Truncate(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace('\n', ' ').Replace('\r', ' ');
            return s.Length <= max ? s : s.Substring(0, max - 3) + "...";
        }
    }
}
