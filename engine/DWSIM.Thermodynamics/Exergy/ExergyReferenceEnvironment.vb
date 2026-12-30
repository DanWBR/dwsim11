'    Exergy Analysis: reference environment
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
    ''' The environment that exergy is measured against: its temperature T0 and pressure P0.
    ''' </summary>
    ''' <remarks>
    ''' The defaults, 25 °C and 101.325 kPa, are those of the reference environment of Szargut et al.
    ''' (1988) as given in Table 2 of Ghannadzadeh et al., "General methodology for exergy balance in
    ''' ProSimPlus process simulator", Energy 44 (2012) 38-59.
    ''' </remarks>
    Public Class ExergyReferenceEnvironment

        ''' <summary>The standard temperature of the reference environment, in K.</summary>
        Public Const StandardTemperature As Double = 298.15

        ''' <summary>The standard pressure of the reference environment, in Pa.</summary>
        Public Const StandardPressure As Double = 101325.0

        ''' <summary>Temperature of the environment, T0, in K.</summary>
        Public Property Temperature As Double = StandardTemperature

        ''' <summary>Pressure of the environment, P0, in Pa.</summary>
        Public Property Pressure As Double = StandardPressure

        ''' <summary>The table of standard chemical exergy of the elements.</summary>
        Public Property ElementTable As ElementExergyTableSource = ElementExergyTableSource.RiveroGarfias2006

        ''' <summary>When False, only the physical exergy of the streams is calculated.</summary>
        Public Property IncludeChemicalExergy As Boolean = True

        Public Sub New()
        End Sub

        ''' <param name="temperature">T0, in K.</param>
        ''' <param name="pressure">P0, in Pa.</param>
        Public Sub New(temperature As Double, pressure As Double)
            Me.Temperature = temperature
            Me.Pressure = pressure
        End Sub

    End Class

End Namespace
