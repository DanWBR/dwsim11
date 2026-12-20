'    Base class of the vertical multiphase flow correlations
'
'    The correlations and their equations follow J. P. Brill and H. Mukherjee, Multiphase Flow in Wells, SPE Monograph
'    Vol. 17, Society of Petroleum Engineers, Richardson, Texas (1999), Chap. 4.
'
'    This file is part of DWSIM, released under the GNU General Public License, version 3 or later.

Namespace FlowPackages

    ''' <summary>
    ''' A correlation developed for upward flow in wells. An increment that rises at least <see cref="AngleThreshold"/>
    ''' degrees from the horizontal is calculated by the correlation; any other increment (near-horizontal, or downward)
    ''' goes to <see cref="HorizontalPackage"/>, the way a production simulator pairs a vertical and a horizontal
    ''' correlation on one pipe. The derived classes give the liquid holdup, the friction gradient and the density of the
    ''' elevation term for upward flow; this class turns them into the pressure drop of the increment.
    ''' </summary>
    <Serializable()> Public MustInherit Class VerticalCorrelation

        Inherits FPBaseClass

        Public Const Gravity As Double = 9.80665

        ''' <summary>Smallest inclination from the horizontal, degrees, at which the correlation is used.</summary>
        Public Property AngleThreshold As Double = 45.0#

        ''' <summary>The correlation for the increments below <see cref="AngleThreshold"/>.</summary>
        Public Property HorizontalPackage As FPBaseClass = New BeggsBrill()

        ''' <summary>The state of the flow in an increment, in SI units.</summary>
        Public Structure FlowState
            ''' <summary>Inside diameter (m), absolute wall roughness (m).</summary>
            Public D, Eps As Double
            ''' <summary>Superficial liquid and gas velocities and the mixture velocity, m/s.</summary>
            Public Vsl, Vsg, Vm As Double
            ''' <summary>Densities (kg/m3), viscosities (Pa.s) and the gas/liquid surface tension (N/m).</summary>
            Public RhoL, RhoG, MuL, MuG, Sigma As Double
            ''' <summary>Pressure, Pa (0 when unknown); sine of the inclination.</summary>
            Public P, SinTheta As Double
            ''' <summary>No-slip liquid holdup, density (kg/m3) and viscosity (Pa.s).</summary>
            Public LambdaL, RhoN, MuN As Double
        End Structure

        ''' <summary>What a correlation gives for an increment.</summary>
        Public Structure Gradient
            Public Regime As String
            ''' <summary>Liquid holdup.</summary>
            Public HL As Double
            ''' <summary>Friction pressure gradient, Pa/m.</summary>
            Public Friction As Double
            ''' <summary>Density of the elevation term, kg/m3.</summary>
            Public Density As Double
            ''' <summary>Dimensionless kinetic energy of the acceleration term (0 when neglected).</summary>
            Public Ek As Double
        End Structure

        Protected MustOverride Function Evaluate(s As FlowState) As Gradient

        Public Overrides Function CalculateDeltaP(ByVal D As Double, ByVal L As Double, ByVal deltaz As Double, ByVal k As Double, ByVal qv As Double, ByVal ql As Double, ByVal muv As Double, ByVal mul As Double, ByVal rhov As Double, ByVal rhol As Double, ByVal surft As Double) As Object()

            If qv <= 0.0# Then Return CalculateDeltaPLiquid(D, L, deltaz, k, ql, mul, rhol)
            If ql <= 0.0# Then Return CalculateDeltaPGas(D, L, deltaz, k, qv, muv, rhov)

            Dim sinT As Double = If(L > 0.0#, Math.Max(-1.0#, Math.Min(1.0#, deltaz / L)), 0.0#)
            Dim angle As Double = Math.Asin(sinT) * 180.0# / Math.PI
            If angle < AngleThreshold Then
                HorizontalPackage.Pressure = Pressure
                HorizontalPackage.Temperature = Temperature
                Return HorizontalPackage.CalculateDeltaP(D, L, deltaz, k, qv, ql, muv, mul, rhov, rhol, surft)
            End If

            Dim s As New FlowState
            Dim A As Double = Math.PI * D * D / 4.0#
            s.D = D : s.Eps = k
            s.Vsl = ql / 86400.0# / A
            s.Vsg = qv / 86400.0# / A
            s.Vm = s.Vsl + s.Vsg
            s.RhoL = rhol : s.RhoG = rhov
            s.MuL = mul * 0.001 : s.MuG = muv * 0.001
            s.Sigma = surft
            s.P = Pressure
            s.SinTheta = sinT
            s.LambdaL = s.Vsl / s.Vm
            s.RhoN = s.RhoL * s.LambdaL + s.RhoG * (1.0# - s.LambdaL)
            s.MuN = s.MuL * s.LambdaL + s.MuG * (1.0# - s.LambdaL)

            Dim g As Gradient = Evaluate(s)

            Dim dPf As Double = g.Friction * L
            Dim dPh As Double = g.Density * Gravity * deltaz
            Dim ek As Double = Math.Max(0.0#, Math.Min(0.95, g.Ek))
            Dim dPt As Double = (dPf + dPh) / (1.0# - ek)

            Return New Object() {g.Regime, g.HL, dPf, dPh, dPt}

        End Function

        ' ---- dimensionless groups of Duns and Ros (Brill and Mukherjee, Eqs. 4.3 to 4.6), in consistent units

        ''' <summary>Liquid velocity number.</summary>
        Public Shared Function NLv(s As FlowState) As Double
            Return s.Vsl * (s.RhoL / (Gravity * s.Sigma)) ^ 0.25
        End Function

        ''' <summary>Gas velocity number.</summary>
        Public Shared Function Ngv(s As FlowState) As Double
            Return s.Vsg * (s.RhoL / (Gravity * s.Sigma)) ^ 0.25
        End Function

        ''' <summary>Pipe diameter number.</summary>
        Public Shared Function Nd(s As FlowState) As Double
            Return s.D * Math.Sqrt(s.RhoL * Gravity / s.Sigma)
        End Function

        ''' <summary>Liquid viscosity number.</summary>
        Public Shared Function NL(s As FlowState) As Double
            Return s.MuL * (Gravity / (s.RhoL * s.Sigma ^ 3)) ^ 0.25
        End Function

        ''' <summary>A velocity in m/s from its dimensionless velocity number (the inverse of Eq. 4.33).</summary>
        Public Shared Function VelocityFromNumber(n As Double, s As FlowState) As Double
            Return n / (s.RhoL / (Gravity * s.Sigma)) ^ 0.25
        End Function

        ''' <summary>Moody friction factor for a Reynolds number, guarding a zero or negative number.</summary>
        Protected Function Moody(Re As Double, D As Double, eps As Double) As Double
            If Not (Re > 1.0#) Then Return 64.0#
            Return FrictionFactor(Re, D, eps)
        End Function

        ''' <summary>
        ''' Liquid holdup from a slip velocity (Eq. 4.36): the root of vs = vsg/(1 - HL) - vsl/HL in (0, 1].
        ''' </summary>
        Public Shared Function HoldupFromSlip(vs As Double, s As FlowState) As Double
            If vs <= 0.0# Then Return s.LambdaL
            Dim hl As Double = (vs - s.Vm + Math.Sqrt((s.Vm - vs) ^ 2 + 4.0# * vs * s.Vsl)) / (2.0# * vs)
            Return Math.Max(s.LambdaL, Math.Min(1.0#, hl))
        End Function

    End Class

End Namespace
