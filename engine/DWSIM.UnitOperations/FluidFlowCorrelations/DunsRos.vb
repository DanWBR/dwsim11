'    Duns and Ros multiphase flow correlation for vertical upward flow
'
'    H. Duns Jr. and N. C. J. Ros, "Vertical Flow of Gas and Liquid Mixtures in Wells", Proc. 6th World Petroleum
'    Congress, Frankfurt (1963) 451. Equations and charts as given by J. P. Brill and H. Mukherjee, Multiphase Flow in
'    Wells, SPE Monograph Vol. 17 (1999), Sec. 4.2.1, Eqs. 4.31 to 4.57 and Figs. 4.6 to 4.9 (digitized in
'    DigitizedCharts.vb).
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' Duns and Ros (1963): four flow regions (bubble, slug, transition and mist) from the dimensionless gas and liquid
    ''' velocity numbers, a slip velocity correlated in each region, and a friction factor for each region.
    ''' </summary>
    <Serializable()> Public Class DunsRos

        Inherits VerticalCorrelation

        Public Enum Region
            Bubble
            Slug
            Transition
            Mist
        End Enum

        ''' <summary>The region of the Duns and Ros flow-pattern map (Eqs. 4.32a to 4.32c).</summary>
        Public Shared Function FlowRegion(s As FlowState) As Region
            Dim xLv = VerticalCorrelation.NLv(s), xGv = VerticalCorrelation.Ngv(s)
            Dim lnd = Math.Log10(VerticalCorrelation.Nd(s))
            Dim L1 = DigitizedCharts.Lookup(DR_L1_X, DR_L1_Y, lnd)
            Dim L2 = DigitizedCharts.Lookup(DR_L2_X, DR_L2_Y, lnd)
            If xGv < L1 + L2 * xLv Then Return Region.Bubble
            If xGv < 50.0# + 36.0# * xLv Then Return Region.Slug
            If xGv > 75.0# + 84.0# * xLv ^ 0.75 Then Return Region.Mist
            Return Region.Transition
        End Function

        Protected Overrides Function Evaluate(s As FlowState) As Gradient
            Select Case FlowRegion(s)
                Case Region.Bubble : Return BubbleOrSlug(s, True)
                Case Region.Slug : Return BubbleOrSlug(s, False)
                Case Region.Mist : Return Mist(s, s.RhoG)
                Case Else : Return Transition(s, BubbleOrSlug(s, False))
            End Select
        End Function

        ''' <summary>Bubble (Eqs. 4.37 to 4.42) or slug flow (Eqs. 4.43 and 4.44).</summary>
        Public Function BubbleOrSlug(s As FlowState, bubble As Boolean) As Gradient

            Dim xLv = VerticalCorrelation.NLv(s), xGv = VerticalCorrelation.Ngv(s)
            Dim xD = VerticalCorrelation.Nd(s), lnl = Math.Log10(VerticalCorrelation.NL(s))
            Dim slipNumber As Double

            If bubble Then
                Dim F1 = 10.0# ^ DigitizedCharts.Lookup(DR_F1_X, DR_F1_Y, lnl)
                Dim F2 = 10.0# ^ DigitizedCharts.Lookup(DR_F2_X, DR_F2_Y, lnl)
                Dim F3 = 10.0# ^ DigitizedCharts.Lookup(DR_F3_X, DR_F3_Y, lnl)
                Dim F4 = DigitizedCharts.Lookup(DR_F4_X, DR_F4_Y, lnl)
                Dim F3p = F3 - F4 / xD
                slipNumber = F1 + F2 * xLv + F3p * (xGv / (1.0# + xLv)) ^ 2
            Else
                Dim F5 = 10.0# ^ DigitizedCharts.Lookup(DR_F5_X, DR_F5_Y, lnl)
                Dim F6 = DigitizedCharts.Lookup(DR_F6_X, DR_F6_Y, lnl)
                Dim F7 = 10.0# ^ DigitizedCharts.Lookup(DR_F7_X, DR_F7_Y, lnl)
                Dim F6p = 0.029 * xD + F6
                slipNumber = (1.0# + F5) * (xGv ^ 0.982 + F6p) / (1.0# + F7 * xLv) ^ 2
            End If

            Dim vs = VerticalCorrelation.VelocityFromNumber(slipNumber, s)
            Dim HL = VerticalCorrelation.HoldupFromSlip(vs, s)

            ' friction (Eqs. 4.39 to 4.42): the liquid-phase Moody factor, corrected for the in-situ gas/liquid ratio
            Dim fr1 = Moody(s.RhoL * s.Vsl * s.D / s.MuL, s.D, s.Eps)
            Dim absc = fr1 * s.Vsg * xD ^ (2.0# / 3.0#) / s.Vsl
            Dim fr2 = 10.0# ^ DigitizedCharts.Lookup(DR_Friction_f2_X, DR_Friction_f2_Y, Math.Log10(Math.Max(absc, 1.0E-30)))
            Dim fr3 = 1.0# + fr1 / 4.0# * Math.Sqrt(s.Vsg / (50.0# * s.Vsl))
            Dim fr = fr1 * fr2 / fr3

            Dim g As New Gradient
            g.Regime = If(bubble, "Bubble", "Slug")
            g.HL = HL
            g.Density = s.RhoL * HL + s.RhoG * (1.0# - HL)
            g.Friction = fr * s.RhoL * s.Vsl * s.Vm / (2.0# * s.D)
            g.Ek = 0.0#
            Return g

        End Function

        ''' <summary>
        ''' Mist flow (Eqs. 4.45 to 4.53): no slip, and the friction of the gas on the waves of the liquid film, whose
        ''' roughness comes from the Weber number of the film (Eqs. 4.49 and 4.50). <paramref name="rhoG"/> is the gas
        ''' density to use, which the transition region lowers (Eq. 4.57).
        ''' </summary>
        Public Function Mist(s As FlowState, rhoG As Double) As Gradient

            ' film roughness, Eqs. 4.49 and 4.50, which are written for d in ft, vsg in ft/s, rho_g in lbm/ft3 and
            ' sigma in dynes/cm; the product NWe x Nmu does not depend on the roughness itself
            Dim nweNmu = (rhoG * s.Vsg ^ 2 / s.Sigma) * (s.MuL ^ 2 / (s.RhoL * s.Sigma))
            Dim sigmaF = s.Sigma * 1000.0#, rhoGF = rhoG / 16.01846, vsgF = s.Vsg / 0.3048, dF = s.D / 0.3048
            Dim ed As Double
            If nweNmu <= 0.005 Then
                ed = 0.0749 * sigmaF / (rhoGF * vsgF ^ 2 * dF)
            Else
                ed = 0.3713 * sigmaF / (rhoGF * vsgF ^ 2 * dF) * nweNmu ^ 0.302
            End If
            ed = Math.Max(ed, s.Eps / s.D)
            ed = Math.Min(ed, 0.499)

            ' the waves take room from the gas: d - eps and vsg d^2/(d - eps)^2 in the friction term
            Dim d2 = s.D * (1.0# - ed)
            Dim vsg2 = s.Vsg * (s.D / d2) ^ 2
            Dim ed2 = ed * s.D / d2
            Dim f As Double
            If ed2 > 0.05 Then
                f = 4.0# * (1.0# / (4.0# * Math.Log10(0.27 * ed2)) ^ 2 + 0.067 * ed2 ^ 1.73)
            Else
                f = Moody(rhoG * vsg2 * d2 / s.MuG, d2, ed2 * d2)
            End If

            Dim rhoN = s.RhoL * s.LambdaL + rhoG * (1.0# - s.LambdaL)
            Dim g As New Gradient
            g.Regime = "Mist"
            g.HL = s.LambdaL
            g.Density = rhoN
            g.Friction = f * rhoG * vsg2 ^ 2 / (2.0# * d2)
            g.Ek = If(s.P > 0.0#, s.Vm * s.Vsg * rhoN / s.P, 0.0#)
            Return g

        End Function

        ''' <summary>
        ''' Transition region (Eqs. 4.55 to 4.57): the slug-flow and the mist-flow gradients, interpolated linearly
        ''' between the two boundaries, with the mist calculated for a gas density scaled by Ngv / Ngv,Tr/M.
        ''' <paramref name="slug"/> is the slug-flow gradient of the method that calls it.
        ''' </summary>
        Public Function Transition(s As FlowState, slug As Gradient) As Gradient
            Dim xLv = VerticalCorrelation.NLv(s), xGv = VerticalCorrelation.Ngv(s)
            Dim nST = 50.0# + 36.0# * xLv, nTM = 75.0# + 84.0# * xLv ^ 0.75
            Dim w = Math.Max(0.0#, Math.Min(1.0#, (nTM - xGv) / (nTM - nST)))
            Return Blend(slug, Mist(s, s.RhoG * xGv / nTM), w, "Transition")
        End Function

        ''' <summary>A fraction <paramref name="a"/> of one gradient and the rest of another.</summary>
        Public Shared Function Blend(first As Gradient, second As Gradient, a As Double, regime As String) As Gradient
            Dim g As New Gradient
            g.Regime = regime
            g.HL = a * first.HL + (1.0# - a) * second.HL
            g.Density = a * first.Density + (1.0# - a) * second.Density
            g.Friction = a * first.Friction + (1.0# - a) * second.Friction
            g.Ek = a * first.Ek + (1.0# - a) * second.Ek
            Return g
        End Function

    End Class

End Namespace
