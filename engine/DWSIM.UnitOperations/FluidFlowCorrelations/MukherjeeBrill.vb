'    Mukherjee and Brill multiphase flow correlation for inclined upward flow
'
'    H. Mukherjee and J. P. Brill, "Liquid Holdup Correlations for Inclined Two-Phase Flow", J. Pet. Tech. (May 1983)
'    1003-1008, and "Pressure Drop Correlations for Inclined Two-Phase Flow", J. Energy Res. Tech. (Dec. 1985) 549.
'    Equations and coefficients as given by J. P. Brill and H. Mukherjee, Multiphase Flow in Wells, SPE Monograph Vol. 17
'    (1999), Sec. 4.2.1, Eqs. 4.128 to 4.141 and Tables 4.4 and 4.5.
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' Mukherjee and Brill (1983, 1985) for upward flow: the bubble/slug and slug/annular-mist transitions of
    ''' Eqs. 4.128 to 4.130, the holdup of Eq. 4.135 with the uphill coefficients of Table 4.4, and the friction factors
    ''' of the bubble, slug and annular patterns (Eqs. 4.136 to 4.141, Table 4.5). Downhill and near-horizontal
    ''' increments go to the horizontal correlation.
    ''' </summary>
    <Serializable()> Public Class MukherjeeBrill

        Inherits VerticalCorrelation

        ' Table 4.4, uphill
        Private Const C1 As Double = -0.380113, C2 As Double = 0.129875, C3 As Double = -0.119788
        Private Const C4 As Double = 2.343227, C5 As Double = 0.475686, C6 As Double = 0.288657

        ' Table 4.5, friction factor ratio fR against the holdup ratio HR
        Private Shared ReadOnly HR_T As Double() = {0.01, 0.2, 0.3, 0.4, 0.5, 0.7, 1.0, 10.0}
        Private Shared ReadOnly FR_T As Double() = {1.0, 0.98, 1.2, 1.25, 1.3, 1.25, 1.0, 1.0}

        Protected Overrides Function Evaluate(s As FlowState) As Gradient

            Dim xLv = NLv(s), xGv = Ngv(s), xL = NL(s)
            Dim sn = s.SinTheta
            Dim HL = Math.Exp((C1 + C2 * sn + C3 * sn ^ 2 + C4 * xL ^ 2) * (xGv ^ C5 / xLv ^ C6))
            HL = Math.Min(1.0#, Math.Max(0.0#, HL))
            Dim rhoS = s.RhoL * HL + s.RhoG * (1.0# - HL)
            Dim fn = Moody(s.RhoN * s.Vm * s.D / s.MuN, s.D, s.Eps)

            Dim g As New Gradient
            g.HL = HL
            g.Density = rhoS
            g.Ek = If(s.P > 0.0#, rhoS * s.Vm * s.Vsg / s.P, 0.0#)

            Dim ngvSM = 10.0# ^ (1.401 - 2.694 * xL + 0.521 * xLv ^ 0.329)
            If xGv > ngvSM Then
                Dim HR = s.LambdaL / Math.Max(HL, 1.0E-09)
                Dim fR = DigitizedCharts.Lookup(HR_T, FR_T, HR)
                g.Regime = "Annular mist"
                g.Friction = fn * fR * rhoS * s.Vm ^ 2 / (2.0# * s.D)
                Return g
            End If

            Dim x = Math.Log10(xGv) + 0.94 + 0.074 * sn - 0.855 * sn ^ 2 + 3.695 * xL
            g.Regime = If(xLv > 10.0# ^ x, "Bubble", "Slug")
            g.Friction = fn * rhoS * s.Vm ^ 2 / (2.0# * s.D)
            Return g

        End Function

    End Class

End Namespace
