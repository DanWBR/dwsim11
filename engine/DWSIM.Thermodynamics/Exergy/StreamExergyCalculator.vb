'    Exergy Analysis: physical exergy of material streams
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

Imports DWSIM.Interfaces.Enums
Imports DWSIM.Localization
Imports DWSIM.Thermodynamics.PropertyPackages
Imports DWSIM.Thermodynamics.Streams

Namespace Exergy

    ''' <summary>
    ''' Calculates the physical exergy of material streams with the stream's own property package.
    ''' </summary>
    ''' <remarks>
    ''' <para>The physical exergy is split into a thermal and a mechanical part (eq. 3 and 4 of
    ''' Ghannadzadeh et al., Energy 44 (2012) 38-59):</para>
    ''' <para>b^ΔT = h(T, P) - T0 s(T, P) - [h(T0, P) - T0 s(T0, P)]</para>
    ''' <para>b^ΔP = h(T0, P) - T0 s(T0, P) - [h(T0, P0) - T0 s(T0, P0)]</para>
    ''' <para>All three states have the stream's composition. The state (T, P) is the stream as it was
    ''' calculated, so that a stream specified by its vapor fraction keeps its phase split. The two
    ''' environmental states come from PT flashes on clones, and the stream itself is left unchanged.</para>
    ''' </remarks>
    Public Class StreamExergyCalculator

        ''' <summary>
        ''' Calculates the physical exergy of a stream that has already been calculated.
        ''' </summary>
        ''' <param name="stream">The stream, with its properties calculated.</param>
        ''' <param name="environment">The reference environment.</param>
        ''' <exception cref="ArgumentException">The stream has not been calculated.</exception>
        Public Shared Function Calculate(stream As MaterialStream, environment As ExergyReferenceEnvironment) As StreamExergy

            If stream Is Nothing Then Throw New ArgumentNullException(NameOf(stream))
            If environment Is Nothing Then Throw New ArgumentNullException(NameOf(environment))

            Dim tag = If(stream.GraphicObject IsNot Nothing, stream.GraphicObject.Tag, stream.Name)

            Dim props = stream.Phases(0).Properties
            If Not props.enthalpy.HasValue OrElse Not props.entropy.HasValue OrElse
                props.temperature.GetValueOrDefault() <= 0.0 OrElse props.pressure.GetValueOrDefault() <= 0.0 Then
                Throw New ArgumentException(L10n.T("Stream {0} has not been calculated, so its exergy can't be calculated either. Solve the flowsheet first.", tag))
            End If

            If stream.PropertyPackage Is Nothing Then
                Throw New ArgumentException(L10n.T("Stream {0} doesn't have a property package, so its exergy can't be calculated.", tag))
            End If

            Dim T0 = environment.Temperature
            Dim P0 = environment.Pressure
            Dim P = props.pressure.GetValueOrDefault()

            Dim h = props.enthalpy.GetValueOrDefault()
            Dim s = props.entropy.GetValueOrDefault()

            Dim hT0P, sT0P, h00, s00 As Double

            Dim result As New StreamExergy With {
                .StreamTag = tag,
                .Environment = environment,
                .MassFlow = stream.GetMassFlow(),
                .MolarFlow = stream.GetMolarFlow(),
                .MolecularWeight = stream.GetOverallMolecularWeight()
            }

            Dim chemical As Action(Of MaterialStream) = Nothing
            If environment.IncludeChemicalExergy Then
                chemical = Sub(cl) AddChemicalExergy(cl, environment, result)
            End If

            Try
                If Math.Abs(P - P0) <= 0.000001 * P0 Then
                    EvaluateAt(stream, T0, P, hT0P, sT0P, chemical)
                    h00 = hT0P
                    s00 = sT0P
                Else
                    EvaluateAt(stream, T0, P, hT0P, sT0P, Nothing)
                    EvaluateAt(stream, T0, P0, h00, s00, chemical)
                End If
            Finally
                stream.AssignSelfToPP()
            End Try

            result.SpecificThermal = (h - hT0P) - T0 * (s - sT0P)
            result.SpecificMechanical = (hT0P - h00) - T0 * (sT0P - s00)

            For Each c In result.ExcludedCompounds
                Select Case c.Gap
                    Case ChemicalExergyGap.Ion
                        result.Warnings.Add(L10n.T("{0}: the chemical exergy of {1} is left out, because DWSIM doesn't calculate the chemical exergy of ions.", tag, c.Name))
                    Case ChemicalExergyGap.NoFormula
                        result.Warnings.Add(L10n.T("{0}: the chemical exergy of {1} is left out, because the compound doesn't have a formula that DWSIM can read.", tag, c.Name))
                    Case ChemicalExergyGap.NoGibbsEnergyOfFormation
                        result.Warnings.Add(L10n.T("{0}: the chemical exergy of {1} is left out, because the compound doesn't have a Gibbs energy of formation.", tag, c.Name))
                    Case ChemicalExergyGap.ElementNotInTable
                        result.Warnings.Add(L10n.T("{0}: the chemical exergy of {1} is left out, because the element table doesn't list {2}.", tag, c.Name, c.MissingElement))
                End Select
            Next

            Return result

        End Function

        ''' <summary>
        ''' Chemical exergy of the stream at (T0, P0), from the clone that was flashed there:
        ''' b_ch = Σ z_i [b0_i + R T0 ln(f_i / P°)], in kJ/mol.
        ''' </summary>
        ''' <remarks>
        ''' <para>b0_i is the standard chemical exergy of compound i as an ideal gas at P° = 101.325 kPa,
        ''' and f_i is its fugacity in the stream at (T0, P0), equal in every phase at equilibrium. For
        ''' an ideal gas mixture f_i = y_i P° and the sum becomes eq. 12 of Ghannadzadeh et al. (2012);
        ''' for a liquid f_i = γ_i x_i f0_i, and R T0 ln(f0_i / P°) is the Gibbs energy of condensation of
        ''' their eq. 15, ΔG0(v→L). The property package supplies the fugacity coefficients, so the
        ''' same expression serves equations of state and activity coefficient models, and it covers
        ''' the mixing exergy at (T0, P0) without a separate term.</para>
        ''' <para>A solid phase is left out with a warning, because b0_i refers to the gas.</para>
        ''' </remarks>
        Private Shared Sub AddChemicalExergy(cl As MaterialStream, environment As ExergyReferenceEnvironment, result As StreamExergy)

            Dim table = ElementExergyTable.Get(environment.ElementTable)
            Dim T0 = environment.Temperature
            Dim P0 = environment.Pressure
            Dim pp = cl.PropertyPackage
            Dim tag = result.StreamTag

            Dim names = cl.Phases(0).Compounds.Keys.ToList()
            Dim n = names.Count
            Dim z = names.Select(Function(nm) cl.Phases(0).Compounds(nm).MoleFraction.GetValueOrDefault()).ToArray()

            Dim fugacity(n - 1) As Double
            For i = 0 To n - 1
                fugacity(i) = Double.NaN
            Next

            Dim phaseIndex = {2, 3, 4}
            Dim phaseState = {State.Vapor, State.Liquid, State.Liquid}
            For k = 0 To phaseIndex.Length - 1
                Dim ph = cl.Phases(phaseIndex(k))
                If ph.Properties.molarfraction.GetValueOrDefault() <= 0.0000000001 Then Continue For
                Dim x = names.Select(Function(nm) ph.Compounds(nm).MoleFraction.GetValueOrDefault()).ToArray()
                Dim phi = pp.DW_CalcFugCoeff(x, T0, P0, phaseState(k))
                For i = 0 To n - 1
                    If Double.IsNaN(fugacity(i)) AndAlso x(i) > 0.0 AndAlso phi(i) > 0.0 AndAlso Not Double.IsInfinity(phi(i)) Then
                        fugacity(i) = phi(i) * x(i) * P0
                    End If
                Next
            Next

            Dim fluid = z.ToArray()
            Dim solid = cl.Phases(7)
            Dim solidFraction = solid.Properties.molarfraction.GetValueOrDefault()
            If solidFraction > 0.0000000001 Then
                For i = 0 To n - 1
                    fluid(i) = Math.Max(0.0, z(i) - solidFraction * solid.Compounds(names(i)).MoleFraction.GetValueOrDefault())
                Next
                result.Warnings.Add(L10n.T("{0}: the stream has a solid phase at T0 and P0, and its chemical exergy is left out.", tag))
            End If

            Dim Pstd = ExergyReferenceEnvironment.StandardPressure
            Dim RT0 = StandardChemicalExergy.GasConstant * T0
            Dim b = 0.0

            For i = 0 To n - 1
                If fluid(i) <= 0.0 Then Continue For
                Dim c = StandardChemicalExergy.OfCompound(cl.Phases(0).Compounds(names(i)).ConstantProperties, table, T0)
                If Not c.Available Then
                    result.ExcludedCompounds.Add(c)
                    Continue For
                End If
                If c.NotCorrectedToT0 Then
                    result.Warnings.Add(L10n.T("{0}: the standard chemical exergy of {1} stays at 298.15 K, because the element table doesn't give the enthalpy of devaluation of {2}.", tag, c.Name, c.ElementWithoutDevaluationEnthalpy))
                End If
                If Double.IsNaN(fugacity(i)) Then
                    result.Warnings.Add(L10n.T("{0}: the chemical exergy of {1} is left out, because the property package didn't return its fugacity at T0 and P0.", tag, c.Name))
                    Continue For
                End If
                b += fluid(i) * (c.Value + RT0 * Math.Log(fugacity(i) / Pstd))
            Next

            If Math.Abs(T0 - ElementExergyTable.StandardTemperature) > 0.001 Then
                result.Warnings.Add(L10n.T("{0}: T0 differs from 298.15 K, so the standard chemical exergies were corrected with eq. A.14 of Kotas, which is exact only for an ideal gas.", tag))
            End If

            result.MolarChemical = b
            result.ChemicalIncluded = True

        End Sub

        ''' <summary>
        ''' Flashes a clone of the stream at T and P, returns its overall specific enthalpy (kJ/kg) and
        ''' entropy (kJ/[kg K]), and hands the flashed clone to <paramref name="onClone"/> when given.
        ''' </summary>
        Private Shared Sub EvaluateAt(stream As MaterialStream, T As Double, P As Double, ByRef h As Double, ByRef s As Double,
                                      onClone As Action(Of MaterialStream))

            Dim cl As MaterialStream = CType(stream.Clone(), MaterialStream)
            Try
                cl.PropertyPackage = stream.PropertyPackage
                cl.AssignSelfToPP()
                cl.SpecType = StreamSpec.Temperature_and_Pressure
                cl.SetTemperature(T)
                cl.SetPressure(P)
                cl.Calculate(True, True)
                h = cl.Phases(0).Properties.enthalpy.GetValueOrDefault()
                s = cl.Phases(0).Properties.entropy.GetValueOrDefault()
                cl.AssignSelfToPP()
                onClone?.Invoke(cl)
            Finally
                cl.Dispose()
            End Try

        End Sub

    End Class

End Namespace
