//    Pressure-flow lines of valves and machines in series, solved at the start of a dynamic step.
//    Copyright 2026 Daniel Wagner Oliveira de Medeiros
//
//    This file is part of DWSIM.
//
//    DWSIM is free software: you can redistribute it and/or modify
//    it under the terms of the GNU General Public License as published by
//    the Free Software Foundation, either version 3 of the License, or
//    (at your option) any later version.
//
//    DWSIM is distributed in the hope that it will be useful,
//    but WITHOUT ANY WARRANTY; without even the implied warranty of
//    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
//    GNU General Public License for more details.
//
//    You should have received a copy of the GNU General Public License
//    along with DWSIM.  If not, see <http://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Linq;
using DWSIM.Interfaces;
using DWSIM.Thermodynamics.Streams;
using DWSIM.UnitOperations.UnitOperations;
using DynEnums = DWSIM.Interfaces.Enums.Dynamics;

namespace DWSIM.Automation.DynamicRunner
{
    /// <summary>
    /// A line of valves and machines in series, with no holdup between them, carries one flow. On a dynamic step each
    /// valve calculates its flow from the pressures of the streams on either side, and a machine that passes the flow
    /// through adds its pressure rise to the pressure of its inlet. When two of these elements share a stream, nothing
    /// else holds the pressure of that stream, so without this solver each valve kept the pressure the stream had at
    /// the start of the run and calculated a flow of its own, and the mass didn't balance along the line.
    /// </summary>
    /// <remarks>
    /// Before the flowsheet is solved on a step, the solver finds the flow that takes the line from the pressure at its
    /// inlet to the pressure at its outlet, and writes that flow and the pressures between the elements to the streams
    /// inside the line. The elements then calculate the same flow on the step. A line ends where a stream isn't between
    /// two of these elements: a boundary stream, or a stream of a vessel, a tank, a pipe or another unit with a holdup.
    /// When the end of a line holds its flow, the solver keeps that flow and finds the pressures instead. A machine
    /// alone between two streams that hold their pressure is a line too, because nothing else gives it a flow.
    /// When a line ends at a vessel, the flow is taken at the pressure the vessel reaches at the end of the step, as a
    /// valve next to a vessel does.
    /// </remarks>
    public static class SeriesLines
    {
        private abstract class Element
        {
            public ISimulationObject Object;
            public MaterialStream Inlet;
            public MaterialStream Outlet;

            /// <summary>Outlet pressure (Pa) when W kg/s pass with the inlet at pin Pa, or NaN when the element can't pass W.</summary>
            public abstract double OutletPressure(double pin, double W);
        }

        private sealed class ValveElement : Element
        {
            public Valve Valve;
            public double Kv;

            public override double OutletPressure(double pin, double W)
            {
                if (!(W > 1.0E-15)) return pin;
                if (!(Kv > 0.0) || !(pin > 0.0)) return double.NaN;
                double pmin = Math.Min(1.0, 1.0E-6 * pin);
                if (Valve.DynamicMassFlow(Inlet, Kv, pin, pmin) < W) return double.NaN;
                // the flow falls as the outlet pressure rises
                double lo = pmin, hi = pin;
                for (int i = 0; i < 200; i++)
                {
                    double mid = 0.5 * (lo + hi);
                    if (Valve.DynamicMassFlow(Inlet, Kv, pin, mid) >= W) lo = mid; else hi = mid;
                    if (hi - lo < Math.Max(1.0E-9 * pin, 1.0E-3)) break;
                }
                return 0.5 * (lo + hi);
            }
        }

        private sealed class CompressorElement : Element
        {
            public Compressor Machine;
            public double Speed, Density, MolarPerMass;

            public override double OutletPressure(double pin, double W)
            {
                return pin + Machine.DynamicPressureRise(W, Density, W * MolarPerMass, Speed);
            }
        }

        private sealed class PumpElement : Element
        {
            public Pump Machine;
            public double Speed, Density;

            public override double OutletPressure(double pin, double W)
            {
                return pin + Machine.DynamicPressureRise(W, Density, Speed);
            }
        }

        /// <summary>
        /// Solves every line of valves and machines in series in the flowsheet for a step of <paramref name="timestep"/>
        /// seconds, and writes the flow and the pressures inside each line to its streams.
        /// </summary>
        public static void Solve(IFlowsheet flowsheet, double timestep)
        {
            foreach (var line in FindLines(flowsheet))
            {
                try { SolveLine(flowsheet, Prepare(line, timestep), timestep); }
                catch (Exception)
                {
                    // the elements still run on the step as they did before this solver existed
                }
            }
        }

        /// <summary>True when <paramref name="obj"/> takes part in a series line: a valve on its flow coefficient, or a machine that passes the flow through.</summary>
        public static bool IsSeriesElement(ISimulationObject obj)
        {
            if (obj == null || obj.GraphicObject == null || !obj.GraphicObject.Active) return false;
            var valve = obj as Valve;
            if (valve != null)
            {
                return valve.CalcMode == Valve.CalculationMode.Kv_General || valve.CalcMode == Valve.CalculationMode.Kv_Gas ||
                       valve.CalcMode == Valve.CalculationMode.Kv_Liquid || valve.CalcMode == Valve.CalculationMode.Kv_Steam;
            }
            var compressor = obj as Compressor;
            if (compressor != null) return compressor.PassesFlowThroughInDynamics;
            var pump = obj as Pump;
            if (pump != null) return pump.PassesFlowThroughInDynamics;
            return false;
        }

        /// <summary>The lines of the flowsheet: each is a list of two or more series elements joined by the streams between them.</summary>
        public static List<List<ISimulationObject>> FindLines(IFlowsheet flowsheet)
        {
            var lines = new List<List<ISimulationObject>>();
            var used = new HashSet<string>();
            foreach (var obj in flowsheet.SimulationObjects.Values)
            {
                if (!IsSeriesElement(obj) || used.Contains(obj.Name)) continue;
                // start at the first element of a line: its inlet isn't a stream inside a line
                var inlet = InletStream(flowsheet, obj);
                if (inlet == null || IsInside(flowsheet, inlet)) continue;
                var line = new List<ISimulationObject> { obj };
                var current = obj;
                while (true)
                {
                    var outlet = OutletStream(flowsheet, current);
                    if (outlet == null || !IsInside(flowsheet, outlet)) break;
                    var next = Downstream(flowsheet, outlet);
                    if (next == null || line.Contains(next)) break;
                    line.Add(next);
                    current = next;
                }
                if (line.Count < 2 && !IsLoneMachine(flowsheet, obj)) continue;
                foreach (var e in line) used.Add(e.Name);
                lines.Add(line);
            }
            return lines;
        }

        /// <summary>
        /// True when <paramref name="obj"/> is a machine that passes the flow through, with streams on both sides that hold
        /// their pressure. Each step it gave its outlet the inlet pressure plus its rise and kept the flow it was given, so
        /// between two vessels the flow stayed at the value of the start of the run and the vessel downstream overwrote the
        /// pressure of the outlet. A valve alone calculates its own flow.
        /// </summary>
        private static bool IsLoneMachine(IFlowsheet flowsheet, ISimulationObject obj)
        {
            if (obj is Valve) return false;
            var inlet = InletStream(flowsheet, obj);
            var outlet = OutletStream(flowsheet, obj);
            return inlet != null && outlet != null && inlet != outlet &&
                   inlet.DynamicsSpec == DynEnums.DynamicsSpecType.Pressure && outlet.DynamicsSpec == DynEnums.DynamicsSpecType.Pressure;
        }

        /// <summary>
        /// True when <paramref name="stream"/> lies inside a line: it leaves one series element and enters another, and it
        /// holds its pressure (a stream that holds its flow already gives the elements around it a common flow).
        /// </summary>
        private static bool IsInside(IFlowsheet flowsheet, MaterialStream stream)
        {
            if (stream.DynamicsSpec != DynEnums.DynamicsSpecType.Pressure) return false;
            var up = Upstream(flowsheet, stream);
            var down = Downstream(flowsheet, stream);
            return up != null && down != null && up != down && IsSeriesElement(up) && IsSeriesElement(down) &&
                   OutletStream(flowsheet, up) == stream && InletStream(flowsheet, down) == stream;
        }

        private static MaterialStream InletStream(IFlowsheet flowsheet, ISimulationObject obj)
        {
            var c = obj.GraphicObject.InputConnectors.Count > 0 ? obj.GraphicObject.InputConnectors[0] : null;
            if (c == null || !c.IsAttached || c.AttachedConnector == null) return null;
            ISimulationObject s;
            return flowsheet.SimulationObjects.TryGetValue(c.AttachedConnector.AttachedFrom.Name, out s) ? s as MaterialStream : null;
        }

        private static MaterialStream OutletStream(IFlowsheet flowsheet, ISimulationObject obj)
        {
            var c = obj.GraphicObject.OutputConnectors.Count > 0 ? obj.GraphicObject.OutputConnectors[0] : null;
            if (c == null || !c.IsAttached || c.AttachedConnector == null) return null;
            ISimulationObject s;
            return flowsheet.SimulationObjects.TryGetValue(c.AttachedConnector.AttachedTo.Name, out s) ? s as MaterialStream : null;
        }

        private static ISimulationObject Upstream(IFlowsheet flowsheet, MaterialStream stream)
        {
            var c = stream.GraphicObject.InputConnectors.FirstOrDefault(x => x.IsAttached && x.AttachedConnector != null);
            if (c == null) return null;
            ISimulationObject o;
            return flowsheet.SimulationObjects.TryGetValue(c.AttachedConnector.AttachedFrom.Name, out o) ? o : null;
        }

        private static ISimulationObject Downstream(IFlowsheet flowsheet, MaterialStream stream)
        {
            var c = stream.GraphicObject.OutputConnectors.FirstOrDefault(x => x.IsAttached && x.AttachedConnector != null);
            if (c == null) return null;
            ISimulationObject o;
            return flowsheet.SimulationObjects.TryGetValue(c.AttachedConnector.AttachedTo.Name, out o) ? o : null;
        }

        private static List<Element> Prepare(List<ISimulationObject> line, double timestep)
        {
            var elements = new List<Element>();
            foreach (var obj in line)
            {
                var fs = obj.GetFlowsheet();
                var inlet = InletStream(fs, obj);
                var outlet = OutletStream(fs, obj);
                Element e;
                var valve = obj as Valve;
                var compressor = obj as Compressor;
                if (valve != null)
                {
                    e = new ValveElement { Valve = valve, Kv = valve.GetEffectiveKv() };
                }
                else if (compressor != null)
                {
                    var mw = inlet.Phases[0].Properties.molecularWeight.GetValueOrDefault();
                    e = new CompressorElement
                    {
                        Machine = compressor,
                        Speed = compressor.DynamicSpeedAfterStep(timestep),
                        Density = compressor.DynamicInletDensity(),
                        MolarPerMass = mw > 0.0 ? 1000.0 / mw : 0.0
                    };
                }
                else
                {
                    var pump = (Pump)obj;
                    e = new PumpElement { Machine = pump, Speed = pump.DynamicSpeedAfterStep(timestep), Density = pump.DynamicInletDensity() };
                }
                e.Object = obj;
                e.Inlet = inlet;
                e.Outlet = outlet;
                elements.Add(e);
            }
            return elements;
        }

        /// <summary>The pressures at the outlets of the elements when W kg/s pass with the line inlet at p0 Pa; null when an element can't pass W.</summary>
        private static double[] March(List<Element> line, double p0, double W)
        {
            var p = new double[line.Count];
            double pin = p0;
            for (int i = 0; i < line.Count; i++)
            {
                double pout = line[i].OutletPressure(pin, W);
                if (double.IsNaN(pout) || double.IsInfinity(pout) || pout <= 0.0) return null;
                p[i] = pout;
                pin = pout;
            }
            return p;
        }

        private static void SolveLine(IFlowsheet flowsheet, List<Element> line, double timestep)
        {
            var first = line[0].Inlet;
            var last = line[line.Count - 1].Outlet;

            bool inletHoldsFlow = first.DynamicsSpec == DynEnums.DynamicsSpecType.Flow;
            bool outletHoldsFlow = last.DynamicsSpec == DynEnums.DynamicsSpecType.Flow;

            if (inletHoldsFlow && outletHoldsFlow) return;

            // at a vessel the line starts or ends at the pressure of the vessel: a machine writes its own outlet pressure
            // to the stream it shares with the vessel downstream, after the vessel has written its pressure there
            var upVessel = Upstream(flowsheet, first) as Vessel;
            var downVessel = Downstream(flowsheet, last) as Vessel;
            double p0 = VesselPressure(upVessel, first);
            double pn = VesselPressure(downVessel, last);
            double W;
            double[] p;

            if (inletHoldsFlow || outletHoldsFlow)
            {
                // the flow is held at one end: the pressures follow from it
                W = Math.Max((inletHoldsFlow ? first : last).GetMassFlow(), 0.0);
                if (inletHoldsFlow)
                {
                    // the inlet pressure that brings the line to the pressure held at its outlet
                    double guess = p0 > 0.0 ? p0 : pn;
                    Func<double, double> h = x =>
                    {
                        var q = March(line, x, W);
                        return q == null ? double.NegativeInfinity : q[q.Length - 1] - pn;
                    };
                    double root;
                    if (!Bracket(h, guess, true, out root)) return;
                    p0 = root;
                    first.SetPressure(p0);
                }
                p = March(line, p0, W);
                if (p == null) return;
            }
            else
            {
                if (!(p0 > 0.0) || !(pn > 0.0)) return;
                double guess = Math.Max(line[0].Outlet.GetMassFlow(), 1.0E-6);
                bool lone = line.Count == 1;
                double root;
                bool found = FlowBetween(line, p0, pn, 0.0, 0.0, guess, out root);
                W = found ? root : 0.0;
                double pIn = p0;

                // a vessel at either end moves its pressure with the mass that the line takes from it or gives to it over
                // the step. The flow sees a part theta of that response, theta = 1 - 1 / k, where k is how far the flow
                // moves the vessel pressures against how strongly the flow follows them, as for a valve next to a vessel.
                // A machine whose map ends before the pressures meet doesn't limit the flow, and then the vessels do
                var up = Vessel.EndOfStepPressure(upVessel, first, timestep);
                var down = Vessel.EndOfStepPressure(downVessel, last, timestep);
                bool coupled = false;
                if (up.Response > 0.0 || down.Response > 0.0)
                {
                    double fullIn = up.Response > 0.0 ? up.Hold : p0, fullOut = down.Response > 0.0 ? down.Hold : pn;
                    double W0 = 0.0;
                    double theta = 1.0;
                    bool atFull = found && fullIn > 0.0 && fullOut > 0.0 && FlowBetween(line, fullIn, fullOut, 0.0, 0.0, Math.Max(W, 1.0E-6), out W0);
                    if (atFull && W0 > 0.0)
                    {
                        double dP = 0.001 * Math.Max(Math.Abs(fullIn - fullOut), 1.0);
                        double wUp, wDn;
                        double sUp = FlowBetween(line, fullIn - dP, fullOut, 0.0, 0.0, W0, out wUp) ? Math.Max(W0 - wUp, 0.0) / dP : 0.0;
                        double sDn = FlowBetween(line, fullIn, fullOut + dP, 0.0, 0.0, W0, out wDn) ? Math.Max(W0 - wDn, 0.0) / dP : 0.0;
                        double stiffness = up.Response * sUp + down.Response * sDn;
                        theta = stiffness > 1.0 ? 1.0 - 1.0 / stiffness : 0.0;
                    }
                    else if (atFull && W > 0.0)
                        // nothing would flow at the pressures the vessels reach without the line, while something flows at
                        // the pressures of the start of the step: the step at those pressures doesn't overshoot
                        theta = 0.0;
                    if (theta > 0.0)
                    {
                        double hIn = p0 + theta * (fullIn - p0), hOut = pn + theta * (fullOut - pn);
                        double rIn = theta * up.Response, rOut = theta * down.Response;
                        double w;
                        if (FlowBetween(line, hIn, hOut, rIn, rOut, Math.Max(found ? W : guess, 1.0E-6), out w))
                        {
                            W = w;
                            pIn = hIn - rIn * W;
                            coupled = true;
                            found = true;
                        }
                    }
                }
                if (!found)
                {
                    // a machine alone that can't reach the outlet pressure passes nothing; one whose map ends before the
                    // pressures meet, with nothing to limit the flow, keeps the flow it has
                    var q = March(line, p0, 1.0E-9);
                    if (lone && q != null && q[q.Length - 1] >= pn) return;
                    W = 0.0;
                }
                if (!coupled) pIn = p0;
                p = W > 0.0 ? March(line, pIn, W) : null;
                if (p == null)
                {
                    // nothing flows forward: the line stands at the pressure of its inlet up to the first element that
                    // can't pass anything, and the streams inside it carry no flow
                    W = 0.0;
                    p = new double[line.Count];
                    for (int i = 0; i < line.Count; i++) p[i] = p0;
                }
            }

            // a machine at either end of the line reads its flow from the stream it shares with the end
            first.SetMassFlow(W);
            last.SetMassFlow(W);
            for (int i = 0; i < line.Count - 1; i++)
            {
                var s = line[i].Outlet;
                s.SetPressure(p[i]);
                s.SetMassFlow(W);
            }
        }

        /// <summary>The pressure (Pa) of the content of <paramref name="drum"/>, or of <paramref name="stream"/> when there isn't a vessel with content.</summary>
        private static double VesselPressure(Vessel drum, MaterialStream stream)
        {
            double p = drum?.AccumulationStream?.GetPressure() ?? 0.0;
            return p > 0.0 && !double.IsNaN(p) && !double.IsInfinity(p) ? p : stream.GetPressure();
        }

        /// <summary>
        /// The flow (kg/s) that takes the line from an inlet at <paramref name="hIn"/> - <paramref name="rIn"/> W to an outlet
        /// at <paramref name="hOut"/> + <paramref name="rOut"/> W, in Pa. False when the search doesn't find it.
        /// </summary>
        private static bool FlowBetween(List<Element> line, double hIn, double hOut, double rIn, double rOut, double guess, out double W)
        {
            Func<double, double> g = x =>
            {
                double pin = hIn - rIn * x;
                if (!(pin > 0.0)) return double.NegativeInfinity;
                var q = March(line, pin, x);
                return q == null ? double.NegativeInfinity : q[q.Length - 1] - (hOut + rOut * x);
            };
            return Bracket(g, guess, false, out W);
        }

        /// <summary>
        /// Root of <paramref name="f"/> on positive arguments, searched from <paramref name="guess"/>. The function rises
        /// with its argument when <paramref name="increasing"/> is true and falls otherwise. Negative infinity marks an
        /// argument where the line can't carry the flow: a flow that is too high, or an inlet pressure that is too low.
        /// False when the search doesn't find a sign change.
        /// </summary>
        private static bool Bracket(Func<double, double> f, double guess, bool increasing, out double root)
        {
            root = double.NaN;
            // F rises with x in both cases; an argument the line can't carry gives -inf when it is too low and +inf
            // when it is too high
            Func<double, double> F = x => increasing ? f(x) : -f(x);
            double a = guess, b = guess;
            double fa = F(a), fb = fa;
            if (fa == 0.0) { root = a; return true; }
            int n = 0;
            if (fa < 0.0)
            {
                do { a = b; fa = fb; b = 2.0 * b; fb = F(b); n++; } while (fb < 0.0 && n < 80);
                if (fb < 0.0) return false;
            }
            else
            {
                do { b = a; fb = fa; a = 0.5 * a; fa = F(a); n++; } while (fa > 0.0 && n < 80);
                if (fa > 0.0) return false;
            }
            // F(a) <= 0 <= F(b): regula falsi kept off the ends of the bracket, and bisection when an end is infinite
            for (int i = 0; i < 200; i++)
            {
                double m;
                if (double.IsInfinity(fa) || double.IsInfinity(fb))
                    m = 0.5 * (a + b);
                else
                {
                    m = a - fa * (b - a) / (fb - fa);
                    double lo = a + 0.05 * (b - a), hi = b - 0.05 * (b - a);
                    if (double.IsNaN(m) || m < lo || m > hi) m = 0.5 * (a + b);
                }
                double fm = F(m);
                // converged when the pressure at the end of the line is within a millipascal, or the bracket closed
                if (Math.Abs(fm) < 1.0E-3 || b - a < 1.0E-10 * b) { root = m; return true; }
                if (fm < 0.0) { a = m; fa = fm; } else { b = m; fb = fm; }
            }
            root = 0.5 * (a + b);
            return true;
        }
    }
}
