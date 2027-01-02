using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DWSIM.Interfaces;
using DWSIM.Localization;
using DWSIM.Thermodynamics.Exergy;
using SkiaSharp;

namespace DWSIM.Reports.Sections
{
    /// <summary>
    /// The exergy analysis of the flowsheet: exergy of the streams, exergy balance, losses and
    /// efficiencies of the unit operations, calculated again from the study that the flowsheet keeps.
    /// </summary>
    public sealed class ExergySection : IReportSection
    {
        public const string SectionId = "exergy";

        public string Id => SectionId;
        public string DisplayName => "Exergy Analysis";
        public string Description => "The exergy of the streams and the exergy balance, losses and efficiencies of the unit operations.";

        public bool IsAvailable(IFlowsheet flowsheet) => ExergyStudy.Load(flowsheet) != null;

        public ReportSectionEntry CreateDefaultEntry(IFlowsheet flowsheet) => new ReportSectionEntry { Landscape = true };

        public ReportSectionSchema Describe(IFlowsheet flowsheet)
        {
            var schema = new ReportSectionSchema();
            schema.Options.Add(new ReportOptionInfo("Streams", L10n.T("Exergy of the streams"), ReportOptionKind.Flag, "True"));
            schema.Options.Add(new ReportOptionInfo("Units", L10n.T("Exergy balance of the unit operations"), ReportOptionKind.Flag, "True"));
            schema.Options.Add(new ReportOptionInfo("Chart", L10n.T("Chart of the exergy losses"), ReportOptionKind.Flag, "True"));
            schema.Options.Add(new ReportOptionInfo("Warnings", L10n.T("Warnings of the analysis"), ReportOptionKind.Flag, "True"));
            return schema;
        }

        static string TableName(ElementExergyTableSource source)
        {
            switch (source)
            {
                case ElementExergyTableSource.Kotas1995: return "Kotas (1995), Table A.2";
                case ElementExergyTableSource.Szargut1989: return "Szargut (1989)";
                default: return "Rivero and Garfias (2006), Table 3";
            }
        }

        /// <summary>The height of the losses chart divided by its width.</summary>
        public const double ChartAspect = 0.45;

        /// <summary>
        /// The chart of the exergy losses of the report: the internal loss (irreversibility) and the external loss (waste
        /// streams) of the units that lose the most, in kW.
        /// </summary>
        /// <param name="r">The exergy balance.</param>
        /// <param name="culture">The culture of the numbers.</param>
        /// <param name="count">How many units the chart shows, the largest losses first.</param>
        public static Chart LossesChart(ExergyBalanceResult r, CultureInfo culture, int count = 12)
        {
            var units = r.Units.OrderByDescending(x => x.Irreversibility + x.ExternalLoss).Take(Math.Max(1, count)).ToList();
            var chart = new Chart { Kind = ChartKind.Bar, Title = ReportL10n.T("Exergy losses by unit operation"), YTitle = "kW", Culture = culture ?? CultureInfo.CurrentCulture };
            chart.Categories.AddRange(units.Select(x => x.Tag));
            chart.Add(ReportL10n.T("Internal (irreversibility)"), null, units.Select(x => x.Irreversibility));
            chart.Add(ReportL10n.T("External (waste streams)"), null, units.Select(x => x.ExternalLoss));
            return chart;
        }

        /// <summary>
        /// The losses chart as a PNG on white, drawn as the report draws it on a page <paramref name="width"/> points
        /// wide and scaled by <paramref name="scale"/>; null when the chart doesn't have any data.
        /// </summary>
        public static byte[] LossesPng(ExergyBalanceResult r, CultureInfo culture, int count = 12, float width = 760f, float scale = 2f)
        {
            var chart = LossesChart(r, culture, count);
            if (!chart.HasData) return null;
            var height = (float)(width * ChartAspect);
            var info = new SKImageInfo((int)Math.Ceiling(width * scale), (int)Math.Ceiling(height * scale));
            using (var surface = SKSurface.Create(info))
            {
                if (surface == null) return null;
                surface.Canvas.Clear(SKColors.White);
                surface.Canvas.Scale(scale);
                chart.Draw(surface.Canvas, width, height);
                using (var image = surface.Snapshot())
                using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
                    return data.ToArray();
            }
        }

        public void Build(ReportContext context, ReportSectionEntry entry, ReportDocument document)
        {
            var study = ExergyStudy.Load(context.Flowsheet);
            if (study == null)
            {
                document.Paragraph(ReportL10n.T("The flowsheet does not have an exergy analysis."), true);
                return;
            }

            ExergyBalanceResult r;
            try { r = ExergyBalanceCalculator.Calculate(context.Flowsheet, study); }
            catch (Exception ex)
            {
                document.Paragraph(ReportL10n.T("The exergy analysis could not be calculated: {0}", ex.Message), true);
                return;
            }

            var env = study.Environment;
            document.Paragraph(ReportL10n.T("Reference environment: T0 = {0} K, P0 = {1} kPa. Standard chemical exergy of the elements: {2}.",
                context.Format(env.Temperature), context.Format(env.Pressure / 1000.0), TableName(env.ElementTable)));
            document.Paragraph(study.Zone.Count == 0
                ? ReportL10n.T("The analysis covers the whole flowsheet.")
                : ReportL10n.T("The analysis covers a zone of {0} unit operations.", study.Zone.Count));

            if (entry.Flag("Streams", true))
            {
                document.Heading(ReportL10n.T("Exergy of the Material Streams"), 2);
                var t = new Table { Small = true }
                    .Column(ReportL10n.T("Stream"), 1.6)
                    .Column(ReportL10n.T("Mass flow (kg/s)"), 1.1, CellAlign.Right)
                    .Column(ReportL10n.T("Thermal (kW)"), 1.1, CellAlign.Right)
                    .Column(ReportL10n.T("Mechanical (kW)"), 1.1, CellAlign.Right)
                    .Column(ReportL10n.T("Chemical (kW)"), 1.1, CellAlign.Right)
                    .Column(ReportL10n.T("Total (kW)"), 1.1, CellAlign.Right);
                foreach (var se in r.MaterialStreams.Values.Where(v => v != null).OrderBy(v => v.StreamTag, SectionTools.NaturalOrder))
                    t.Row(se.StreamTag, context.Number(se.MassFlow), context.Number(se.ThermalRate), context.Number(se.MechanicalRate),
                          context.Number(se.ChemicalIncluded ? se.ChemicalRate : double.NaN), context.Number(se.TotalRate));
                document.Table(t);

                if (r.EnergyStreams.Count > 0)
                {
                    document.Heading(ReportL10n.T("Exergy of the Energy Streams"), 2);
                    var e = new Table { Small = true }
                        .Column(ReportL10n.T("Stream"), 1.6)
                        .Column(ReportL10n.T("Carries"), 1.0)
                        .Column(ReportL10n.T("Energy (kW)"), 1.1, CellAlign.Right)
                        .Column(ReportL10n.T("Temperature (K)"), 1.1, CellAlign.Right)
                        .Column(ReportL10n.T("Exergy (kW)"), 1.1, CellAlign.Right);
                    foreach (var ee in r.EnergyStreams.Values.OrderBy(v => v.StreamTag, SectionTools.NaturalOrder))
                        e.Row(ee.StreamTag, ee.Kind == EnergyStreamKind.Work ? ReportL10n.T("Work") : ReportL10n.T("Heat"),
                              context.Number(ee.Duty), context.Number(ee.Temperature), context.Number(ee.Rate));
                    document.Table(e);
                }
            }

            if (entry.Flag("Units", true))
            {
                document.Heading(ReportL10n.T("Exergy Balance of the Unit Operations"), 2);
                var u = new Table { Small = true }
                    .Column(ReportL10n.T("Unit operation"), 1.6)
                    .Column(ReportL10n.T("Input (kW)"), 1.0, CellAlign.Right)
                    .Column(ReportL10n.T("Useful output (kW)"), 1.0, CellAlign.Right)
                    .Column(ReportL10n.T("External loss (kW)"), 1.0, CellAlign.Right)
                    .Column(ReportL10n.T("Irreversibility (kW)"), 1.0, CellAlign.Right)
                    .Column(ReportL10n.T("Efficiency defect"), 0.9, CellAlign.Right)
                    .Column(ReportL10n.T("Simple efficiency"), 0.9, CellAlign.Right)
                    .Column(ReportL10n.T("Rational efficiency"), 0.9, CellAlign.Right);
                foreach (var b in r.Units.OrderByDescending(x => x.Irreversibility))
                    u.Row(b.Tag, context.Number(b.InputRate), context.Number(b.UsefulOutputRate), context.Number(b.ExternalLoss), context.Number(b.Irreversibility),
                          context.Number(b.EfficiencyDefect), context.Number(b.SimpleEfficiency), context.Number(b.RationalEfficiency));
                var z = r.Zone;
                u.Row(new Cell(ReportL10n.T("Zone"), null, true), context.Number(z.InputRate), context.Number(z.UsefulOutputRate), context.Number(z.ExternalLoss),
                      context.Number(z.Irreversibility), new Cell(""), context.Number(z.SimpleEfficiency), new Cell(""));
                document.Table(u);
                document.Paragraph(ReportL10n.T("The efficiency defect is the fraction of the exergy input of the zone that the unit destroys. The rational efficiency compares the desired exergy effect of the unit with the exergy it uses; units without a desired effect, such as mixers and reactors, leave it blank."), true);
            }

            if (entry.Flag("Chart", true) && r.Units.Count > 0)
            {
                var chart = LossesChart(r, context.Culture);
                if (chart.HasData) document.Chart(chart, ChartAspect, 0.9);
            }

            if (entry.Flag("Warnings", true) && r.Warnings.Count > 0)
            {
                document.Heading(ReportL10n.T("Warnings"), 2);
                foreach (var w in r.Warnings.Distinct()) document.Paragraph(w, true);
            }
        }
    }
}
