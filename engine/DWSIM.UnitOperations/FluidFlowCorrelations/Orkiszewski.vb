'    Orkiszewski multiphase flow correlation for vertical upward flow
'
'    J. Orkiszewski, "Predicting Two-Phase Pressure Drops in Vertical Pipes", J. Pet. Tech. (June 1967) 829-838.
'    Equations as given by J. P. Brill and H. Mukherjee, Multiphase Flow in Wells, SPE Monograph Vol. 17 (1999),
'    Sec. 4.2.1, Eqs. 4.58 to 4.84 and Table 4.1.
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' Orkiszewski (1967): the Griffith bubble-flow method, Orkiszewski's slug-flow method with the liquid distribution
    ''' coefficient of Table 4.1, and the Duns and Ros method in the transition and mist regions.
    ''' </summary>
    <Serializable()> Public Class Orkiszewski

        Inherits VerticalCorrelation

        ''' <summary>Water is the continuous liquid phase (Eqs. 4.72 and 4.73); otherwise oil (Eqs. 4.74 to 4.76).</summary>
        Public Property WaterContinuous As Boolean = False

        Protected Overrides Function Evaluate(s As FlowState) As Gradient

            Dim bubble As Gradient = Nothing
            If HagedornBrown.GriffithBubble(s, bubble) Then Return bubble

            Select Case DunsRos.FlowRegion(s)
                Case DunsRos.Region.Mist : Return New DunsRos().Mist(s, s.RhoG)
                Case DunsRos.Region.Transition : Return New DunsRos().Transition(s, Slug(s))
            End Select
            Return Slug(s)

        End Function

        ''' <summary>Slug flow, Eqs. 4.63 to 4.79, with the second modification of Brill and Mukherjee (Eqs. 4.83 and
        ''' 4.84) where the slug density falls below the no-slip density.</summary>
        Private Function Slug(s As FlowState) As Gradient

            ' bubble rise velocity, Eqs. 4.64 to 4.71, in field units (ft, ft/s, lbm/ft3, cp)
            Dim dF = s.D / 0.3048, vmF = s.Vm / 0.3048, rhoLF = s.RhoL / 16.01846, muLcp = s.MuL * 1000.0#
            Dim sgd = Math.Sqrt(32.174 * dF)
            Dim ReL = s.RhoL * s.Vm * s.D / s.MuL
            Dim vb = 0.5 * sgd
            For it As Integer = 1 To 30
                Dim Reb = s.RhoL * vb * 0.3048 * s.D / s.MuL
                Dim vNew As Double
                If Reb <= 3000.0# Then
                    vNew = (0.546 + 0.00000874 * ReL) * sgd
                ElseIf Reb >= 8000.0# Then
                    vNew = (0.35 + 0.00000874 * ReL) * sgd
                Else
                    Dim vbs = (0.251 + 0.00000874 * ReL) * sgd
                    vNew = 0.5 * (vbs + Math.Sqrt(vbs ^ 2 + 13.59 * muLcp / (rhoLF * Math.Sqrt(dF))))
                End If
                If Math.Abs(vNew - vb) < 0.0001 * Math.Max(vb, 0.001) Then vb = vNew : Exit For
                vb = vNew
            Next

            ' liquid distribution coefficient, Table 4.1 (mu in cp, d in ft, vm in ft/s)
            Dim gam As Double
            Dim lgd = Math.Log10(dF), lgv = Math.Log10(Math.Max(vmF, 0.000001))
            If WaterContinuous Then
                If vmF < 10.0# Then
                    gam = 0.013 * Math.Log10(muLcp) / dF ^ 1.38 - 0.681 + 0.232 * lgv - 0.428 * lgd
                Else
                    gam = 0.045 * Math.Log10(muLcp) / dF ^ 0.799 - 0.709 - 0.162 * lgv - 0.888 * lgd
                End If
            Else
                If vmF < 10.0# Then
                    gam = 0.0127 * Math.Log10(muLcp + 1.0#) / dF ^ 1.415 - 0.284 + 0.167 * lgv + 0.113 * lgd
                Else
                    Dim X = -lgv * (0.01 * Math.Log10(muLcp + 1.0#) / dF ^ 1.571 + 0.397 + 0.63 * lgd)
                    gam = 0.0274 * Math.Log10(muLcp + 1.0#) / dF ^ 1.371 + 0.161 + 0.569 * lgd + X
                End If
            End If
            Dim vsl = s.Vsl / 0.3048, vsg = s.Vsg / 0.3048
            Dim rhoS0 = (s.RhoL * (vsl + vb) + s.RhoG * vsg) / (vmF + vb)
            If vmF < 10.0# Then
                gam = Math.Max(gam, -0.065 * vmF)
            Else
                gam = Math.Max(gam, -vb / (vmF + vb) * (1.0# - rhoS0 / s.RhoL))
            End If

            Dim rhoS = rhoS0 + s.RhoL * gam
            Dim g As New Gradient
            g.Regime = "Slug"
            g.Ek = 0.0#
            If rhoS < s.RhoN Then
                g.Density = s.RhoN
                g.HL = s.LambdaL
                Dim ffn = Moody(s.RhoN * s.Vm * s.D / s.MuN, s.D, s.Eps)
                g.Friction = ffn * s.RhoN * s.Vm ^ 2 / (2.0# * s.D)
            Else
                g.Density = rhoS
                g.HL = Math.Min(1.0#, Math.Max(s.LambdaL, (rhoS - s.RhoG) / (s.RhoL - s.RhoG)))
                Dim ff = Moody(ReL, s.D, s.Eps)
                g.Friction = ff * s.RhoL * s.Vm ^ 2 / (2.0# * s.D) * ((vsl + vb) / (vmF + vb) + gam)
            End If
            Return g

        End Function

    End Class

End Namespace
