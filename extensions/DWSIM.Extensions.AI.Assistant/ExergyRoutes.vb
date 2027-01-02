'    DWSIM Assistant: exergy analysis endpoints
'    Copyright 2027 Daniel Wagner O. de Medeiros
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

Imports System.Collections.Generic
Imports System.Globalization
Imports System.Linq
Imports DWSIM.Interfaces
Imports DWSIM.Interfaces.Enums.GraphicObjects
Imports DWSIM.Reports.Sections
Imports DWSIM.Thermodynamics.Exergy
Imports Newtonsoft.Json
Imports Newtonsoft.Json.Linq

''' <summary>
''' The exergy analysis over the assistant's HTTP API: <c>/api/ext/exergy/&lt;route&gt;</c>. The routes read and change
''' the study that the Exergy Analysis window keeps in the flowsheet, calculate the balance with
''' <see cref="ExergyBalanceCalculator"/> and return the tables, the hints and the losses chart of the window and the
''' report. <see cref="ExtensionRoutes"/> registers this class itself, because it lives in the assistant extension.
''' </summary>
''' <remarks>
''' Routes: <c>settings</c> (read or change the reference environment, the zone, the waste streams, the energy streams and
''' the desired effects), <c>run</c> (the balance of the zone and of each unit), <c>streams</c> (the exergy of the
''' material and energy streams), <c>hints</c> (the usual sources of the losses of the units that lose the most, and the
''' ways to reduce them) and <c>chart</c> (the losses chart of the report, as a picture). Exergy flows are in kW,
''' specific exergies in kJ/kg, temperatures in K and pressures in kPa.
''' </remarks>
Public Class ExergyRoutes

    Public Shared RoutePrefix As String = "exergy"

    Private Shared ReadOnly Ci As CultureInfo = CultureInfo.InvariantCulture

    ''' <summary>Where the improvement hints come from.</summary>
    Private Const HintSource As String = "Table 3 of Ghannadzadeh et al., Energy 44 (2012) 38-59"

    Public Shared Function Handle(fs As IFlowsheet, method As String, subPath As String, body As String, refreshCanvas As Action) As String

        Dim segments = If(subPath, "").Split(New Char() {"/"c}, StringSplitOptions.RemoveEmptyEntries)
        Dim route = If(segments.Length > 0, segments(0).ToLowerInvariant(), "")
        Dim payload As JObject = Nothing
        If Not String.IsNullOrWhiteSpace(body) Then
            Try
                payload = JObject.Parse(body)
            Catch ex As Exception
                Return Fail("invalid_json", ex.Message)
            End Try
        End If
        If payload Is Nothing Then payload = New JObject()
        If fs Is Nothing Then Return Fail("no_flowsheet", "No flowsheet is open.")

        Select Case route
            Case "settings" : Return Settings(fs, payload)
            Case "run" : Return Run(fs, payload)
            Case "streams" : Return Streams(fs, payload)
            Case "hints" : Return Hints(fs, payload)
            Case "chart" : Return ChartRoute(fs, payload)
            Case Else
                Return Fail("unknown_route", "The exergy routes are settings, run, streams, hints and chart.")
        End Select

    End Function

    ' ---------------------------------------------------------------- settings

    Private Shared Function Settings(fs As IFlowsheet, p As JObject) As String

        Dim study = If(ExergyStudy.Load(fs), New ExergyStudy())
        Dim errors As New List(Of String)
        Dim changes As New List(Of Action)

        Dim env = study.Environment
        Dim tK As Double = Double.NaN
        If p("temperature_k") IsNot Nothing AndAlso p("temperature_k").Type <> JTokenType.Null Then tK = p.Value(Of Double)("temperature_k")
        If p("temperature_c") IsNot Nothing AndAlso p("temperature_c").Type <> JTokenType.Null Then tK = p.Value(Of Double)("temperature_c") + 273.15
        If Not Double.IsNaN(tK) Then
            If tK <= 0.0 Then errors.Add("The temperature of the environment must be above 0 K.") Else changes.Add(Sub() env.Temperature = tK)
        End If
        If p("pressure_kpa") IsNot Nothing AndAlso p("pressure_kpa").Type <> JTokenType.Null Then
            Dim pk = p.Value(Of Double)("pressure_kpa")
            If pk <= 0.0 Then errors.Add("The pressure of the environment must be above 0 kPa.") Else changes.Add(Sub() env.Pressure = pk * 1000.0)
        End If
        If p("element_table") IsNot Nothing AndAlso p("element_table").Type <> JTokenType.Null Then
            Dim src As ElementExergyTableSource
            If TryTable(p.Value(Of String)("element_table"), src) Then
                changes.Add(Sub() env.ElementTable = src)
            Else
                errors.Add("The element table is rivero_garfias_2006, kotas_1995 or szargut_1989.")
            End If
        End If
        If p("include_chemical") IsNot Nothing AndAlso p("include_chemical").Type = JTokenType.Boolean Then
            Dim inc = p.Value(Of Boolean)("include_chemical")
            changes.Add(Sub() env.IncludeChemicalExergy = inc)
        End If

        Dim units = fs.SimulationObjects.Values.Where(AddressOf ExergyBalanceCalculator.IsUnit).ToList()
        Dim outlets = OutletStreams(fs)
        Dim energy = EnergyStreams(fs)
        Dim heatOut = HeatRejected(energy)

        If TypeOf p("zone") Is JArray Then
            Dim names As New List(Of String)
            For Each tok In DirectCast(p("zone"), JArray)
                Dim u = ByTag(units, tok.ToString())
                If u Is Nothing Then errors.Add(String.Format(Ci, "{0} isn't a unit operation of the flowsheet.", tok)) Else names.Add(u.Name)
            Next
            changes.Add(Sub() study.Zone = names.Distinct().ToList())
        End If

        If TypeOf p("waste_streams") Is JArray Then
            Dim waste As New HashSet(Of String)
            For Each tok In DirectCast(p("waste_streams"), JArray)
                Dim s = ByTag(outlets.Concat(heatOut), tok.ToString())
                If s Is Nothing Then errors.Add(String.Format(Ci, "{0} isn't an outlet stream or a heat flow that leaves a unit without going to another one.", tok)) Else waste.Add(s.Name)
            Next
            changes.Add(Sub()
                            study.StreamRoles = waste.ToDictionary(Function(w) w, Function(w) StreamRole.Waste)
                            For Each e In heatOut.Where(Function(x) Not waste.Contains(x.Name))
                                study.StreamRoles(e.Name) = StreamRole.Useful
                            Next
                        End Sub)
        End If

        If TypeOf p("energy_streams") Is JArray Then
            For Each tok In DirectCast(p("energy_streams"), JArray).OfType(Of JObject)()
                Dim s = ByTag(energy, tok.Value(Of String)("stream"))
                If s Is Nothing Then
                    errors.Add(String.Format(Ci, "{0} isn't an energy stream of the flowsheet.", tok.Value(Of String)("stream")))
                    Continue For
                End If
                Dim name = s.Name
                Dim es = DirectCast(s, IEnergyStream)
                Dim carries = If(tok.Value(Of String)("carries"), "").Trim().ToLowerInvariant()
                If carries <> "" Then
                    Select Case carries
                        Case "automatic" : changes.Add(Sub() study.EnergyStreamKinds.Remove(name))
                        Case "work" : changes.Add(Sub() study.EnergyStreamKinds(name) = EnergyStreamKind.Work)
                        Case "heat" : changes.Add(Sub() study.EnergyStreamKinds(name) = EnergyStreamKind.Heat)
                        Case Else : errors.Add("An energy stream carries automatic, work or heat.")
                    End Select
                End If
                Dim t As Double = Double.NaN
                Dim given = False
                If tok("temperature_k") IsNot Nothing Then
                    given = True
                    If tok("temperature_k").Type <> JTokenType.Null Then t = tok.Value(Of Double)("temperature_k")
                ElseIf tok("temperature_c") IsNot Nothing Then
                    given = True
                    If tok("temperature_c").Type <> JTokenType.Null Then t = tok.Value(Of Double)("temperature_c") + 273.15
                End If
                If given Then
                    If Double.IsNaN(t) OrElse t = 0.0 Then
                        changes.Add(Sub() es.Temperature = 0.0)
                    ElseIf t < 0.0 Then
                        errors.Add("The temperature of a heat flow must be above 0 K.")
                    Else
                        changes.Add(Sub() es.Temperature = t)
                    End If
                End If
            Next
        End If

        If TypeOf p("desired_effects") Is JArray Then
            For Each tok In DirectCast(p("desired_effects"), JArray).OfType(Of JObject)()
                Dim u = ByTag(units, tok.Value(Of String)("unit"))
                If u Is Nothing Then
                    errors.Add(String.Format(Ci, "{0} isn't a unit operation of the flowsheet.", tok.Value(Of String)("unit")))
                    Continue For
                End If
                Dim name = u.Name
                Dim rule As DesiredEffectRule
                If Not TryRule(tok.Value(Of String)("rule"), rule) Then
                    errors.Add("The desired effect is automatic, none, material_exergy_gain, work_delivered or heat_delivered.")
                ElseIf rule = DesiredEffectRule.Automatic Then
                    changes.Add(Sub() study.DesiredEffects.Remove(name))
                Else
                    changes.Add(Sub() study.DesiredEffects(name) = rule)
                End If
            Next
        End If

        If errors.Count > 0 Then
            Return Fail("invalid_settings", String.Join(" ", errors.Distinct()) & " Nothing was changed.")
        End If

        For Each c In changes
            c()
        Next
        If changes.Count > 0 Then study.Save(fs)

        Dim o = Describe(fs, study, units, outlets, energy, heatOut)
        o("success") = True
        o("changed") = changes.Count > 0
        o("kept_in_flowsheet") = ExergyStudy.Load(fs) IsNot Nothing
        If changes.Count > 0 Then o("note") = "The settings are kept in the flowsheet; save the simulation file to keep them."
        Return o.ToString(Formatting.None)

    End Function

    Private Shared Function Describe(fs As IFlowsheet, study As ExergyStudy, units As List(Of ISimulationObject),
                                     outlets As List(Of ISimulationObject), energy As List(Of ISimulationObject),
                                     heatOut As List(Of ISimulationObject)) As JObject

        Dim env = study.Environment
        Dim o As New JObject()
        o("environment") = New JObject From {
            {"temperature_k", Num(env.Temperature)},
            {"temperature_c", Num(env.Temperature - 273.15)},
            {"pressure_kpa", Num(env.Pressure / 1000.0)},
            {"element_table", TableKey(env.ElementTable)},
            {"include_chemical", env.IncludeChemicalExergy}}

        Dim zone = study.Zone.Select(Function(n) TagOf(fs, n)).Where(Function(t) t <> "").ToList()
        o("zone") = New JArray(zone)
        o("zone_covers") = If(zone.Count = 0, "the whole flowsheet", String.Format(Ci, "{0} unit operations", zone.Count))

        Dim ua As New JArray()
        For Each u In units.OrderBy(Function(x) x.GraphicObject.Tag, StringComparer.CurrentCultureIgnoreCase)
            Dim rule As DesiredEffectRule = DesiredEffectRule.Automatic
            study.DesiredEffects.TryGetValue(u.Name, rule)
            ua.Add(New JObject From {
                {"unit", u.GraphicObject.Tag},
                {"type", u.GraphicObject.ObjectType.ToString()},
                {"in_zone", study.Zone.Count = 0 OrElse study.Zone.Contains(u.Name)},
                {"desired_effect", RuleKey(rule)}})
        Next
        o("units") = ua

        Dim wa As New JArray()
        For Each s In outlets.OrderBy(Function(x) x.GraphicObject.Tag, StringComparer.CurrentCultureIgnoreCase)
            Dim role As StreamRole = StreamRole.Useful
            study.StreamRoles.TryGetValue(s.Name, role)
            wa.Add(New JObject From {{"stream", s.GraphicObject.Tag}, {"kind", "material"}, {"waste", role = StreamRole.Waste}})
        Next
        For Each s In heatOut.OrderBy(Function(x) x.GraphicObject.Tag, StringComparer.CurrentCultureIgnoreCase)
            Dim role As StreamRole = StreamRole.Waste
            study.StreamRoles.TryGetValue(s.Name, role)
            wa.Add(New JObject From {{"stream", s.GraphicObject.Tag}, {"kind", "heat rejected"}, {"waste", role = StreamRole.Waste}})
        Next
        o("outlets") = wa

        Dim ea As New JArray()
        For Each s In energy.OrderBy(Function(x) x.GraphicObject.Tag, StringComparer.CurrentCultureIgnoreCase)
            Dim kind As EnergyStreamKind
            Dim carries = If(study.EnergyStreamKinds.TryGetValue(s.Name, kind), If(kind = EnergyStreamKind.Work, "work", "heat"), "automatic")
            ' the temperature is kept in the energy stream
            Dim te = DirectCast(s, IEnergyStream).Temperature
            Dim tk As JToken = If(te > 0.0, Num(te), JValue.CreateNull())
            ea.Add(New JObject From {{"stream", s.GraphicObject.Tag}, {"carries", carries}, {"temperature_k", tk}})
        Next
        o("energy_streams") = ea
        Return o

    End Function

    ' ---------------------------------------------------------------- run

    Private Shared Function Calculate(fs As IFlowsheet, ByRef result As ExergyBalanceResult, ByRef failure As String) As Boolean
        Dim study = If(ExergyStudy.Load(fs), New ExergyStudy())
        ' the window keeps the study in the flowsheet when it calculates, so the report can include it
        study.Save(fs)
        Try
            result = ExergyBalanceCalculator.Calculate(fs, study)
            Return True
        Catch ex As Exception
            failure = Fail("calculation_failed", "The exergy analysis failed: " & ex.Message)
            Return False
        End Try
    End Function

    Private Shared Function Run(fs As IFlowsheet, p As JObject) As String

        Dim r As ExergyBalanceResult = Nothing
        Dim failure As String = Nothing
        If Not Calculate(fs, r, failure) Then Return failure

        Dim limit = Math.Max(1, If(p.Value(Of Integer?)("limit"), 30))
        Dim z = r.Zone
        Dim o As New JObject()
        o("success") = True
        o("environment") = New JObject From {
            {"temperature_k", Num(r.Study.Environment.Temperature)},
            {"pressure_kpa", Num(r.Study.Environment.Pressure / 1000.0)},
            {"element_table", TableKey(r.Study.Environment.ElementTable)},
            {"include_chemical", r.Study.Environment.IncludeChemicalExergy}}
        o("zone") = New JObject From {
            {"covers", If(r.Study.Zone.Count = 0, "the whole flowsheet", String.Format(Ci, "{0} unit operations", r.Study.Zone.Count))},
            {"input_kw", Num(z.InputRate)},
            {"useful_output_kw", Num(z.UsefulOutputRate)},
            {"external_loss_kw", Num(z.ExternalLoss)},
            {"irreversibility_kw", Num(Clean(z.Irreversibility, z.InputRate))},
            {"simple_efficiency", Num(z.SimpleEfficiency)},
            {"efficiency_with_external_losses", Num(z.EfficiencyWithExternalLosses)}}

        Dim ordered = r.Units.OrderByDescending(Function(b) b.Irreversibility).ToList()
        Dim ua As New JArray()
        For Each b In ordered.Take(limit)
            ua.Add(New JObject From {
                {"unit", b.Tag},
                {"type", b.ObjectType.ToString()},
                {"input_kw", Num(b.InputRate)},
                {"useful_output_kw", Num(b.UsefulOutputRate)},
                {"external_loss_kw", Num(b.ExternalLoss)},
                {"irreversibility_kw", Num(Clean(b.Irreversibility, b.InputRate))},
                {"irreversibility_from_entropy_kw", If(b.IrreversibilityFromEntropy.HasValue, Num(b.IrreversibilityFromEntropy.Value), JValue.CreateNull())},
                {"efficiency_defect", Num(Clean(b.EfficiencyDefect, 1.0))},
                {"relative_irreversibility", Num(b.RelativeIrreversibility)},
                {"simple_efficiency", Num(b.SimpleEfficiency)},
                {"rational_efficiency", Num(b.RationalEfficiency)},
                {"desired_effect_kw", If(b.DesiredEffect.HasValue, Num(b.DesiredEffect.Value), JValue.CreateNull())},
                {"complete", b.Complete}})
        Next
        o("units") = ua
        o("unit_count") = ordered.Count
        If ordered.Count > limit Then o("more") = String.Format(Ci, "{0} more units lose less; raise limit to see them.", ordered.Count - limit)
        o("warnings") = New JArray(r.Warnings.Distinct())
        o("note") = "The efficiency defect is the fraction of the exergy input of the zone that the unit destroys. " &
                    "The rational efficiency compares the desired exergy effect of the unit with the exergy it uses; units without a desired effect, such as mixers and reactors, leave it empty. " &
                    "The settings are kept in the flowsheet; save the simulation file to keep them."
        Return o.ToString(Formatting.None)

    End Function

    ' ---------------------------------------------------------------- streams

    Private Shared Function Streams(fs As IFlowsheet, p As JObject) As String

        Dim r As ExergyBalanceResult = Nothing
        Dim failure As String = Nothing
        If Not Calculate(fs, r, failure) Then Return failure

        Dim only As HashSet(Of String) = Nothing
        If TypeOf p("streams") Is JArray Then
            only = New HashSet(Of String)(DirectCast(p("streams"), JArray).Select(Function(t) t.ToString()), StringComparer.OrdinalIgnoreCase)
        End If
        Dim limit = Math.Max(1, If(p.Value(Of Integer?)("limit"), 60))

        Dim ma As New JArray()
        Dim material = r.MaterialStreams.Values.Where(Function(v) v IsNot Nothing AndAlso (only Is Nothing OrElse only.Contains(v.StreamTag))) _
            .OrderBy(Function(v) v.StreamTag, StringComparer.CurrentCultureIgnoreCase).ToList()
        For Each s In material.Take(limit)
            Dim m As New JObject From {
                {"stream", s.StreamTag},
                {"mass_flow_kg_s", Num(s.MassFlow)},
                {"thermal_kw", Num(s.ThermalRate)},
                {"mechanical_kw", Num(s.MechanicalRate)},
                {"physical_kw", Num(s.PhysicalRate)},
                {"chemical_kw", If(s.ChemicalIncluded, Num(s.ChemicalRate), JValue.CreateNull())},
                {"total_kw", Num(s.TotalRate)},
                {"specific_physical_kj_kg", Num(s.SpecificPhysical)},
                {"specific_chemical_kj_kg", If(s.ChemicalIncluded, Num(s.SpecificChemical), JValue.CreateNull())},
                {"specific_total_kj_kg", Num(s.SpecificTotal)}}
            If s.ExcludedCompounds.Count > 0 Then
                m("chemical_left_out") = New JArray(s.ExcludedCompounds.Select(Function(c) New JObject From {
                    {"compound", c.Name},
                    {"reason", If(c.MissingElement <> "", "no exergy for element " & c.MissingElement, c.Gap.ToString())}}))
            End If
            If s.Warnings.Count > 0 Then m("warnings") = New JArray(s.Warnings.Distinct())
            ma.Add(m)
        Next

        Dim ea As New JArray()
        For Each e In r.EnergyStreams.Values.Where(Function(v) v IsNot Nothing AndAlso (only Is Nothing OrElse only.Contains(v.StreamTag))) _
            .OrderBy(Function(v) v.StreamTag, StringComparer.CurrentCultureIgnoreCase).Take(limit)
            ea.Add(New JObject From {
                {"stream", e.StreamTag},
                {"carries", If(e.Kind = EnergyStreamKind.Work, "work", "heat")},
                {"energy_kw", Num(e.Duty)},
                {"temperature_k", Num(e.Temperature)},
                {"temperature_from", SourceKey(e.TemperatureSource)},
                {"exergy_kw", Num(e.Rate)}})
        Next

        Dim o As New JObject()
        o("success") = True
        o("material_streams") = ma
        o("energy_streams") = ea
        If material.Count > limit Then o("more") = String.Format(Ci, "{0} more material streams; raise limit to see them.", material.Count - limit)
        o("note") = "The chemical exergy includes the exergy of mixing, at T0 and P0. Heat takes its exergy as Q (1 - T0/T)."
        Return o.ToString(Formatting.None)

    End Function

    ' ---------------------------------------------------------------- hints

    Private Shared Function Hints(fs As IFlowsheet, p As JObject) As String

        Dim r As ExergyBalanceResult = Nothing
        Dim failure As String = Nothing
        If Not Calculate(fs, r, failure) Then Return failure

        Dim picked As List(Of BlockExergyBalance)
        Dim unitTag = p.Value(Of String)("unit")
        If Not String.IsNullOrWhiteSpace(unitTag) Then
            picked = r.Units.Where(Function(b) String.Equals(b.Tag, unitTag.Trim(), StringComparison.OrdinalIgnoreCase)).ToList()
            If picked.Count = 0 Then Return Fail("unknown_unit", String.Format(Ci, "{0} isn't a unit operation of the analysis.", unitTag))
        Else
            Dim count = Math.Max(1, Math.Min(20, If(p.Value(Of Integer?)("count"), 5)))
            picked = r.Units.OrderByDescending(Function(b) b.Irreversibility + b.ExternalLoss).Take(count).ToList()
        End If

        Dim ua As New JArray()
        For Each b In picked
            Dim list = ExergyImprovementHints.For(b.ObjectType)
            Dim u As New JObject From {
                {"unit", b.Tag},
                {"type", b.ObjectType.ToString()},
                {"irreversibility_kw", Num(Clean(b.Irreversibility, b.InputRate))},
                {"external_loss_kw", Num(b.ExternalLoss)},
                {"relative_irreversibility", Num(b.RelativeIrreversibility)},
                {"covered", list.Count > 0},
                {"hints", New JArray(list.Select(Function(h) New JObject From {{"source_of_loss", h.Item1}, {"way_to_reduce", h.Item2}}))}}
            ua.Add(u)
        Next

        Dim o As New JObject()
        o("success") = True
        o("units") = ua
        o("source") = HintSource
        o("note") = "These are the usual sources of the losses of each kind of unit, not a diagnosis of this unit. A unit with covered = false is a kind the table doesn't cover."
        Return o.ToString(Formatting.None)

    End Function

    ' ---------------------------------------------------------------- chart

    Private Shared Function ChartRoute(fs As IFlowsheet, p As JObject) As String

        Dim r As ExergyBalanceResult = Nothing
        Dim failure As String = Nothing
        If Not Calculate(fs, r, failure) Then Return failure

        Dim count = Math.Max(1, Math.Min(30, If(p.Value(Of Integer?)("count"), 12)))
        Dim png = ExergySection.LossesPng(r, CultureInfo.CurrentCulture, count)
        If png Is Nothing Then Return Fail("no_data", "The analysis doesn't have any unit operation with a loss to show.")

        Dim rows As New JArray()
        For Each b In r.Units.OrderByDescending(Function(x) x.Irreversibility + x.ExternalLoss).Take(count)
            rows.Add(New JObject From {
                {"unit", b.Tag},
                {"irreversibility_kw", Num(Clean(b.Irreversibility, b.InputRate))},
                {"external_loss_kw", Num(b.ExternalLoss)}})
        Next

        Dim o As New JObject()
        o("success") = True
        o("rows") = rows
        o("_images") = New JArray(New JObject From {
            {"png_base64", Convert.ToBase64String(png)},
            {"caption", "Exergy losses by unit operation (kW): internal (irreversibility) and external (waste streams)."}})
        Return o.ToString(Formatting.None)

    End Function

    ' ---------------------------------------------------------------- helpers

    Private Shared Function OutletStreams(fs As IFlowsheet) As List(Of ISimulationObject)
        Return fs.SimulationObjects.Values.Where(Function(o) o.GraphicObject IsNot Nothing AndAlso o.GraphicObject.ObjectType = ObjectType.MaterialStream AndAlso
                                                          o.GraphicObject.InputConnectors.Count > 0 AndAlso o.GraphicObject.InputConnectors(0).IsAttached).ToList()
    End Function

    Private Shared Function EnergyStreams(fs As IFlowsheet) As List(Of ISimulationObject)
        Return fs.SimulationObjects.Values.Where(Function(o) o.GraphicObject IsNot Nothing AndAlso o.GraphicObject.ObjectType = ObjectType.EnergyStream).ToList()
    End Function

    ''' <summary>Energy streams that leave a unit and don't go to another one: heat rejected to the environment.</summary>
    Private Shared Function HeatRejected(energy As List(Of ISimulationObject)) As List(Of ISimulationObject)
        Return energy.Where(Function(e) e.GraphicObject.InputConnectors.Count > 0 AndAlso e.GraphicObject.InputConnectors(0).IsAttached AndAlso
                                        (e.GraphicObject.OutputConnectors.Count = 0 OrElse Not e.GraphicObject.OutputConnectors(0).IsAttached)).ToList()
    End Function

    Private Shared Function ByTag(objects As IEnumerable(Of ISimulationObject), tag As String) As ISimulationObject
        If String.IsNullOrWhiteSpace(tag) Then Return Nothing
        Dim t = tag.Trim()
        Return If(objects.FirstOrDefault(Function(o) String.Equals(o.GraphicObject.Tag, t, StringComparison.OrdinalIgnoreCase)),
                  objects.FirstOrDefault(Function(o) String.Equals(o.Name, t, StringComparison.OrdinalIgnoreCase)))
    End Function

    Private Shared Function TagOf(fs As IFlowsheet, name As String) As String
        Dim o As ISimulationObject = Nothing
        If fs.SimulationObjects.TryGetValue(name, o) AndAlso o.GraphicObject IsNot Nothing Then Return o.GraphicObject.Tag
        Return ""
    End Function

    Private Shared Function Key(s As String) As String
        Return If(s, "").Replace("_", "").Replace(" ", "").Replace("-", "").ToLowerInvariant()
    End Function

    Private Shared Function TryTable(s As String, ByRef source As ElementExergyTableSource) As Boolean
        For Each v As ElementExergyTableSource In [Enum].GetValues(GetType(ElementExergyTableSource))
            If Key(v.ToString()) = Key(s) Then
                source = v
                Return True
            End If
        Next
        Return False
    End Function

    Private Shared Function TableKey(source As ElementExergyTableSource) As String
        Select Case source
            Case ElementExergyTableSource.Kotas1995 : Return "kotas_1995"
            Case ElementExergyTableSource.Szargut1989 : Return "szargut_1989"
            Case Else : Return "rivero_garfias_2006"
        End Select
    End Function

    Private Shared Function TryRule(s As String, ByRef rule As DesiredEffectRule) As Boolean
        For Each v As DesiredEffectRule In [Enum].GetValues(GetType(DesiredEffectRule))
            If Key(v.ToString()) = Key(s) Then
                rule = v
                Return True
            End If
        Next
        Return False
    End Function

    Private Shared Function RuleKey(rule As DesiredEffectRule) As String
        Select Case rule
            Case DesiredEffectRule.None : Return "none"
            Case DesiredEffectRule.MaterialExergyGain : Return "material_exergy_gain"
            Case DesiredEffectRule.WorkDelivered : Return "work_delivered"
            Case DesiredEffectRule.HeatDelivered : Return "heat_delivered"
            Case Else : Return "automatic"
        End Select
    End Function

    Private Shared Function SourceKey(s As HeatTemperatureSource) As String
        Select Case s
            Case HeatTemperatureSource.UserEntered : Return "entered"
            Case HeatTemperatureSource.SourceUnit : Return "mean temperature of the unit that gives the heat"
            Case HeatTemperatureSource.ReceivingUnit : Return "mean temperature of the unit that receives the heat (the heat transfer loss isn't counted)"
            Case Else : Return "work"
        End Select
    End Function

    ''' <summary>Zero for a value that is only numerical noise against the scale.</summary>
    Private Shared Function Clean(v As Double, scale As Double) As Double
        Return If(Math.Abs(v) < 0.000001 * Math.Max(1.0, Math.Abs(scale)), 0.0, v)
    End Function

    Private Shared Function Num(v As Double) As JToken
        If Double.IsNaN(v) OrElse Double.IsInfinity(v) Then Return JValue.CreateNull()
        Return New JValue(Double.Parse(v.ToString("G6", Ci), Ci))
    End Function

    Private Shared Function Fail(code As String, message As String) As String
        Return New JObject From {{"success", False}, {"error", code}, {"message", message}}.ToString(Formatting.None)
    End Function

End Class
