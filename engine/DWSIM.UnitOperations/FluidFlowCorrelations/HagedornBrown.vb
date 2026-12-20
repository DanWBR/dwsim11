'    Hagedorn and Brown multiphase flow correlation for vertical upward flow
'
'    A. R. Hagedorn and K. E. Brown, "Experimental Study of Pressure Gradients Occurring During Continuous Two-Phase Flow
'    in Small-Diameter Vertical Conduits", J. Pet. Tech. (April 1965) 475-484. Equations, charts and modifications as
'    given by J. P. Brill and H. Mukherjee, Multiphase Flow in Wells, SPE Monograph Vol. 17 (1999), Sec. 4.2.1,
'    Eqs. 4.2 to 4.10 and Figs. 4.2 to 4.4 (digitized in DigitizedCharts.vb), with the Griffith bubble-flow method of
'    Eqs. 4.58 to 4.62.
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' Hagedorn and Brown (1965), with the modifications Brill and Mukherjee describe: the Griffith bubble-flow method
    ''' where the Griffith and Wallis criterion predicts bubble flow, and the no-slip holdup wherever the correlation
    ''' gives less. With <see cref="UseDunsRosMap"/>, the Duns and Ros method replaces it where the Duns and Ros map
    ''' predicts transition or mist flow.
    ''' </summary>
    <Serializable()> Public Class HagedornBrown

        Inherits VerticalCorrelation

        ''' <summary>Use the Duns and Ros method in the transition and mist regions of its map.</summary>
        Public Property UseDunsRosMap As Boolean = False

        ''' <summary>Standard pressure of the abscissa of Fig. 4.2, 14.7 psia, Pa.</summary>
        Private Const Psc As Double = 101352.93

        Protected Overrides Function Evaluate(s As FlowState) As Gradient

            If UseDunsRosMap Then
                Dim dr As New DunsRos
                Select Case DunsRos.FlowRegion(s)
                    Case DunsRos.Region.Mist : Return dr.Mist(s, s.RhoG)
                    Case DunsRos.Region.Transition : Return dr.Transition(s, dr.BubbleOrSlug(s, False))
                End Select
            End If

            Dim bubble As Gradient = Nothing
            If GriffithBubble(s, bubble) Then Return bubble

            Dim xLv = NLv(s), xGv = Ngv(s), xD = Nd(s), xL = NL(s)
            Dim nlc = 10.0# ^ DigitizedCharts.Lookup(HB_NLC_X, HB_NLC_Y, Math.Log10(xL))
            Dim p = If(s.P > 0.0#, s.P, Psc)
            Dim a1 = xLv / xGv ^ 0.575 * (p / Psc) ^ 0.1 * nlc / xD
            Dim hlPsi = DigitizedCharts.Lookup(HB_HLpsi_X, HB_HLpsi_Y, Math.Log10(Math.Max(a1, 1.0E-30)))
            Dim a2 = xGv * xL ^ 0.38 / xD ^ 2.14
            Dim psi = If(a2 <= HB_psi_X(0), 1.0#, DigitizedCharts.Lookup(HB_psi_X, HB_psi_Y, a2))
            Dim HL = Math.Min(1.0#, Math.Max(s.LambdaL, hlPsi * psi))

            Dim rhoS = s.RhoL * HL + s.RhoG * (1.0# - HL)
            Dim muS = s.MuL ^ HL * s.MuG ^ (1.0# - HL)
            Dim ff = Moody(s.RhoN * s.Vm * s.D / muS, s.D, s.Eps)

            Dim g As New Gradient
            g.Regime = "Slug (Hagedorn and Brown)"
            g.HL = HL
            g.Density = rhoS
            g.Friction = ff * s.RhoN ^ 2 * s.Vm ^ 2 / (2.0# * rhoS * s.D)
            g.Ek = 0.0#
            Return g

        End Function

        ''' <summary>
        ''' The Griffith bubble-flow method where the Griffith and Wallis criterion of Eqs. 4.58 and 4.59 predicts bubble
        ''' flow: holdup from a slip velocity of 0.8 ft/s (Eq. 4.60) and the friction of the liquid (Eqs. 4.61, 4.62).
        ''' Returns false when the flow isn't bubble flow.
        ''' </summary>
        Public Shared Function GriffithBubble(s As FlowState, ByRef result As Gradient) As Boolean
            Dim vmF = s.Vm / 0.3048, dF = s.D / 0.3048
            Dim LB = Math.Max(0.13, 1.071 - 0.2218 * vmF ^ 2 / dF)
            If s.Vsg / s.Vm >= LB Then Return False
            Dim vs = 0.8 * 0.3048
            Dim r = s.Vm / vs
            Dim HL = 1.0# - 0.5 * (1.0# + r - Math.Sqrt(Math.Max(0.0#, (1.0# + r) ^ 2 - 4.0# * s.Vsg / vs)))
            HL = Math.Min(1.0#, Math.Max(s.LambdaL, HL))
            Dim vL = s.Vsl / HL
            Dim fb As New BeggsBrill
            Dim ff = fb.FrictionFactor(Math.Max(1.0#, s.RhoL * vL * s.D / s.MuL), s.D, s.Eps)
            result = New Gradient
            result.Regime = "Bubble (Griffith)"
            result.HL = HL
            result.Density = s.RhoL * HL + s.RhoG * (1.0# - HL)
            result.Friction = ff * s.RhoL * vL ^ 2 / (2.0# * s.D)
            result.Ek = 0.0#
            Return True
        End Function

    End Class

End Namespace
