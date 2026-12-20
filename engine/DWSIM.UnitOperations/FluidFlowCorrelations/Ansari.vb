'    Ansari et al. comprehensive mechanistic model for upward two-phase flow in wellbores
'
'    A. M. Ansari, N. D. Sylvester, C. Sarica, O. Shoham and J. P. Brill, "A Comprehensive Mechanistic Model for Upward
'    Two-Phase Flow in Wellbores", SPE Production & Facilities (May 1994) 143-151. Equations as given by J. P. Brill and
'    H. Mukherjee, Multiphase Flow in Wells, SPE Monograph Vol. 17 (1999), Sec. 4.2.2, Eqs. 4.158 to 4.239.
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' Ansari et al. (1994): flow pattern from the Taitel et al. and Barnea transitions (Eqs. 4.158 to 4.172), and
    ''' separate physical models for bubble flow (dispersed or bubbly, Eqs. 4.173 to 4.184), fully developed slug flow
    ''' (Eqs. 4.185 to 4.203) and annular flow (Eqs. 4.204 to 4.239).
    ''' </summary>
    <Serializable()> Public Class Ansari

        Inherits VerticalCorrelation

        Protected Overrides Function Evaluate(s As FlowState) As Gradient

            Dim dRho = s.RhoL - s.RhoG
            Dim sn = Math.Max(s.SinTheta, 0.01)
            Dim vsH = 1.53 * (Gravity * s.Sigma * dRho / s.RhoL ^ 2) ^ 0.25

            ' annular flow: Eq. 4.163 and the two Barnea criteria
            Dim vsgAnn = 3.1 * (Gravity * s.Sigma * dRho / s.RhoG ^ 2) ^ 0.25
            If s.Vsg > vsgAnn Then
                Dim ann As Gradient = Nothing
                If AnnularExists(s, ann) Then Return ann
            End If

            ' dispersed bubble: Barnea, Eq. 4.161, unless the void fraction is above 0.76 (Eq. 4.162)
            Dim fns = Moody(s.RhoN * s.Vm * s.D / s.MuN, s.D, s.Eps)
            Dim lhs = 2.0# * (0.4 * s.Sigma / (dRho * Gravity)) ^ 0.5 * (s.RhoL / s.Sigma) ^ 0.6 * (fns / (2.0# * s.D)) ^ 0.4 * s.Vm ^ 1.2
            Dim rhs = 0.725 + 4.15 * (s.Vsg / s.Vm) ^ 0.5
            If lhs > rhs AndAlso s.Vsg < 3.17 * s.Vsl Then Return Dispersed(s)

            ' bubbly flow: only in pipes larger than dmin (Eq. 4.158), below transition B (Eq. 4.159)
            Dim dmin = 19.01 * Math.Sqrt(dRho * s.Sigma / (s.RhoL ^ 2 * Gravity))
            If s.D > dmin AndAlso s.Vsl > 3.0# * (s.Vsg - 0.25 * vsH * sn) Then Return Bubbly(s, vsH)

            Return Slug(s, vsH)

        End Function

        ''' <summary>Dispersed bubble flow: no slip (Eqs. 4.173 to 4.175, 4.181 to 4.184).</summary>
        Private Function Dispersed(s As FlowState) As Gradient
            Dim ff = Moody(s.RhoN * s.Vm * s.D / s.MuN, s.D, s.Eps)
            Dim g As New Gradient
            g.Regime = "Dispersed bubble"
            g.HL = s.LambdaL
            g.Density = s.RhoN
            g.Friction = ff * s.RhoN * s.Vm ^ 2 / (2.0# * s.D)
            Return g
        End Function

        ''' <summary>Bubbly flow: the holdup of the implicit Eq. 4.178, solved by bisection, and Eqs. 4.179 to 4.184.</summary>
        Private Function Bubbly(s As FlowState, vsH As Double) As Gradient
            Dim lo = 0.0#, hi = 1.0#
            For it As Integer = 1 To 60
                Dim h = 0.5 * (lo + hi)
                Dim fx = vsH * Math.Sqrt(h) - (s.Vsg / (1.0# - h) - 1.2 * s.Vm)
                ' fx falls with the gas fraction: at h -> 1 the gas velocity term grows without bound
                If fx > 0.0# Then lo = h Else hi = h
            Next
            Dim HL = Math.Max(s.LambdaL, 0.5 * (lo + hi))
            Dim rhoTP = s.RhoL * HL + s.RhoG * (1.0# - HL)
            Dim muTP = s.MuL * HL + s.MuG * (1.0# - HL)
            Dim ff = Moody(rhoTP * s.Vm * s.D / muTP, s.D, s.Eps)
            Dim g As New Gradient
            g.Regime = "Bubbly"
            g.HL = HL
            g.Density = rhoTP
            g.Friction = ff * rhoTP * s.Vm ^ 2 / (2.0# * s.D)
            Return g
        End Function

        ''' <summary>Fully developed slug flow, Eqs. 4.185 to 4.203.</summary>
        Private Function Slug(s As FlowState, vsH As Double) As Gradient
            Dim dRho = s.RhoL - s.RhoG
            Dim vTB = 1.2 * s.Vm + 0.35 * Math.Sqrt(Gravity * s.D * dRho / s.RhoL)
            Dim HgLS = Math.Min(0.9999, s.Vsg / (0.425 + 2.65 * s.Vm))
            Dim HLLS = 1.0# - HgLS
            Dim vgLS = 1.2 * s.Vm + vsH * Math.Sqrt(HLLS)
            Dim Abar = HgLS * (vTB - vgLS) + s.Vm
            Dim c = 9.916 * Math.Sqrt(Gravity * s.D)

            ' Eq. 4.195 for HLTB by Newton-Raphson (Eqs. 4.197 to 4.199), kept inside (0, 1)
            Dim HLTB = 0.15
            For it As Integer = 1 To 50
                Dim sq = Math.Sqrt(Math.Max(1.0E-12, 1.0# - HLTB))
                Dim F = c * Math.Sqrt(Math.Max(0.0#, 1.0# - sq)) * HLTB - vTB * (1.0# - HLTB) + Abar
                Dim dF = vTB + c * Math.Sqrt(Math.Max(1.0E-12, 1.0# - sq)) + c * HLTB / (4.0# * Math.Sqrt(Math.Max(1.0E-12, (1.0# - HLTB) * (1.0# - sq))))
                Dim nxt = HLTB - F / dF
                nxt = Math.Max(0.000001, Math.Min(0.999999, nxt))
                If Math.Abs(nxt - HLTB) < 0.0000001 Then HLTB = nxt : Exit For
                HLTB = nxt
            Next

            Dim HgTB = 1.0# - HLTB
            Dim vLTB = 9.916 * Math.Sqrt(Gravity * s.D * (1.0# - Math.Sqrt(HgTB)))
            Dim vLLS = vTB - (vTB + vLTB) * HLTB / HLLS
            Dim vgTB = vTB - (vTB - vgLS) * (1.0# - HLLS) / Math.Max(1.0E-09, 1.0# - HLTB)
            Dim beta = (s.Vsg - vgLS * (1.0# - HLLS)) / (vgTB * (1.0# - HLTB) - vgLS * (1.0# - HLLS))
            beta = Math.Max(0.0#, Math.Min(1.0#, beta))

            Dim rhoLS = s.RhoL * HLLS + s.RhoG * (1.0# - HLLS)
            Dim muLS = s.MuL * HLLS + s.MuG * (1.0# - HLLS)
            Dim fLS = Moody(rhoLS * s.Vm * s.D / muLS, s.D, s.Eps)

            Dim g As New Gradient
            g.Regime = "Slug"
            g.HL = (1.0# - beta) * HLLS + beta * HLTB
            g.Density = (1.0# - beta) * rhoLS + beta * s.RhoG
            g.Friction = fLS * rhoLS * s.Vm ^ 2 / (2.0# * s.D) * (1.0# - beta)
            Return g
        End Function

        ''' <summary>
        ''' Annular flow (Eqs. 4.204 to 4.239): the film thickness from the combined momentum balance of Eq. 4.233, with
        ''' the Barnea criteria of Eqs. 4.165 and 4.169 deciding whether the pattern is annular at all. Returns false when
        ''' either criterion fails, which leaves slug or bubble flow.
        ''' </summary>
        Private Function AnnularExists(s As FlowState, ByRef result As Gradient) As Boolean

            Dim vcrit = 10000.0# * s.Vsg * s.MuG / s.Sigma * Math.Sqrt(s.RhoG / s.RhoL)
            Dim FE = Math.Max(0.0#, Math.Min(0.999, 1.0# - Math.Exp(-0.125 * (vcrit - 1.5))))
            Dim lamLC = FE * s.Vsl / (FE * s.Vsl + s.Vsg)
            Dim rhoC = s.RhoL * lamLC + s.RhoG * (1.0# - lamLC)
            Dim vSC = FE * s.Vsl + s.Vsg
            Dim muSC = s.MuL * lamLC + s.MuG * (1.0# - lamLC)
            Dim fSC = Moody(rhoC * vSC * s.D / muSC, s.D, s.Eps)
            Dim fSL = Moody(s.RhoL * s.Vsl * s.D / s.MuL, s.D, s.Eps)
            Dim dpSC = fSC * rhoC * vSC ^ 2 / (2.0# * s.D)
            Dim dpSL = fSL * s.RhoL * s.Vsl ^ 2 / (2.0# * s.D)
            Dim XM2 = (1.0# - FE) ^ 2 * dpSL / dpSC          ' fF/fSL taken as 1
            Dim YM = Gravity * s.SinTheta * (s.RhoL - rhoC) / dpSC
            Dim zk = If(FE > 0.9, 300.0#, 24.0# * (s.RhoL / s.RhoG) ^ (1.0# / 3.0#))

            ' Eq. 4.233 for the dimensionless film thickness, by bisection on (0, 0.5)
            Dim fun = Function(dd As Double) As Double
                          Dim hf = 4.0# * dd * (1.0# - dd)
                          Dim zz = 1.0# + zk * dd
                          Return YM - zz / (hf * (1.0# - hf) ^ 2.5) + XM2 / hf ^ 3
                      End Function
            Dim lo = 0.000001, hi = 0.499
            Dim flo = fun(lo)
            For it As Integer = 1 To 80
                Dim m = 0.5 * (lo + hi)
                Dim fm = fun(m)
                If Math.Sign(fm) = Math.Sign(flo) Then lo = m : flo = fm Else hi = m
            Next
            Dim dl = 0.5 * (lo + hi)
            Dim HLF = 4.0# * dl * (1.0# - dl)

            ' Barnea: the film bridges the pipe (Eq. 4.165), or the film is unstable (Eqs. 4.169 to 4.172)
            If HLF + lamLC * (1.0# - 2.0# * dl) ^ 2 > 0.12 Then Return False
            Dim fmin = Function(h As Double) As Double
                           Return YM - (2.0# - 1.5 * h) / (h ^ 3 * (1.0# - 1.5 * h)) * XM2
                       End Function
            ' the right side of Eq. 4.169 grows without bound at both ends of (0, 2/3), so the equation has a root only
            ' where YM is large enough; the smallest root is the thinnest film at which the film becomes unstable, and
            ' without a root the film is stable at any thickness
            Dim prevH = 0.001, prevF = fmin(prevH), hfMin = Double.MaxValue
            For hh As Double = 0.002 To 0.665 Step 0.001
                Dim fh = fmin(hh)
                If prevF < 0.0# AndAlso fh >= 0.0# Then
                    Dim a = prevH, b = hh
                    For it As Integer = 1 To 40
                        Dim m = 0.5 * (a + b)
                        If fmin(m) < 0.0# Then a = m Else b = m
                    Next
                    hfMin = 0.5 * (a + b)
                    Exit For
                End If
                prevH = hh : prevF = fh
            Next
            If HLF > hfMin Then Return False

            Dim zz2 = 1.0# + zk * dl
            Dim phiC2 = zz2 / (1.0# - 2.0# * dl) ^ 5
            result = New Gradient
            result.Regime = "Annular"
            result.HL = HLF + lamLC * (1.0# - 2.0# * dl) ^ 2
            result.Density = rhoC
            result.Friction = phiC2 * dpSC
            result.Ek = 0.0#
            Return True

        End Function

    End Class

End Namespace
