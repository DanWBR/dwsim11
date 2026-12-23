using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace DWSIM.Validation.Tests.Framework
{
    /// <summary>The console runner: runs the named cases, or all of them, and prints their tables.</summary>
    internal static class Runner
    {
        public static int Run(Dictionary<string, Action> cases, string[] args)
        {
            Directory.SetCurrentDirectory(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
            DWSIM.Automation.FluentAPI.Flowsheet.RegisterAssemblyResolver();

            var names = args.Length > 0 ? args : new List<string>(cases.Keys).ToArray();

            int failed = 0;
            foreach (var name in names)
            {
                Console.WriteLine();
                Console.WriteLine("=== Running: " + name);
                if (!cases.TryGetValue(name, out var action))
                {
                    Console.WriteLine("Unknown test: " + name);
                    failed++;
                    continue;
                }
                ResultLog.CurrentCase = name.ToUpperInvariant();
                var clock = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    action();
                    ResultLog.AddCase(true, clock.Elapsed.TotalSeconds, "");
                    Console.WriteLine("--- " + name + ": OK");
                }
                catch (Exception ex)
                {
                    failed++;
                    ResultLog.AddCase(false, clock.Elapsed.TotalSeconds, ex.Message);
                    Console.WriteLine("--- " + name + ": FAIL");
                    Console.WriteLine(ex.Message);
                    if (ex is AggregateException agg)
                    {
                        foreach (var inner in agg.InnerExceptions)
                        {
                            Console.WriteLine("  inner: " + inner.GetType().Name + ": " + inner.Message);
                            if (Environment.GetEnvironmentVariable("VTEST_VERBOSE") == "1")
                                Console.WriteLine(inner.StackTrace);
                        }
                    }
                    else if (ex.InnerException != null)
                    {
                        Console.WriteLine("  inner: " + ex.InnerException.GetType().Name + ": " + ex.InnerException.Message);
                        if (Environment.GetEnvironmentVariable("VTEST_VERBOSE") == "1")
                            Console.WriteLine(ex.InnerException.StackTrace);
                    }
                    if (Environment.GetEnvironmentVariable("VTEST_VERBOSE") == "1")
                        Console.WriteLine(ex.StackTrace);
                }
                Console.Out.Flush();
            }

            ResultLog.Save();
            Console.WriteLine();
            Console.WriteLine(failed == 0 ? "ALL TESTS PASSED" : (failed + " TEST(S) FAILED"));
            if (!Console.IsInputRedirected)
            {
                Console.WriteLine("Press any key to close...");
                Console.ReadKey();
            }
            Console.Out.Flush();
            Environment.Exit(failed);
            return failed;
        }
    }
}
