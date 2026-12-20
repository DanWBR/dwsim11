'    Black Oil Property Package 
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


Imports DWSIM.Thermodynamics.PropertyPackages
Imports DWSIM.Thermodynamics.PropertyPackages.Auxiliary
Imports DWSIM.MathOps.MathEx
Imports System.Linq
Imports DWSIM.Interfaces.Enums

Namespace PropertyPackages

    <System.Serializable()> Public Class BlackOilPropertyPackage

        Inherits PropertyPackages.PropertyPackage

        Protected bop As New Auxiliary.BlackOilProperties

        ''' <summary>The correlation for the gas in solution in the oil of the stock-tank components (Standing or Lasater).</summary>
        Public Property SolutionGasCorrelation As Auxiliary.SolutionGasCorrelation
            Get
                Return bop.RsCorrelation
            End Get
            Set(value As Auxiliary.SolutionGasCorrelation)
                bop.RsCorrelation = value
            End Set
        End Property

        ''' <summary>The correlation for the viscosity of the dead oil, when the oil doesn't have viscosity points.</summary>
        Public Property DeadOilViscosityCorrelation As Auxiliary.DeadOilViscosityCorrelation
            Get
                Return bop.DeadOilViscosity
            End Get
            Set(value As Auxiliary.DeadOilViscosityCorrelation)
                bop.DeadOilViscosity = value
            End Set
        End Property

        ''' <summary>The correlation that takes the dead oil viscosity to the oil saturated with gas.</summary>
        Public Property SaturatedOilViscosityCorrelation As Auxiliary.SaturatedOilViscosityCorrelation
            Get
                Return bop.SaturatedOilViscosity
            End Get
            Set(value As Auxiliary.SaturatedOilViscosityCorrelation)
                bop.SaturatedOilViscosity = value
            End Set
        End Property

        ''' <summary>How the viscosity of a liquid of oil and water is made from the viscosity of each one.</summary>
        Public Property EmulsionViscosity As Auxiliary.EmulsionViscosity
            Get
                Return bop.Emulsion
            End Get
            Set(value As Auxiliary.EmulsionViscosity)
                bop.Emulsion = value
            End Set
        End Property

        ''' <summary>The water cut, in % of the liquid volume, above which the Swap emulsion takes the water viscosity.</summary>
        Public Property EmulsionCutoff As Double
            Get
                Return bop.EmulsionCutoff
            End Get
            Set(value As Double)
                bop.EmulsionCutoff = value
            End Set
        End Property

        ''' <summary>The correlations of the package, for code that evaluates the stock-tank components without streams.</summary>
        Public ReadOnly Property Correlations As Auxiliary.BlackOilProperties
            Get
                Return bop
            End Get
        End Property

        Public Overrides Function SaveData() As System.Collections.Generic.List(Of System.Xml.Linq.XElement)
            Dim data = MyBase.SaveData()
            data.Add(New System.Xml.Linq.XElement("SolutionGasCorrelation", CInt(SolutionGasCorrelation)))
            data.Add(New System.Xml.Linq.XElement("DeadOilViscosityCorrelation", CInt(DeadOilViscosityCorrelation)))
            data.Add(New System.Xml.Linq.XElement("SaturatedOilViscosityCorrelation", CInt(SaturatedOilViscosityCorrelation)))
            data.Add(New System.Xml.Linq.XElement("EmulsionViscosity", CInt(EmulsionViscosity)))
            data.Add(New System.Xml.Linq.XElement("EmulsionCutoff", EmulsionCutoff.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            Return data
        End Function

        Public Overrides Function LoadData(data As System.Collections.Generic.List(Of System.Xml.Linq.XElement)) As Boolean
            Dim read = Function(name As String) data.FirstOrDefault(Function(x) x.Name.LocalName = name)
            Dim v As Integer
            Dim el = read("SolutionGasCorrelation")
            If el IsNot Nothing AndAlso Integer.TryParse(el.Value, v) Then SolutionGasCorrelation = CType(v, Auxiliary.SolutionGasCorrelation)
            el = read("DeadOilViscosityCorrelation")
            If el IsNot Nothing AndAlso Integer.TryParse(el.Value, v) Then DeadOilViscosityCorrelation = CType(v, Auxiliary.DeadOilViscosityCorrelation)
            el = read("SaturatedOilViscosityCorrelation")
            If el IsNot Nothing AndAlso Integer.TryParse(el.Value, v) Then SaturatedOilViscosityCorrelation = CType(v, Auxiliary.SaturatedOilViscosityCorrelation)
            el = read("EmulsionViscosity")
            If el IsNot Nothing AndAlso Integer.TryParse(el.Value, v) Then EmulsionViscosity = CType(v, Auxiliary.EmulsionViscosity)
            el = read("EmulsionCutoff")
            Dim cut As Double
            If el IsNot Nothing AndAlso Double.TryParse(el.Value, Globalization.NumberStyles.Float, Globalization.CultureInfo.InvariantCulture, cut) Then EmulsionCutoff = cut
            Return MyBase.LoadData(data)
        End Function

        Public Sub New(ByVal comode As Boolean)

            MyBase.New(comode)

        End Sub

        Public Sub New()

            MyBase.New()

            Me.IsConfigurable = True

            Me._packagetype = PropertyPackages.PackageType.Specialized

            With PropertyMethodsInfo
                .Vapor_Fugacity = "Ideal"
                .Vapor_Thermal_Conductivity = "Black-Oil Correlation"
                .Vapor_Viscosity = "Black-Oil Correlation"
                .Vapor_Enthalpy_Entropy_CpCv = "Black-Oil Correlation"
                .Vapor_Density = "Black-Oil Correlation"
                .Liquid_Fugacity = "Vapor Pressure"
                .Liquid_Enthalpy_Entropy_CpCv = "Black-Oil Correlation"
                .Liquid_ThermalConductivity = "Black-Oil Correlation"
                .Liquid_Viscosity = "Black-Oil Correlation"
            End With

        End Sub

        ''' <summary>
        ''' The flash returns the oil of the fluids as the first liquid and their water as the second one, and the phase
        ''' properties are calculated for that order. A liquid density from the compound data, which the equilibrium would
        ''' order the liquids by, can't tell the oil of a black oil fluid from its water.
        ''' </summary>
        Public Overrides ReadOnly Property LiquidPhasesKeepFlashOrder As Boolean
            Get
                Return True
            End Get
        End Property

        Public Overrides Sub ConfigParameters()

        End Sub

        Public Overrides ReadOnly Property FlashBase() As Auxiliary.FlashAlgorithms.FlashAlgorithm
            Get
                FlashAlgorithm = New Auxiliary.FlashAlgorithms.BlackOil
                Return FlashAlgorithm
            End Get
        End Property

        Public Function CalcBOFluid(Vxw As Double(), constprops As List(Of Interfaces.ICompoundConstantProperties)) As BlackOilFluid
            Dim bof As New BlackOilFluid
            ' multipliers are mole-weighted below (every compound defaults to 1, so an uncalibrated fluid stays 1)
            bof.RsMult = 0.0 : bof.BoMult = 0.0 : bof.PbMult = 0.0 : bof.ViscMult = 0.0
            Dim i As Integer = 0
            For Each c In constprops
                If c.Molar_Weight = 0.0# Then
                    c.Molar_Weight = (c.BO_GOR * c.BO_SGG) * bop.VaporMolecularWeight(c.BO_SGG) +
                                     (c.BO_SGO * 1000 * (100 - c.BO_BSW) / 100 + 1000 * c.BO_BSW / 100) * bop.LiquidMolecularWeight(c.BO_SGO, c.BO_BSW)
                    c.Molar_Weight /= (c.BO_GOR * c.BO_SGG) + (c.BO_SGO * 1000 * (100 - c.BO_BSW) / 100 + 1000 * c.BO_BSW / 100)
                End If
                With bof
                    .SGO += Vxw(i) * c.BO_SGO
                    .SGG += Vxw(i) * c.BO_SGG
                    .BSW += Vxw(i) * c.BO_BSW
                    .GOR += Vxw(i) * c.BO_GOR
                    .t1 += Vxw(i) * c.BO_OilViscTemp1
                    .t2 += Vxw(i) * c.BO_OilViscTemp2
                    .v1 += Vxw(i) * c.BO_OilVisc1
                    .v2 += Vxw(i) * c.BO_OilVisc2
                    .PNA_A += Vxw(i) * c.BO_PNA_A
                    .PNA_N += Vxw(i) * c.BO_PNA_N
                    .PNA_P += Vxw(i) * c.BO_PNA_P
                    .RsMult += Vxw(i) * c.BO_RsMult
                    .BoMult += Vxw(i) * c.BO_BoMult
                    .PbMult += Vxw(i) * c.BO_PbMult
                    .ViscMult += Vxw(i) * c.BO_OilViscMult
                End With
                i += 1
            Next
            Return bof
        End Function

        Public Overrides Function AUX_VAPDENS(ByVal T As Double, ByVal P As Double) As Double

            Dim bof As BlackOilFluid = CalcBOFluid(RET_VMOL(Phase.Vapor), DW_GetConstantProperties())

            Return bop.VaporDensity(T, P, bof.SGG)

        End Function

        Public Overrides Sub DW_CalcProp(ByVal [property] As String, ByVal phase As Phase)

            Dim result As Double = 0.0#
            Dim resultObj As Object = Nothing
            Dim phaseID As Integer = -1
            Dim state As String = ""

            Dim T, P As Double
            T = Me.CurrentMaterialStream.Phases(0).Properties.temperature.GetValueOrDefault
            P = Me.CurrentMaterialStream.Phases(0).Properties.pressure.GetValueOrDefault

            Select Case phase
                Case Phase.Vapor
                    state = "V"
                Case Phase.Liquid, Phase.Liquid1, Phase.Liquid2, Phase.Liquid3, Phase.Aqueous
                    state = "L"
                Case Phase.Solid
                    state = "S"
            End Select

            Select Case phase
                Case PropertyPackages.Phase.Mixture
                    phaseID = 0
                Case PropertyPackages.Phase.Vapor
                    phaseID = 2
                Case PropertyPackages.Phase.Liquid1
                    phaseID = 3
                Case PropertyPackages.Phase.Liquid2
                    phaseID = 4
                Case PropertyPackages.Phase.Liquid3
                    phaseID = 5
                Case PropertyPackages.Phase.Liquid
                    phaseID = 1
                Case PropertyPackages.Phase.Aqueous
                    phaseID = 6
                Case PropertyPackages.Phase.Solid
                    phaseID = 7
            End Select

            Me.CurrentMaterialStream.Phases(phaseID).Properties.molecularWeight = Me.AUX_MMM(phase)

            Select Case phase

                Case Phase.Vapor

                    Dim bof As BlackOilFluid = CalcBOFluid(RET_VMOL(Phase.Vapor), DW_GetConstantProperties())

                    Select Case [property].ToLower
                        Case "isothermalcompressibility", "bulkmodulus", "joulethomsoncoefficient", "speedofsound", "internalenergy", "gibbsenergy", "helmholtzenergy"
                            CalcAdditionalPhaseProperties(phaseID)
                        Case "compressibilityfactor"
                            result = 1 / (bop.VaporDensity(T, P, bof.SGG) * 1000 / bop.VaporMolecularWeight(bof.SGG)) / 8.314 / T * P
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.compressibilityFactor = result
                        Case "heatcapacity", "heatcapacitycp"
                            result = PhaseCp(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.heatCapacityCp = result
                        Case "heatcapacitycv"
                            result = PhaseCv(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.heatCapacityCv = result
                        Case "enthalpy", "enthalpynf"
                            result = Me.DW_CalcEnthalpy(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.enthalpy = result
                            result = Me.CurrentMaterialStream.Phases(phaseID).Properties.enthalpy.GetValueOrDefault * Me.CurrentMaterialStream.Phases(phaseID).Properties.molecularWeight.GetValueOrDefault
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_enthalpy = result
                        Case "entropy", "entropynf"
                            result = Me.DW_CalcEntropy(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.entropy = result
                            result = Me.CurrentMaterialStream.Phases(phaseID).Properties.entropy.GetValueOrDefault * Me.CurrentMaterialStream.Phases(phaseID).Properties.molecularWeight.GetValueOrDefault
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_entropy = result
                        Case "excessenthalpy"
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.excessEnthalpy = 0.0#
                        Case "excessentropy"
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.excessEntropy = 0.0#
                        Case "enthalpyf"
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.enthalpyF = 0.0#
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_enthalpyF = 0.0#
                        Case "entropyf"
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.entropyF = 0.0#
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_entropyF = 0.0#
                        Case "viscosity"
                            result = bop.VaporViscosity(T, P, bof.SGG)
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.viscosity = result
                        Case "thermalconductivity"
                            result = bop.VaporThermalConductivity(T, P, bof.SGG, bof.SGO)
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.thermalConductivity = result
                        Case "fugacity", "fugacitycoefficient", "logfugacitycoefficient", "activity", "activitycoefficient"
                            Me.DW_CalcCompFugCoeff(phase)
                        Case "volume", "density"
                            result = bop.VaporDensity(T, P, bof.SGG)
                            Me.CurrentMaterialStream.Phases(phaseID).Properties.density = result
                        Case "surfacetension"
                            Me.CurrentMaterialStream.Phases(0).Properties.surfaceTension = Me.DW_CalcTensaoSuperficial_ISOL(Phase.Liquid1, T, P)
                        Case Else
                            Dim ex As Exception = New CapeOpen.CapeThrmPropertyNotAvailableException
                            ThrowCAPEException(ex, "Error", ex.Message, "ICapeThermoMaterial", ex.Source, ex.StackTrace, "CalcSinglePhaseProp/CalcTwoPhaseProp/CalcProp", ex.GetHashCode)
                    End Select

                Case Phase.Liquid1, Phase.Liquid2

                    Select Case [property].ToLower
                        Case "isothermalcompressibility", "bulkmodulus", "joulethomsoncoefficient", "speedofsound"
                            CalcAdditionalPhaseProperties(phaseID)
                        Case "fugacity", "fugacitycoefficient", "logfugacitycoefficient", "activity", "activitycoefficient"
                            Me.DW_CalcCompFugCoeff(phase)
                        Case "surfacetension"
                            Me.CurrentMaterialStream.Phases(0).Properties.surfaceTension = Me.DW_CalcTensaoSuperficial_ISOL(Phase.Liquid1, T, P)
                        Case "compressibilityfactor", "heatcapacity", "heatcapacitycp", "heatcapacitycv", "enthalpy", "enthalpynf", "entropy", "entropynf",
                             "excessenthalpy", "excessentropy", "enthalpyf", "entropyf", "viscosity", "thermalconductivity", "volume", "density"
                            FillLiquidPhase(phase, phaseID, T, P)
                        Case Else
                            Dim ex As Exception = New CapeOpen.CapeThrmPropertyNotAvailableException
                            ThrowCAPEException(ex, "Error", ex.Message, "ICapeThermoMaterial", ex.Source, ex.StackTrace, "CalcSinglePhaseProp/CalcTwoPhaseProp/CalcProp", ex.GetHashCode)
                    End Select

            End Select


        End Sub

        ''' <summary>The overall liquid of the base class, whose viscosity the Swap emulsion takes from the oil or from
        ''' the water by the water cut, where the base class averages the liquid phases by volume.</summary>
        Public Overrides Sub DW_CalcLiqMixtureProps()
            MyBase.DW_CalcLiqMixtureProps()
            If bop.Emulsion <> Auxiliary.EmulsionViscosity.Swap Then Return
            With Me.CurrentMaterialStream
                Dim volO = .Phases(3).Properties.volumetric_flow.GetValueOrDefault
                Dim volW = .Phases(4).Properties.volumetric_flow.GetValueOrDefault
                If volO + volW <= 0.0# Then Return
                Dim mu = bop.LiquidMixtureViscosity(volO, .Phases(3).Properties.viscosity.GetValueOrDefault, volW, .Phases(4).Properties.viscosity.GetValueOrDefault)
                .Phases(1).Properties.viscosity = mu
                Dim rho = .Phases(1).Properties.density.GetValueOrDefault
                If rho > 0.0# Then .Phases(1).Properties.kinematic_viscosity = mu / rho
            End With
        End Sub

        Public Overrides Sub DW_CalcPhaseProps(ByVal Phase As PropertyPackages.Phase)

            Dim result As Double

            Dim T, P As Double
            Dim composition As Object = Nothing
            Dim phasemolarfrac As Double = Nothing
            Dim overallmolarflow As Double = Nothing

            Dim phaseID As Integer
            T = Me.CurrentMaterialStream.Phases(0).Properties.temperature.GetValueOrDefault
            P = Me.CurrentMaterialStream.Phases(0).Properties.pressure.GetValueOrDefault

            Select Case Phase
                Case PropertyPackages.Phase.Mixture
                    phaseID = 0
                Case PropertyPackages.Phase.Vapor
                    phaseID = 2
                Case PropertyPackages.Phase.Liquid1
                    phaseID = 3
                Case PropertyPackages.Phase.Liquid2
                    phaseID = 4
                Case PropertyPackages.Phase.Liquid3
                    phaseID = 5
                Case PropertyPackages.Phase.Liquid
                    phaseID = 1
                Case PropertyPackages.Phase.Aqueous
                    phaseID = 6
                Case PropertyPackages.Phase.Solid
                    phaseID = 7
            End Select

            If phaseID > 0 Then

                overallmolarflow = Me.CurrentMaterialStream.Phases(0).Properties.molarflow.GetValueOrDefault
                phasemolarfrac = Me.CurrentMaterialStream.Phases(phaseID).Properties.molarfraction.GetValueOrDefault
                result = overallmolarflow * phasemolarfrac
                Me.CurrentMaterialStream.Phases(phaseID).Properties.molarflow = result
                result = result * Me.AUX_MMM(Phase) / 1000
                Me.CurrentMaterialStream.Phases(phaseID).Properties.massflow = result
                Me.DW_CalcCompVolFlow(phaseID)
                Me.DW_CalcCompFugCoeff(Phase)

            End If

            If phaseID = 2 Then

                Dim bof As BlackOilFluid = CalcBOFluid(RET_VMOL(Phase.Vapor), DW_GetConstantProperties())

                ' the molar weight of the phase is the one its mass flow was calculated with (AUX_MMM), so that the molar
                ' and the mass flows of the phase agree; the compressibility factor takes the molar weight of the gas
                Me.CurrentMaterialStream.Phases(phaseID).Properties.molecularWeight = AUX_MMM(Phase.Vapor)

                result = 1 / (bop.VaporDensity(T, P, bof.SGG) * 1000 / bop.VaporMolecularWeight(bof.SGG)) / 8.314 / T * P
                Me.CurrentMaterialStream.Phases(phaseID).Properties.compressibilityFactor = result
                result = PhaseCp(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                Me.CurrentMaterialStream.Phases(phaseID).Properties.heatCapacityCp = result
                result = PhaseCv(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                Me.CurrentMaterialStream.Phases(phaseID).Properties.heatCapacityCv = result
                result = Me.DW_CalcEnthalpy(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                Me.CurrentMaterialStream.Phases(phaseID).Properties.enthalpy = result
                result = Me.CurrentMaterialStream.Phases(phaseID).Properties.enthalpy.GetValueOrDefault * Me.CurrentMaterialStream.Phases(phaseID).Properties.molecularWeight.GetValueOrDefault
                Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_enthalpy = result
                result = Me.DW_CalcEntropy(RET_VMOL(Phase.Vapor), T, P, PropertyPackages.State.Vapor)
                Me.CurrentMaterialStream.Phases(phaseID).Properties.entropy = result
                result = Me.CurrentMaterialStream.Phases(phaseID).Properties.entropy.GetValueOrDefault * Me.CurrentMaterialStream.Phases(phaseID).Properties.molecularWeight.GetValueOrDefault
                Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_entropy = result
                Me.CurrentMaterialStream.Phases(phaseID).Properties.excessEnthalpy = 0.0#
                Me.CurrentMaterialStream.Phases(phaseID).Properties.excessEntropy = 0.0#
                Me.CurrentMaterialStream.Phases(phaseID).Properties.enthalpyF = 0.0#
                Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_enthalpyF = 0.0#
                Me.CurrentMaterialStream.Phases(phaseID).Properties.entropyF = 0.0#
                Me.CurrentMaterialStream.Phases(phaseID).Properties.molar_entropyF = 0.0#
                result = bop.VaporViscosity(T, P, bof.SGG)
                Me.CurrentMaterialStream.Phases(phaseID).Properties.viscosity = result
                result = bop.VaporThermalConductivity(T, P, bof.SGG, bof.SGO)
                Me.CurrentMaterialStream.Phases(phaseID).Properties.thermalConductivity = result
                result = bop.VaporDensity(T, P, bof.SGG)
                Me.CurrentMaterialStream.Phases(phaseID).Properties.density = result
                Me.CurrentMaterialStream.Phases(phaseID).Properties.kinematic_viscosity = Me.CurrentMaterialStream.Phases(phaseID).Properties.viscosity / Me.CurrentMaterialStream.Phases(phaseID).Properties.density.Value

            ElseIf phaseID = 3 Then

                FillLiquidPhase(PropertyPackages.Phase.Liquid1, phaseID, T, P)

            ElseIf phaseID = 4 Then

                FillLiquidPhase(PropertyPackages.Phase.Liquid2, phaseID, T, P)

            ElseIf phaseID = 1 Then

                DW_CalcLiqMixtureProps()

            Else

                DW_CalcOverallProps()

            End If

            If phaseID > 0 Then
                result = overallmolarflow * phasemolarfrac * Me.AUX_MMM(Phase) / 1000 / Me.CurrentMaterialStream.Phases(phaseID).Properties.density.GetValueOrDefault
                Me.CurrentMaterialStream.Phases(phaseID).Properties.volumetric_flow = result
            End If

        End Sub

        ' ---- stock-tank components (BO_Component 1 = oil, 2 = gas, 3 = water)

        ''' <summary>
        ''' True when the compounds are stock-tank components. Every phase is then made of those components themselves, so a
        ''' stream that leaves a separator as gas, oil or water stays that when it is flashed again. A whole fluid splits by
        ''' its own GOR and water cut instead, and the two can't share a simulation.
        ''' </summary>
        Public Function UsesComponents() As Boolean
            Dim cprops = DW_GetConstantProperties()
            Dim components = cprops.Any(Function(c) c.BO_Component > 0)
            If components AndAlso cprops.Any(Function(c) c.BO_Component <= 0) Then
                Throw New Exception(Localization.L10n.T("The Black Oil package can't mix whole black oil fluids with stock-tank oil, gas and water compounds in one simulation."))
            End If
            Return components
        End Function

        ''' <summary>
        ''' The fractions of every compound in the vapor, the oil and the water at (T, P), for stock-tank components. The
        ''' water is liquid on its own and the oil is liquid; the oils take gas into solution up to their Standing solution
        ''' gas at (T, P), all of the gas while there is room for it, and the rest of the gas stays free. Every gas
        ''' component dissolves in the same proportion.
        ''' </summary>
        Public Function ComponentSplit(Vz As Double(), T As Double, P As Double) As Double()()
            Dim cprops = DW_GetConstantProperties()
            Dim n = Vz.Length - 1
            Dim fv(n), fo(n), fw(n) As Double
            Dim capacity, gasStd As Double
            For i As Integer = 0 To n
                Dim c = cprops(i)
                Dim m = Vz(i) * c.Molar_Weight
                Select Case c.BO_Component
                    Case 1
                        fo(i) = 1.0#
                        capacity += m / bop.StockTankOilDensity(c.BO_SGO) * bop.SolutionGas(T, P, c.BO_SGO, c.BO_SGG, c.BO_RsMult)
                    Case 2
                        gasStd += m / bop.StockTankGasDensity(c.BO_SGG)
                    Case Else
                        fw(i) = 1.0#
                End Select
            Next
            Dim dissolved = If(gasStd > 0.0#, Math.Min(1.0#, capacity / gasStd), 0.0#)
            For i As Integer = 0 To n
                If cprops(i).BO_Component = 2 Then
                    fo(i) = dissolved
                    fv(i) = 1.0# - dissolved
                End If
            Next
            Return {fv, fo, fw}
        End Function

        ''' <summary>The enthalpy of a stock-tank component, kJ/kg: the dead oil, the gas (dissolved or free, with no heat of
        ''' solution) and the water, each on its own.</summary>
        Private Function ComponentEnthalpy(c As Interfaces.ICompoundConstantProperties, T As Double, P As Double) As Double
            Select Case c.BO_Component
                Case 1 : Return bop.LiquidEnthalpy(T, P, c.BO_SGO, c.BO_SGG, 0.0#)
                Case 2 : Return bop.VaporEnthalpy(T, P, c.BO_SGG, c.BO_SGO)
                Case Else : Return bop.WaterEnthalpy(T, P)
            End Select
        End Function

        ''' <summary>The heat capacity of a stock-tank component, kJ/kg.K (Cv for the gas when <paramref name="cv"/>).</summary>
        Private Function ComponentCp(c As Interfaces.ICompoundConstantProperties, T As Double, P As Double, cv As Boolean) As Double
            Select Case c.BO_Component
                Case 1 : Return bop.LiquidCp(T, P, c.BO_SGG, c.BO_SGO, 0.0#)
                Case 2 : Return If(cv, bop.VaporCv(T, P, c.BO_SGG, c.BO_SGO), bop.VaporCp(T, P, c.BO_SGG, c.BO_SGO))
                Case Else : Return bop.WaterCp(T)
            End Select
        End Function

        ''' <summary>An oil phase of stock-tank components as one live oil.</summary>
        Public Structure LiveOil
            ''' <summary>Stock-tank oil specific gravity; gravity of the gas in solution; gas in solution, sm3/sm3.</summary>
            Public SGO, SGG, Rs As Double
            Public v1, t1, v2, t2, BoMult, ViscMult, RsMult As Double
        End Structure

        ''' <summary>The oil phase of mole fractions <paramref name="vx"/> as one live oil: its stock-tank oils by volume, its
        ''' dissolved gas per stock-tank volume, and the gravity of that gas (the oils' own when nothing is dissolved).</summary>
        Public Function OilPhaseOf(vx As Double()) As LiveOil
            Dim cprops = DW_GetConstantProperties()
            Dim oil As New LiveOil
            Dim mo, vo, mg, vg, sggOwn As Double
            Dim allPoints As Boolean = True
            For i As Integer = 0 To vx.Length - 1
                Dim c = cprops(i)
                Dim m = vx(i) * c.Molar_Weight
                If m <= 0.0# Then Continue For
                If c.BO_Component = 1 Then
                    mo += m
                    vo += m / bop.StockTankOilDensity(c.BO_SGO)
                    sggOwn += m * c.BO_SGG
                    If c.BO_OilVisc1 = 0.0# OrElse c.BO_OilVisc2 = 0.0# Then allPoints = False
                    oil.v1 += m * c.BO_OilVisc1 : oil.t1 += m * c.BO_OilViscTemp1
                    oil.v2 += m * c.BO_OilVisc2 : oil.t2 += m * c.BO_OilViscTemp2
                    oil.BoMult += m * c.BO_BoMult : oil.ViscMult += m * c.BO_OilViscMult : oil.RsMult += m * c.BO_RsMult
                ElseIf c.BO_Component = 2 Then
                    mg += m
                    Dim v = m / bop.StockTankGasDensity(c.BO_SGG)
                    vg += v
                    oil.SGG += v * c.BO_SGG
                End If
            Next
            If mo <= 0.0# Then
                oil.SGO = 0.85 : oil.SGG = 0.7 : oil.BoMult = 1.0# : oil.ViscMult = 1.0# : oil.RsMult = 1.0#
                Return oil
            End If
            oil.SGO = mo / vo / bop.StockTankWaterDensity()
            oil.Rs = vg / vo
            oil.SGG = If(vg > 0.0#, oil.SGG / vg, sggOwn / mo)
            oil.v1 /= mo : oil.t1 /= mo : oil.v2 /= mo : oil.t2 /= mo
            ' the viscosity points of the oils only stand for the phase when every oil has them: averaged with the zeros
            ' of an oil without points, they came out below the range of the Twu correlation, whose viscosity was then NaN
            If Not allPoints Then oil.v1 = 0.0# : oil.v2 = 0.0#
            oil.BoMult /= mo : oil.ViscMult /= mo : oil.RsMult /= mo
            Return oil
        End Function

        ''' <summary>
        ''' The properties of a liquid phase: the oil of the fluids with the gas in solution (first liquid), or their water
        ''' (second liquid). Each one is the liquid correlation of its own part, the way the correlations of a whole fluid
        ''' weight the two by the water cut; the phases then mix into the overall liquid as liquid phases do.
        ''' </summary>
        Private Sub FillLiquidPhase(phase As Phase, phaseID As Integer, T As Double, P As Double)

            Dim vx = RET_VMOL(phase)
            Dim cprops = DW_GetConstantProperties()
            Dim rho, mw As Double

            With Me.CurrentMaterialStream.Phases(phaseID).Properties

                .molecularWeight = AUX_MMM(phase)

                If UsesComponents() Then
                    mw = .molecularWeight.GetValueOrDefault
                    .heatCapacityCp = PhaseCp(vx, T, P, PropertyPackages.State.Liquid)
                    .enthalpy = DW_CalcEnthalpy(vx, T, P, PropertyPackages.State.Liquid)
                    If phase = PropertyPackages.Phase.Liquid2 Then
                        rho = bop.WaterDensity(T, PhaseSumIndexed(vx, Function(i) cprops(i).BO_SGW))
                        .viscosity = bop.WaterViscosity(T)
                        .thermalConductivity = bop.WaterThermalConductivity(T)
                    Else
                        Dim oil = OilPhaseOf(vx)
                        rho = bop.LiveOilDensity(T, P, oil.SGO, oil.SGG, oil.Rs, oil.BoMult)
                        .viscosity = bop.LiveOilViscosity(T, P, oil.SGO, oil.SGG, oil.Rs, oil.v1, oil.t1, oil.v2, oil.t2, oil.BoMult, oil.ViscMult, oil.RsMult)
                        .thermalConductivity = bop.LiquidThermalConductivity(T, P, oil.SGO, 0.0#)
                    End If
                ElseIf phase = PropertyPackages.Phase.Liquid2 Then
                    rho = bop.WaterDensity(T)
                    mw = 18.015
                    .heatCapacityCp = bop.WaterCp(T)
                    .enthalpy = bop.WaterEnthalpy(T, P)
                    .viscosity = bop.WaterViscosity(T)
                    .thermalConductivity = bop.WaterThermalConductivity(T)
                Else
                    Dim bof As BlackOilFluid = CalcBOFluid(vx, cprops)
                    rho = bop.LiquidDensity(T, P, bof.SGO, bof.SGG, bof.GOR, 0.0#, bof.RsMult, bof.BoMult)
                    mw = bop.LiquidMolecularWeight(bof.SGO, 0.0#)
                    .heatCapacityCp = PhaseSumIndexed(vx, Function(i) bop.LiquidCp(T, P, cprops(i).BO_SGG, cprops(i).BO_SGO, 0.0#))
                    .enthalpy = PhaseSumIndexed(vx, Function(i) OilEnthalpy(cprops(i), T, P))
                    .viscosity = bop.LiquidViscosity(T, P, bof.SGO, bof.SGG, bof.GOR, 0.0#, bof.v1, bof.t1, bof.v2, bof.t2, bof.RsMult, bof.BoMult, bof.PbMult, bof.ViscMult)
                    .thermalConductivity = bop.LiquidThermalConductivity(T, P, bof.SGO, 0.0#)
                End If

                .density = rho
                .compressibilityFactor = 1 / (rho * 1000 / mw) / 8.314 / T * P
                .heatCapacityCv = .heatCapacityCp
                .molar_enthalpy = .enthalpy.GetValueOrDefault * .molecularWeight.GetValueOrDefault
                .entropy = .enthalpy.GetValueOrDefault / T
                .molar_entropy = .entropy.GetValueOrDefault * .molecularWeight.GetValueOrDefault
                .excessEnthalpy = 0.0#
                .excessEntropy = 0.0#
                .enthalpyF = 0.0#
                .molar_enthalpyF = 0.0#
                .entropyF = 0.0#
                .molar_entropyF = 0.0#
                .kinematic_viscosity = .viscosity.GetValueOrDefault / rho

            End With

        End Sub

        Public Overrides Sub DW_CalcTwoPhaseProps(ByVal Phase1 As PropertyPackages.Phase, ByVal Phase2 As PropertyPackages.Phase)

            Dim result As Double

            Dim T, P As Double
            Dim composition1 As Object = Nothing
            Dim composition2 As Object = Nothing

            T = Me.CurrentMaterialStream.Phases(0).Properties.temperature.GetValueOrDefault
            P = Me.CurrentMaterialStream.Phases(0).Properties.pressure.GetValueOrDefault

            result = 1
            Me.CurrentMaterialStream.Phases(0).Properties.kvalue = result
            result = 0
            Me.CurrentMaterialStream.Phases(0).Properties.logKvalue = result

            Me.CurrentMaterialStream.Phases(0).Properties.surfaceTension = DW_CalcTensaoSuperficial_ISOL(Phase.Liquid1, T, P)

        End Sub

        Public Overrides Function DW_CalcMassaEspecifica_ISOL(ByVal Phase1 As PropertyPackages.Phase, ByVal T As Double, ByVal P As Double, Optional ByVal pvp As Double = 0) As Double
            If UsesComponents() AndAlso Phase1 <> Phase.Vapor Then Return ComponentLiquidISOL(Phase1, T, P, 0)
            Dim bof As BlackOilFluid = CalcBOFluid(RET_VMOL(Phase1), DW_GetConstantProperties())
            If Phase1 = Phase.Liquid2 Then
                Return bop.WaterDensity(T)
            ElseIf Phase1 = Phase.Liquid1 Then
                Return bop.LiquidDensity(T, P, bof.SGO, bof.SGG, bof.GOR, 0.0#, bof.RsMult, bof.BoMult)
            ElseIf Phase1 = Phase.Liquid Then
                Return bop.LiquidDensity(T, P, bof.SGO, bof.SGG, bof.GOR, bof.BSW, bof.RsMult, bof.BoMult)
            ElseIf Phase1 = Phase.Vapor Then
                Return bop.VaporDensity(T, P, bof.SGG)
            End If
        End Function

        Public Overrides Function DW_CalcTensaoSuperficial_ISOL(ByVal Phase1 As PropertyPackages.Phase, ByVal T As Double, ByVal P As Double) As Double
            ' gas-oil interfacial tension (N/m). A zero value makes two-phase pressure-drop correlations
            ' (Beggs-Brill NLv ~ (rhoL/(g*sigma))^0.25) blow up to NaN, so return a physical dead-oil value.
            Return 0.02#
        End Function

        Public Overrides Function DW_CalcViscosidadeDinamica_ISOL(ByVal Phase1 As PropertyPackages.Phase, ByVal T As Double, ByVal P As Double) As Double
            If UsesComponents() AndAlso Phase1 <> Phase.Vapor Then Return ComponentLiquidISOL(Phase1, T, P, 1)
            Dim bof As BlackOilFluid = CalcBOFluid(RET_VMOL(Phase1), DW_GetConstantProperties())
            If Phase1 = Phase.Liquid2 Then
                Return bop.WaterViscosity(T)
            ElseIf Phase1 = Phase.Liquid1 Then
                Return bop.LiquidViscosity(T, P, bof.SGO, bof.SGG, bof.GOR, 0.0#, bof.v1, bof.t1, bof.v2, bof.t2, bof.RsMult, bof.BoMult, bof.PbMult, bof.ViscMult)
            ElseIf Phase1 = Phase.Liquid Then
                Return bop.LiquidViscosity(T, P, bof.SGO, bof.SGG, bof.GOR, bof.BSW, bof.v1, bof.t1, bof.v2, bof.t2, bof.RsMult, bof.BoMult, bof.PbMult, bof.ViscMult)
            ElseIf Phase1 = Phase.Vapor Then
                Return bop.VaporViscosity(T, P, bof.SGG)
            End If
        End Function

        Public Overrides Function DW_CalcEnergyFlowMistura_ISOL(ByVal T As Double, ByVal P As Double) As Double
            Return 0.0#
        End Function

        ''' <summary>
        ''' The density (0), the viscosity (1) or the thermal conductivity (2) of a liquid of stock-tank components: its oil
        ''' (the oil and gas components) and its water (the water components), each with its own correlation, mixed by
        ''' volume as the liquid phases are.
        ''' </summary>
        Private Function ComponentLiquidISOL(phase As Phase, T As Double, P As Double, what As Integer) As Double
            Dim vx = RET_VMOL(phase)
            Dim cprops = DW_GetConstantProperties()
            Dim n = vx.Length - 1
            Dim vo(n), vw(n) As Double
            Dim mo, mw As Double
            For i As Integer = 0 To n
                Dim m = vx(i) * cprops(i).Molar_Weight
                If cprops(i).BO_Component = 3 Then vw(i) = vx(i) : mw += m Else vo(i) = vx(i) : mo += m
            Next
            Dim oil = OilPhaseOf(vo)
            Dim sgw = If(mw > 0.0#, PhaseSumIndexed(vw, Function(i) cprops(i).BO_SGW), 1.0#)
            Dim rhoO = If(mo > 0.0#, bop.LiveOilDensity(T, P, oil.SGO, oil.SGG, oil.Rs, oil.BoMult), 1.0#)
            Dim rhoW = bop.WaterDensity(T, sgw)
            Dim volO = mo / rhoO, volW = mw / rhoW
            If volO + volW <= 0.0# Then Return 0.0#
            Select Case what
                Case 0 : Return (mo + mw) / (volO + volW)
                Case 1
                    Dim muO = If(mo > 0.0#, bop.LiveOilViscosity(T, P, oil.SGO, oil.SGG, oil.Rs, oil.v1, oil.t1, oil.v2, oil.t2, oil.BoMult, oil.ViscMult, oil.RsMult), 0.0#)
                    Return bop.LiquidMixtureViscosity(volO, muO, volW, bop.WaterViscosity(T))
                Case Else
                    Dim kO = If(mo > 0.0#, bop.LiquidThermalConductivity(T, P, oil.SGO, 0.0#), 0.0#)
                    Return (volO * kO + volW * bop.WaterThermalConductivity(T)) / (volO + volW)
            End Select
        End Function

        Public Overrides Function DW_CalcCp_ISOL(ByVal Phase1 As PropertyPackages.Phase, ByVal T As Double, ByVal P As Double) As Double
            If UsesComponents() Then Return PhaseCp(RET_VMOL(Phase1), T, P, If(Phase1 = Phase.Vapor, PropertyPackages.State.Vapor, PropertyPackages.State.Liquid))
            If Phase1 = Phase.Liquid2 Then
                Return bop.WaterCp(T)
            ElseIf Phase1 = Phase.Liquid1 Then
                Dim cprops = DW_GetConstantProperties()
                Return PhaseSumIndexed(RET_VMOL(Phase1), Function(i) bop.LiquidCp(T, P, cprops(i).BO_SGG, cprops(i).BO_SGO, 0.0#))
            ElseIf Phase1 = Phase.Liquid Then
                Return PhaseCp(RET_VMOL(Phase1), T, P, PropertyPackages.State.Liquid)
            ElseIf Phase1 = Phase.Vapor Then
                Return PhaseCp(RET_VMOL(Phase1), T, P, PropertyPackages.State.Vapor)
            End If
        End Function

        Public Overrides Function DW_CalcK_ISOL(ByVal Phase1 As PropertyPackages.Phase, ByVal T As Double, ByVal P As Double) As Double
            If UsesComponents() AndAlso Phase1 <> Phase.Vapor Then Return ComponentLiquidISOL(Phase1, T, P, 2)
            Dim bof As BlackOilFluid = CalcBOFluid(RET_VMOL(Phase1), DW_GetConstantProperties())
            If Phase1 = Phase.Liquid2 Then
                Return bop.WaterThermalConductivity(T)
            ElseIf Phase1 = Phase.Liquid1 Then
                Return bop.LiquidThermalConductivity(T, P, bof.SGO, 0.0#)
            ElseIf Phase1 = Phase.Liquid Then
                Return bop.LiquidThermalConductivity(T, P, bof.SGO, bof.BSW)
            ElseIf Phase1 = Phase.Vapor Then
                Return bop.VaporThermalConductivity(T, P, bof.SGG, bof.SGO)
            End If
        End Function

        Public Overrides Function DW_CalcMM_ISOL(ByVal Phase1 As PropertyPackages.Phase, ByVal T As Double, ByVal P As Double) As Double
            Return AUX_MMM(Phase1)
        End Function

        Public Overrides Function DW_CalcPVAP_ISOL(ByVal T As Double) As Double

            Dim bof As BlackOilFluid = CalcBOFluid(RET_VMOL(Phase.Mixture), DW_GetConstantProperties())
            Return bop.VaporPressure(T, bof.SGO, bof.BSW, bof.PbMult)

        End Function

        Public Overrides Function SupportsComponent(ByVal comp As Interfaces.ICompoundConstantProperties) As Boolean

            If Me.SupportedComponents.Contains(comp.ID) Then
                Return True
            Else
                Return False
            End If

        End Function

        ''' <summary>
        ''' The mass enthalpy of a phase: the mass-weighted sum of the enthalpies of its black oil compounds, each one with
        ''' its own oil and gas gravities (ideal mixing of the fluids). The enthalpy of a mixture of black oil streams is
        ''' then the sum of the enthalpies of the streams, so that a mixer or a pressure-enthalpy flash of the mixture finds
        ''' the temperature of the streams back. A liquid is taken as the liquid of the fluids at (T, P): each compound's
        ''' oil and water by their masses.
        ''' </summary>
        Public Overrides Function DW_CalcEnthalpy(ByVal Vx As System.Array, ByVal T As Double, ByVal P As Double, ByVal st As State) As Double

            If st <> PropertyPackages.State.Liquid AndAlso st <> PropertyPackages.State.Vapor Then Return 0.0#
            If UsesComponents() Then Return PhaseSum(Vx, Function(c) ComponentEnthalpy(c, T, P))
            If st = PropertyPackages.State.Vapor Then Return PhaseSum(Vx, Function(c) bop.VaporEnthalpy(T, P, c.BO_SGG, c.BO_SGO))
            Dim fw = LiquidWaterFractions(T, P)
            Dim cprops = DW_GetConstantProperties()
            Return PhaseSumIndexed(Vx, Function(i) (1.0# - fw(i)) * OilEnthalpy(cprops(i), T, P) + fw(i) * bop.WaterEnthalpy(T, P))

        End Function

        ''' <summary>The mass enthalpy of the oil of a compound, with the gas in solution and without its water.</summary>
        Private Function OilEnthalpy(c As Interfaces.ICompoundConstantProperties, T As Double, P As Double) As Double
            Return bop.LiquidEnthalpy(T, P, c.BO_SGO, c.BO_SGG, 0.0#)
        End Function

        ''' <summary>The mass fraction of water in the liquid of every compound at (T, P).</summary>
        Private Function LiquidWaterFractions(T As Double, P As Double) As Double()
            Dim split = DW_CalcPhaseSplit(T, P)
            Dim fw(split.Item1.Length - 1) As Double
            For i As Integer = 0 To fw.Length - 1
                Dim liq = 1.0# - split.Item1(i)
                fw(i) = If(liq > 0.0#, Math.Min(1.0#, split.Item2(i) / liq), 0.0#)
            Next
            Return fw
        End Function

        ''' <summary>
        ''' The mass enthalpy of a stream of mole fractions <paramref name="Vz"/> at (T, P): every compound split into its
        ''' free gas, its oil and its water, each with its own enthalpy. The phases of a stream add up to this value, so the
        ''' pressure-enthalpy flash solves for it.
        ''' </summary>
        Public Function MixtureEnthalpy(Vz As Double(), T As Double, P As Double) As Double
            If UsesComponents() Then Return PhaseSum(Vz, Function(c) ComponentEnthalpy(c, T, P))
            Dim split = DW_CalcPhaseSplit(T, P)
            Dim cprops = DW_GetConstantProperties()
            Dim hw = bop.WaterEnthalpy(T, P)
            Return PhaseSumIndexed(Vz, Function(i)
                                           Dim xg = split.Item1(i), xw = split.Item2(i)
                                           Return xg * bop.VaporEnthalpy(T, P, cprops(i).BO_SGG, cprops(i).BO_SGO) +
                                                  Math.Max(0.0#, 1.0# - xg - xw) * OilEnthalpy(cprops(i), T, P) + xw * hw
                                       End Function)
        End Function

        ''' <summary>The mass fractions of the compounds in a phase of mole fractions <paramref name="Vx"/>.</summary>
        Private Function PhaseMassFractions(Vx As Double(), cprops As List(Of Interfaces.ICompoundConstantProperties)) As Double()
            CalcBOFluid(Vx, cprops)   ' gives a compound without a molar weight its own
            Dim w(Vx.Length - 1) As Double
            Dim s As Double = 0.0#
            For i As Integer = 0 To Vx.Length - 1
                w(i) = Vx(i) * cprops(i).Molar_Weight
                s += w(i)
            Next
            If s > 0.0# Then
                For i As Integer = 0 To Vx.Length - 1
                    w(i) /= s
                Next
            End If
            Return w
        End Function

        ''' <summary>The mass-weighted sum of a property of the compounds of a phase.</summary>
        Private Function PhaseSum(Vx As System.Array, prop As Func(Of Interfaces.ICompoundConstantProperties, Double)) As Double
            Dim vx2 = DirectCast(Vx, Double())
            If vx2.Sum <= 0.0# Then Return 0.0#
            Dim cprops = DW_GetConstantProperties()
            Dim w = PhaseMassFractions(vx2, cprops)
            Dim result As Double = 0.0#
            For i As Integer = 0 To w.Length - 1
                If w(i) > 0.0# Then result += w(i) * prop(cprops(i))
            Next
            Return result
        End Function

        ''' <summary>The mass-weighted sum of a value of the compounds of a phase, by the index of the compound.</summary>
        Private Function PhaseSumIndexed(Vx As System.Array, prop As Func(Of Integer, Double)) As Double
            Dim vx2 = DirectCast(Vx, Double())
            If vx2.Sum <= 0.0# Then Return 0.0#
            Dim w = PhaseMassFractions(vx2, DW_GetConstantProperties())
            Dim result As Double = 0.0#
            For i As Integer = 0 To w.Length - 1
                If w(i) > 0.0# Then result += w(i) * prop(i)
            Next
            Return result
        End Function

        Private Function PhaseCp(Vx As System.Array, T As Double, P As Double, st As State) As Double
            If UsesComponents() Then Return PhaseSum(Vx, Function(c) ComponentCp(c, T, P, False))
            If st <> PropertyPackages.State.Liquid Then Return PhaseSum(Vx, Function(c) bop.VaporCp(T, P, c.BO_SGG, c.BO_SGO))
            Dim fw = LiquidWaterFractions(T, P)
            Dim cprops = DW_GetConstantProperties()
            Dim cpw = bop.WaterCp(T)
            Return PhaseSumIndexed(Vx, Function(i) (1.0# - fw(i)) * bop.LiquidCp(T, P, cprops(i).BO_SGG, cprops(i).BO_SGO, 0.0#) + fw(i) * cpw)
        End Function

        Private Function PhaseCv(Vx As System.Array, T As Double, P As Double, st As State) As Double
            If UsesComponents() Then Return PhaseSum(Vx, Function(c) ComponentCp(c, T, P, True))
            If st <> PropertyPackages.State.Liquid Then Return PhaseSum(Vx, Function(c) bop.VaporCv(T, P, c.BO_SGG, c.BO_SGO))
            Return PhaseCp(Vx, T, P, st)
        End Function

        ''' <summary>The molar weight of a phase from the molar weights of its compounds. The flash splits every black oil
        ''' compound by the mass fraction of its free gas, so the phases take the molar weight of the compounds: the mass of
        ''' the gas and the liquid then add up to the mass of the stream.</summary>
        Private Function PhaseMolarWeight(Vx As Double()) As Double
            Dim cprops = DW_GetConstantProperties()
            CalcBOFluid(Vx, cprops)
            Dim mw As Double = 0.0#
            For i As Integer = 0 To Vx.Length - 1
                mw += Vx(i) * cprops(i).Molar_Weight
            Next
            Return mw
        End Function

        Public Overrides Function DW_CalcKvalue(ByVal Vx As System.Array, ByVal T As Double, ByVal P As Double) As Double()
            Return New Double() {1.0#, 1.0#}
        End Function

        Public Overrides Function DW_CalcEnthalpyDeparture(ByVal Vx As System.Array, ByVal T As Double, ByVal P As Double, ByVal st As State) As Double
            Return 0.0#
        End Function

        Public Overrides Function DW_CalcBubP(ByVal Vx As System.Array, ByVal T As Double, Optional ByVal Pref As Double = 0, Optional ByVal K As System.Array = Nothing, Optional ByVal ReuseK As Boolean = False) As Object
            Dim bof As BlackOilFluid = CalcBOFluid(Vx, DW_GetConstantProperties())
            Return New Object() {bop.VaporPressure(T, bof.SGO, bof.BSW, bof.PbMult)}
        End Function

        Public Overrides Function DW_CalcBubT(ByVal Vx As System.Array, ByVal P As Double, Optional ByVal Tref As Double = 0, Optional ByVal K As System.Array = Nothing, Optional ByVal ReuseK As Boolean = False) As Object
            Return New Object() {0.0#}
        End Function

        Public Overrides Function DW_CalcDewP(ByVal Vx As System.Array, ByVal T As Double, Optional ByVal Pref As Double = 0, Optional ByVal K As System.Array = Nothing, Optional ByVal ReuseK As Boolean = False) As Object
            Dim bof As BlackOilFluid = CalcBOFluid(Vx, DW_GetConstantProperties())
            Return New Object() {bop.VaporPressure(T, bof.SGO, bof.BSW, bof.PbMult)}
        End Function

        Public Overrides Function DW_CalcDewT(ByVal Vx As System.Array, ByVal P As Double, Optional ByVal Tref As Double = 0, Optional ByVal K As System.Array = Nothing, Optional ByVal ReuseK As Boolean = False) As Object
            Dim water As Interfaces.ICompound = (From subst As Interfaces.ICompound In Me.CurrentMaterialStream.Phases(0).Compounds.Values Select subst Where subst.ConstantProperties.CAS_Number = "7732-18-5").SingleOrDefault
            Return New Object() {0.0#}
        End Function

        Public Overrides Function DW_CalcCv_ISOL(ByVal Phase1 As Phase, ByVal T As Double, ByVal P As Double) As Double
            If Phase1 = Phase.Liquid1 OrElse Phase1 = Phase.Liquid2 Then
                Return DW_CalcCp_ISOL(Phase1, T, P)
            ElseIf Phase1 = Phase.Liquid Then
                Return PhaseCv(RET_VMOL(Phase1), T, P, PropertyPackages.State.Liquid)
            ElseIf Phase1 = Phase.Vapor Then
                Return PhaseCv(RET_VMOL(Phase1), T, P, PropertyPackages.State.Vapor)
            End If
        End Function

        Public Overrides Sub DW_CalcCompPartialVolume(ByVal phase As Phase, ByVal T As Double, ByVal P As Double)

        End Sub

        Public Overrides Function DW_CalcEntropy(ByVal Vx As System.Array, ByVal T As Double, ByVal P As Double, ByVal st As State) As Double
            Return DW_CalcEnthalpy(Vx, T, P, st) / T
        End Function

        Public Overrides Function DW_CalcEntropyDeparture(ByVal Vx As System.Array, ByVal T As Double, ByVal P As Double, ByVal st As State) As Double
            Return 0.0#
        End Function

        Public Overrides Function DW_CalcFugCoeff(ByVal Vx As System.Array, ByVal T As Double, ByVal P As Double, ByVal st As State) As Double()

            Calculator.WriteToConsole(Me.ComponentName & " fugacity coefficient calculation for phase '" & st.ToString & "' requested at T = " & T & " K and P = " & P & " Pa.", 2)
            Calculator.WriteToConsole("Compounds: " & Me.RET_VNAMES.ToArrayString, 2)
            Calculator.WriteToConsole("Mole fractions: " & Vx.ToArrayString(), 2)

            Dim constprops As New List(Of Interfaces.ICompoundConstantProperties)
            For Each s As Interfaces.ICompound In Me.CurrentMaterialStream.Phases(0).Compounds.Values
                constprops.Add(s.ConstantProperties)
            Next

            Dim n As Integer = Vx.Length - 1
            Dim i As Integer
            Dim fugcoeff(n) As Double

            If st = State.Liquid Then

                Dim Tc As Double() = Me.RET_VTC()

                For i = 0 To n
                    fugcoeff(i) = Me.AUX_PVAPi(i, T) / P
                Next

            Else

                For i = 0 To n
                    fugcoeff(i) = 1.0#
                Next

            End If

            Calculator.WriteToConsole("Result: " & fugcoeff.ToArrayString(), 2)

            Return fugcoeff

        End Function

        Public Overrides Function AUX_PVAPi(sub1 As String, T As Double) As Double

            Dim comp As Interfaces.ICompound = (From subst As Interfaces.ICompound In Me.CurrentMaterialStream.Phases(0).Compounds.Values Select subst Where subst.ConstantProperties.Name = sub1).SingleOrDefault

            Return bop.VaporPressure(T, comp.ConstantProperties.BO_SGO, comp.ConstantProperties.BO_BSW, comp.ConstantProperties.BO_PbMult)

        End Function

        ''' <summary>The mass fraction of every compound that is free gas at (T, P).</summary>
        Public Function DW_CalcXY(T As Double, P As Double) As Double()
            Return DW_CalcPhaseSplit(T, P).Item1
        End Function

        ''' <summary>
        ''' The mass fractions of every compound that are free gas (Item1) and water (Item2) at (T, P); the rest is its oil,
        ''' with the gas still in solution. The water stays liquid and separate from the oil.
        ''' </summary>
        Public Function DW_CalcPhaseSplit(T As Double, P As Double) As Tuple(Of Double(), Double())

            Dim cprops = DW_GetConstantProperties()
            Dim Xv As New List(Of Double)
            Dim waterList As New List(Of Double)

            For Each cprop In cprops

                Dim API, WOR, GORss As Double

                Dim Tf, Trank, Ppsia As Double

                Tf = (T - 273.15) * 9 / 5 + 32
                Trank = Tf + 459.67
                Ppsia = P * 0.000145038

                API = 141.5 / cprop.BO_SGO - 131.5

                WOR = cprop.BO_BSW / (100 - cprop.BO_BSW)

                GORss = cprop.BO_GOR * 5.6738

                Dim SGdg, Rs, Pb As Double

                SGdg = cprop.BO_SGG

                Rs = SGdg * (((Ppsia) / 18.2 + 1.4) * 10 ^ (0.0125 * API - 0.00091 * Tf)) ^ 1.2048

                Pb = 18.2 * ((GORss / SGdg) ^ (1 / 1.2048) * 10 ^ (0.00091 * Tf - 0.0125 * API) - 1.4)

                Dim Bo, Bos, Boss, C, SGfg100 As Double

                Bos = 0.9759 + 0.00012 * (Rs * (SGdg / cprop.BO_SGO) ^ 0.5 + 1.25 * Tf) ^ 1.2

                ' lab-PVT calibration (Bos above uses the raw Rs so each multiplier stays independent)
                Rs = Rs * cprop.BO_RsMult
                Pb = Pb * cprop.BO_PbMult

                Dim Tsep, Psep As Double

                Tsep = Tf
                Psep = Ppsia

                SGfg100 = cprop.BO_SGG * (1 + 0.00005912 * API * Tsep * Math.Log(Psep / 114.7) / Math.Log(10))

                C = 0.0001 * (2.81 * cprop.BO_GOR + 3.1 * Tf + 171 / SGfg100 - 118 * SGfg100 - 1102)

                Boss = Bos * (Pb / Ppsia) ^ C

                If Ppsia < Pb Then Bo = Bos Else Bo = Boss

                Bo = Bo * cprop.BO_BoMult   ' lab-PVT oil FVF calibration

                Dim Z, Zant, Tpc, Ppc, rhopr, Ppr, Tpr As Double

                Ppc = 677 + 15 * cprop.BO_SGG - 37.5 * cprop.BO_SGG ^ 2
                Tpc = 168 + 325 * cprop.BO_SGG - 12.5 * cprop.BO_SGG ^ 2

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
                    Z = 1 + C1 * rhopr + C2 * rhopr ^ 2 - A9 * C3 * rhopr ^ 5 + A10 * (1 + A11 * rhopr ^ 2) * (rhopr ^ 2 / Tpr ^ 3) * Math.Exp(-A11 * rhopr ^ 2)

                    cnt += 1

                Loop Until Math.Abs(Z - Zant) < 0.0001 Or cnt > 1000

                Dim Bg As Double

                Bg = 0.02827 * Z * Trank / Ppsia

                Dim rhoo, rhog, rhoa, rhoo0, rhog0, rhoa0 As Double

                rhoa0 = 997
                rhog0 = cprop.BO_SGG * 1.22
                rhoo0 = cprop.BO_SGO * 997

                rhoo = (rhoo0 + rhog0 * Rs / 5.6738) / Bo

                rhog = rhog0 / Bg

                Dim Bw As Double

                A1 = 0.9911 + 0.0000635 * Tf + 0.00000085 * Tf ^ 2
                A2 = -0.000001093 - 0.000000003497 * Tf + 0.00000000000457 * Tf ^ 2
                A3 = -0.00000000005 + 0.0000000000006429 * Tf - 0.00000000000000143 * Tf ^ 2

                Bw = A1 + A2 * Ppsia + A3 * Ppsia ^ 2

                rhoa = rhoa0 / Bw

                Dim denom, xg, xo, xw As Double

                If cprop.BO_BSW >= 100.0# Then
                    ' all water
                    xg = 0.0#
                    xw = 1.0#
                Else
                    denom = rhog0 * cprop.BO_GOR + rhoo0 + rhoa0 * WOR
                    xg = (rhog * Bg * (GORss - Rs) / 5.6738) / denom
                    xw = rhoa * Bw * WOR / denom
                    If Double.IsNaN(xg) OrElse xg < 0.0# Then xg = 0.0#
                    If Double.IsNaN(xw) OrElse xw < 0.0# Then xw = 0.0#
                    If xg + xw > 1.0# Then xw = 1.0# - xg
                End If
                xo = 1 - xg - xw

                Xv.Add(xg)
                waterList.Add(xw)

            Next

            Return Tuple.Create(Xv.ToArray, waterList.ToArray)

        End Function

        Public Overrides Function AUX_MMM(Vz() As Double, Optional state As String = "") As Double

            Return PhaseMolarWeight(Vz)

        End Function

        Public Overrides Function AUX_MMM(Phase As Phase) As Double

            Select Case Phase
                Case PropertyPackages.Phase.Vapor, PropertyPackages.Phase.Liquid, PropertyPackages.Phase.Liquid1, PropertyPackages.Phase.Liquid2, PropertyPackages.Phase.Liquid3
                    Return PhaseMolarWeight(RET_VMOL(Phase))
                Case PropertyPackages.Phase.Mixture
                    Dim val As Double = 0.0#
                    Dim subst As Interfaces.ICompound
                    For Each subst In Me.CurrentMaterialStream.Phases(Me.RET_PHASEID(Phase)).Compounds.Values
                        val += subst.MoleFraction.GetValueOrDefault * subst.ConstantProperties.Molar_Weight
                    Next
                    Return val
                Case Else
                    Return 0.0#
            End Select

        End Function

        Public Overrides ReadOnly Property MobileCompatible As Boolean
            Get
                Return False
            End Get
        End Property

        Public Overrides Function AUX_Z(Vx() As Double, T As Double, P As Double, state As PhaseName) As Double

            Dim IObj As Inspector.InspectorItem = Inspector.Host.GetNewInspectorItem()

            Inspector.Host.CheckAndAdd(IObj, "", "AUX_Z", "Compressibility Factor", "Compressibility Factor Calculation Routine")

            IObj?.SetCurrent()

            Dim bof As BlackOilFluid = CalcBOFluid(Vx, DW_GetConstantProperties())

            Dim val = 1 / (bop.VaporDensity(T, P, bof.SGG) * 1000 / AUX_MMM(Vx)) / 8.314 / T * P

            IObj?.Paragraphs.Add("<h2>Results</h2>")

            IObj?.Paragraphs.Add(String.Format("Compressibility Factor: {0}", val))

            IObj?.Close()

            Return val

        End Function

    End Class

End Namespace