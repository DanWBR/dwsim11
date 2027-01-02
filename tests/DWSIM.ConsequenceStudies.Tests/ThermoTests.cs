using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.ConsequenceStudies.Core;
using DWSIM.Thermodynamics.Streams;
using NUnit.Framework;

namespace DWSIM.ConsequenceStudies.Tests
{
    /// <summary>
    /// The thermodynamics of the engine (<see cref="DwsimThermo"/>) against DWSIM's own flash of a material stream in the
    /// same state, with the same property package: the wrapper must pass the property package's values through in SI
    /// units, for gases, liquids and mixtures, with the named package and with the package of a flowsheet.
    /// </summary>
    [TestFixture, NonParallelizable]
    public class ThermoTests
    {
        static readonly (string name, string[] comps, double[] z, double T, double P)[] Cases =
        {
            ("methane gas", new[] { "Methane" }, new[] { 1.0 }, 300.0, 50e5),
            ("propane liquid", new[] { "Propane" }, new[] { 1.0 }, 293.15, 10e5),
            ("natural gas", new[] { "Methane", "Ethane", "Propane" }, new[] { 0.9, 0.06, 0.04 }, 280.0, 70e5),
        };

        /// <summary>DWSIM's stream at (T, P, z), solved with the flowsheet's package; returns the flowsheet and the phase present.</summary>
        static (Flowsheet fs, DWSIM.Interfaces.IPhase phase, double vf) Stream(string[] comps, double[] z, double T, double P)
        {
            var fs = Flowsheet.Create("thermo");
            foreach (var c in comps) fs.WithCompound(c);
            fs.WithPropertyPackage(PropertyPackages.PengRobinson1978);
            var s = fs.AddMaterialStream("s").At(T.Kelvin(), P.Pascal()).WithMassFlow(1.0.KgPerSecond())
                .WithComposition(cb => { for (int i = 0; i < comps.Length; i++) cb.Mole(comps[i], z[i]); });
            fs.Solve();
            var ms = (MaterialStream)s.Object;
            double vf = ms.Phases[2].Properties.molarfraction.GetValueOrDefault();
            return (fs, vf >= 0.5 ? ms.Phases[2] : ms.Phases[3], vf);
        }

        static void Check(string name, string[] comps, double[] z, double T, double P, DWSIM.Interfaces.IPhase phase, double vf)
        {
            var fr = new Dictionary<string, double>();
            for (int i = 0; i < comps.Length; i++) fr[comps[i]] = z[i];
            var m = DwsimThermo.ComputeMixtureProperties(fr, T, P);
            Assert.That(m.Error, Is.Null.Or.Empty, name);
            var p = phase.Properties;
            Assert.That(m.VaporFraction, Is.EqualTo(vf).Within(1e-6), name + " vapor fraction");
            Assert.That(m.DensityKgM3, Is.EqualTo(p.density.GetValueOrDefault()).Within(1e-6).Percent, name + " density");
            Assert.That(m.ViscosityPaS, Is.EqualTo(p.viscosity.GetValueOrDefault()).Within(1e-6).Percent, name + " viscosity");
            // DWSIM keeps cp in kJ/(kg K) on the phase; the wrapper gives J/(kg K)
            Assert.That(m.CpJPerKgK, Is.EqualTo(p.heatCapacityCp.GetValueOrDefault() * 1000).Within(1e-6).Percent, name + " cp");
            Assert.That(m.GammaCpCv, Is.EqualTo(p.heatCapacityCp.GetValueOrDefault() / p.heatCapacityCv.GetValueOrDefault()).Within(1e-6).Percent, name + " cp/cv");
            // DWSIM keeps the enthalpy in kJ/kg on the phase, as the wrapper gives it
            Assert.That(DwsimThermo.GetMassEnthalpyKJperKg(fr, T, P), Is.EqualTo(p.enthalpy.GetValueOrDefault()).Within(1e-6).Percent, name + " enthalpy");
        }

        [Test]
        public void TheNamedPackageGivesTheValuesOfAStreamFlash()
        {
            Assert.That(DwsimThermo.Initialize(), Is.True, DwsimThermo.LastError);
            DwsimThermo.SetPropertyPackage(PropertyPackages.PengRobinson1978);
            foreach (var c in Cases)
            {
                var (_, phase, vf) = Stream(c.comps, c.z, c.T, c.P);
                Check(c.name, c.comps, c.z, c.T, c.P, phase, vf);
            }
        }

        [Test]
        public void ThePackageOfAFlowsheetIsRebuiltFromItsData()
        {
            Assert.That(DwsimThermo.Initialize(), Is.True, DwsimThermo.LastError);
            try
            {
                foreach (var c in Cases)
                {
                    var (fs, phase, vf) = Stream(c.comps, c.z, c.T, c.P);
                    var pp = (DWSIM.Thermodynamics.PropertyPackages.PropertyPackage)fs.Inner.PropertyPackages.Values.First();
                    var data = new XElement("PropertyPackage", pp.SaveData());
                    Assert.That(DwsimThermo.UsePropertyPackage(data), Is.Null);
                    Assert.That(DwsimThermo.UsesFlowsheetPackage, Is.True);
                    Check(c.name, c.comps, c.z, c.T, c.P, phase, vf);
                }
            }
            finally { DwsimThermo.UseNamedPropertyPackage(); }
        }

        [Test]
        public void AGasExpandsAndCoolsThroughTheValve()
        {
            Assert.That(DwsimThermo.Initialize(), Is.True, DwsimThermo.LastError);
            DwsimThermo.SetPropertyPackage(PropertyPackages.PengRobinson1978);
            // methane from 50 bar and 300 K to 1 atm at constant enthalpy: DWSIM's own PH flash of a stream is the reference
            var fr = new Dictionary<string, double> { { "Methane", 1.0 } };
            double h = DwsimThermo.GetMassEnthalpyKJperKg(fr, 300.0, 50e5);
            var r = DwsimThermo.PHFlash(fr, 101325.0, h, 280.0);
            Assert.That(r.Error, Is.Null.Or.Empty);
            var fs = Flowsheet.Create("ph").WithCompound("Methane").WithPropertyPackage(PropertyPackages.PengRobinson1978);
            var inlet = fs.AddMaterialStream("in").At(300.0.Kelvin(), 50e5.Pascal()).WithMassFlow(1.0.KgPerSecond());
            var outlet = fs.AddMaterialStream("out");
            fs.AddValve("V").ConnectFeed(inlet, 0).ConnectProduct(outlet, 0).WithOutletPressure(101325.0.Pascal());
            fs.Solve();
            double tOut = ((MaterialStream)outlet.Object).GetTemperature();
            Assert.That(r.TemperatureK, Is.EqualTo(tOut).Within(0.05), "temperature after the valve");
            Assert.That(r.TemperatureK, Is.LessThan(300.0), "the Joule-Thomson effect cools methane");
        }
    }
}
