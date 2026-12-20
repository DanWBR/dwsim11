'    Gray vertical flow correlation for gas wells
'
'    H. E. Gray, "Vertical Flow Correlation in Gas Wells", in User's Manual for API 14B Subsurface Controlled Safety Valve
'    Sizing Computer Program, Appendix B, American Petroleum Institute (1974). Equations as given by J. P. Brill and
'    H. Mukherjee, Multiphase Flow in Wells, SPE Monograph Vol. 17 (1999), Sec. 4.2.1, Eqs. 4.11 to 4.20.
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' Gray (1974), for gas wells that also produce condensate or water: an empirical holdup (Eq. 4.15) and a friction
    ''' factor from a pseudo wall roughness that grows with the liquid on the wall (Eqs. 4.18 to 4.20). The modified form
    ''' takes the Moody friction factor at the actual no-slip Reynolds number, where the original takes fully turbulent
    ''' flow, and keeps the pseudo roughness below the pipe radius.
    ''' </summary>
    <Serializable()> Public Class Gray

        Inherits VerticalCorrelation

        ''' <summary>False for the modified form (actual Reynolds number, roughness below the radius).</summary>
        Public Property Original As Boolean = False

        Protected Overrides Function Evaluate(s As FlowState) As Gradient

            Dim R = s.Vsl / s.Vsg
            Dim dRho = Math.Max(s.RhoL - s.RhoG, 1.0E-06)
            Dim Nv = s.RhoN ^ 2 * s.Vm ^ 4 / (Gravity * s.Sigma * dRho)
            Dim NDg = Gravity * dRho * s.D ^ 2 / s.Sigma
            Dim B = 0.0814 * (1.0# - 0.0554 * Math.Log(1.0# + 730.0# * R / (R + 1.0#)))
            Dim HL = 1.0# - (1.0# - Math.Exp(-2.314 * (Nv * (1.0# + 205.0# / NDg)) ^ B)) / (R + 1.0#)
            HL = Math.Min(1.0#, Math.Max(0.0#, HL))

            ' pseudo wall roughness, Eqs. 4.18 to 4.20 (consistent units), at least 2.77e-5 ft
            Dim epsP = 28.5 * s.Sigma / (s.RhoN * s.Vm ^ 2)
            Dim eps As Double
            If R >= 0.007 Then
                eps = epsP
            Else
                eps = s.Eps + R * (epsP - s.Eps) / 0.007
            End If
            eps = Math.Max(eps, 0.0000277 * 0.3048)
            If Not Original Then eps = Math.Min(eps, s.D / 2.0#)

            Dim Re = If(Original, 1000000.0#, s.RhoN * s.Vm * s.D / s.MuN)
            Dim ff = Moody(Re, s.D, Math.Min(eps, s.D / 2.0#))

            Dim g As New Gradient
            g.Regime = If(Original, "Gray (original)", "Gray (modified)")
            g.HL = HL
            g.Density = s.RhoL * HL + s.RhoG * (1.0# - HL)
            g.Friction = ff * s.RhoN * s.Vm ^ 2 / (2.0# * s.D)
            g.Ek = 0.0#
            Return g

        End Function

    End Class

End Namespace
