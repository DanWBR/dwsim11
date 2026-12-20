// The friction and holdup multipliers of a flow correlation, as the FFACTOR and HFACTOR subcodes of the PIPESIM
// VCORRELATION and HCORRELATION keywords define them: FFACTOR multiplies the friction pressure gradient and HFACTOR
// multiplies the liquid holdup fraction, which changes the elevation pressure drop. The flow is the one of Example 3.2
// of Brill and Mukherjee, Multiphase Flow in Wells (SPE Monograph 17, 1999).

using System;
using DWSIM.UnitOperations.FlowPackages;
using NUnit.Framework;
using PipeOp = DWSIM.UnitOperations.UnitOperations.Pipe;
using FlowPackage = DWSIM.UnitOperations.UnitOperations.FlowPackage;

namespace DWSIM.Engine.SmokeTests
{
    [TestFixture]
    public class TunedFlowPackageTests
    {
        const double Ft = 0.3048, LbFt3 = 16.01846;
        const double D = 0.5 * Ft, Vsl = 3.97 * Ft, Vsg = 3.86 * Ft;
        const double RhoL = 47.61 * LbFt3, RhoG = 5.88 * LbFt3;

        static object[] Run(FPBaseClass fpp, double L, double dz)
        {
            double A = Math.PI * D * D / 4.0;
            fpp.Pressure = 1700.0 * 6894.757;
            fpp.Temperature = 330.0;
            return fpp.CalculateDeltaP(D, L, dz, 0.00006 * Ft, Vsg * A * 86400.0, Vsl * A * 86400.0, 0.016, 0.97, RhoG, RhoL, 8.41e-3);
        }

        static double N(object o) => Convert.ToDouble(o);

        [Test]
        public void FactorsOfOneLeaveTheCorrelationAsItIs()
        {
            var fpp = PipeOp.CreateFlowPackage(FlowPackage.Hagedorn_Brown, 45.0, FlowPackage.Beggs_Brill, 1.0, 1.0, 1.0, 1.0);
            Assert.That(fpp, Is.InstanceOf<HagedornBrown>());
        }

        [Test]
        public void FrictionFactorScalesOnlyTheFrictionOfAVerticalIncrement()
        {
            var bare = Run(PipeOp.CreateFlowPackage(FlowPackage.Hagedorn_Brown, 45.0, FlowPackage.Beggs_Brill), 1.0, 1.0);
            var tuned = Run(PipeOp.CreateFlowPackage(FlowPackage.Hagedorn_Brown, 45.0, FlowPackage.Beggs_Brill, 0.9, 1.0, 2.0, 1.0), 1.0, 1.0);
            Assert.That(N(tuned[2]), Is.EqualTo(0.9 * N(bare[2])).Within(1e-9 * Math.Abs(N(bare[2]))), "friction");
            Assert.That(N(tuned[3]), Is.EqualTo(N(bare[3])), "elevation");
            Assert.That(N(tuned[1]), Is.EqualTo(N(bare[1])), "holdup");
            Assert.That(N(tuned[4]) - N(bare[4]), Is.EqualTo(N(tuned[2]) - N(bare[2])).Within(1e-9), "total");
        }

        [Test]
        public void HoldupFactorChangesTheElevationWithTheMixtureDensity()
        {
            var bare = Run(PipeOp.CreateFlowPackage(FlowPackage.Hagedorn_Brown, 45.0, FlowPackage.Beggs_Brill), 1.0, 1.0);
            var tuned = Run(PipeOp.CreateFlowPackage(FlowPackage.Hagedorn_Brown, 45.0, FlowPackage.Beggs_Brill, 1.0, 1.1, 1.0, 1.0), 1.0, 1.0);
            double h0 = N(bare[1]), h1 = Math.Min(1.0, 1.1 * h0);
            Assert.That(N(tuned[1]), Is.EqualTo(h1).Within(1e-12), "holdup");
            Assert.That(N(tuned[3]) - N(bare[3]), Is.EqualTo(TunedFlowPackage.Gravity * 1.0 * (RhoL - RhoG) * (h1 - h0)).Within(1e-6), "elevation");
            Assert.That(N(tuned[2]), Is.EqualTo(N(bare[2])), "friction");
        }

        [Test]
        public void HorizontalFactorsApplyBelowTheAngle()
        {
            // a flat increment: the well correlation hands it to Beggs and Brill, and only the horizontal factors count
            var bare = Run(PipeOp.CreateFlowPackage(FlowPackage.Hagedorn_Brown, 45.0, FlowPackage.Beggs_Brill), 10.0, 0.0);
            var tuned = Run(PipeOp.CreateFlowPackage(FlowPackage.Hagedorn_Brown, 45.0, FlowPackage.Beggs_Brill, 0.5, 1.0, 2.0, 1.0), 10.0, 0.0);
            Assert.That(N(tuned[2]), Is.EqualTo(2.0 * N(bare[2])).Within(1e-9 * Math.Abs(N(bare[2]))), "friction");
        }
    }
}
