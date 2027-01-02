using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DWSIM.ConsequenceStudies.Core;
using DWSIM.ConsequenceStudies.Models;
using DWSIM.ConsequenceStudies.Validation;
using NUnit.Framework;

namespace DWSIM.ConsequenceStudies.Tests
{
    /// <summary>
    /// The engine of Consequence Studies: the self-tests it brought from DisperSim 3D, and the benchmarks of its
    /// fast models against the field trials they came with.
    /// </summary>
    [TestFixture]
    public class EngineTests
    {
        /// <summary>Every self-test class of the engine (a static <c>RunAndPrint(TextWriter)</c> that returns a pass).</summary>
        public static IEnumerable<TestCaseData> SelfTests()
        {
            var types = typeof(GeometrySelfTest).Assembly.GetTypes()
                .Where(t => t.Namespace == typeof(GeometrySelfTest).Namespace && t.Name.EndsWith("SelfTest"))
                .OrderBy(t => t.Name);
            foreach (var t in types)
            {
                var m = t.GetMethod("RunAndPrint", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(TextWriter) }, null);
                if (m != null) yield return new TestCaseData(t).SetName("SelfTest_" + t.Name);
            }
        }

        [TestCaseSource(nameof(SelfTests))]
        public void TheSelfTestPasses(Type selfTest)
        {
            var writer = new StringWriter();
            var m = selfTest.GetMethod("RunAndPrint", BindingFlags.Public | BindingFlags.Static, null, new[] { typeof(TextWriter) }, null);
            var passed = (bool)m.Invoke(null, new object[] { writer });
            TestContext.WriteLine(writer.ToString());
            Assert.That(passed, Is.True, writer.ToString());
        }

        /// <summary>
        /// The Gaussian plume and puff benchmarks, with the result each gave in DisperSim 3D 0.4.1 (CLI --validate, the
        /// build of 2026-12-14): a self-consistency check must pass, and a field trial must give the same verdict, so
        /// that the move into DWSIM doesn't change what the fast models predict.
        /// </summary>
        public static IEnumerable<TestCaseData> FastBenchmarks()
        {
            var expected = new (string file, bool pass, double fac2)[]
            {
                ("desert-tortoise-04", false, 0.3333),
                ("gauss-D-selftest", true, 1),
                ("gauss-puff-selftest", true, 1),
                ("jack-rabbit-i-t07", false, 0),
                ("jack-rabbit-ii-t01", false, 0.1667),
                ("jack-rabbit-ii-t07", false, 0.3333),
                ("prairie-grass-07-B", false, 0.6),
                ("prairie-grass-11-C", false, 0.4),
                ("prairie-grass-22-D", true, 0.4),
                ("prairie-grass-29-E", true, 1),
                ("prairie-grass-35-E", true, 0.6),
            };
            foreach (var e in expected)
                yield return new TestCaseData(e.file, e.pass, e.fac2).SetName("Benchmark_" + e.file);
        }

        [TestCaseSource(nameof(FastBenchmarks))]
        public void TheFastBenchmarkGivesTheSameVerdict(string file, bool pass, double fac2)
        {
            var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "benchmarks", file + ".dsbench");
            var spec = BenchmarkLoader.Load(path);
            var log = new StringWriter();
            var report = ValidationRunner.Run(spec, new CfdConfiguration(), msg => log.WriteLine(msg));
            TestContext.WriteLine(log.ToString());
            Assert.That(report.Success, Is.True, report.ErrorMessage);
            Assert.That(report.Spm.FAC2, Is.EqualTo(fac2).Within(1e-3));
            Assert.That(report.Pass, Is.EqualTo(pass));
        }
    }
}
