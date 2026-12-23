using System;
using System.Collections.Generic;
using System.Linq;
using DWSIM.Thermodynamics;
using DWSIM.Thermodynamics.PropertyPackages.Auxiliary;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    /// <summary>
    /// The binary parameter tables of NRTL, UNIQUAC and Wilson. The tables have a few pairs twice, in both orders, from
    /// different fits; the models looked a pair up in both orders and so took one value from each set.
    /// </summary>
    [TestFixture]
    public class ActivityParameterSetTests
    {
        private static List<string> BothOrders<T>(Dictionary<string, Dictionary<string, T>> table, Func<T, T, bool> mirrored) =>
            (from a in table from b in a.Value
             where a.Key != "" && b.Key != "" // compounds that the ChemSep converter has no name for
                && string.CompareOrdinal(a.Key, b.Key) < 0 && table.ContainsKey(b.Key) && table[b.Key].ContainsKey(a.Key) && !mirrored(b.Value, table[b.Key][a.Key])
             select a.Key + "/" + b.Key).ToList();

        [Test]
        public void EveryPairHasOneSetOfParameters()
        {
            Assert.That(BothOrders(new NRTL().InteractionParameters, (x, y) => x.A12 == y.A21 && x.A21 == y.A12 && x.alpha12 == y.alpha12), Is.Empty);
            Assert.That(BothOrders(new UNIQUAC().InteractionParameters, (x, y) => x.A12 == y.A21 && x.A21 == y.A12), Is.Empty);
            Assert.That(BothOrders(new WilsonModel().BIPs, (x, y) => x[0] == y[1] && x[1] == y[0]), Is.Empty);
        }

        [TestCase("Acetone", "Ethanol")]
        [TestCase("Ethanol", "Chloroform")]
        [TestCase("Methyl ethyl ketone", "Water")]
        [TestCase("Ethyl acetate", "Water")]
        public void NrtlActivityCoefficientsSatisfyGibbsDuhem(string a, string b)
        {
            var m = new NRTL();
            var ids = new[] { a, b };
            foreach (var x in new[] { 0.1, 0.3, 0.6, 0.9 })
            {
                const double h = 1e-5;
                var up = m.GAMMA_MR(320.0, new[] { x + h, 1 - x - h }, ids);
                var dn = m.GAMMA_MR(320.0, new[] { x - h, 1 - x + h }, ids);
                Assert.That(up[0], Is.Not.EqualTo(1.0), "the table has no parameters for this pair");
                double d1 = (Math.Log(up[0]) - Math.Log(dn[0])) / (2 * h), d2 = (Math.Log(up[1]) - Math.Log(dn[1])) / (2 * h);
                Assert.That(x * d1 + (1 - x) * d2, Is.EqualTo(0.0).Within(1e-6 * (1 + Math.Abs(d1))), $"x = {x}");
            }
        }

        [Test]
        public void ASecondSetFromAnOldFileIsRemovedUnlessTheUserChangedIt()
        {
            // ethanol/acetone, the second set of the table, as earlier versions saved it beside acetone/ethanol
            var m = new NRTL();
            m.InteractionParameters["Ethanol"]["Acetone"] = new NRTL_IPData { A12 = 375.3497, A21 = 45.3706, alpha12 = 0.3006 };
            m.RemoveSecondDatabaseSets();
            Assert.That(m.InteractionParameters["Ethanol"].ContainsKey("Acetone"), Is.False);
            Assert.That(m.InteractionParameters["Acetone"].ContainsKey("Ethanol"), Is.True);

            m.InteractionParameters["Ethanol"]["Acetone"] = new NRTL_IPData { A12 = 400.0, A21 = 45.3706, alpha12 = 0.3006 };
            m.RemoveSecondDatabaseSets();
            Assert.That(m.InteractionParameters["Ethanol"].ContainsKey("Acetone"), Is.True);

            var w = new WilsonModel(); // carbon tetrachloride/methanol beside methanol/carbon tetrachloride
            w.BIPs["56-23-5"]["67-56-1"] = new[] { 97.146, 1882.8322 };
            w.RemoveSecondDatabaseSets();
            Assert.That(w.BIPs["56-23-5"].ContainsKey("67-56-1"), Is.False);
            Assert.That(w.GetBIPs("67-56-1", "56-23-5"), Is.EqualTo(2247.3808));
            Assert.That(w.GetBIPs("56-23-5", "67-56-1"), Is.EqualTo(134.489));
        }
    }
}
