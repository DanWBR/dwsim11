// Vertical multiphase flow correlations checked against the worked examples of J. P. Brill and H. Mukherjee, Multiphase
// Flow in Wells, SPE Monograph Vol. 17 (1999), Chap. 4. Every example takes the flow of Example 3.2: vsL = 3.97 ft/s,
// vsg = 3.86 ft/s, d = 6 in., rhoL = 47.61 lbm/ft3, rhog = 5.88 lbm/ft3, muL = 0.97 cp, mug = 0.016 cp,
// sigma = 8.41 dynes/cm, eps = 0.00006 ft, at 1,700 psia (Example 4.2).

using System;
using DWSIM.UnitOperations.FlowPackages;
using NUnit.Framework;

namespace DWSIM.Engine.SmokeTests
{
    [TestFixture]
    public class WellFlowCorrelationTests
    {
        const double Ft = 0.3048, LbFt3 = 16.01846, PsiPerFt = 6894.757 / 0.3048;
        const double D = 0.5 * Ft, Vsl = 3.97 * Ft, Vsg = 3.86 * Ft;

        /// <summary>The pressure gradient (psi/ft) and the holdup of a correlation for the flow of Example 3.2 in a
        /// vertical increment of 1 m.</summary>
        static (double Gradient, double Holdup, string Regime) Example32(FPBaseClass fpp)
        {
            double A = Math.PI * D * D / 4.0;
            fpp.Pressure = 1700.0 * 6894.757;
            fpp.Temperature = 330.0;
            var r = fpp.CalculateDeltaP(D, 1.0, 1.0, 0.00006 * Ft, Vsg * A * 86400.0, Vsl * A * 86400.0, 0.016, 0.97,
                                        5.88 * LbFt3, 47.61 * LbFt3, 8.41e-3);
            return (Convert.ToDouble(r[4]) / PsiPerFt, Convert.ToDouble(r[1]), Convert.ToString(r[0]));
        }

        static void Check(string name, FPBaseClass fpp, double bookGradient, double tolerance, double bookHoldup = double.NaN,
                          double holdupTolerance = 0.0)
        {
            var (g, hl, regime) = Example32(fpp);
            TestContext.WriteLine($"{name}: {g:F4} psi/ft (book {bookGradient}), holdup {hl:F3} (book {bookHoldup}), {regime}");
            Assert.That(g, Is.EqualTo(bookGradient).Within(tolerance), name + ": pressure gradient");
            if (!double.IsNaN(bookHoldup))
                Assert.That(hl, Is.EqualTo(bookHoldup).Within(holdupTolerance), name + ": liquid holdup");
        }

        [Test]
        public void HagedornBrownExample42() => Check("Hagedorn and Brown", new HagedornBrown(), 0.193, 0.004, 0.507, 0.005);

        [Test]
        public void DunsRosExample43() => Check("Duns and Ros", new DunsRos(), 0.208, 0.004, 0.559, 0.005);

        [Test]
        public void OrkiszewskiExample44() => Check("Orkiszewski", new Orkiszewski(), 0.226, 0.004);

        [Test]
        public void AzizGovierFogarasiExample45() => Check("Aziz et al.", new AzizGovierFogarasi(), 0.232, 0.004, 0.639, 0.005);

        [Test]
        public void MukherjeeBrillExample48() => Check("Mukherjee and Brill", new MukherjeeBrill(), 0.209, 0.004, 0.560, 0.005);

        [Test]
        public void AnsariExample49() => Check("Ansari et al.", new Ansari(), 4.921e3 / PsiPerFt, 0.004);

        [Test]
        public void GrayGivesAHoldupBetweenNoSlipAndOne()
        {
            var (g, hl, _) = Example32(new Gray());
            TestContext.WriteLine($"Gray: {g:F4} psi/ft, holdup {hl:F3}");
            Assert.That(hl, Is.InRange(0.507, 1.0));
            Assert.That(g, Is.GreaterThan(0.0));
        }

        [Test]
        public void ANearHorizontalIncrementGoesToTheHorizontalCorrelation()
        {
            double A = Math.PI * D * D / 4.0;
            var hb = new HagedornBrown();
            var bb = new BeggsBrill();
            var a = hb.CalculateDeltaP(D, 10.0, 1.0, 0.00006 * Ft, Vsg * A * 86400.0, Vsl * A * 86400.0, 0.016, 0.97, 5.88 * LbFt3, 47.61 * LbFt3, 8.41e-3);
            var b = bb.CalculateDeltaP(D, 10.0, 1.0, 0.00006 * Ft, Vsg * A * 86400.0, Vsl * A * 86400.0, 0.016, 0.97, 5.88 * LbFt3, 47.61 * LbFt3, 8.41e-3);
            Assert.That(Convert.ToDouble(a[4]), Is.EqualTo(Convert.ToDouble(b[4])));
        }
    }
}
