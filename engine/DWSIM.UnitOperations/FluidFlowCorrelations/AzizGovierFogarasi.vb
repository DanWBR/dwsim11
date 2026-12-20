'    Aziz, Govier and Fogarasi multiphase flow correlation for vertical upward flow
'
'    K. Aziz, G. W. Govier and M. Fogarasi, "Pressure Drop in Wells Producing Oil and Gas", J. Cdn. Pet. Tech. (July-Sept.
'    1972) 38-48. Equations as given by J. P. Brill and H. Mukherjee, Multiphase Flow in Wells, SPE Monograph Vol. 17
'    (1999), Sec. 4.2.1, Eqs. 4.85 to 4.102.
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' Aziz, Govier and Fogarasi (1972): the flow pattern from the Govier and Aziz map (Eqs. 4.85 to 4.89), a drift-flux
    ''' holdup for bubble and slug flow (Eqs. 4.90 to 4.98), and the Duns and Ros method in mist flow, with linear
    ''' interpolation in the transition region (Eqs. 4.101 and 4.102).
    ''' </summary>
    <Serializable()> Public Class AzizGovierFogarasi

        Inherits VerticalCorrelation

        Protected Overrides Function Evaluate(s As FlowState) As Gradient

            ' map coordinates, Eqs. 4.85 and 4.86: velocities in ft/s, densities in lbm/ft3, sigma in dynes/cm
            Dim rhoLF = s.RhoL / 16.01846, rhoGF = s.RhoG / 16.01846, sigF = s.Sigma * 1000.0#
            Dim fac = ((72.0# / sigF) * (rhoLF / 62.4)) ^ 0.25
            Dim Nx = s.Vsg / 0.3048 * (rhoGF / 0.0764) ^ (1.0# / 3.0#) * fac
            Dim Ny = s.Vsl / 0.3048 * fac
            Dim N1 = 0.51 * (100.0# * Ny) ^ 0.172
            Dim N2 = 8.6 + 3.8 * Ny
            Dim N3 = 70.0# * (100.0# * Ny) ^ -0.152

            If Nx < N1 Then Return Bubble(s)
            If Ny >= 4.0# Then
                If Nx < 26.5 Then Return Slug(s)
                Return New DunsRos().Mist(s, s.RhoG)
            End If
            If Nx < N2 Then Return Slug(s)
            If Nx > N3 Then Return New DunsRos().Mist(s, s.RhoG)
            Dim w = Math.Max(0.0#, Math.Min(1.0#, (N3 - Nx) / (N3 - N2)))
            Return DunsRos.Blend(Slug(s), New DunsRos().Mist(s, s.RhoG), w, "Transition")

        End Function

        ''' <summary>Bubble flow, Eqs. 4.90 to 4.94.</summary>
        Private Function Bubble(s As FlowState) As Gradient
            Dim vbs = 1.41 * (s.Sigma * Gravity * (s.RhoL - s.RhoG) / s.RhoL ^ 2) ^ 0.25
            Dim HL = Holdup(s, vbs)
            Dim rhoS = s.RhoL * HL + s.RhoG * (1.0# - HL)
            Dim ff = Moody(s.RhoL * s.Vm * s.D / s.MuL, s.D, s.Eps)
            Dim g As New Gradient
            g.Regime = "Bubble"
            g.HL = HL
            g.Density = rhoS
            g.Friction = ff * rhoS * s.Vm ^ 2 / (2.0# * s.D)
            Return g
        End Function

        ''' <summary>Slug flow, Eqs. 4.95 to 4.100, with the Taylor-bubble rise velocity of Wallis.</summary>
        Private Function Slug(s As FlowState) As Gradient
            Dim dRho = s.RhoL - s.RhoG
            Dim NE = Gravity * s.D ^ 2 * dRho / s.Sigma
            Dim Nv = Math.Sqrt(s.D ^ 3 * Gravity * s.RhoL * dRho) / s.MuL
            Dim m As Double
            If Nv >= 250.0# Then
                m = 10.0#
            ElseIf Nv > 18.0# Then
                m = 69.0# * Nv ^ -0.35
            Else
                m = 25.0#
            End If
            Dim C = 0.345 * (1.0# - Math.Exp(-0.029 * Nv)) * (1.0# - Math.Exp((3.37 - NE) / m))
            Dim vbs = C * Math.Sqrt(Gravity * s.D * dRho / s.RhoL)
            Dim HL = Holdup(s, vbs)
            Dim ff = Moody(s.RhoL * s.Vm * s.D / s.MuL, s.D, s.Eps)
            Dim g As New Gradient
            g.Regime = "Slug"
            g.HL = HL
            g.Density = s.RhoL * HL + s.RhoG * (1.0# - HL)
            g.Friction = ff * s.RhoL * HL * s.Vm ^ 2 / (2.0# * s.D)
            Return g
        End Function

        ''' <summary>Holdup from the rise velocity of the bubbles in the flowing mixture, Eqs. 4.90 and 4.91.</summary>
        Private Shared Function Holdup(s As FlowState, vbs As Double) As Double
            Dim vbf = 1.2 * s.Vm + vbs
            Return Math.Min(1.0#, Math.Max(s.LambdaL, 1.0# - s.Vsg / vbf))
        End Function

    End Class

End Namespace
