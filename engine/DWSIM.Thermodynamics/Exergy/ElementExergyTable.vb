'    Exergy Analysis: standard chemical exergy of the elements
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

Imports System.Collections.Concurrent
Imports System.Globalization
Imports System.IO

Namespace Exergy

    ''' <summary>The published tables of standard chemical exergy of the elements that DWSIM carries.</summary>
    Public Enum ElementExergyTableSource

        ''' <summary>R. Rivero, M. Garfias, Energy 31 (2006) 3310-3326, Table 3.</summary>
        RiveroGarfias2006 = 0

        ''' <summary>T.J. Kotas, The Exergy Method of Thermal Plant Analysis (1995 reprint), Table A.2,
        ''' with the values of J. Szargut (1983).</summary>
        Kotas1995 = 1

        ''' <summary>J. Szargut, Applied Energy 32 (1989) 269-286, as listed in Table 3 of Rivero and
        ''' Garfias (2006); the values behind the reference environment of Szargut et al. (1988).</summary>
        Szargut1989 = 2

    End Enum

    ''' <summary>
    ''' Standard chemical exergy, and where the source gives it the standard enthalpy of devaluation,
    ''' of each element per atom, at 298.15 K and 101.325 kPa.
    ''' </summary>
    ''' <remarks>
    ''' The tables list some elements as molecules (H2, O2, N2, Cl2, ...); the values here are per atom,
    ''' so that eq. 9 of Ghannadzadeh et al. (2012) can multiply them by the atom counts of a formula.
    ''' The data files are Assets/ExergyElements_*.txt, and each file names its source.
    ''' </remarks>
    Public Class ElementExergyTable

        ''' <summary>The temperature of the tabulated values, in K.</summary>
        Public Const StandardTemperature As Double = 298.15

        Private Shared ReadOnly Tables As New ConcurrentDictionary(Of ElementExergyTableSource, ElementExergyTable)

        Private ReadOnly _exergy As New Dictionary(Of String, Double)(StringComparer.Ordinal)
        Private ReadOnly _devaluation As New Dictionary(Of String, Double)(StringComparer.Ordinal)

        ''' <summary>The source of the values.</summary>
        Public ReadOnly Property Source As ElementExergyTableSource

        Private Sub New(source As ElementExergyTableSource)
            Me.Source = source
            Load()
        End Sub

        ''' <summary>Returns the table of a source, read once from its data file.</summary>
        Public Shared Function [Get](source As ElementExergyTableSource) As ElementExergyTable
            Return Tables.GetOrAdd(source, Function(s) New ElementExergyTable(s))
        End Function

        ''' <summary>The element symbols that the table lists.</summary>
        Public ReadOnly Property Symbols As IEnumerable(Of String)
            Get
                Return _exergy.Keys
            End Get
        End Property

        ''' <summary>Standard chemical exergy of one atom of the element, in kJ/mol.</summary>
        Public Function TryGetExergy(symbol As String, ByRef value As Double) As Boolean
            Return _exergy.TryGetValue(symbol, value)
        End Function

        ''' <summary>Standard enthalpy of devaluation of one atom of the element, in kJ/mol.</summary>
        Public Function TryGetDevaluationEnthalpy(symbol As String, ByRef value As Double) As Boolean
            Return _devaluation.TryGetValue(symbol, value)
        End Function

        Private Sub Load()

            Dim resource As String
            Select Case Source
                Case ElementExergyTableSource.Kotas1995
                    resource = "DWSIM.Thermodynamics.ExergyElements_Kotas1995.txt"
                Case ElementExergyTableSource.Szargut1989
                    resource = "DWSIM.Thermodynamics.ExergyElements_Szargut1989.txt"
                Case Else
                    resource = "DWSIM.Thermodynamics.ExergyElements_RiveroGarfias2006.txt"
            End Select

            Using stream = GetType(ElementExergyTable).Assembly.GetManifestResourceStream(resource)
                Using reader As New StreamReader(stream)
                    Do
                        Dim line = reader.ReadLine()
                        If line Is Nothing Then Exit Do
                        line = line.Trim()
                        If line.Length = 0 OrElse line.StartsWith("#") Then Continue Do
                        Dim cols = line.Split(";"c)
                        Dim symbol = cols(0).Trim()
                        Dim atoms = Integer.Parse(cols(2), CultureInfo.InvariantCulture)
                        _exergy(symbol) = Double.Parse(cols(3), CultureInfo.InvariantCulture) / atoms
                        If cols.Length > 4 AndAlso cols(4).Trim().Length > 0 Then
                            _devaluation(symbol) = Double.Parse(cols(4), CultureInfo.InvariantCulture) / atoms
                        End If
                    Loop
                End Using
            End Using

        End Sub

    End Class

End Namespace
