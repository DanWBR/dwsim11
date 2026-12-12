using System.Linq;
using DWSIM.Automation.FluentAPI;
using DWSIM.Extensions.SolidCraft;
using DWSIM.Extensions.SolidCraft.Viewer3D.Fluent;
using NUnit.Framework;

namespace DWSIM.FluentAPI.Tests
{
    /// <summary>The drainage of the plant (open): drain points, closed and oily water drains, the storm water and the separator.</summary>
    [TestFixture]
    public class DrainageBasisTests
    {
        /// <summary>A hydrocarbon separator at 30 bar with a pump on its oil, a drum of water and nitrogen at 8 bar and an atmospheric hexane tank.</summary>
        static Flowsheet Plant()
        {
            var fs = Flowsheet.Create("drainage").WithCompounds("Methane", "Propane", "N-butane", "N-hexane", "Water", "Nitrogen").WithPropertyPackage(PropertyPackages.PengRobinson);
            var feed = fs.AddMaterialStream("1").At(30.0.Celsius(), 3000000.0.Pascal()).WithMassFlow(5.0.KgPerSecond())
                .WithComposition(c => c.Mole("Methane", 0.5).Mole("Propane", 0.2).Mole("N-butane", 0.15).Mole("N-hexane", 0.15));
            var gas = fs.AddMaterialStream("2");
            var oil = fs.AddMaterialStream("3");
            fs.AddSeparator("V-100").ConnectFeed(feed, 0).ConnectProduct(gas, 0).ConnectProduct(oil, 1);
            var pumped = fs.AddMaterialStream("3P");
            fs.AddPump("P-100").ConnectFeed(oil, 0).ConnectProduct(pumped, 0).WithOutletPressure(4000000.0.Pascal());
            var water = fs.AddMaterialStream("4").At(80.0.Celsius(), 800000.0.Pascal()).WithMassFlow(2.0.KgPerSecond())
                .WithComposition(c => c.Mole("Water", 0.95).Mole("Nitrogen", 0.05));
            var wgas = fs.AddMaterialStream("5");
            var wliq = fs.AddMaterialStream("6");
            fs.AddSeparator("V-200").ConnectFeed(water, 0).ConnectProduct(wgas, 0).ConnectProduct(wliq, 1);
            var tin = fs.AddMaterialStream("7").At(30.0.Celsius(), 101325.0.Pascal()).WithMassFlow(1.0.KgPerSecond())
                .WithComposition(c => c.Mole("N-hexane", 1.0));
            var tout = fs.AddMaterialStream("8");
            fs.AddTank("TK-1").ConnectFeed(tin, 0).ConnectProduct(tout, 0);
            fs.AutoLayout();
            fs.Solve();
            return fs;
        }

        [Test]
        public void TheDrainsOfThePlant()
        {
            var fs = Plant();
            var drainage = Plant3D.Of(fs.Inner).Drainage;
            var b = drainage.Basis();
            foreach (var p in b.Points)
                TestContext.WriteLine(string.Join(" | ", p.Tag, p.Kind, p.Off, p.Reason, p.Hazardous, p.Route, p.DoubleBlock, p.TemperatureC.ToString("0"), p.PressureBarg.ToString("0.0"),
                    p.ValveNps, p.LiquidM3.ToString("0.00"), string.Join(" ", p.Warnings)));
            TestContext.WriteLine("drum " + b.DrumM3.ToString("0.0") + " m3 " + b.DrumDiameterMm + "x" + b.DrumLengthMm + ", pump " + b.PumpM3h + " m3/h; area " + b.AreaM2.ToString("0") + " m2, storm "
                + b.StormM3h.ToString("0") + " m3/h, " + b.CatchBasins + " basins, DN " + b.StormPipeDn + "; separator " + b.SeparatorM3h.ToString("0") + " m3/h, " + b.SeparatorM2.ToString("0") + " m2, "
                + b.SeparatorWidthMm + " x " + b.SeparatorLengthMm);

            var v100 = b.Points.Single(p => p.Tag == "V-100");
            Assert.That(v100.Hazardous && v100.Route == "closed", "the oil goes to the closed drain");
            Assert.That(v100.DoubleBlock, "29 barg is above the 10 barg of the double block");
            Assert.That(v100.LiquidM3, Is.GreaterThan(0));
            var v200 = b.Points.Single(p => p.Tag == "V-200");
            Assert.That(v200.Hazardous, Is.False);
            Assert.That(v200.Route, Is.EqualTo("open"), "water goes to a funnel of the oily water drain");
            Assert.That(v200.DoubleBlock, Is.False);
            Assert.That(v200.TemperatureC, Is.EqualTo(80).Within(2));
            var tank = b.Points.Single(p => p.Tag == "TK-1");
            Assert.That(tank.Route == "closed" && !tank.DoubleBlock, "an atmospheric hexane tank drains to the closed drain with one valve");
            var pump = b.Points.Single(p => p.Tag == "P-100");
            Assert.That(pump.Kind, Is.EqualTo("pump"));
            Assert.That(pump.PressureBarg, Is.EqualTo(40 - 1.01325).Within(0.1), "the casing holds the discharge");
            Assert.That(pump.DoubleBlock && pump.ValveNps == 0.75);

            // the closed drain drum holds the largest hold-up with 20 % more, and its pump empties it in an hour
            var largest = b.Points.Where(p => p.Route == "closed" && !p.Off).Max(p => p.LiquidM3);
            Assert.That(b.DrumM3, Is.EqualTo(System.Math.Max(5, 1.2 * largest)).Within(1e-9));
            Assert.That(b.PumpM3h, Is.GreaterThanOrEqualTo(b.DrumM3));
            // Q = C i A, a basin for every 400 m², a pipe that carries it full
            Assert.That(b.AreaM2, Is.GreaterThan(50));
            Assert.That(b.StormM3h, Is.EqualTo(0.9 * 0.120 * b.AreaM2).Within(1e-6));
            Assert.That(b.CatchBasins, Is.EqualTo(System.Math.Max(2, (int)System.Math.Ceiling(b.AreaM2 / 400))));
            Assert.That(DrainageCalc.FullPipeM3h(b.StormPipeDn), Is.GreaterThanOrEqualTo(b.StormM3h));
            // API 421: droplets of 150 µm rise at 1.8 mm/s; the area is 1.6 Q / Vt, five times as long as wide
            Assert.That(DrainageCalc.RiseVelocity, Is.EqualTo(1.81e-3).Within(0.02e-3));
            Assert.That(b.SeparatorM2, Is.EqualTo(1.6 * b.SeparatorM3h / 3600 / DrainageCalc.RiseVelocity).Within(1e-6));
            Assert.That(b.SeparatorWidthMm * b.SeparatorLengthMm / 1e6, Is.GreaterThanOrEqualTo(b.SeparatorM2 * 0.999));
        }

        [Test]
        public void WhatTheUserChanges()
        {
            var fs = Plant();
            var drainage = Plant3D.Of(fs.Inner).Drainage;
            drainage.SetRoute("V-100", "open");
            drainage.SetOff("TK-1", true);
            drainage.SetRain(200);
            var b = drainage.Basis();
            var v100 = b.Points.Single(p => p.Tag == "V-100");
            Assert.That(v100.Route == "open" && v100.TypedRoute);
            Assert.That(v100.Warnings, Has.Some.Contains("open funnel"));
            Assert.That(b.Points.Single(p => p.Tag == "TK-1").Off);
            Assert.That(b.StormM3h, Is.EqualTo(0.9 * 0.200 * b.AreaM2).Within(1e-6));
            Assert.Throws<System.ArgumentException>(() => drainage.SetRoute("V-100", "river"));
            Assert.Throws<System.ArgumentException>(() => drainage.SetRain(-5));
            drainage.SetRoute("V-100", null);
            Assert.That(drainage.Basis().Points.Single(p => p.Tag == "V-100").Route, Is.EqualTo("closed"), "DWSIM's choice back");
        }
    }
}
