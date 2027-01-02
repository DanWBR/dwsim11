'    Exergy Analysis: exergy balance of unit operations and zones
'    Copyright 2026 Daniel Wagner O. de Medeiros
'
'    This file is part of DWSIM.
'
'    DWSIM is free software: you can redistribute it and/or modify
'    it under the terms of the GNU General Public License as published by
'    the Free Software Foundation, either version 3 of the License, or
'    (at your option) any later version.
'
'    DWSIM is distributed in the hope that it will be useful,
'    but WITHOUT ANY WARRANTY; without even the implied warranty of
'    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
'    GNU General Public License for more details.
'
'    You should have received a copy of the GNU General Public License
'    along with DWSIM.  If not, see <http://www.gnu.org/licenses/>.

Imports DWSIM.Interfaces
Imports DWSIM.Interfaces.Enums.GraphicObjects
Imports DWSIM.Localization
Imports DWSIM.Thermodynamics.Streams

Namespace Exergy

    ''' <summary>The role of an output stream in the exergy balance.</summary>
    Public Enum StreamRole
        ''' <summary>A product, or a stream that another unit operation uses.</summary>
        Useful = 0
        ''' <summary>A stream rejected to the environment, such as a flue gas, a purge or a vent; its
        ''' exergy is the external exergy loss.</summary>
        Waste = 1
    End Enum

    ''' <summary>What an energy stream carries.</summary>
    Public Enum EnergyStreamKind
        ''' <summary>Shaft or electrical work, whose exergy equals the energy.</summary>
        Work = 0
        ''' <summary>Heat, whose exergy is Q (1 - T0/T).</summary>
        Heat = 1
    End Enum

    ''' <summary>Where the temperature of a heat flow came from.</summary>
    Public Enum HeatTemperatureSource
        ''' <summary>The stream carries work.</summary>
        NotApplicable = 0
        ''' <summary>The temperature the user entered for the energy stream.</summary>
        UserEntered = 1
        ''' <summary>The thermodynamic mean temperature of the process stream of the unit that gives
        ''' the heat (eq. 24 of Ghannadzadeh et al., 2012).</summary>
        SourceUnit = 2
        ''' <summary>The thermodynamic mean temperature of the process stream of the unit that receives
        ''' the heat, used when nothing else is known; the heat transfer loss is then not counted.</summary>
        ReceivingUnit = 3
    End Enum

    ''' <summary>The settings of an exergy analysis of a flowsheet.</summary>
    Public Class ExergyStudy

        ''' <summary>The reference environment.</summary>
        Public Property Environment As New ExergyReferenceEnvironment

        ''' <summary>Names (IDs) of the unit operations in the zone; empty for the whole flowsheet.</summary>
        Public Property Zone As New List(Of String)

        ''' <summary>Roles of output streams, by stream name (ID). Material streams not listed are
        ''' useful; heat that leaves the flowsheet without going to another unit is waste unless it is
        ''' listed as useful.</summary>
        Public Property StreamRoles As New Dictionary(Of String, StreamRole)

        ''' <summary>
        ''' Temperatures of heat flows in K, by energy stream name (ID), as files saved before the energy stream had its
        ''' own temperature kept them. <see cref="Load"/> moves them onto the energy streams
        ''' (<see cref="IEnergyStream.Temperature"/>), which hold the temperature from then on.
        ''' </summary>
        Public Property HeatTemperatures As New Dictionary(Of String, Double)

        ''' <summary>The kind of energy streams whose kind the user set, by name (ID).</summary>
        Public Property EnergyStreamKinds As New Dictionary(Of String, EnergyStreamKind)

        ''' <summary>The desired effect of units whose rule the user set, by unit name (ID).</summary>
        Public Property DesiredEffects As New Dictionary(Of String, DesiredEffectRule)

        ''' <summary>The key under which the study is kept in the flowsheet's extra properties.</summary>
        Public Const StorageKey As String = "ExergyAnalysis.Study"

        ''' <summary>
        ''' The study kept in the flowsheet, or Nothing when it doesn't have one. The heat temperatures of a study saved
        ''' before the energy stream had its own temperature go to the energy streams that don't have one yet, and the
        ''' study is kept again without them.
        ''' </summary>
        Public Shared Function Load(flowsheet As IFlowsheet) As ExergyStudy
            Try
                Dim extra = DirectCast(flowsheet.ExtraProperties, IDictionary(Of String, Object))
                Dim value As Object = Nothing
                If extra.TryGetValue(StorageKey, value) AndAlso TypeOf value Is String Then
                    Dim study = Newtonsoft.Json.JsonConvert.DeserializeObject(Of ExergyStudy)(DirectCast(value, String))
                    If study IsNot Nothing AndAlso study.HeatTemperatures IsNot Nothing AndAlso study.HeatTemperatures.Count > 0 Then
                        For Each kv In study.HeatTemperatures
                            Dim obj As ISimulationObject = Nothing
                            If flowsheet.SimulationObjects.TryGetValue(kv.Key, obj) AndAlso TypeOf obj Is IEnergyStream Then
                                Dim es = DirectCast(obj, IEnergyStream)
                                If es.Temperature <= 0.0 AndAlso kv.Value > 0.0 Then es.Temperature = kv.Value
                            End If
                        Next
                        study.HeatTemperatures.Clear()
                        study.Save(flowsheet)
                    End If
                    Return study
                End If
            Catch
            End Try
            Return Nothing
        End Function

        ''' <summary>Keeps the study in the flowsheet, so that it is saved with the simulation file.</summary>
        Public Sub Save(flowsheet As IFlowsheet)
            Dim extra = DirectCast(flowsheet.ExtraProperties, IDictionary(Of String, Object))
            extra(StorageKey) = Newtonsoft.Json.JsonConvert.SerializeObject(Me)
        End Sub

    End Class

    ''' <summary>The exergy of one energy stream.</summary>
    Public Class EnergyStreamExergy

        Public Property Name As String = ""
        Public Property StreamTag As String = ""
        Public Property Kind As EnergyStreamKind

        ''' <summary>Energy flow, in kW.</summary>
        Public Property Duty As Double

        ''' <summary>Temperature of the heat flow, in K; NaN for work.</summary>
        Public Property Temperature As Double = Double.NaN

        Public Property TemperatureSource As HeatTemperatureSource

        ''' <summary>Exergy flow, in kW.</summary>
        Public Property Rate As Double

    End Class

    ''' <summary>One stream that crosses the boundary of a unit operation or a zone.</summary>
    Public Class BoundaryStream

        Public Property Name As String = ""
        Public Property StreamTag As String = ""
        Public Property IsEnergy As Boolean
        Public Property IsInlet As Boolean
        Public Property Role As StreamRole

        ''' <summary>Exergy flow, in kW.</summary>
        Public Property Rate As Double

        ''' <summary>Thermal part of the physical exergy flow of a material stream, in kW.</summary>
        Public Property ThermalRate As Double

        ''' <summary>Mechanical part of the physical exergy flow of a material stream, in kW.</summary>
        Public Property MechanicalRate As Double

        ''' <summary>Kind of an energy stream.</summary>
        Public Property EnergyKind As EnergyStreamKind

        ''' <summary>True when an energy stream that leaves the unit goes to another unit.</summary>
        Public Property GoesToAnotherUnit As Boolean

        ''' <summary>Index of the unit's connector the stream is attached to.</summary>
        Public Property PortIndex As Integer

    End Class

    ''' <summary>The exergy balance of one unit operation or zone (eq. 33 of Ghannadzadeh et al., 2012).</summary>
    Public Class BlockExergyBalance

        Public Property Name As String = ""
        Public Property Tag As String = ""
        Public Property ObjectType As ObjectType

        Public ReadOnly Property Streams As New List(Of BoundaryStream)

        ''' <summary>Exergy entering, B_in, in kW.</summary>
        Public Property InputRate As Double

        ''' <summary>Useful exergy leaving, in kW.</summary>
        Public Property UsefulOutputRate As Double

        ''' <summary>Exergy leaving with waste streams, the external exergy loss, in kW.</summary>
        Public Property ExternalLoss As Double

        ''' <summary>Exergy destroyed, the internal exergy loss I = B_in - B_out, in kW.</summary>
        Public ReadOnly Property Irreversibility As Double
            Get
                Return InputRate - UsefulOutputRate - ExternalLoss
            End Get
        End Property

        ''' <summary>
        ''' The irreversibility from the Gouy-Stodola relation, I = T0 Π (eq. 3.15 of Kotas, 1995
        ''' reprint), in kW; Nothing for reactors, because DWSIM's entropies don't share a reference
        ''' across compounds.
        ''' </summary>
        Public Property IrreversibilityFromEntropy As Double?

        ''' <summary>Simple exergy efficiency, η = B_out / B_in = 1 - I / B_in (eq. 39).</summary>
        Public ReadOnly Property SimpleEfficiency As Double
            Get
                If InputRate <= 0.0 Then Return Double.NaN
                Return (UsefulOutputRate + ExternalLoss) / InputRate
            End Get
        End Property

        ''' <summary>Exergy efficiency with the external losses, (B_out - B_waste) / B_in (eq. 40).</summary>
        Public ReadOnly Property EfficiencyWithExternalLosses As Double
            Get
                If InputRate <= 0.0 Then Return Double.NaN
                Return UsefulOutputRate / InputRate
            End Get
        End Property

        ''' <summary>False when a stream around the unit could not be evaluated.</summary>
        Public Property Complete As Boolean = True

        ''' <summary>The desired exergetic effect ΔB_desired, in kW; Nothing when the unit doesn't
        ''' have one that can be expressed in exergy (mixers, reactors, dissipative coolers).</summary>
        Public Property DesiredEffect As Double?

        ''' <summary>
        ''' Rational efficiency ψ = ΔB_desired / ΔB_used, with ΔB_used = ΔB_desired + I + B_waste
        ''' (eq. 41 and 42 of Ghannadzadeh et al., 2012; eq. 3.38 of Kotas, 1995 reprint); NaN when the
        ''' unit doesn't have a desired effect.
        ''' </summary>
        Public ReadOnly Property RationalEfficiency As Double
            Get
                If Not DesiredEffect.HasValue Then Return Double.NaN
                Dim used = DesiredEffect.Value + Irreversibility + ExternalLoss
                If used <= 0.0 Then Return Double.NaN
                Return DesiredEffect.Value / used
            End Get
        End Property

        ''' <summary>Efficiency defect δ = I / B_in of the zone (eq. 3.41 of Kotas): the fraction of the
        ''' zone's exergy input that this unit destroys.</summary>
        Public Property EfficiencyDefect As Double = Double.NaN

        ''' <summary>Relative irreversibility I / ΣI of the zone (eq. 3.43 of Kotas).</summary>
        Public Property RelativeIrreversibility As Double = Double.NaN

    End Class

    ''' <summary>How the desired exergetic effect of a unit is defined.</summary>
    Public Enum DesiredEffectRule
        ''' <summary>From the kind of unit, after Kotas (1995 reprint), chapter 4.</summary>
        Automatic = 0
        ''' <summary>The unit doesn't have a desired effect.</summary>
        None = 1
        ''' <summary>The exergy that the material streams gain across the unit.</summary>
        MaterialExergyGain = 2
        ''' <summary>The work that the unit delivers.</summary>
        WorkDelivered = 3
        ''' <summary>The exergy of the heat that the unit delivers to other units.</summary>
        HeatDelivered = 4
    End Enum

    ''' <summary>The result of an exergy analysis of a flowsheet.</summary>
    Public Class ExergyBalanceResult

        Public Property Study As ExergyStudy

        ''' <summary>Exergy of the material streams, by name (ID).</summary>
        Public ReadOnly Property MaterialStreams As New Dictionary(Of String, StreamExergy)

        ''' <summary>Exergy of the energy streams, by name (ID).</summary>
        Public ReadOnly Property EnergyStreams As New Dictionary(Of String, EnergyStreamExergy)

        ''' <summary>The balance of each unit operation of the zone.</summary>
        Public ReadOnly Property Units As New List(Of BlockExergyBalance)

        ''' <summary>The balance of the zone as a whole.</summary>
        Public Property Zone As BlockExergyBalance

        Public ReadOnly Property Warnings As New List(Of String)

    End Class

    ''' <summary>
    ''' Exergy balance of the unit operations of a flowsheet and of a zone made of some of them:
    ''' B_in = B_out,useful + B_out,waste + I (eq. 33 of Ghannadzadeh et al., Energy 44 (2012) 38-59).
    ''' </summary>
    Public Class ExergyBalanceCalculator

        ''' <summary>Kinds of unit operations whose energy streams carry shaft or electrical work.</summary>
        Private Shared ReadOnly WorkUnits As New HashSet(Of ObjectType) From {
            ObjectType.Pump, ObjectType.Compressor, ObjectType.Expander, ObjectType.CompressorExpander,
            ObjectType.WindTurbine, ObjectType.HydroelectricTurbine, ObjectType.SolarPanel,
            ObjectType.PEMFuelCell, ObjectType.WaterElectrolyzer}

        ''' <summary>Exergy of a heat flow Q at temperature T: Q (1 - T0/T) (eq. 2.1 and 2.2 of Kotas;
        ''' eq. 20 of Ghannadzadeh et al.).</summary>
        Public Shared Function HeatExergy(Q As Double, T As Double, T0 As Double) As Double
            Return Q * (1.0 - T0 / T)
        End Function

        ''' <summary>
        ''' The thermodynamic mean temperature of a stream that goes from state 1 to state 2,
        ''' T = (h2 - h1)/(s2 - s1) (eq. 24 of Ghannadzadeh et al.), in K. When the entropy hardly
        ''' changes, the mean of the two temperatures is returned.
        ''' </summary>
        Public Shared Function MeanTemperature(inlet As MaterialStream, outlet As MaterialStream) As Double
            Dim dh = outlet.GetMassEnthalpy() - inlet.GetMassEnthalpy()
            Dim ds = outlet.GetMassEntropy() - inlet.GetMassEntropy()
            If Math.Abs(ds) < 0.000000001 OrElse dh / ds <= 0.0 Then
                Return 0.5 * (inlet.GetTemperature() + outlet.GetTemperature())
            End If
            Return dh / ds
        End Function

        ''' <summary>Calculates the exergy balance of the zone of the study, and of each of its units.</summary>
        ''' <exception cref="OperationCanceledException">The calculation was canceled.</exception>
        Public Shared Function Calculate(flowsheet As IFlowsheet, study As ExergyStudy, Optional cancel As Threading.CancellationToken = Nothing) As ExergyBalanceResult

            Dim result As New ExergyBalanceResult With {.Study = study}
            Dim env = study.Environment

            Dim units = flowsheet.SimulationObjects.Values.Where(Function(o) IsUnit(o)).ToList()
            If study.Zone.Count > 0 Then
                units = units.Where(Function(o) study.Zone.Contains(o.Name)).ToList()
            End If
            Dim unitNames As New HashSet(Of String)(units.Select(Function(u) u.Name))

            Dim zone As New BlockExergyBalance With {.Name = "", .Tag = L10n.T("Zone")}

            For Each unit In units

                cancel.ThrowIfCancellationRequested()

                Dim block As New BlockExergyBalance With {.Name = unit.Name, .Tag = unit.GraphicObject.Tag, .ObjectType = unit.GraphicObject.ObjectType}
                Dim entropyFlow = 0.0
                Dim entropyKnown = Not unit.GraphicObject.ObjectType.ToString().StartsWith("RCT_")

                For Each link In Links(unit)

                    Dim obj = flowsheet.SimulationObjects(link.Item1)
                    Dim isInlet = link.Item2
                    Dim bs As New BoundaryStream With {.Name = obj.Name, .StreamTag = obj.GraphicObject.Tag, .IsInlet = isInlet, .PortIndex = link.Item3}

                    If TypeOf obj Is MaterialStream Then
                        Dim ms = DirectCast(obj, MaterialStream)
                        Dim se = MaterialExergy(ms, env, result)
                        If se Is Nothing Then
                            block.Complete = False
                            entropyKnown = False
                        Else
                            bs.Rate = se.TotalRate
                            bs.ThermalRate = se.ThermalRate
                            bs.MechanicalRate = se.MechanicalRate
                            Dim sflow = ms.GetMassFlow() * ms.GetMassEntropy()
                            entropyFlow += If(isInlet, -sflow, sflow)
                        End If
                        If Not isInlet AndAlso study.StreamRoles.ContainsKey(obj.Name) Then bs.Role = study.StreamRoles(obj.Name)
                    ElseIf TypeOf obj Is IEnergyStream Then
                        bs.IsEnergy = True
                        Dim ee = EnergyExergy(flowsheet, obj, study, result)
                        bs.Rate = ee.Rate
                        bs.EnergyKind = ee.Kind
                        bs.GoesToAnotherUnit = Not isInlet AndAlso OtherEnd(obj, unit.Name, isInlet) IsNot Nothing
                        ' Heat that leaves the flowsheet (to cooling water or air) is lost unless the user
                        ' says it is used.
                        If Not isInlet Then
                            If study.StreamRoles.ContainsKey(obj.Name) Then
                                bs.Role = study.StreamRoles(obj.Name)
                            ElseIf ee.Kind = EnergyStreamKind.Heat AndAlso Not bs.GoesToAnotherUnit Then
                                bs.Role = StreamRole.Waste
                            End If
                        End If
                        If ee.Kind = EnergyStreamKind.Heat AndAlso ee.Temperature > 0.0 Then
                            Dim sq = ee.Duty / ee.Temperature
                            entropyFlow += If(isInlet, -sq, sq)
                        End If
                    Else
                        Continue For
                    End If

                    block.Streams.Add(bs)
                    AddToBalance(block, bs)

                    ' The stream crosses the zone boundary when the unit at its other end is outside.
                    Dim other = OtherEnd(obj, unit.Name, isInlet)
                    If other Is Nothing OrElse Not unitNames.Contains(other) Then
                        zone.Streams.Add(bs)
                        AddToBalance(zone, bs)
                    End If

                Next

                If entropyKnown Then block.IrreversibilityFromEntropy = env.Temperature * entropyFlow

                Dim rule = DesiredEffectRule.Automatic
                If study.DesiredEffects.ContainsKey(unit.Name) Then rule = study.DesiredEffects(unit.Name)
                block.DesiredEffect = DesiredEffectOf(block, rule)

                If Not block.Complete Then
                    result.Warnings.Add(L10n.T("{0}: a stream around the unit couldn't be evaluated, so its exergy balance is incomplete.", block.Tag))
                ElseIf block.IrreversibilityFromEntropy.HasValue Then
                    Dim scale = Math.Max(Math.Abs(block.InputRate), 1.0)
                    If Math.Abs(block.IrreversibilityFromEntropy.Value - block.Irreversibility) > 0.01 * scale Then
                        result.Warnings.Add(L10n.T("{0}: the irreversibility from the exergy balance ({1:N3} kW) differs from the one from the entropy balance ({2:N3} kW). Check that the unit's energy streams are complete; a heat loss to the environment also makes the two differ.", block.Tag, block.Irreversibility, block.IrreversibilityFromEntropy.Value))
                    End If
                End If

                result.Units.Add(block)

            Next

            zone.Complete = result.Units.All(Function(u) u.Complete)
            result.Zone = zone

            Dim totalI = result.Units.Sum(Function(u) u.Irreversibility)
            For Each u In result.Units
                If zone.InputRate > 0.0 Then u.EfficiencyDefect = u.Irreversibility / zone.InputRate
                If totalI > 0.0 Then u.RelativeIrreversibility = u.Irreversibility / totalI
            Next

            Return result

        End Function

        Private Shared Sub AddToBalance(block As BlockExergyBalance, bs As BoundaryStream)
            If bs.IsInlet Then
                block.InputRate += bs.Rate
            ElseIf bs.Role = StreamRole.Waste Then
                block.ExternalLoss += bs.Rate
            Else
                block.UsefulOutputRate += bs.Rate
            End If
        End Sub

        Private Shared Function MaterialExergy(ms As MaterialStream, env As ExergyReferenceEnvironment, result As ExergyBalanceResult) As StreamExergy
            If result.MaterialStreams.ContainsKey(ms.Name) Then Return result.MaterialStreams(ms.Name)
            Try
                Dim se = StreamExergyCalculator.Calculate(ms, env)
                result.MaterialStreams(ms.Name) = se
                result.Warnings.AddRange(se.Warnings)
                Return se
            Catch ex As Exception
                result.Warnings.Add(ex.Message)
                result.MaterialStreams(ms.Name) = Nothing
                Return Nothing
            End Try
        End Function

        Private Shared Function EnergyExergy(flowsheet As IFlowsheet, obj As ISimulationObject, study As ExergyStudy, result As ExergyBalanceResult) As EnergyStreamExergy

            If result.EnergyStreams.ContainsKey(obj.Name) Then Return result.EnergyStreams(obj.Name)

            Dim es = DirectCast(obj, IEnergyStream)
            Dim ee As New EnergyStreamExergy With {.Name = obj.Name, .StreamTag = obj.GraphicObject.Tag, .Duty = Math.Abs(es.GetEnergyFlow())}

            Dim source = Endpoint(obj, True)
            Dim target = Endpoint(obj, False)
            Dim sourceUnit = If(source Is Nothing, Nothing, flowsheet.SimulationObjects(source))
            Dim targetUnit = If(target Is Nothing, Nothing, flowsheet.SimulationObjects(target))

            If study.EnergyStreamKinds.ContainsKey(obj.Name) Then
                ee.Kind = study.EnergyStreamKinds(obj.Name)
            ElseIf (sourceUnit IsNot Nothing AndAlso WorkUnits.Contains(sourceUnit.GraphicObject.ObjectType)) OrElse
                   (targetUnit IsNot Nothing AndAlso WorkUnits.Contains(targetUnit.GraphicObject.ObjectType)) Then
                ee.Kind = EnergyStreamKind.Work
            Else
                ee.Kind = EnergyStreamKind.Heat
            End If

            If ee.Kind = EnergyStreamKind.Work Then
                ee.TemperatureSource = HeatTemperatureSource.NotApplicable
                ee.Rate = ee.Duty
            Else
                Dim T As Double = Double.NaN
                If es.Temperature > 0.0 Then
                    T = es.Temperature
                    ee.TemperatureSource = HeatTemperatureSource.UserEntered
                ElseIf study.HeatTemperatures IsNot Nothing AndAlso study.HeatTemperatures.ContainsKey(obj.Name) Then
                    T = study.HeatTemperatures(obj.Name)
                    ee.TemperatureSource = HeatTemperatureSource.UserEntered
                ElseIf sourceUnit IsNot Nothing AndAlso targetUnit IsNot Nothing Then
                    T = ProcessMeanTemperature(flowsheet, sourceUnit)
                    ee.TemperatureSource = HeatTemperatureSource.SourceUnit
                Else
                    Dim receiver = If(targetUnit, sourceUnit)
                    If receiver IsNot Nothing Then T = ProcessMeanTemperature(flowsheet, receiver)
                    ee.TemperatureSource = HeatTemperatureSource.ReceivingUnit
                    result.Warnings.Add(L10n.T("{0}: the temperature of this heat flow isn't set, so the analysis takes the mean temperature of the process stream of the unit, and the heat transfer loss of the unit isn't counted. Enter the temperature of the heating or cooling medium.", ee.StreamTag))
                End If
                If Double.IsNaN(T) OrElse T <= 0.0 Then
                    result.Warnings.Add(L10n.T("{0}: the temperature of this heat flow couldn't be found, so its exergy is counted as zero. Enter the temperature of the heating or cooling medium.", ee.StreamTag))
                    ee.Rate = 0.0
                Else
                    ee.Temperature = T
                    ee.Rate = HeatExergy(ee.Duty, T, study.Environment.Temperature)
                End If
            End If

            result.EnergyStreams(obj.Name) = ee
            Return ee

        End Function

        ''' <summary>
        ''' The thermodynamic mean temperature of the process stream of a unit with one material inlet
        ''' and one material outlet; NaN for other units.
        ''' </summary>
        Private Shared Function ProcessMeanTemperature(flowsheet As IFlowsheet, unit As ISimulationObject) As Double
            Dim inlets = Links(unit).Where(Function(l) l.Item2).Select(Function(l) flowsheet.SimulationObjects(l.Item1)).OfType(Of MaterialStream).ToList()
            Dim outlets = Links(unit).Where(Function(l) Not l.Item2).Select(Function(l) flowsheet.SimulationObjects(l.Item1)).OfType(Of MaterialStream).ToList()
            If inlets.Count = 1 AndAlso outlets.Count = 1 Then Return MeanTemperature(inlets(0), outlets(0))
            Return Double.NaN
        End Function

        ''' <summary>
        ''' The desired exergetic effect of a unit, after the definitions of Kotas (1995 reprint),
        ''' chapter 4: the work of a turbine (eq. 4.4), the exergy gain of the fluid in a compressor or
        ''' pump (eq. 4.44), the rise of the thermal component in a valve below T0 (eq. 4.39), the gain
        ''' of the heated stream in a heat exchanger (eq. 4.75) and the exergy of the products less that
        ''' of the feed in a separation (eq. 4.99a). Mixers, reactors and coolers that reject heat to
        ''' the environment don't have one (p. 121, 132-138, 154-157).
        ''' </summary>
        Private Shared Function DesiredEffectOf(block As BlockExergyBalance, rule As DesiredEffectRule) As Double?

            Dim matIn = block.Streams.Where(Function(s) Not s.IsEnergy AndAlso s.IsInlet).ToList()
            Dim matOut = block.Streams.Where(Function(s) Not s.IsEnergy AndAlso Not s.IsInlet AndAlso s.Role = StreamRole.Useful).ToList()
            Dim materialGain = matOut.Sum(Function(s) s.Rate) - matIn.Sum(Function(s) s.Rate)
            Dim workOut = block.Streams.Where(Function(s) s.IsEnergy AndAlso Not s.IsInlet AndAlso s.EnergyKind = EnergyStreamKind.Work).Sum(Function(s) s.Rate)
            Dim heatOut = block.Streams.Where(Function(s) s.IsEnergy AndAlso Not s.IsInlet AndAlso s.EnergyKind = EnergyStreamKind.Heat AndAlso s.GoesToAnotherUnit).Sum(Function(s) s.Rate)
            Dim hasEnergyIn = block.Streams.Any(Function(s) s.IsEnergy AndAlso s.IsInlet)

            Select Case rule
                Case DesiredEffectRule.None
                    Return Nothing
                Case DesiredEffectRule.MaterialExergyGain
                    Return materialGain
                Case DesiredEffectRule.WorkDelivered
                    Return workOut
                Case DesiredEffectRule.HeatDelivered
                    Return heatOut
            End Select

            Select Case block.ObjectType
                Case ObjectType.Expander, ObjectType.WindTurbine, ObjectType.HydroelectricTurbine
                    Return If(workOut > 0.0, workOut, CType(Nothing, Double?))
                Case ObjectType.Compressor, ObjectType.Pump
                    Return materialGain
                Case ObjectType.CompressorExpander
                    If workOut > 0.0 Then Return workOut
                    Return materialGain
                Case ObjectType.Valve
                    Dim thermalRise = matOut.Sum(Function(s) s.ThermalRate) - matIn.Sum(Function(s) s.ThermalRate)
                    Return Math.Max(0.0, thermalRise)
                Case ObjectType.Heater, ObjectType.Cooler, ObjectType.HeaterCooler, ObjectType.AirCooler2
                    If materialGain > 0.0 AndAlso hasEnergyIn Then Return materialGain
                    If heatOut > 0.0 Then Return heatOut
                    If materialGain > 0.0 Then Return materialGain
                    Return Nothing
                Case ObjectType.HeatExchanger
                    Dim best As Double? = Nothing
                    For Each o In matOut
                        Dim i = matIn.FirstOrDefault(Function(s) s.PortIndex = o.PortIndex)
                        If i Is Nothing Then Continue For
                        Dim gain = o.Rate - i.Rate
                        If gain > 0.0 AndAlso (Not best.HasValue OrElse gain > best.Value) Then best = gain
                    Next
                    Return best
                Case ObjectType.DistillationColumn, ObjectType.AbsorptionColumn, ObjectType.RefluxedAbsorber,
                     ObjectType.ReboiledAbsorber, ObjectType.ShortcutColumn, ObjectType.ComponentSeparator,
                     ObjectType.Vessel, ObjectType.TPVessel, ObjectType.SolidSeparator, ObjectType.Filter
                    Return If(materialGain > 0.0, materialGain, CType(Nothing, Double?))
            End Select

            Return Nothing

        End Function

        ''' <summary>A unit operation: an object that isn't a stream and has a stream attached.</summary>
        Public Shared Function IsUnit(obj As ISimulationObject) As Boolean
            If obj.GraphicObject Is Nothing Then Return False
            Dim t = obj.GraphicObject.ObjectType
            If t = ObjectType.MaterialStream OrElse t = ObjectType.EnergyStream Then Return False
            Return Links(obj).Any()
        End Function

        ''' <summary>The streams attached to a unit: (name of the stream, True when it enters the unit).</summary>
        Private Shared Iterator Function Links(unit As ISimulationObject) As IEnumerable(Of Tuple(Of String, Boolean, Integer))
            Dim go = unit.GraphicObject
            If go.InputConnectors IsNot Nothing Then
                For i = 0 To go.InputConnectors.Count - 1
                    Dim c = go.InputConnectors(i)
                    If c.IsAttached AndAlso c.AttachedConnector IsNot Nothing AndAlso c.AttachedConnector.AttachedFrom IsNot Nothing Then
                        Yield Tuple.Create(c.AttachedConnector.AttachedFrom.Name, True, i)
                    End If
                Next
            End If
            If go.OutputConnectors IsNot Nothing Then
                For i = 0 To go.OutputConnectors.Count - 1
                    Dim c = go.OutputConnectors(i)
                    If c.IsAttached AndAlso c.AttachedConnector IsNot Nothing AndAlso c.AttachedConnector.AttachedTo IsNot Nothing Then
                        Yield Tuple.Create(c.AttachedConnector.AttachedTo.Name, False, i)
                    End If
                Next
            End If
            Dim ec = go.EnergyConnector
            If ec IsNot Nothing AndAlso ec.IsAttached AndAlso ec.AttachedConnector IsNot Nothing Then
                Dim ac = ec.AttachedConnector
                If ac.AttachedFrom IsNot Nothing AndAlso ac.AttachedFrom.Name = go.Name Then
                    If ac.AttachedTo IsNot Nothing Then Yield Tuple.Create(ac.AttachedTo.Name, False, -1)
                ElseIf ac.AttachedFrom IsNot Nothing Then
                    Yield Tuple.Create(ac.AttachedFrom.Name, True, -1)
                End If
            End If
        End Function

        ''' <summary>The unit at the other end of a stream, or Nothing when that end is free.</summary>
        Private Shared Function OtherEnd(stream As ISimulationObject, unitName As String, enteringUnit As Boolean) As String
            ' A stream that enters the unit comes from the unit at its inlet, and the other way round.
            Dim e = Endpoint(stream, enteringUnit)
            If e = unitName Then e = Endpoint(stream, Not enteringUnit)
            Return e
        End Function

        ''' <summary>The unit attached to the inlet (source) or outlet (target) end of a stream.</summary>
        Private Shared Function Endpoint(stream As ISimulationObject, source As Boolean) As String
            Dim go = stream.GraphicObject
            If source Then
                If go.InputConnectors IsNot Nothing AndAlso go.InputConnectors.Count > 0 Then
                    Dim c = go.InputConnectors(0)
                    If c.IsAttached AndAlso c.AttachedConnector IsNot Nothing AndAlso c.AttachedConnector.AttachedFrom IsNot Nothing Then Return c.AttachedConnector.AttachedFrom.Name
                End If
            Else
                If go.OutputConnectors IsNot Nothing AndAlso go.OutputConnectors.Count > 0 Then
                    Dim c = go.OutputConnectors(0)
                    If c.IsAttached AndAlso c.AttachedConnector IsNot Nothing AndAlso c.AttachedConnector.AttachedTo IsNot Nothing Then Return c.AttachedConnector.AttachedTo.Name
                End If
            End If
            Return Nothing
        End Function

    End Class

End Namespace
