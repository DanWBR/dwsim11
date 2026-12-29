Imports DWSIM.Interfaces.Enums
Imports DWSIM.Thermodynamics.Streams
Imports DWSIM.UnitOperations.UnitOperations.Auxiliary.Pipe

Namespace UnitOperations

    ''' <summary>
    ''' Dynamic mode of a pipe segment that carries gas, or gas and liquid. Each cell stores the mass that its volume holds
    ''' at its pressure, and the flow between two cells is the one whose pressure drop is the difference of their pressures.
    ''' In a short line the pressures of the cells even out within a millisecond, far below the step of a process
    ''' simulation, so the pressures and flows of the whole line, together with the valves next to it, are solved at the end of the
    ''' step (implicit Euler), which is stable at any step.
    ''' </summary>
    Partial Public Class Pipe

        ''' <summary>
        ''' What an end of the line does with the flow. The flow is fixed, or it follows the pressure P of the end through
        ''' a valve, or the end faces a pressure Hold + Response x flow.
        ''' </summary>
        Private Class LineEnd
            Public Fixed As Boolean
            Public Flow As Double
            Public Valve As Func(Of Double, Double)
            Public Hold As Double
            Public Response As Double
        End Class

        ''' <summary>Pressures of the cells (Pa) and flows through their faces (kg/s, positive downstream).</summary>
        Private Class LineSolution
            Public P As Double()
            Public W As Double()
            Public InletPressure As Double
            Public OutletPressure As Double
        End Class

        'how many gas lines in series look at the response of the next one
        Private Const MaximumLinesInSeries As Integer = 4

        ''' <summary>Specific volume (m3/kg) of a cell at its pressure: the part of the liquid and solid and the part of the vapour.</summary>
        Private Shared Function CellSpecificVolume(cell As MaterialStream) As (Dense As Double, Vapour As Double)
            Dim v = 1.0 / cell.Phases(0).Properties.density.GetValueOrDefault
            Dim wv = cell.Phases(2).Properties.massfraction.GetValueOrDefault
            Dim rv = cell.Phases(2).Properties.density.GetValueOrDefault
            Dim vv = 0.0
            If wv > 0.0 AndAlso rv > 0.0 Then vv = Math.Min(wv / rv, v)
            Return (v - vv, vv)
        End Function

        ''' <summary>
        ''' Solves the mass balances of the cells over dt with the pressure drops between them. Newton's method on the
        ''' pressures: each flow is written as a linear function of the two pressures around it, so the system is tridiagonal.
        ''' </summary>
        ''' <param name="mass">Mass in each cell at the start of the step (kg).</param>
        ''' <param name="cells">State of each cell (phases and pressure) that the densities and pressure drops are taken from.</param>
        Private Function SolveGasLine(segs As List(Of PipeSection), cells As List(Of MaterialStream), mass As Double(), fpp As FlowPackages.FPBaseClass,
                                      inlet As LineEnd, outlet As LineEnd, dt As Double, guess As LineSolution) As LineSolution

            Dim n = segs.Count - 1
            Dim P(n), P0(n), vd(n), vv(n), vol(n), K(n), S(n) As Double
            Dim W(n + 1) As Double

            Dim scale = Math.Max(Math.Abs(inlet.Flow), Math.Abs(outlet.Flow))
            For i = 0 To n
                Dim v = CellSpecificVolume(cells(i))
                P0(i) = cells(i).GetPressure()
                vd(i) = v.Dense : vv(i) = v.Vapour
                vol(i) = CellVolume(segs(i))
                P(i) = If(guess Is Nothing, P0(i), guess.P(i))
            Next
            For f = 0 To n + 1
                W(f) = If(guess Is Nothing, inlet.Flow, guess.W(f))
                scale = Math.Max(scale, Math.Abs(W(f)))
            Next
            If Not scale > 0.0 Then scale = 0.001 * mass.Sum()
            Dim small = 1.0E-4 * scale

            'an end that would run backwards is shut: the blocks around a line don't take a reverse flow
            Dim shutIn = False, shutOut = False

            'face f lies between cells f - 1 and f: half of the drop of each of them
            Dim halfK = Function(f As Integer) If(f > 0, 0.5 * K(f - 1), 0.0) + If(f <= n, 0.5 * K(f), 0.0)
            Dim halfS = Function(f As Integer) If(f > 0, 0.5 * S(f - 1), 0.0) + If(f <= n, 0.5 * S(f), 0.0)

            For attempt = 1 To 3

                For iter = 1 To 80

                    For i = 0 To n
                        'drop = S + K W |W|, at the flow through the middle of the cell; the vapour density follows the pressure
                        Dim Wm = Math.Max(Math.Abs(0.5 * (W(i) + W(i + 1))), 0.01 * scale)
                        Dim d = CellPressureDrop(segs(i), cells(i), fpp, Wm)
                        Dim expansion = (vd(i) + vv(i) * P0(i) / P(i)) / (vd(i) + vv(i))
                        K(i) = Math.Max(Math.Abs(d.Friction) / Wm ^ 2 * expansion, 1.0E-6 / scale ^ 2)
                        S(i) = d.Hydrostatic / expansion
                    Next

                    'every flow as W = A + Bup x P(f - 1) - Bdn x P(f)
                    Dim A(n + 1), B(n + 1) As Double
                    For f = 1 To n
                        B(f) = 1.0 / (2.0 * halfK(f) * Math.Max(Math.Abs(W(f)), small))
                        A(f) = W(f) - B(f) * (halfS(f) + halfK(f) * W(f) * Math.Abs(W(f)))
                    Next

                    Dim ends = Sub(f As Integer, side As LineEnd, closed As Boolean, sign As Double, Pc As Double)
                                   'sign = 1 at the inlet, where the flow falls as the cell pressure rises, and -1 at the outlet
                                   Dim ks = halfK(f), st = halfS(f), Wa = Math.Abs(W(f))
                                   If closed Then
                                       A(f) = 0.0 : B(f) = 0.0
                                   ElseIf side.Fixed Then
                                       A(f) = side.Flow : B(f) = 0.0
                                   ElseIf side.Valve IsNot Nothing Then
                                       Dim Pf = Math.Max(Pc + sign * (st + ks * W(f) * Wa), 0.5 * MinimumLinePressure)
                                       Dim h = 1.0E-4 * Pf
                                       Dim f0 = side.Valve(Pf), f1 = side.Valve(Pf + h)
                                       Dim slope = Math.Abs(f1 - f0) / h
                                       'W = f0 - sign x slope x (Pface - Pf), Pface = Pc + sign x (S + 2 K |W*| W - K |W*| W*)
                                       Dim den = 1.0 + slope * 2.0 * ks * Wa
                                       B(f) = slope / den
                                       A(f) = (f0 - sign * slope * (sign * (st - ks * W(f) * Wa) - Pf)) / den
                                   Else
                                       Dim g = 1.0 / (side.Response + 2.0 * ks * Math.Max(Wa, small))
                                       B(f) = g
                                       A(f) = W(f) - g * (st + side.Response * W(f) + ks * W(f) * Wa - sign * side.Hold)
                                   End If
                               End Sub
                    ends(0, inlet, shutIn, 1.0, P(0))
                    ends(n + 1, outlet, shutOut, -1.0, P(n))

                    'Thomas algorithm
                    Dim cu(n), rh(n), X(n) As Double
                    For i = 0 To n
                        Dim v = vd(i) + vv(i) * P0(i) / P(i)
                        Dim held = vol(i) / v
                        Dim slope = vol(i) * vv(i) * P0(i) / P(i) ^ 2 / v ^ 2
                        'a cell without vapour gives a little all the same, or the balance has no solution
                        slope = Math.Max(slope, 1.0E-4 * held / P(i))
                        Dim lower = If(i > 0, -dt * B(i), 0.0)
                        Dim upper = If(i < n, -dt * B(i + 1), 0.0)
                        Dim diag = slope + dt * (B(i) + B(i + 1))
                        Dim rhs = mass(i) - held + slope * P(i) + dt * (A(i) - A(i + 1))
                        If i > 0 Then
                            diag -= lower * cu(i - 1)
                            rhs -= lower * rh(i - 1)
                        End If
                        cu(i) = upper / diag
                        rh(i) = rhs / diag
                    Next
                    For i = n To 0 Step -1
                        X(i) = rh(i) - If(i < n, cu(i) * X(i + 1), 0.0)
                    Next

                    Dim change = 0.0
                    For i = 0 To n
                        Dim target = Math.Min(Math.Max(X(i), 0.4 * P(i)), 2.5 * P(i))
                        If iter > 25 Then target = 0.5 * (target + P(i))
                        target = Math.Max(target, MinimumLinePressure)
                        change = Math.Max(change, Math.Abs(target - P(i)) / P(i))
                        P(i) = target
                    Next
                    For f = 0 To n + 1
                        Dim Wn = A(f)
                        If f > 0 Then Wn += B(f) * P(f - 1)
                        If f <= n Then Wn -= B(f) * P(f)
                        change = Math.Max(change, 0.01 * Math.Abs(Wn - W(f)) / scale)
                        W(f) = Wn
                    Next

                    If change < 1.0E-7 Then Exit For

                Next

                Dim again = False
                If Not shutIn AndAlso W(0) < 0.0 Then shutIn = True : W(0) = 0.0 : again = True
                If Not shutOut AndAlso W(n + 1) < 0.0 Then shutOut = True : W(n + 1) = 0.0 : again = True
                If Not again Then Exit For

            Next

            Return New LineSolution With {
                .P = P, .W = W,
                .InletPressure = P(0) + halfS(0) + halfK(0) * W(0) * Math.Abs(W(0)),
                .OutletPressure = P(n) - halfS(n + 1) - halfK(n + 1) * W(n + 1) * Math.Abs(W(n + 1))}

        End Function

        ''' <summary>What the inlet stream of the line does with the flow.</summary>
        Private Function DescribeInlet(ims As MaterialStream, timestep As Double) As LineEnd

            Dim W = ims.GetMassFlow()
            If Double.IsNaN(W) OrElse W < 0.0 Then W = 0.0

            If Not FlowComesFromUpstream(ims) Then
                Dim vessel = VesselEnd(ims, False, timestep)
                Return New LineEnd With {.Flow = W, .Hold = vessel.Hold, .Response = vessel.Response}
            End If

            Dim valve = TryCast(ConnectedObject(ims, False), Valve)
            Dim source = valve?.GetInletMaterialStream(0)
            If ims.DynamicsSpec = Dynamics.DynamicsSpecType.Pressure AndAlso source IsNot Nothing AndAlso source.DynamicsSpec = Dynamics.DynamicsSpecType.Pressure Then
                Dim ps = source.GetPressure()
                Return New LineEnd With {.Flow = W, .Valve = Function(p) If(p < ps, valve.CalculateDynamicMassFlow(ps, p), 0.0)}
            End If

            Return New LineEnd With {.Fixed = True, .Flow = W}

        End Function

        ''' <summary>What the outlet stream of the line does with the flow. A gas line downstream answers with the pressure that it would reach.</summary>
        Private Function DescribeOutlet(oms As MaterialStream, timestep As Double, depth As Integer) As LineEnd

            Dim W = oms.GetMassFlow()
            If Double.IsNaN(W) OrElse W < 0.0 Then W = 0.0

            Dim drawn = FlowDrawnDownstream(oms)
            If drawn >= 0.0 AndAlso Not TypeOf ConnectedObject(oms, True) Is Pipe Then Return New LineEnd With {.Fixed = True, .Flow = drawn}

            Dim target = ConnectedObject(oms, True)

            If TypeOf target Is Valve Then
                Dim valve = DirectCast(target, Valve)
                Dim vout = valve.GetOutletMaterialStream(0)
                If vout IsNot Nothing Then
                    Dim p2 = vout.GetPressure()
                    Dim kv = valve.GetEffectiveKv()
                    Dim pref = oms.GetPressure()
                    Return New LineEnd With {.Flow = W, .Valve = Function(p) If(p > p2 AndAlso kv > 0.0, valve.DynamicMassFlow(oms, kv, p, p2, pref), 0.0)}
                End If
            ElseIf TypeOf target Is Pipe AndAlso depth < MaximumLinesInSeries Then
                Dim nextPipe = DirectCast(target, Pipe)
                Dim wa = Math.Max(W, 1.0E-6)
                Dim pa = nextPipe.PredictInletPressure(wa, timestep, depth + 1)
                If pa > 0.0 Then
                    Dim pb = nextPipe.PredictInletPressure(1.01 * wa, timestep, depth + 1)
                    Dim response = Math.Max((pb - pa) / (0.01 * wa), 0.0)
                    Return New LineEnd With {.Flow = W, .Hold = pa - response * wa, .Response = response}
                End If
            End If

            Dim vesselOut = VesselEnd(oms, True, timestep)
            Return New LineEnd With {.Flow = W, .Hold = vesselOut.Hold, .Response = vesselOut.Response}

        End Function

        ''' <summary>
        ''' The pressure that an end of the line faces: the pressure of the stream, or, when the stream comes from or goes to a
        ''' vessel, the pressure that the vessel reaches at the end of the step with the flow of the line (see
        ''' <see cref="Vessel.EndOfStepPressure"/>). Without it the line saw the vessel at a pressure that held for the whole
        ''' step, and a line larger than the vessel took in one step more than the vessel had, so the two swung between full
        ''' and empty.
        ''' </summary>
        Private Function VesselEnd(stream As MaterialStream, downstream As Boolean, timestep As Double) As (Hold As Double, Response As Double)
            Dim vessel = TryCast(ConnectedObject(stream, downstream), Vessel)
            If vessel Is Nothing Then Return (stream.GetPressure(), 0.0)
            Return Vessel.EndOfStepPressure(vessel, stream, timestep)
        End Function

        ''' <summary>The inlet pressure (Pa) that a gas line reaches if W comes in during the step, or -1 when it has no content yet or runs as a liquid line.</summary>
        Private Function PredictInletPressure(W As Double, timestep As Double, depth As Integer) As Double
            Dim ims = GetInletMaterialStream(0), oms = GetOutletMaterialStream(0)
            Dim segs = DynamicCells()
            If oms Is Nothing OrElse AccumulationStreams.Count <> segs.Count OrElse RunsAsLiquidLine(ims) Then Return -1.0
            For Each cell In AccumulationStreams
                cell.SetFlowsheet(FlowSheet)
            Next
            Return SolveGasLine(segs, AccumulationStreams, AccumulationStreams.Select(Function(c) c.GetMassFlow()).ToArray(), CreateSelectedFlowPackage(),
                                New LineEnd With {.Fixed = True, .Flow = W}, DescribeOutlet(oms, timestep, depth), timestep, Nothing).InletPressure
        End Function

        ''' <summary>One integration step of a line that carries gas (see the summary of this file).</summary>
        Private Sub RunGasLine(ims As MaterialStream, oms As MaterialStream, es As Streams.EnergyStream, segs As List(Of PipeSection), timestep As Double, substeps As Integer)

            Dim fpp = CreateSelectedFlowPackage()
            Dim n = segs.Count - 1
            Dim dt = timestep / substeps

            Dim inlet = DescribeInlet(ims, timestep)
            Dim solution As LineSolution = Nothing
            Dim taken = 0.0, sent = 0.0
            Dim results(n) As PipeResults

            For s = 1 To substeps

                Dim start = AccumulationStreams
                Dim mass = start.Select(Function(c) c.GetMassFlow()).ToArray()
                Dim state = start
                Dim outlet = DescribeOutlet(oms, timestep, 0)

                'the densities and the enthalpies move with the solution: repeated until the cells hold what they are given
                For pass = 1 To 8

                    solution = SolveGasLine(segs, state, mass, fpp, inlet, outlet, dt, solution)

                    Dim nextState = AdvectCells(segs, start, ims, solution, fpp, dt, results)
                    state = nextState

                    Dim mismatch = 0.0
                    For i = 0 To n
                        Dim fits = state(i).Phases(0).Properties.density.GetValueOrDefault * CellVolume(segs(i))
                        mismatch = Math.Max(mismatch, Math.Abs(state(i).GetMassFlow() / fits - 1.0))
                    Next
                    If mismatch < 0.0005 Then Exit For

                Next

                AccumulationStreams = state
                taken += solution.W(0) * dt
                sent += solution.W(n + 1) * dt

            Next

            For Each seg In Profile.Sections.Values
                seg.Results.Clear()
            Next
            PressureDrop_Friction = 0.0
            PressureDrop_Static = 0.0
            For i = 0 To n
                Dim Wm = 0.5 * (solution.W(i) + solution.W(i + 1))
                Dim d = CellPressureDrop(segs(i), AccumulationStreams(i), fpp, Math.Abs(Wm), results(i))
                results(i).DynamicInternalMassFlowRate = Wm
                PressureDrop_Friction += d.Friction * Math.Sign(Wm)
                PressureDrop_Static += d.Hydrostatic
                segs(i).Results.Add(results(i))
            Next

            Dim last = AccumulationStreams(n)
            Dim throughput = taken / timestep

            If Not inlet.Fixed Then ims.SetMassFlow(throughput)
            If inlet.Fixed OrElse inlet.Valve IsNot Nothing Then
                ims.SetPressure(Math.Max(solution.InletPressure, MinimumLinePressure))
            Else
                SetSuctionFlow(ims, throughput)
            End If

            Dim holdsOutlet = ConnectedObject(oms, True) Is Nothing AndAlso oms.DynamicsSpec = Dynamics.DynamicsSpecType.Pressure
            Dim pout = If(holdsOutlet, oms.GetPressure(), Math.Max(solution.OutletPressure, MinimumLinePressure))
            oms.AssignFromPhase(PhaseLabel.Mixture, last, False)
            If FlowDrawnDownstream(oms) < 0.0 OrElse TypeOf ConnectedObject(oms, True) Is Pipe Then oms.SetMassFlow(Math.Max(sent / timestep, 1.0E-9))
            oms.SetPressure(pout)
            oms.SpecType = StreamSpec.Pressure_and_Enthalpy
            oms.AtEquilibrium = False

            OutletTemperature = last.GetTemperature()
            DeltaT = OutletTemperature - ims.GetTemperature()
            DeltaP = pout - ims.GetPressure()
            DeltaQ = (last.GetMassEnthalpy() - ims.GetMassEnthalpy()) * throughput

            es?.SetEnergyFlow(DeltaQ.GetValueOrDefault())

        End Sub

        ''' <summary>
        ''' Moves the content with the flows of a solution and returns the new cells at the new pressures. What leaves a cell
        ''' has the state that the cell ends with, so a cell is only closed after the ones that feed it.
        ''' </summary>
        Private Function AdvectCells(segs As List(Of PipeSection), start As List(Of MaterialStream), ims As MaterialStream, solution As LineSolution,
                                     fpp As FlowPackages.FPBaseClass, dt As Double, results As PipeResults()) As List(Of MaterialStream)

            Dim n = segs.Count - 1
            Dim W = solution.W
            Dim closed(n) As MaterialStream
            Dim done = 0

            Do While done <= n

                Dim before = done

                For i = 0 To n

                    If closed(i) IsNot Nothing Then Continue For
                    If i > 0 AndAlso W(i) > 0.0 AndAlso closed(i - 1) Is Nothing Then Continue For
                    If i < n AndAlso W(i + 1) < 0.0 AndAlso closed(i + 1) Is Nothing Then Continue For

                    Dim cell = DirectCast(start(i).CloneXML(), MaterialStream)
                    Dim leaving = 0.0

                    If W(i) > 0.0 Then cell = cell.Add(WithFlow(If(i = 0, ims, closed(i - 1)), W(i)), dt) Else leaving -= W(i) * dt
                    If W(i + 1) < 0.0 Then
                        If i < n Then cell = cell.Add(WithFlow(closed(i + 1), -W(i + 1)), dt)
                    Else
                        leaving += W(i + 1) * dt
                    End If

                    cell.SetFlowsheet(FlowSheet)
                    cell.PropertyPackage = PropertyPackage
                    cell.SpecType = StreamSpec.Pressure_and_Enthalpy

                    Dim r As New PipeResults()
                    Dim d = CellPressureDrop(segs(i), start(i), fpp, Math.Abs(0.5 * (W(i) + W(i + 1))), r)
                    Dim position = 0.0
                    For k = 0 To i
                        position += CellLength(segs(k))
                    Next
                    ExchangeCellHeat(cell, segs(i), r, d.Holdup, position, segs.Count, dt)
                    results(i) = r

                    'the work of the pressure change on the content, V dP (kJ)
                    Dim m = cell.GetMassFlow()
                    cell.SetMassEnthalpy(cell.GetMassEnthalpy() + CellVolume(segs(i)) * (solution.P(i) - start(i).GetPressure()) / 1000.0 / m)
                    cell.SetPressure(solution.P(i))
                    cell.SetMassFlow(Math.Max(m - leaving, 0.001 * m))
                    cell.AssignSelfToPP()
                    cell.Calculate()

                    closed(i) = cell
                    done += 1

                Next

                If done = before Then Exit Do

            Loop

            Return closed.ToList()

        End Function

        Private Shared Function WithFlow(stream As MaterialStream, W As Double) As MaterialStream
            Dim s = DirectCast(stream.CloneXML(), MaterialStream)
            s.SetMassFlow(W)
            Return s
        End Function

    End Class

End Namespace
