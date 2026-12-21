
'    Black Oil Property Package additional routines
'    Copyright 2015 Daniel Wagner O. de Medeiros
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

Imports System.Math
Imports props1 = DWSIM.Thermodynamics.PetroleumCharacterization.Methods.PropertyMethods

Namespace PropertyPackages.Auxiliary
    ''' <summary>Correlations for the gas in solution in the oil of the stock-tank components.</summary>
    Public Enum SolutionGasCorrelation
        Standing = 0
        Lasater = 1
    End Enum

    ''' <summary>Correlations for the viscosity of the oil without gas in solution (dead oil).</summary>
    Public Enum DeadOilViscosityCorrelation
        ''' <summary>The formula the package used before the correlation could be chosen.</summary>
        Standard = 0
        BeggsRobinson = 1
        Glaso = 2
    End Enum

    ''' <summary>Correlations that take the dead oil viscosity to the viscosity of the oil saturated with gas.</summary>
    Public Enum SaturatedOilViscosityCorrelation
        BeggsRobinson = 0
        ChewConnally = 1
    End Enum

    ''' <summary>How the viscosity of a liquid of oil and water is made from the viscosity of each one.</summary>
    Public Enum EmulsionViscosity
        ''' <summary>The two viscosities averaged by volume.</summary>
        VolumeAverage = 0
        ''' <summary>The oil viscosity up to a water cut, and the water viscosity above it.</summary>
        Swap = 1
    End Enum

    <System.Serializable> Public Class BlackOilFluid

        Public SGG, SGO, BSW, GOR, v1, t1, v2, t2, PNA_P, PNA_N, PNA_A As Double

        ' lab-PVT calibration multipliers (1 = uncalibrated correlation)
        Public RsMult As Double = 1.0
        Public BoMult As Double = 1.0
        Public PbMult As Double = 1.0
        Public ViscMult As Double = 1.0

        Sub New()

        End Sub

    End Class

    <System.Serializable> Public Class BlackOilProperties

        Private water As New Auxiliary.IAPWS_IF97

        Sub New()


        End Sub

        Public Function LiquidNormalBoilingPoint(SGO As Double, BSW As Double) As Double
            Dim MW As Double = LiquidMolecularWeight(SGO, 0)
            Return (100 - BSW) / 100 * (1080 - Math.Exp(6.97996 - 0.01964 * MW ^ (2 / 3))) + BSW / 100 * 373.15
        End Function
        Public Function LiquidMolecularWeight(SGO As Double, BSW As Double) As Double
            Return (100 - BSW) / 100 * (((Math.Log(1.07 - SGO) - 3.56073) / (-2.93886)) ^ 10) + BSW / 100 * 18
        End Function
        Public Function VaporPressure(T As Double, SGO As Double, BSW As Double, Optional PbMult As Double = 1.0) As Double

            Dim Tc, Pc, w As Double

            Dim MW As Double = LiquidMolecularWeight(SGO, 0)

            Dim NBP As Double = 1080 - Math.Exp(6.97996 - 0.01964 * MW ^ (2 / 3))

            Tc = props1.Tc_LeeKesler(NBP, SGO)
            Pc = props1.Pc_LeeKesler(NBP, SGO)
            w = props1.AcentricFactor_LeeKesler(Tc, Pc, NBP)

            Dim tmp, f0, f1 As Double

            Dim Tr As Double = T / Tc

            f0 = 5.92714 - 6.09648 / Tr - 1.28862 * Math.Log(Tr) + 0.169347 * Tr ^ 6
            f1 = 15.2518 - 15.6875 / Tr - 13.4721 * Math.Log(Tr) + 0.43577 * Tr ^ 6

            tmp = Pc * Math.Exp(f0 + w * f1) * PbMult   ' lab-PVT bubble-point calibration

            Return (100 - BSW) / 100 * tmp + BSW / 100 * water.pSatW(T)

        End Function
        Public Function LiquidEnthalpy(T As Double, P As Double, SGO As Double, SGG As Double, BSW As Double) As Double

            Dim methods As New Utilities.Hypos.Methods.HYP
            Dim Tc, Pc, MW As Double
            Dim NBP As Double = LiquidNormalBoilingPoint(SGO, 0)

            Tc = props1.Tc_LeeKesler(NBP, SGO)
            Pc = props1.Pc_LeeKesler(NBP, SGO)
            ' the heat of vaporization of the dead oil (Vetere, kJ/kmol) per kg of that oil, as LiquidCp takes it
            MW = LiquidMolecularWeight(SGO, 0)

            Dim DHvap As Double
            DHvap = methods.DHvb_Vetere(Tc, Pc, NBP) / MW

            Dim Hid As Double = 0.0#
            Dim deltaT As Double = (T - 298.15) / 10
            Dim i As Integer
            Dim Ti As Double

            Ti = 298.15
            For i = 0 To 9
                Hid += VaporCp(Ti, P, SGG, SGO) * deltaT
                Ti += deltaT
            Next

            Return (100 - BSW) / 100 * (Hid - DHvap) + BSW / 100 * water.enthalpyW(T, P / 100000)

        End Function
        Public Function LiquidDensity(T As Double, P As Double, SGO As Double, SGG As Double, GOR As Double, BSW As Double,
                                      Optional RsMult As Double = 1.0, Optional BoMult As Double = 1.0) As Double

            Dim API, WOR, GORss As Double

            Dim Tf, Trank, Ppsia As Double

            Tf = (T - 273.15) * 9 / 5 + 32
            Trank = Tf + 459.67
            Ppsia = P * 0.000145038

            API = 141.5 / SGO - 131.5

            WOR = BSW / (100 - BSW)

            GORss = GOR * 5.6738

            Dim Rs, Pb As Double

            Rs = SGG * (((Ppsia) / 18.2 + 1.4) * 10 ^ (0.0125 * API - 0.00091 * Tf)) ^ 1.2048

            Pb = 18.2 * ((GORss / SGG) ^ (1 / 1.2048) * 10 ^ (0.00091 * Tf - 0.0125 * API) - 1.4)

            Dim Bos As Double

            Bos = 0.9759 + 0.00012 * (Rs * (SGG / SGO) ^ 0.5 + 1.25 * Tf) ^ 1.2

            ' lab-PVT calibration: scale each correlated value independently
            Rs = Rs * RsMult
            Bos = Bos * BoMult

            Dim rhoo, rhoo0 As Double

            rhoo0 = SGO * 997

            rhoo = (rhoo0 + Rs / 5.6738) / Bos

            Return (100 - BSW) / 100 * rhoo + BSW / 100 * water.densSatLiqTW(T)

        End Function
        Public Function LiquidCp(T As Double, P As Double, SGG As Double, SGO As Double, BSW As Double) As Double
            Dim Tc, Pc, w, MW As Double
            Dim NBP As Double = LiquidNormalBoilingPoint(SGO, 0)
            Tc = props1.Tc_LeeKesler(NBP, SGO)
            Pc = props1.Pc_LeeKesler(NBP, SGO)
            w = props1.AcentricFactor_LeeKesler(Tc, Pc, NBP)
            MW = LiquidMolecularWeight(SGO, 0)
            Return (100 - BSW) / 100 * PROPS.Cpl_rb(VaporCp(T, P, SGG, SGO), T, Tc, w, MW) + BSW / 100 * water.cpSatLiqTW(T)
        End Function
        Public Function LiquidCv(T As Double, P As Double, SGG As Double, SGO As Double, BSW As Double) As Double
            Return LiquidCp(T, P, SGG, SGO, BSW)
        End Function
        Public Function LiquidThermalConductivity(T As Double, P As Double, SGO As Double, BSW As Double) As Double
            Dim Tc, Pc, w, MW As Double
            Dim NBP As Double = LiquidNormalBoilingPoint(SGO, 0)
            Tc = props1.Tc_LeeKesler(NBP, SGO)
            Pc = props1.Pc_LeeKesler(NBP, SGO)
            w = props1.AcentricFactor_LeeKesler(Tc, Pc, NBP)
            MW = LiquidMolecularWeight(SGO, 0)
            Return (100 - BSW) / 100 * PROPS.condl_latini(T, NBP, Tc, MW, "H") + BSW / 100 * water.thconSatLiqTW(T)
        End Function
        ' ---- stock-tank components: every fluid as its stock-tank oil, its stock-tank gas and its water

        ''' <summary>The pressure of the stock tank the correlations are written for, 14.7 psia, in Pa.</summary>
        Public ReadOnly StockTankPressure As Double = 14.7 * 6894.757293168
        ''' <summary>The temperature of the stock tank, 60 F, in K.</summary>
        Public ReadOnly StockTankTemperature As Double = (60.0 - 32.0) / 1.8 + 273.15
        ''' <summary>Standard cubic feet per stock-tank barrel in one standard cubic meter per stock-tank cubic meter, from the
        ''' definitions of the foot (0.3048 m) and of the barrel (0.158987294928 m3).</summary>
        Public Shared ReadOnly ScfPerStb As Double = 0.158987294928 / 0.3048 ^ 3

        ''' <summary>The density of fresh water in the stock tank, kg/m3. The stock-tank temperature is fixed, so the value is
        ''' computed once.</summary>
        Public Function StockTankWaterDensity() As Double
            Return StockTankWater
        End Function
        Private Shared ReadOnly StockTankWater As Double = New Auxiliary.IAPWS_IF97().densSatLiqTW((60.0 - 32.0) / 1.8 + 273.15)
        ''' <summary>The density of a stock-tank oil of specific gravity SGO, kg/m3.</summary>
        Public Function StockTankOilDensity(SGO As Double) As Double
            Return SGO * StockTankWaterDensity()
        End Function
        ''' <summary>The density of a stock-tank gas of specific gravity SGG, kg/m3 (ideal gas).</summary>
        Public Function StockTankGasDensity(SGG As Double) As Double
            Return StockTankPressure * VaporMolecularWeight(SGG) / 1000.0 / (8.314 * StockTankTemperature)
        End Function

        ''' <summary>The correlation for the gas in solution of the stock-tank components.</summary>
        Public Property RsCorrelation As SolutionGasCorrelation = SolutionGasCorrelation.Standing

        ''' <summary>The correlation for the viscosity of the dead oil, when the oil doesn't have viscosity points.</summary>
        Public Property DeadOilViscosity As DeadOilViscosityCorrelation = DeadOilViscosityCorrelation.Standard

        ''' <summary>The correlation that takes the dead oil viscosity to the oil saturated with gas.</summary>
        Public Property SaturatedOilViscosity As SaturatedOilViscosityCorrelation = SaturatedOilViscosityCorrelation.BeggsRobinson

        ''' <summary>How the viscosity of a liquid of oil and water is made.</summary>
        Public Property Emulsion As EmulsionViscosity = EmulsionViscosity.VolumeAverage

        ''' <summary>The water cut, in % of the liquid volume, above which <see cref="EmulsionViscosity.Swap"/> takes the
        ''' water viscosity for the liquid.</summary>
        Public Property EmulsionCutoff As Double = 60.0#

        ''' <summary>Takes the choice of correlations of another set of properties.</summary>
        Public Sub CopyCorrelationsFrom(other As BlackOilProperties)
            RsCorrelation = other.RsCorrelation
            DeadOilViscosity = other.DeadOilViscosity
            SaturatedOilViscosity = other.SaturatedOilViscosity
            Emulsion = other.Emulsion
            EmulsionCutoff = other.EmulsionCutoff
        End Sub

        ' The oil viscosity correlations below are the ones given by T. Ahmed, Reservoir Engineering Handbook, 2nd ed.
        ' (Gulf Professional Publishing, 2001), Chapter 2, in field units: temperature in F, pressure in psia, gas in
        ' solution in scf/STB and viscosity in cP.

        ''' <summary>The viscosity of the dead oil at Tf (F), cP, by <see cref="DeadOilViscosity"/>.</summary>
        Public Function DeadOilViscosityCP(Tf As Double, API As Double) As Double
            ' the correlations take the logarithm of the temperature in F, so the temperature stays above 1 F
            Tf = Math.Max(Tf, 1.0#)
            Select Case DeadOilViscosity
                Case DeadOilViscosityCorrelation.BeggsRobinson
                    ' Beggs and Robinson (1975), Eq. 2-118
                    Dim x = 10 ^ (3.0324 - 0.02023 * API) * Tf ^ -1.163
                    Return 10 ^ x - 1.0#
                Case DeadOilViscosityCorrelation.Glaso
                    ' Glaso (1980), Eq. 2-119
                    Dim a = 10.313 * Log10(Tf) - 36.447
                    Return 31410000000.0# * Tf ^ -3.444 * Log10(API) ^ a
                Case Else
                    Return -1.0# + 10 ^ (10 ^ (1.8653 - 0.025086 * API - 0.5644 * Log10(Tf)))
            End Select
        End Function

        ''' <summary>The viscosity of the oil saturated with rsScf scf/STB of gas, cP, from the dead oil viscosity, by
        ''' <see cref="SaturatedOilViscosity"/>.</summary>
        Public Function SaturatedOilViscosityCP(rsScf As Double, muod As Double) As Double
            If SaturatedOilViscosity = SaturatedOilViscosityCorrelation.ChewConnally Then
                ' Chew and Connally (1959), in the form of Standing (1977), Eq. 2-120
                Dim a = rsScf * (0.00000022 * rsScf - 0.00074)
                Dim b = 0.68 / 10 ^ (0.0000862 * rsScf) + 0.25 / 10 ^ (0.0011 * rsScf) + 0.062 / 10 ^ (0.00374 * rsScf)
                Return 10 ^ a * muod ^ b
            End If
            ' Beggs and Robinson (1975), Eq. 2-121
            Return 10.715 * (rsScf + 100) ^ -0.515 * muod ^ (5.44 * (rsScf + 150) ^ -0.338)
        End Function

        ''' <summary>The viscosity of an oil compressed above its bubble point, cP: Vazquez and Beggs (1980), Eq. 2-123.</summary>
        Public Shared Function UndersaturatedOilViscosityCP(muob As Double, Ppsia As Double, Pbpsia As Double) As Double
            Dim m = 2.6 * Ppsia ^ 1.187 * 10 ^ (-0.000039 * Ppsia - 5)
            Return muob * (Ppsia / Pbpsia) ^ m
        End Function

        ''' <summary>The viscosity of a liquid of oil and water from their volumes and viscosities, by <see cref="Emulsion"/>.</summary>
        Public Function LiquidMixtureViscosity(volO As Double, muO As Double, volW As Double, muW As Double) As Double
            If volO + volW <= 0.0# Then Return 0.0#
            If Emulsion = EmulsionViscosity.Swap Then Return If(100.0# * volW / (volO + volW) > EmulsionCutoff, muW, muO)
            Return (volO * muO + volW * muW) / (volO + volW)
        End Function

        ''' <summary>The bubble point of an oil that holds Rs sm3/sm3 of gas at T, Pa: the pressure at which the oil
        ''' saturates, by <see cref="RsCorrelation"/>, searched between the stock-tank pressure and pMax.</summary>
        Public Function BubblePoint(T As Double, Rs As Double, SGO As Double, SGG As Double, pMax As Double,
                                    Optional RsMult As Double = 1.0) As Double
            Dim lo = StockTankPressure, hi = pMax
            If hi <= lo OrElse SolutionGas(T, lo, SGO, SGG, RsMult) >= Rs Then Return lo
            If SolutionGas(T, hi, SGO, SGG, RsMult) <= Rs Then Return hi
            For i As Integer = 1 To 60
                Dim mid = Math.Sqrt(lo * hi)
                If SolutionGas(T, mid, SGO, SGG, RsMult) < Rs Then lo = mid Else hi = mid
                If hi / lo < 1.000001 Then Exit For
            Next
            Return Math.Sqrt(lo * hi)
        End Function

        ''' <summary>The gas that a saturated oil holds in solution at (T, P), sm3/sm3, by <see cref="RsCorrelation"/>.</summary>
        Public Function SolutionGas(T As Double, P As Double, SGO As Double, SGG As Double, Optional RsMult As Double = 1.0) As Double
            If RsCorrelation = SolutionGasCorrelation.Lasater Then Return SolutionGasLasater(T, P, SGO, SGG, RsMult)
            Return SolutionGasStanding(T, P, SGO, SGG, RsMult)
        End Function

        ' Lasater (1958), as given by J. P. Brill and H. Mukherjee, Multiphase Flow in Wells, SPE Monograph Vol. 17 (1999),
        ' Eq. B-7 with Figs. B-6 and B-7, which were digitized for DWSIM from the 300 dpi scan of the printed figures. Fig. B-6
        ' (molar weight of the tank oil against its gravity) is read as a table; the curve of Fig. B-7 (bubble point pressure
        ' factor against the mole fraction of gas) runs through scattered data points, so the line was read row by row and
        ' fitted with a fourth-degree polynomial (rms deviation 0.068 in the factor), tabulated here.
        Private Shared ReadOnly LasaterAPI As Double() = {16, 18, 20, 22, 24, 26, 28, 30, 32, 34, 36, 38, 40, 42, 44, 46, 48, 50, 52, 54}
        Private Shared ReadOnly LasaterMo As Double() = {477.3, 460.3, 438.5, 420.6, 402.7, 378.8, 359.8, 335.6, 314.6, 290.5, 273.1, 256.6, 234.9, 217.1, 204.1, 185.9, 172.2, 160.4, 150.3, 141.5}
        Private Shared ReadOnly LasaterYg As Double() = {0.0, 0.05, 0.1, 0.15, 0.2, 0.25, 0.3, 0.35, 0.4, 0.45, 0.5, 0.55, 0.6, 0.65, 0.7, 0.75, 0.8, 0.85}
        Private Shared ReadOnly LasaterFactor As Double() = {0.081, 0.188, 0.299, 0.424, 0.569, 0.743, 0.95, 1.197, 1.489, 1.829, 2.221, 2.666, 3.167, 3.724, 4.338, 5.007, 5.73, 6.505}

        Private Shared Function Interpolate(xs As Double(), ys As Double(), x As Double) As Double
            Dim n = xs.Length
            Dim i As Integer = 1
            If x <= xs(0) Then
                i = 1
            ElseIf x >= xs(n - 1) Then
                i = n - 1
            Else
                While xs(i) < x
                    i += 1
                End While
            End If
            Return ys(i - 1) + (ys(i) - ys(i - 1)) * (x - xs(i - 1)) / (xs(i) - xs(i - 1))
        End Function

        ''' <summary>
        ''' The gas in solution of a saturated oil at (T, P) by Lasater (1958), sm3/sm3: the bubble point pressure factor
        ''' p yg / T (psia, R) gives the mole fraction of the gas in the oil (Fig. B-7), and Rs = 132,755 SGO / Mo x
        ''' yg / (1 - yg) scf/STB (Eq. B-7), with the molar weight Mo of the tank oil from its gravity (Fig. B-6).
        ''' </summary>
        Public Function SolutionGasLasater(T As Double, P As Double, SGO As Double, SGG As Double, Optional RsMult As Double = 1.0) As Double
            Dim TR = (T - 273.15) * 9 / 5 + 32 + 459.67
            Dim Ppsia = P * 0.000145038
            Dim API = 141.5 / SGO - 131.5
            Dim Mo = Math.Max(100.0#, Interpolate(LasaterAPI, LasaterMo, API))
            Dim pf = Ppsia * SGG / TR
            Dim yg As Double
            If pf <= LasaterFactor(0) Then
                yg = 0.0#
            Else
                yg = Math.Min(0.95, Math.Max(0.0#, Interpolate(LasaterFactor, LasaterYg, pf)))
            End If
            Dim rs = 132755.0# * SGO / Mo * yg / (1.0# - yg)
            Return rs * RsMult / ScfPerStb
        End Function

        ''' <summary>
        ''' The gas that a saturated oil holds in solution at (T, P), in sm3 per stock-tank m3 of oil: the Standing
        ''' correlation the property package uses for its whole fluids, with the lab calibration multiplier.
        ''' </summary>
        Public Function SolutionGasStanding(T As Double, P As Double, SGO As Double, SGG As Double, Optional RsMult As Double = 1.0) As Double
            Dim Tf = (T - 273.15) * 9 / 5 + 32
            Dim Ppsia = P * 0.000145038
            Dim API = 141.5 / SGO - 131.5
            Dim rs = SGG * ((Ppsia / 18.2 + 1.4) * 10 ^ (0.0125 * API - 0.00091 * Tf)) ^ 1.2048
            If Double.IsNaN(rs) OrElse rs < 0.0# Then rs = 0.0#
            Return rs * RsMult / ScfPerStb
        End Function

        ''' <summary>
        ''' The formation volume factor of an oil that holds Rs sm3/sm3 of gas in solution, at (T, P): Standing at its
        ''' bubble point, and above the bubble point the same undersaturated correction as the whole fluids take.
        ''' </summary>
        Public Function OilFormationVolumeFactor(T As Double, P As Double, SGO As Double, SGG As Double, Rs As Double,
                                                 Optional BoMult As Double = 1.0) As Double
            Dim Tf = (T - 273.15) * 9 / 5 + 32
            Dim Ppsia = P * 0.000145038
            Dim API = 141.5 / SGO - 131.5
            Dim rsScf = Rs * ScfPerStb
            Dim bo = 0.9759 + 0.00012 * (rsScf * (SGG / SGO) ^ 0.5 + 1.25 * Tf) ^ 1.2
            If rsScf > 0.0# Then
                Dim pb = 18.2 * ((rsScf / SGG) ^ (1 / 1.2048) * 10 ^ (0.00091 * Tf - 0.0125 * API) - 1.4)
                If pb > 0.0# AndAlso Ppsia > pb Then
                    Dim sgfg100 = SGG * (1 + 0.00005912 * API * Tf * Math.Log(Ppsia / 114.7) / Math.Log(10))
                    Dim c = 0.0001 * (2.81 * Rs + 3.1 * Tf + 171 / sgfg100 - 118 * sgfg100 - 1102)
                    bo = bo * (pb / Ppsia) ^ c
                End If
            End If
            Return bo * BoMult
        End Function

        ''' <summary>The density of an oil that holds Rs sm3/sm3 of a gas of specific gravity SGG in solution, kg/m3: the
        ''' mass of its stock-tank oil and of its gas over its volume at (T, P).</summary>
        Public Function LiveOilDensity(T As Double, P As Double, SGO As Double, SGG As Double, Rs As Double,
                                       Optional BoMult As Double = 1.0) As Double
            Return (StockTankOilDensity(SGO) + Rs * StockTankGasDensity(SGG)) / OilFormationVolumeFactor(T, P, SGO, SGG, Rs, BoMult)
        End Function

        ''' <summary>
        ''' The viscosity of an oil that holds Rs sm3/sm3 of gas in solution, Pa.s. The dead oil viscosity comes from the
        ''' viscosity points of the stock-tank oil when it has them (kinematic viscosity, m2/s, at t1 and t2, K), and
        ''' otherwise from <see cref="DeadOilViscosity"/>. <see cref="SaturatedOilViscosity"/> takes it to the oil with Rs
        ''' in solution, and when the oil could hold more gas at P, Vazquez and Beggs compress it from its bubble point.
        ''' </summary>
        Public Function LiveOilViscosity(T As Double, P As Double, SGO As Double, SGG As Double, Rs As Double,
                                         v1 As Double, t1 As Double, v2 As Double, t2 As Double,
                                         Optional BoMult As Double = 1.0, Optional ViscMult As Double = 1.0,
                                         Optional RsMult As Double = 1.0) As Double
            Dim muod As Double
            If v1 <> 0 Then
                muod = props1.ViscTwu(T, t1, t2, v1, v2) * LiveOilDensity(T, StockTankPressure, SGO, SGG, 0.0#, BoMult) * 1000.0#
            Else
                muod = DeadOilViscosityCP((T - 273.15) * 9 / 5 + 32, 141.5 / SGO - 131.5)
            End If
            Dim mu = SaturatedOilViscosityCP(Rs * ScfPerStb, muod)
            If SolutionGas(T, P, SGO, SGG, RsMult) > Rs * (1.0# + 0.000001) Then
                Dim pb = BubblePoint(T, Rs, SGO, SGG, P, RsMult)
                mu = UndersaturatedOilViscosityCP(mu, P * 0.000145038, pb * 0.000145038)
            End If
            Return mu * 0.001 * ViscMult
        End Function

        ''' <summary>The density of a water of specific gravity SGW at T, kg/m3: fresh water scaled by its gravity.</summary>
        Public Function WaterDensity(T As Double, SGW As Double) As Double
            Return SGW * water.densSatLiqTW(T)
        End Function

        ' The water of a black oil fluid on its own, as the liquid correlations above take it for their water part.
        Public Function WaterDensity(T As Double) As Double
            Return water.densSatLiqTW(T)
        End Function
        Public Function WaterViscosity(T As Double) As Double
            Return water.viscSatLiqTW(T)
        End Function
        Public Function WaterCp(T As Double) As Double
            Return water.cpSatLiqTW(T)
        End Function
        Public Function WaterEnthalpy(T As Double, P As Double) As Double
            Return water.enthalpyW(T, P / 100000)
        End Function
        Public Function WaterThermalConductivity(T As Double) As Double
            Return water.thconSatLiqTW(T)
        End Function
        ''' <summary>Standing solution gas-oil ratio Rs at (T, P), in m3/m3 STD (uncalibrated correlation).</summary>
        Public Function SolutionGOR(T As Double, P As Double, SGO As Double, SGG As Double) As Double
            Dim Tf As Double = (T - 273.15) * 9 / 5 + 32
            Dim Ppsia As Double = P * 0.000145038
            Dim API As Double = 141.5 / SGO - 131.5
            Dim Rs As Double = SGG * (((Ppsia) / 18.2 + 1.4) * 10 ^ (0.0125 * API - 0.00091 * Tf)) ^ 1.2048
            Return Rs / 5.6738
        End Function

        ''' <summary>Standing bubble point pressure of a live oil at T for a producing GOR, in Pa (uncalibrated).</summary>
        Public Function BubblePointStanding(T As Double, SGO As Double, SGG As Double, GOR As Double) As Double
            Dim Tf As Double = (T - 273.15) * 9 / 5 + 32
            Dim API As Double = 141.5 / SGO - 131.5
            Dim GORss As Double = GOR * 5.6738
            Dim Pb As Double = 18.2 * ((GORss / SGG) ^ (1 / 1.2048) * 10 ^ (0.00091 * Tf - 0.0125 * API) - 1.4)
            Return Pb / 0.000145038
        End Function

        ''' <summary>Standing oil formation volume factor Bo at (T, P), m3/m3 (uncalibrated correlation).</summary>
        Public Function OilFVF(T As Double, P As Double, SGO As Double, SGG As Double, GOR As Double) As Double
            Dim Tf As Double = (T - 273.15) * 9 / 5 + 32
            Dim Ppsia As Double = P * 0.000145038
            Dim API As Double = 141.5 / SGO - 131.5
            Dim GORss As Double = GOR * 5.6738
            Dim Rs As Double = SGG * (((Ppsia) / 18.2 + 1.4) * 10 ^ (0.0125 * API - 0.00091 * Tf)) ^ 1.2048
            Dim Pb As Double = 18.2 * ((GORss / SGG) ^ (1 / 1.2048) * 10 ^ (0.00091 * Tf - 0.0125 * API) - 1.4)
            Dim Bos As Double = 0.9759 + 0.00012 * (Rs * (SGG / SGO) ^ 0.5 + 1.25 * Tf) ^ 1.2
            Dim Tsep As Double = Tf, Psep As Double = Ppsia
            Dim SGfg100 As Double = SGG * (1 + 0.00005912 * API * Tsep * Math.Log(Psep / 114.7) / Math.Log(10))
            Dim C As Double = 0.0001 * (2.81 * GOR + 3.1 * Tf + 171 / SGfg100 - 118 * SGfg100 - 1102)
            Dim Boss As Double = Bos * (Pb / Ppsia) ^ C
            If Ppsia < Pb Then Return Bos Else Return Boss
        End Function

        Public Function LiquidViscosity(T As Double, P As Double, SGO As Double, SGG As Double, GOR As Double, BSW As Double, v1 As Double, t1 As Double, v2 As Double, t2 As Double,
                                        Optional RsMult As Double = 1.0, Optional BoMult As Double = 1.0, Optional PbMult As Double = 1.0, Optional ViscMult As Double = 1.0) As Double

            If v1 <> 0 Then

                Return props1.ViscTwu(T, t1, t2, v1, v2) * LiquidDensity(T, P, SGO, SGG, GOR, BSW, RsMult, BoMult) * ViscMult

            Else

                Dim API, WOR, GORss As Double

                Dim Tf, Trank, Ppsia As Double

                Tf = (T - 273.15) * 9 / 5 + 32
                Trank = Tf + 459.67
                Ppsia = P * 0.000145038

                API = 141.5 / SGO - 131.5

                WOR = BSW / (100 - BSW)

                GORss = GOR * 5.6738

                Dim Rs, Pb As Double

                Rs = SGG * (((Ppsia) / 18.2 + 1.4) * 10 ^ (0.0125 * API - 0.00091 * Tf)) ^ 1.2048

                Pb = 18.2 * ((GORss / SGG) ^ (1 / 1.2048) * 10 ^ (0.00091 * Tf - 0.0125 * API) - 1.4)

                ' lab-PVT calibration of Rs and Pb
                Rs = Rs * RsMult
                Pb = Pb * PbMult

                Dim Bos As Double

                Bos = 0.9759 + 0.00012 * (Rs * (SGG / SGO) ^ 0.5 + 1.25 * Tf) ^ 1.2

                Dim Tsep, Psep As Double

                Tsep = Tf
                Psep = Ppsia

                Dim muod, muos, muoss, muo, muossat As Double

                muod = DeadOilViscosityCP(Tf, API)

                muos = SaturatedOilViscosityCP(Rs, muod)

                muossat = SaturatedOilViscosityCP(GORss, muod)

                muoss = muossat * (Pb / Ppsia) ^ (2.6 * Ppsia ^ 1.187 * 10 ^ (-0.000039 * Ppsia - 5))

                If Ppsia < Pb Then muo = muos Else muo = muoss

                muo = muo * ViscMult   ' lab-PVT oil viscosity calibration

                Return LiquidMixtureViscosity(100 - BSW, muo * 0.001, BSW, water.viscSatLiqTW(T))

            End If

        End Function
        Public Function VaporMolecularWeight(SGG As Double) As Double
            Return SGG * 28.97
        End Function
        Public Function VaporEnthalpy(T As Double, P As Double, SGG As Double, SGO As Double) As Double

            Dim Hid As Double = 0.0#
            Dim deltaT As Double = (T - 298.15) / 10
            Dim i As Integer
            Dim Ti As Double
            Ti = 298.15
            For i = 0 To 9
                Hid += VaporCp(Ti, P, SGG, SGO) * deltaT
                Ti += deltaT
            Next

            Return Hid

        End Function
        Public Function VaporDensity(T As Double, P As Double, SGG As Double) As Double
            Dim val As Double
            val = VaporCompressibilityFactor(T, P, SGG)
            val = (8.314 * val * T / P)
            val = 1 / val * VaporMolecularWeight(SGG) / 1000
            Return val
        End Function
        Public Function VaporCp(T As Double, P As Double, SGG As Double, SGO As Double) As Double
            Dim WK, w As Double
            Dim NBP As Double = LiquidNormalBoilingPoint(SGO, 0)
            WK = (1.8 * NBP) ^ (1 / 3) / SGO
            Dim Tc As Double = props1.Tc_LeeKesler(NBP, SGO)
            Dim Pc As Double = props1.Pc_LeeKesler(NBP, SGO)
            w = props1.AcentricFactor_LeeKesler(Tc, Pc, NBP)
            Return PROPS.Cpig_lk(WK, w, T)
        End Function
        Public Function VaporCv(T As Double, P As Double, SGG As Double, SGO As Double) As Double
            Dim MW As Double = VaporMolecularWeight(SGG)
            Return (VaporCp(T, P, SGG, SGO) * MW - 8.314) / MW
        End Function
        Public Function VaporThermalConductivity(T As Double, P As Double, SGG As Double, SGO As Double) As Double
            Dim Tc, Pc, Vc, Zc, w, MW, Cv As Double
            Dim NBP As Double = LiquidNormalBoilingPoint(SGO, 0)
            Tc = props1.Tc_LeeKesler(NBP, SGO)
            Pc = props1.Pc_LeeKesler(NBP, SGO)
            w = props1.AcentricFactor_LeeKesler(Tc, Pc, NBP)
            Zc = PROPS.Zc1(w)
            Vc = 8.314 * Zc * Tc / Pc
            MW = VaporMolecularWeight(SGG)
            Cv = VaporCv(T, P, SGG, SGO)
            Return PROPS.condtg_elyhanley(T, Tc, Vc, Zc, w, MW, Cv)
        End Function
        Public Function VaporViscosity(T As Double, P As Double, SGG As Double) As Double

            Dim Tpc, Ppc, Ppr, Tpr As Double

            Ppc = 677 + 15 * SGG - 37.5 * SGG ^ 2
            Tpc = 168 + 325 * SGG - 12.5 * SGG ^ 2

            Dim Tf, Trank, Ppsia As Double

            Tf = (T - 273.15) * 9 / 5 + 32
            Trank = Tf + 459.67
            Ppsia = P * 0.000145038

            Ppr = Ppsia / Ppc
            Tpr = Trank / Tpc

            Dim mug1, mug1_, mug, A0, A12, A13, A14, A15 As Double
            Dim A1, A2, A3, A4, A5, A6, A7, A8, A9, A10, A11, C As Double

            mug1_ = (0.00001709 - 0.000002062 * SGG) * Tf + 0.008188 - 0.00615 * Log(SGG) / Log(10)

            mug1 = mug1_

            A0 = -2.4621182
            A1 = 2.97054714
            A2 = -0.286264054
            A3 = 0.00805420522
            A4 = 2.80860949
            A5 = -3.49803305
            A6 = 0.36037302
            A7 = -0.0104432413
            A8 = -0.793385684
            A9 = 1.39643306
            A10 = -0.149144925
            A11 = 0.00441015512
            A12 = 0.0839387178
            A13 = -0.186408848
            A14 = 0.0203367881
            A15 = -0.000609579263

            C = A0 + A1 * Ppr + A2 * Ppr ^ 2 + A3 * Ppr ^ 3 + Tpr * (A4 + A5 * Ppr + A6 * Ppr ^ 2 + A7 * Ppr ^ 3) + Tpr ^ 2 * (A8 + A9 * Ppr + A10 * Ppr ^ 2 + A11 * Ppr ^ 3) + Tpr ^ 3 * (A12 + A13 * Ppr + A14 * Ppr ^ 2 + A15 * Ppr ^ 3)

            mug = mug1 / Tpr * Exp(C)

            Return mug * 0.001

        End Function
        Public Function VaporCompressibilityFactor(T As Double, P As Double, SGG As Double) As Double

            Dim Tf, Trank, Ppsia As Double

            Tf = (T - 273.15) * 9 / 5 + 32
            Trank = Tf + 459.67
            Ppsia = P * 0.000145038

            Dim Z, Zant, Tpc, Ppc, rhopr, Ppr, Tpr As Double

            Ppc = 677 + 15 * SGG - 37.5 * SGG ^ 2
            Tpc = 168 + 325 * SGG - 12.5 * SGG ^ 2

            Dim A1, A2, A3, A4, A5, A6, A7, A8, A9, A10, A11, C1, C2, C3 As Double

            A1 = 0.3265
            A2 = -1.07
            A3 = -0.5339
            A4 = 0.01569
            A5 = -0.05165
            A6 = 0.5475
            A7 = -0.7361
            A8 = 0.1844
            A9 = 0.1056
            A10 = 0.6134
            A11 = 0.721

            Ppr = Ppsia / Ppc
            Tpr = Trank / Tpc

            Z = 1

            Dim cnt As Integer = 0

            Do

                rhopr = 0.27 * Ppr / (Z * Tpr)

                C1 = A1 + A2 / Tpr + A3 / Tpr ^ 3 + A4 / Tpr ^ 4 + A5 / Tpr ^ 5
                C2 = A6 + A7 / Tpr + A8 / Tpr ^ 2
                C3 = A7 / Tpr + A8 / Tpr ^ 2

                Zant = Z
                Z = 1 + C1 * rhopr + C2 * rhopr ^ 2 - A9 * C3 * rhopr ^ 5 + A10 * (1 + A11 * rhopr ^ 2) * (rhopr ^ 2 / Tpr ^ 3) * Exp(-A11 * rhopr ^ 2)

                cnt += 1

            Loop Until Abs(Z - Zant) < 0.0001 Or cnt > 1000

            Return Z

        End Function

    End Class

End Namespace


