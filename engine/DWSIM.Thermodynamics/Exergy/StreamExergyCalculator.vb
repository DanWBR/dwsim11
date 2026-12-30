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

            Try
                EvaluateAt(stream, T0, P, hT0P, sT0P)
                If Math.Abs(P - P0) <= 0.000001 * P0 Then
                    h00 = hT0P
                    s00 = sT0P
                Else
                    EvaluateAt(stream, T0, P0, h00, s00)
                End If
            Finally
                stream.AssignSelfToPP()
            End Try

            Dim result As New StreamExergy With {
                .StreamTag = tag,
                .Environment = environment,
                .MassFlow = stream.GetMassFlow(),
                .MolarFlow = stream.GetMolarFlow(),
                .MolecularWeight = stream.GetOverallMolecularWeight(),
                .SpecificThermal = (h - hT0P) - T0 * (s - sT0P),
                .SpecificMechanical = (hT0P - h00) - T0 * (sT0P - s00)
            }

            Return result

        End Function

        ''' <summary>
        ''' Flashes a clone of the stream at T and P, and returns its overall specific enthalpy
        ''' (kJ/kg) and entropy (kJ/[kg K]).
        ''' </summary>
        Private Shared Sub EvaluateAt(stream As MaterialStream, T As Double, P As Double, ByRef h As Double, ByRef s As Double)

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
            Finally
                cl.Dispose()
            End Try

        End Sub

    End Class

End Namespace
