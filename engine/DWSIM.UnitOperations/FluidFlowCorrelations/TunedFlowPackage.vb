'    Matching factors on the friction and the holdup of a flow correlation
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

Namespace FlowPackages

    ''' <summary>
    ''' A flow correlation with matching factors, as the FFACTOR and HFACTOR subcodes of the PIPESIM VCORRELATION and
    ''' HCORRELATION keywords define them (PIPESIM keyword reference): the friction factor multiplies the friction
    ''' pressure drop, and the holdup factor multiplies the liquid holdup and so changes the elevation pressure drop.
    ''' The vertical factors apply to the increments at or above <see cref="AngleThreshold"/> from the horizontal, and
    ''' the horizontal factors to the others.
    ''' </summary>
    Public Class TunedFlowPackage

        Inherits FPBaseClass

        Public Const Gravity As Double = 9.80665

        Public Property Inner As FPBaseClass

        Public Property AngleThreshold As Double = 45.0#

        Public Property VerticalFrictionFactor As Double = 1.0#

        Public Property VerticalHoldupFactor As Double = 1.0#

        Public Property HorizontalFrictionFactor As Double = 1.0#

        Public Property HorizontalHoldupFactor As Double = 1.0#

        ''' <summary>True when any factor differs from 1, so that the pipe needs this wrapper.</summary>
        Public Shared Function IsTuned(vf As Double, vh As Double, hf As Double, hh As Double) As Boolean
            Return vf <> 1.0# OrElse vh <> 1.0# OrElse hf <> 1.0# OrElse hh <> 1.0#
        End Function

        Public Overrides Function CalculateDeltaP(ByVal D As Double, ByVal L As Double, ByVal deltaz As Double, ByVal k As Double, ByVal qv As Double, ByVal ql As Double, ByVal muv As Double, ByVal mul As Double, ByVal rhov As Double, ByVal rhol As Double, ByVal surft As Double) As Object()

            Inner.Pressure = Pressure
            Inner.Temperature = Temperature
            Dim res = Inner.CalculateDeltaP(D, L, deltaz, k, qv, ql, muv, mul, rhov, rhol, surft)

            Dim sinT As Double = If(L > 0.0#, Math.Max(-1.0#, Math.Min(1.0#, deltaz / L)), 0.0#)
            Dim vertical As Boolean = Math.Asin(sinT) * 180.0# / Math.PI >= AngleThreshold
            Dim ff As Double = If(vertical, VerticalFrictionFactor, HorizontalFrictionFactor)
            Dim hf As Double = If(vertical, VerticalHoldupFactor, HorizontalHoldupFactor)
            If ff = 1.0# AndAlso hf = 1.0# Then Return res

            Dim dpf As Double = Convert.ToDouble(res(2))
            Dim dph As Double = Convert.ToDouble(res(3))
            Dim dpt As Double = Convert.ToDouble(res(4))

            Dim dpf2 As Double = dpf * ff
            Dim dph2 As Double = dph
            ' the holdup changes only where both phases flow; the elevation term takes the new mixture density
            If hf <> 1.0# AndAlso qv > 0.0# AndAlso ql > 0.0# AndAlso res(1) IsNot Nothing AndAlso IsNumeric(res(1)) Then
                Dim hl As Double = Convert.ToDouble(res(1))
                Dim hl2 As Double = Math.Max(0.0#, Math.Min(1.0#, hl * hf))
                dph2 = dph + Gravity * deltaz * (rhol - rhov) * (hl2 - hl)
                res(1) = hl2
            End If

            res(2) = dpf2
            res(3) = dph2
            res(4) = dpt + (dpf2 - dpf) + (dph2 - dph)
            Return res

        End Function

    End Class

End Namespace
