'    Exergy Analysis: exergy of one material stream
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

Namespace Exergy

    ''' <summary>
    ''' The exergy of one material stream, with its thermal and mechanical parts kept apart.
    ''' </summary>
    ''' <remarks>
    ''' The thermal part takes the stream from its state (T, P) to (T0, P), and the mechanical part
    ''' from (T0, P) to (T0, P0), both at the stream's own composition: eq. 3, 4 and 6 of
    ''' Ghannadzadeh et al., Energy 44 (2012) 38-59. The rational efficiencies of heat exchangers,
    ''' compressors and expanders need the two parts separately.
    ''' </remarks>
    Public Class StreamExergy

        ''' <summary>Tag of the stream.</summary>
        Public Property StreamTag As String = ""

        ''' <summary>The environment the exergy refers to.</summary>
        Public Property Environment As ExergyReferenceEnvironment

        ''' <summary>Mass flow of the stream, in kg/s.</summary>
        Public Property MassFlow As Double

        ''' <summary>Molar flow of the stream, in mol/s.</summary>
        Public Property MolarFlow As Double

        ''' <summary>Molecular weight of the stream, in kg/kmol.</summary>
        Public Property MolecularWeight As Double

        ''' <summary>Thermal part of the specific physical exergy, b^ΔT, in kJ/kg.</summary>
        Public Property SpecificThermal As Double

        ''' <summary>Mechanical part of the specific physical exergy, b^ΔP, in kJ/kg.</summary>
        Public Property SpecificMechanical As Double

        ''' <summary>Specific physical exergy, b^ph = b^ΔT + b^ΔP, in kJ/kg.</summary>
        Public ReadOnly Property SpecificPhysical As Double
            Get
                Return SpecificThermal + SpecificMechanical
            End Get
        End Property

        ''' <summary>Molar physical exergy, in kJ/kmol.</summary>
        Public ReadOnly Property MolarPhysical As Double
            Get
                Return SpecificPhysical * MolecularWeight
            End Get
        End Property

        ''' <summary>Thermal part of the physical exergy flow, in kW.</summary>
        Public ReadOnly Property ThermalRate As Double
            Get
                Return MassFlow * SpecificThermal
            End Get
        End Property

        ''' <summary>Mechanical part of the physical exergy flow, in kW.</summary>
        Public ReadOnly Property MechanicalRate As Double
            Get
                Return MassFlow * SpecificMechanical
            End Get
        End Property

        ''' <summary>Physical exergy flow, in kW.</summary>
        Public ReadOnly Property PhysicalRate As Double
            Get
                Return MassFlow * SpecificPhysical
            End Get
        End Property

        ''' <summary>True when the chemical exergy was calculated.</summary>
        Public Property ChemicalIncluded As Boolean

        ''' <summary>Chemical exergy of the stream at (T0, P0), which includes its exergy of mixing, in kJ/mol.</summary>
        Public Property MolarChemical As Double

        ''' <summary>Chemical exergy flow, in kW.</summary>
        Public ReadOnly Property ChemicalRate As Double
            Get
                Return MolarFlow * MolarChemical
            End Get
        End Property

        ''' <summary>Specific chemical exergy, in kJ/kg.</summary>
        Public ReadOnly Property SpecificChemical As Double
            Get
                If MolecularWeight <= 0.0 Then Return 0.0
                Return MolarChemical * 1000.0 / MolecularWeight
            End Get
        End Property

        ''' <summary>Specific total exergy, physical plus chemical, in kJ/kg.</summary>
        Public ReadOnly Property SpecificTotal As Double
            Get
                Return SpecificPhysical + SpecificChemical
            End Get
        End Property

        ''' <summary>Total exergy flow, physical plus chemical, in kW.</summary>
        Public ReadOnly Property TotalRate As Double
            Get
                Return PhysicalRate + ChemicalRate
            End Get
        End Property

        ''' <summary>The compounds whose chemical exergy was left out, with the reason.</summary>
        Public ReadOnly Property ExcludedCompounds As New List(Of CompoundChemicalExergy)

        ''' <summary>Problems found while the exergy was calculated, as texts for the user.</summary>
        Public ReadOnly Property Warnings As New List(Of String)

    End Class

End Namespace
