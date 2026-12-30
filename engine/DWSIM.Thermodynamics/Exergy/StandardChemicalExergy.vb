'    Exergy Analysis: standard chemical exergy of compounds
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
Imports DWSIM.Thermodynamics.BaseClasses

Namespace Exergy

    ''' <summary>Why the standard chemical exergy of a compound could not be calculated.</summary>
    Public Enum ChemicalExergyGap
        None = 0
        ''' <summary>The compound doesn't have a formula that DWSIM can read into elements.</summary>
        NoFormula = 1
        ''' <summary>The compound doesn't have an ideal gas Gibbs energy of formation.</summary>
        NoGibbsEnergyOfFormation = 2
        ''' <summary>The compound is an ion, whose standard state is the aqueous solution.</summary>
        Ion = 3
        ''' <summary>The element table doesn't list one of the compound's elements.</summary>
        ElementNotInTable = 4
    End Enum

    ''' <summary>The standard chemical exergy of one compound, or the reason it is missing.</summary>
    Public Class CompoundChemicalExergy

        ''' <summary>Name of the compound.</summary>
        Public Property Name As String = ""

        ''' <summary>Standard chemical exergy of the compound as an ideal gas at T0, in kJ/mol.</summary>
        Public Property Value As Double

        ''' <summary>Why the value is missing; <see cref="ChemicalExergyGap.None"/> when it is there.</summary>
        Public Property Gap As ChemicalExergyGap = ChemicalExergyGap.None

        ''' <summary>The element the table lacks, when <see cref="Gap"/> is ElementNotInTable.</summary>
        Public Property MissingElement As String = ""

        ''' <summary>True when T0 differs from 298.15 K and the value could not be corrected to it,
        ''' because the table doesn't give the enthalpy of devaluation of one of the elements.</summary>
        Public Property NotCorrectedToT0 As Boolean

        ''' <summary>The element whose enthalpy of devaluation is missing.</summary>
        Public Property ElementWithoutDevaluationEnthalpy As String = ""

        Public ReadOnly Property Available As Boolean
            Get
                Return Gap = ChemicalExergyGap.None
            End Get
        End Property

    End Class

    ''' <summary>
    ''' Standard chemical exergy of compounds from their Gibbs energy of formation and the standard
    ''' chemical exergy of their elements.
    ''' </summary>
    Public Class StandardChemicalExergy

        ''' <summary>Molar gas constant, in kJ/(mol K).</summary>
        Public Const GasConstant As Double = 0.008314462618

        ''' <summary>
        ''' Standard chemical exergy of a compound as an ideal gas: b0 = ΔGf0 + Σ n_j b0_j (eq. 9 of
        ''' Ghannadzadeh et al., Energy 44 (2012) 38-59; eq. A.10 of Kotas, 1995 reprint), corrected
        ''' to T0 with <see cref="CorrectToTemperature"/> when T0 differs from 298.15 K.
        ''' </summary>
        ''' <param name="cp">The compound.</param>
        ''' <param name="table">Standard chemical exergy of the elements.</param>
        ''' <param name="T0">Temperature of the environment, in K.</param>
        Public Shared Function OfCompound(cp As ICompoundConstantProperties, table As ElementExergyTable, T0 As Double) As CompoundChemicalExergy

            Dim result As New CompoundChemicalExergy With {.Name = cp.Name}

            If cp.IsIon OrElse cp.Charge <> 0 Then
                result.Gap = ChemicalExergyGap.Ion
                Return result
            End If

            Dim elements = ElementsOf(cp)
            If elements.Count = 0 Then
                result.Gap = ChemicalExergyGap.NoFormula
                Return result
            End If

            ' A pure element in its standard state has ΔGf0 = 0; any other compound with a zero
            ' value is a compound whose value was never entered.
            Dim mw = cp.Molar_Weight
            Dim dGf = cp.IG_Gibbs_Energy_of_Formation_25C * mw / 1000.0
            If dGf = 0.0 AndAlso elements.Count > 1 Then
                result.Gap = ChemicalExergyGap.NoGibbsEnergyOfFormation
                Return result
            End If

            Dim sumExergy = 0.0
            For Each el In elements
                Dim bj As Double
                If Not table.TryGetExergy(el.Key, bj) Then
                    result.Gap = ChemicalExergyGap.ElementNotInTable
                    result.MissingElement = el.Key
                    Return result
                End If
                sumExergy += el.Value * bj
            Next

            Dim b0 = dGf + sumExergy

            If Math.Abs(T0 - ElementExergyTable.StandardTemperature) > 0.001 Then
                Dim hdev As Double
                Dim missing As String = Nothing
                If TryDevaluationEnthalpy(cp, elements, table, hdev, missing) Then
                    b0 = CorrectToTemperature(b0, hdev, T0)
                Else
                    result.NotCorrectedToT0 = True
                    result.ElementWithoutDevaluationEnthalpy = missing
                End If
            End If

            result.Value = b0
            Return result

        End Function

        ''' <summary>
        ''' Corrects a standard chemical exergy for an environment temperature T0 that differs from
        ''' T° = 298.15 K: ε0 = ε° T0/T° + h_dev (T° - T0)/T°.
        ''' </summary>
        ''' <remarks>
        ''' This is eq. A.14 of Kotas (1995 reprint, p. 253), ε0 = ε° T0/T° - ΔH° (T° - T0)/T°, written
        ''' with the standard enthalpy of devaluation h_dev = -ΔH°, the enthalpy released when the
        ''' compound reacts to its reference substances. Kotas notes that the assumption behind it is
        ''' exact only for an ideal gas and holds reasonably well for real gases.
        ''' </remarks>
        ''' <param name="standardExergy">ε° at 298.15 K, in kJ/mol.</param>
        ''' <param name="devaluationEnthalpy">h_dev, in kJ/mol.</param>
        ''' <param name="T0">Temperature of the environment, in K.</param>
        Public Shared Function CorrectToTemperature(standardExergy As Double, devaluationEnthalpy As Double, T0 As Double) As Double
            Dim Tstd = ElementExergyTable.StandardTemperature
            Return standardExergy * T0 / Tstd + devaluationEnthalpy * (Tstd - T0) / Tstd
        End Function

        ''' <summary>
        ''' Standard enthalpy of devaluation of a compound, h_dev = ΔHf0 + Σ n_j h_dev,j, the same
        ''' formation route as eq. A.10 of Kotas applied to the enthalpy. It reproduces his Table A.3
        ''' and A.4 values from the element values of Table A.2: 283.25 against 283.15 kJ/mol for CO
        ''' and 802.93 against 802.32 kJ/mol for CH4.
        ''' </summary>
        ''' <remarks>
        ''' Rivero and Garfias (2006) don't give enthalpies of devaluation, so the elements that a table
        ''' lacks take the value of Kotas's Table A.2.
        ''' </remarks>
        Private Shared Function TryDevaluationEnthalpy(cp As ICompoundConstantProperties, elements As Dictionary(Of String, Double),
                                                       table As ElementExergyTable, ByRef value As Double, ByRef missing As String) As Boolean
            Dim kotas = ElementExergyTable.Get(ElementExergyTableSource.Kotas1995)
            Dim sum = 0.0
            For Each el In elements
                Dim hj As Double
                If Not table.TryGetDevaluationEnthalpy(el.Key, hj) AndAlso Not kotas.TryGetDevaluationEnthalpy(el.Key, hj) Then
                    missing = el.Key
                    Return False
                End If
                sum += el.Value * hj
            Next
            value = cp.IG_Enthalpy_of_Formation_25C * cp.Molar_Weight / 1000.0 + sum
            Return True
        End Function

        ''' <summary>
        ''' The atom counts of a compound. Compounds read from the ChemSep database carry only their
        ''' formula, so the counts are read from it the first time they are needed.
        ''' </summary>
        Public Shared Function ElementsOf(cp As ICompoundConstantProperties) As Dictionary(Of String, Double)
            Dim result As New Dictionary(Of String, Double)(StringComparer.Ordinal)
            If (cp.Elements Is Nothing OrElse cp.Elements.Count = 0) AndAlso Not String.IsNullOrWhiteSpace(cp.Formula) Then
                Dim concrete = TryCast(cp, ConstantProperties)
                If concrete IsNot Nothing Then
                    Try
                        concrete.UpdateElements()
                    Catch
                    End Try
                End If
            End If
            If cp.Elements Is Nothing Then Return result
            For Each entry As DictionaryEntry In cp.Elements
                If entry.Key Is Nothing Then Continue For
                Dim n = Convert.ToDouble(entry.Value, Globalization.CultureInfo.InvariantCulture)
                If n > 0.0 Then result(entry.Key.ToString()) = n
            Next
            Return result
        End Function

    End Class

End Namespace
