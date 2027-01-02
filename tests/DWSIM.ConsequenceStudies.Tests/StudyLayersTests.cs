using System;
using System.Collections.Generic;
using System.Linq;
using DWSIM.ConsequenceStudies.Geometry;
using DWSIM.ConsequenceStudies.Link;
using DWSIM.ConsequenceStudies.Models;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace DWSIM.ConsequenceStudies.Tests
{
    /// <summary>
    /// The study as the layers of DWSIM 3D (a hazard message): objects in mm in the plant's frame, a detector the user
    /// can drag, the wind, and the isosurfaces of a concentration field at its levels.
    /// </summary>
    [TestFixture]
    public class StudyLayersTests
    {
        static Scene3D Scene()
        {
            var scene = new Scene3D { Name = "study" };
            scene.TopLevelSources.Add(new ReleaseSource3D { Id = "s1", Name = "Leak", Position = new Point3D(10, 20, 1.5), ReleaseAzimuthDeg = 90, ReleaseElevationDeg = 0 });
            scene.GasDetectors.Add(new GasDetector3D { Id = "d1", Name = "GD-1", Position = new Point3D(-5, 3, 0.5) });
            scene.DispersionScenarios.Add(new DispersionScenario { DomainSizeM = 100, Meteo = new MeteorologicalConditions { WindSpeed = 5, WindDirectionDeg = 270 } });
            scene.ActiveScenarioIndex = 0;
            return scene;
        }

        [Test]
        public void TheObjectsGoInMillimetresInThePlantsFrame()
        {
            var msg = StudyLayers.Build(Scene());
            var items = (JArray)msg["items"];
            var spray = items.First(i => (string)i["kind"] == "spray");
            Assert.That(spray["at"].Select(v => (double)v), Is.EqualTo(new[] { 10000.0, 20000.0, 1500.0 }));
            // azimuth 90 is east
            Assert.That((double)spray["dir"][0], Is.EqualTo(1.0).Within(1e-9));
            Assert.That((double)spray["dir"][1], Is.EqualTo(0.0).Within(1e-9));

            var det = items.First(i => (string)i["kind"] == "detector");
            Assert.That((string)det["id"], Is.EqualTo(StudyLayers.DetectorPrefix + "d1"));
            Assert.That((bool)det["movable"], Is.True);

            var domain = items.First(i => (string)i["kind"] == "polyline");
            Assert.That(domain["points"].Count(), Is.EqualTo(4));
            Assert.That((double)domain["points"][1][0], Is.EqualTo(100000.0));

            // the wind blows from the west, so it goes east
            Assert.That((double)msg["wind"]["to"][0], Is.EqualTo(1.0).Within(1e-9));
            Assert.That((double)msg["wind"]["speed"], Is.EqualTo(5.0));
            Assert.That(msg["legend"]["add"], Is.Null, "nothing to place unless the window waits for a point");
        }

        [Test]
        public void WaitingForAPointOffersThePointKind()
        {
            var msg = StudyLayers.Build(Scene(), picking: true);
            Assert.That((string)msg["legend"]["add"]["kinds"][0]["key"], Is.EqualTo(StudyLayers.PointKind));
        }

        [Test]
        public void AFieldGivesAnIsosurfaceAtEachVisibleLevel()
        {
            // a ball of concentration around (0, 0, 10 m) on a 40 m grid of 2 m cells
            int n = 20; double half = 20, cell = 2 * half / n;
            var field = new double[n, n, n];
            for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) for (int k = 0; k < n; k++)
            {
                double x = -half + i * cell, y = -half + j * cell, z = k * cell; // the values stand at the nodes of the grid
                field[i, j, k] = Math.Exp(-(x * x + y * y + (z - 10) * (z - 10)) / 50.0);
            }
            var levels = new List<DispersionThreshold>
            {
                new DispersionThreshold { Name = "LFL", ConcentrationValue = 0.5, Visible = true, Color = new Color(255, 255, 0, 0), Opacity = 0.5 },
                new DispersionThreshold { Name = "hidden", ConcentrationValue = 0.1, Visible = false, Color = new Color(255, 0, 0, 255), Opacity = 0.5 },
            };
            var msg = StudyLayers.Build(Scene(), new DispersionFrame { Field = field, Thresholds = levels, DomainHalf = half });
            var meshes = ((JArray)msg["items"]).Where(i => (string)i["kind"] == "mesh").ToList();
            Assert.That(meshes, Has.Count.EqualTo(1), "one mesh for the visible level");
            var v = meshes[0]["vertices"].Select(x => (double)x).ToArray();
            Assert.That(v.Length % 3, Is.EqualTo(0));
            Assert.That(meshes[0]["triangles"].Count(), Is.GreaterThan(0));
            // the level 0.5 of exp(-r^2/50) is a sphere of r = sqrt(50 ln 2) = 5.9 m around (0, 0, 10 m)
            double r = Math.Sqrt(50 * Math.Log(2)) * 1000;
            for (int i = 0; i < v.Length; i += 3)
            {
                double d = Math.Sqrt(v[i] * v[i] + v[i + 1] * v[i + 1] + (v[i + 2] - 10000) * (v[i + 2] - 10000));
                Assert.That(d, Is.EqualTo(r).Within(0.15 * r), "vertex on the sphere");
            }
            Assert.That((string)meshes[0]["color"], Is.EqualTo("#ff0000"));
        }
    }
}
