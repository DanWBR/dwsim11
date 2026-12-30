'    Pressurized Storage Sphere
'    Copyright 2026 Daniel Wagner O. de Medeiros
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

Imports System.Linq
Imports DWSIM.Thermodynamics
Imports DWSIM.Thermodynamics.Streams
Imports DWSIM.SharedClasses
Imports DWSIM.Interfaces.Enums
Imports DWSIM.Localization

Namespace UnitOperations

    ''' <summary>
    ''' A pressurized storage sphere, such as an LPG sphere: a liquid stored under its own vapor. The user gives the
    ''' diameter, the fill level (the liquid as a fraction of the volume) and the storage temperature; the sphere takes
    ''' the composition of its inlets and finds the content at saturation that fills it to that level, so it reports the
    ''' pressure, the liquid and vapor masses and the inventory. The liquid leaves at the bottom, at the vapor pressure
    ''' plus the head of the liquid above the nozzle, and the vapor at the top. It also carries the design, relief, fire
    ''' protection and support data that the safety studies and the 3D plant model read. In dynamic mode it works as the
    ''' two-phase vessel it derives from, with the volume of the sphere.
    ''' </summary>
    <System.Serializable()> Public Class StorageSphere

        Inherits Vessel

        ''' <summary>Standard gravity, m/s2.</summary>
        Private Const Gravity As Double = 9.80665

        ''' <summary>Gets or sets the simulation object class category (Separators, with the vessels).</summary>
        Public Overrides Property ObjectClass As SimulationObjectClass = SimulationObjectClass.Separators

#Region "Inputs"

        ''' <summary>Inside diameter of the sphere, m.</summary>
        Public Property SphereDiameter As Double = 12.0

        ''' <summary>Liquid as a fraction of the volume of the sphere (0 to 1).</summary>
        Public Property FillFraction As Double = 0.5

        ''' <summary>True to store the content at the temperature of the inlets; False to use <see cref="StorageTemperature"/>.</summary>
        Public Property TemperatureFromInlet As Boolean = True

        ''' <summary>Storage temperature, K, when <see cref="TemperatureFromInlet"/> is False.</summary>
        Public Property StorageTemperature As Double = 298.15

        ''' <summary>Mass flow drawn through the vapor outlet, kg/s (0 for a closed equalization line).</summary>
        Public Property VaporOutletFlow As Double = 0.0

        ''' <summary>Design pressure, Pa (absolute); 0 when it isn't given.</summary>
        Public Property DesignPressure As Double = 0.0

        ''' <summary>Design temperature, K; 0 when it isn't given.</summary>
        Public Property DesignTemperature As Double = 0.0

        ''' <summary>Set pressure of the relief valve, Pa (absolute); 0 when it isn't given.</summary>
        Public Property ReliefSetPressure As Double = 0.0

        ''' <summary>Maximum fill level, as a fraction of the volume; 0 when it isn't given.</summary>
        Public Property MaximumFillFraction As Double = 0.0

        ''' <summary>Number of support legs; 0 to let the 3D model choose it from the diameter.</summary>
        Public Property LegCount As Integer = 0

        ''' <summary>Elevation of the bottom of the sphere above grade, m.</summary>
        Public Property BottomElevation As Double = 2.0

        ''' <summary>Whether the support legs have fireproofing.</summary>
        Public Property LegFireproofing As Boolean = False

        ''' <summary>Fire rating of the leg fireproofing, minutes; 0 when it isn't given.</summary>
        Public Property FireproofingRating As Double = 0.0

        ''' <summary>Whether the sphere has a water spray system.</summary>
        Public Property WaterSpray As Boolean = False

        ''' <summary>Whether the sphere is insulated.</summary>
        Public Property Insulated As Boolean = False

        ''' <summary>Insulation thickness, m.</summary>
        Public Property InsulationThickness As Double = 0.0

        ''' <summary>Whether the sphere has a stair up to the top.</summary>
        Public Property HasStair As Boolean = True

        ''' <summary>Whether the sphere has a platform on the top.</summary>
        Public Property HasTopPlatform As Boolean = True

#End Region

#Region "Results"

        ''' <summary>Pressure of the vapor space, Pa.</summary>
        Public Property ContentPressure As Double = 0.0

        ''' <summary>Pressure at the bottom nozzle (vapor pressure plus the liquid head), Pa.</summary>
        Public Property BottomPressure As Double = 0.0

        ''' <summary>Temperature of the content, K.</summary>
        Public Property ContentTemperature As Double = 0.0

        ''' <summary>Molar vapor fraction of the content.</summary>
        Public Property ContentVaporFraction As Double = 0.0

        ''' <summary>Volume of the sphere, m3.</summary>
        Public Property SphereVolume As Double = 0.0

        ''' <summary>Volume of the stored liquid, m3.</summary>
        Public Property StoredLiquidVolume As Double = 0.0

        ''' <summary>Volume of the vapor space, m3.</summary>
        Public Property StoredVaporVolume As Double = 0.0

        ''' <summary>Mass of the stored liquid, kg.</summary>
        Public Property StoredLiquidMass As Double = 0.0

        ''' <summary>Mass of the vapor, kg.</summary>
        Public Property StoredVaporMass As Double = 0.0

        ''' <summary>Total mass of the content, kg.</summary>
        Public Property StoredMass As Double = 0.0

        ''' <summary>Density of the stored liquid, kg/m3.</summary>
        Public Property StoredLiquidDensity As Double = 0.0

        ''' <summary>Density of the vapor, kg/m3.</summary>
        Public Property StoredVaporDensity As Double = 0.0

        ''' <summary>Height of the liquid above the bottom of the sphere, m.</summary>
        Public Property LiquidHeight As Double = 0.0

        ''' <summary>Inside area of the shell in contact with the liquid, m2.</summary>
        Public Property WettedArea As Double = 0.0

#End Region

        ''' <summary>Initializes a new default instance of the <see cref="StorageSphere"/> class.</summary>
        Public Sub New()
            MyBase.New()
        End Sub

        ''' <summary>Initializes a new instance of the <see cref="StorageSphere"/> class with a name and description.</summary>
        Public Sub New(ByVal name As String, ByVal description As String)
            MyBase.New(name, description)
        End Sub

        ''' <summary>Creates a deep copy of this sphere via XML serialization.</summary>
        Public Overrides Function CloneXML() As Object
            Dim obj As ICustomXMLSerialization = New StorageSphere()
            obj.LoadData(Me.SaveData)
            Return obj
        End Function

        ''' <summary>
        ''' The dynamic properties of the two-phase vessel, with the volume and the liquid height of the sphere, so that the
        ''' dynamic model starts from its geometry.
        ''' </summary>
        Public Overrides Sub CreateDynamicProperties()
            MyBase.CreateDynamicProperties()
            SyncDynamicGeometry()
        End Sub

        ''' <summary>Gives the dynamic model the volume of the sphere and its diameter as the height available for liquid.</summary>
        Private Sub SyncDynamicGeometry()
            If Not SphereDiameter > 0.0 Then Exit Sub
            If ExtraProperties Is Nothing Then Exit Sub
            Dim dyn = DirectCast(ExtraProperties, IDictionary(Of String, Object))
            If dyn.ContainsKey("Volume") Then SetDynamicProperty("Volume", Math.PI * SphereDiameter ^ 3 / 6.0)
            If dyn.ContainsKey("Height") Then SetDynamicProperty("Height", SphereDiameter)
            If dyn.ContainsKey("Vessel Orientation") Then SetDynamicProperty("Vessel Orientation", 0)
        End Sub

        ''' <summary>Volume of a sphere of diameter <paramref name="diameter"/> filled to the height <paramref name="h"/> from its bottom, m3.</summary>
        Public Shared Function CapVolume(diameter As Double, h As Double) As Double
            Dim r = diameter / 2.0
            Dim hh = Math.Max(0.0, Math.Min(diameter, h))
            Return Math.PI * hh * hh * (3.0 * r - hh) / 3.0
        End Function

        ''' <summary>Height from the bottom at which a sphere of diameter <paramref name="diameter"/> holds <paramref name="volume"/>, m.</summary>
        Public Shared Function HeightOfVolume(diameter As Double, volume As Double) As Double
            Dim total = Math.PI * diameter ^ 3 / 6.0
            If Not volume > 0.0 Then Return 0.0
            If volume >= total Then Return diameter
            Dim lo = 0.0, hi = diameter
            For iter = 1 To 100
                Dim mid = 0.5 * (lo + hi)
                If CapVolume(diameter, mid) < volume Then lo = mid Else hi = mid
                If hi - lo < 1.0E-9 * diameter Then Exit For
            Next
            Return 0.5 * (lo + hi)
        End Function

        ''' <summary>
        ''' Finds the content of the sphere: the inlet composition at the storage temperature, at the molar vapor fraction
        ''' whose liquid fills <see cref="FillFraction"/> of the volume, and writes the outlets.
        ''' </summary>
        Public Overrides Sub Calculate(Optional ByVal args As Object = Nothing)

            If Not SphereDiameter > 0.0 Then Throw New Exception(L10n.T("Give the sphere a diameter greater than zero."))
            If Not (FillFraction > 0.0 AndAlso FillFraction < 1.0) Then Throw New Exception(L10n.T("The fill level must be between 0 and 100 % of the volume."))

            ' the inlets, mixed
            Dim feeds As New List(Of MaterialStream)
            For Each cp In GraphicObject.InputConnectors
                If cp.IsAttached AndAlso cp.Type = GraphicObjects.ConType.ConIn Then
                    Dim inlet As MaterialStream = FlowSheet.SimulationObjects(cp.AttachedConnector.AttachedFrom.Name)
                    If Not inlet.Calculated Then Throw New Exception(FlowSheet.GetTranslatedString("Umaoumaiscorrentesna"))
                    feeds.Add(inlet)
                End If
            Next
            If feeds.Count = 0 Then Throw New Exception(L10n.T("Connect an inlet stream to the sphere: its composition is the composition of the content."))

            Dim names = feeds(0).Phases(0).Compounds.Keys.ToList()
            Dim molesIn = names.Select(Function(n) 0.0).ToArray()
            Dim massIn = 0.0, molarIn = 0.0, enthalpyIn = 0.0, tempSum = 0.0, tempPlain = 0.0
            For Each inlet In feeds
                Dim wIn = inlet.Phases(0).Properties.massflow.GetValueOrDefault()
                Dim nIn = inlet.Phases(0).Properties.molarflow.GetValueOrDefault()
                For i = 0 To names.Count - 1
                    molesIn(i) += inlet.Phases(0).Compounds(names(i)).MoleFraction.GetValueOrDefault() * If(nIn > 0.0, nIn, 1.0)
                Next
                massIn += wIn
                molarIn += nIn
                Dim hIn = inlet.Phases(0).Properties.enthalpy.GetValueOrDefault()
                If Not Double.IsNaN(hIn) Then enthalpyIn += wIn * hIn
                tempSum += wIn * inlet.Phases(0).Properties.temperature.GetValueOrDefault()
                tempPlain += inlet.Phases(0).Properties.temperature.GetValueOrDefault()
            Next
            Dim molesTotal = molesIn.Sum()
            If Not molesTotal > 0.0 Then Throw New Exception(L10n.T("The inlet of the sphere doesn't have a composition."))
            Dim z = molesIn.Select(Function(x) x / molesTotal).ToArray()

            Dim T = If(TemperatureFromInlet, If(massIn > 0.0, tempSum / massIn, tempPlain / feeds.Count), StorageTemperature)
            If Not T > 0.0 Then Throw New Exception(L10n.T("The storage temperature of the sphere isn't defined."))

            ' the content at saturation that fills the sphere to its level
            Dim template As MaterialStream = feeds(0).CloneXML
            template.SetFlowsheet(FlowSheet)
            template.PropertyPackage = PropertyPackage
            template.SetOverallMolarComposition(z)

            Dim content As MaterialStream = Nothing
            Dim liquidShare = Function(beta As Double) As Double
                                  content = SaturatedContent(template, T, beta)
                                  Dim vl = content.Phases(1).Properties.volumetric_flow.GetValueOrDefault()
                                  Dim vv = content.Phases(2).Properties.volumetric_flow.GetValueOrDefault()
                                  If Not (vl + vv > 0.0) Then Throw New Exception(L10n.T("The content of the sphere isn't a liquid under its own vapor at {0} K: check the composition and the storage temperature.", T.ToString("0.##")))
                                  Return vl / (vl + vv)
                              End Function

            ' the liquid share falls from 1 at the bubble point to 0 at the dew point; the root is searched on log10(beta)
            Dim xLo = -9.0, xHi = 0.0
            Dim gLo, gHi As Double
            Try
                gLo = liquidShare(10.0 ^ xLo) - FillFraction
                gHi = liquidShare(10.0 ^ xHi) - FillFraction
            Catch ex As Exception
                Throw New Exception(L10n.T("The content of the sphere isn't a liquid under its own vapor at {0} K: check the composition and the storage temperature.", T.ToString("0.##")), ex)
            End Try
            If gLo < 0.0 OrElse gHi > 0.0 Then Throw New Exception(L10n.T("The content of the sphere isn't a liquid under its own vapor at {0} K: check the composition and the storage temperature.", T.ToString("0.##")))
            Dim xm = xLo, side = 0
            For iter = 1 To 80
                ' regula falsi with the Illinois correction
                xm = (xLo * gHi - xHi * gLo) / (gHi - gLo)
                Dim gm = liquidShare(10.0 ^ xm) - FillFraction
                If Math.Abs(gm) < 1.0E-7 OrElse Math.Abs(xHi - xLo) < 1.0E-10 Then Exit For
                If gm > 0.0 Then
                    xLo = xm : gLo = gm
                    If side = -1 Then gHi /= 2.0
                    side = -1
                Else
                    xHi = xm : gHi = gm
                    If side = 1 Then gLo /= 2.0
                    side = 1
                End If
            Next
            Dim betaContent = 10.0 ^ xm

            ' per mol of content (the stream carries 1 mol/s)
            Dim vLiq = content.Phases(1).Properties.volumetric_flow.GetValueOrDefault()
            Dim vVap = content.Phases(2).Properties.volumetric_flow.GetValueOrDefault()
            Dim molesStored = Math.PI * SphereDiameter ^ 3 / 6.0 / (vLiq + vVap)

            SphereVolume = Math.PI * SphereDiameter ^ 3 / 6.0
            ContentTemperature = T
            ContentPressure = content.Phases(0).Properties.pressure.GetValueOrDefault()
            ContentVaporFraction = betaContent
            StoredLiquidVolume = molesStored * vLiq
            StoredVaporVolume = molesStored * vVap
            StoredLiquidMass = molesStored * content.Phases(1).Properties.massflow.GetValueOrDefault()
            StoredVaporMass = molesStored * content.Phases(2).Properties.massflow.GetValueOrDefault()
            StoredMass = StoredLiquidMass + StoredVaporMass
            StoredLiquidDensity = content.Phases(1).Properties.density.GetValueOrDefault()
            StoredVaporDensity = content.Phases(2).Properties.density.GetValueOrDefault()
            LiquidHeight = HeightOfVolume(SphereDiameter, StoredLiquidVolume)
            ' the area of a spherical cap of height h is 2 pi r h
            WettedArea = Math.PI * SphereDiameter * LiquidHeight
            BottomPressure = ContentPressure + StoredLiquidDensity * Gravity * LiquidHeight

            SyncDynamicGeometry()
            SetDynamicProperty("Liquid Level", LiquidHeight)
            SetDynamicProperty("Operating Pressure", ContentPressure)

            ' the outlets: the vapor drawn at the top, the rest of the inlet as liquid at the bottom
            Dim enthalpyOut = 0.0
            Dim vapOut = GetOutletMaterialStream(0)
            Dim liqOut = GetOutletMaterialStream(1)
            Dim vaporDraw = If(vapOut IsNot Nothing, Math.Max(0.0, VaporOutletFlow), 0.0)
            If vaporDraw > massIn + 1.0E-12 Then Throw New Exception(L10n.T("The vapor drawn from the sphere ({0} kg/s) is larger than what comes in ({1} kg/s).", vaporDraw.ToString("G4"), massIn.ToString("G4")))

            Dim y = names.Select(Function(n) content.Phases(2).Compounds(n).MoleFraction.GetValueOrDefault()).ToArray()
            Dim mwVap = content.Phases(2).Properties.molecularWeight.GetValueOrDefault()
            Dim molesVapOut = If(mwVap > 0.0, vaporDraw / mwVap * 1000.0, 0.0)
            Dim molesLiqOut = names.Select(Function(n, i) molesIn(i) * If(molarIn > 0.0, 1.0, 0.0) - y(i) * molesVapOut).ToArray()
            If molesLiqOut.Any(Function(x) x < -1.0E-9 * Math.Max(1.0, molesTotal)) Then Throw New Exception(L10n.T("The vapor drawn from the sphere takes more of a compound than comes in. Lower the vapor outlet flow."))

            If vapOut IsNot Nothing Then
                WriteOutlet(vapOut, names, y, molesVapOut, T, ContentPressure)
                enthalpyOut += vaporDraw * content.Phases(2).Properties.enthalpy.GetValueOrDefault()
            End If
            If liqOut IsNot Nothing Then
                Dim nLiq = molesLiqOut.Select(Function(x) Math.Max(0.0, x)).Sum()
                Dim xLiq = If(nLiq > 0.0, molesLiqOut.Select(Function(x) Math.Max(0.0, x) / nLiq).ToArray(), z)
                WriteOutlet(liqOut, names, xLiq, nLiq, T, BottomPressure)
                ' the enthalpy of the liquid outlet at its own conditions
                Dim probe As MaterialStream = template.CloneXML
                probe.SetFlowsheet(FlowSheet)
                probe.PropertyPackage = PropertyPackage
                probe.PropertyPackage.CurrentMaterialStream = probe
                probe.SetOverallMolarComposition(xLiq)
                probe.SetMolarFlow(Math.Max(nLiq, 1.0E-9))
                probe.SetTemperature(T)
                probe.SetPressure(BottomPressure)
                probe.SpecType = StreamSpec.Temperature_and_Pressure
                probe.Calculate()
                enthalpyOut += probe.Phases(0).Properties.massflow.GetValueOrDefault() * probe.Phases(0).Properties.enthalpy.GetValueOrDefault() * If(nLiq > 0.0, 1.0, 0.0)
            End If

            ' the heat that keeps the content at the storage temperature, kW
            DeltaQ = If(massIn > 0.0, enthalpyOut - enthalpyIn, 0.0)
            Dim es = GetInletEnergyStream(6)
            If es IsNot Nothing Then
                es.EnergyFlow = DeltaQ
                es.GraphicObject.Calculated = True
            End If

            ' the limits the user gave
            If MaximumFillFraction > 0.0 AndAlso FillFraction > MaximumFillFraction Then
                FlowSheet.ShowMessage(L10n.T("{0}: the fill level ({1} %) is above the maximum fill level ({2} %).", GraphicObject.Tag, (FillFraction * 100).ToString("0.#"), (MaximumFillFraction * 100).ToString("0.#")), IFlowsheet.MessageType.Warning)
            End If
            If ReliefSetPressure > 0.0 AndAlso ContentPressure >= ReliefSetPressure Then
                FlowSheet.ShowMessage(L10n.T("{0}: the pressure of the content ({1} kPa) reaches the set pressure of the relief valve ({2} kPa).", GraphicObject.Tag, (ContentPressure / 1000).ToString("0.#"), (ReliefSetPressure / 1000).ToString("0.#")), IFlowsheet.MessageType.Warning)
            End If
            If DesignPressure > 0.0 AndAlso BottomPressure > DesignPressure Then
                FlowSheet.ShowMessage(L10n.T("{0}: the pressure at the bottom ({1} kPa) is above the design pressure ({2} kPa).", GraphicObject.Tag, (BottomPressure / 1000).ToString("0.#"), (DesignPressure / 1000).ToString("0.#")), IFlowsheet.MessageType.Warning)
            End If
            If DesignTemperature > 0.0 AndAlso T > DesignTemperature Then
                FlowSheet.ShowMessage(L10n.T("{0}: the storage temperature ({1} K) is above the design temperature ({2} K).", GraphicObject.Tag, T.ToString("0.#"), DesignTemperature.ToString("0.#")), IFlowsheet.MessageType.Warning)
            End If

        End Sub

        ''' <summary>The template at <paramref name="T"/> and the molar vapor fraction <paramref name="beta"/>, carrying 1 mol/s.</summary>
        Private Function SaturatedContent(template As MaterialStream, T As Double, beta As Double) As MaterialStream
            Dim st As MaterialStream = template.CloneXML
            st.SetFlowsheet(FlowSheet)
            st.PropertyPackage = PropertyPackage
            st.PropertyPackage.CurrentMaterialStream = st
            st.SetMolarFlow(1.0)
            st.SetTemperature(T)
            st.SpecType = StreamSpec.Temperature_and_VaporFraction
            st.Phases(2).Properties.molarfraction = Math.Min(1.0, Math.Max(0.0, beta))
            st.Calculate()
            Return st
        End Function

        ''' <summary>Writes an outlet with the molar composition <paramref name="x"/> and the molar flow <paramref name="moles"/> (mol/s) at T and P.</summary>
        Private Sub WriteOutlet(oms As MaterialStream, names As List(Of String), x As Double(), moles As Double, T As Double, P As Double)
            oms.Clear()
            oms.Phases(0).Properties.temperature = T
            oms.Phases(0).Properties.pressure = P
            Dim mw = 0.0
            For i = 0 To names.Count - 1
                mw += x(i) * oms.Phases(0).Compounds(names(i)).ConstantProperties.Molar_Weight
            Next
            For i = 0 To names.Count - 1
                Dim comp = oms.Phases(0).Compounds(names(i))
                comp.MoleFraction = x(i)
                comp.MassFraction = If(mw > 0.0, x(i) * comp.ConstantProperties.Molar_Weight / mw, 0.0)
            Next
            oms.Phases(0).Properties.molarflow = moles
            oms.Phases(0).Properties.massflow = moles * mw / 1000.0
            oms.SpecType = StreamSpec.Temperature_and_Pressure
        End Sub

#Region "Properties"

        Private Shared ReadOnly InputNames As String() = {"Sphere Diameter", "Fill Level", "Storage Temperature", "Vapor Outlet Flow",
            "Design Pressure", "Design Temperature", "Relief Set Pressure", "Maximum Fill Level", "Number of Legs", "Bottom Elevation",
            "Fireproofing Rating", "Insulation Thickness"}

        Private Shared ReadOnly ResultNames As String() = {"Pressure", "Bottom Pressure", "Content Temperature", "Content Vapor Fraction",
            "Sphere Volume", "Liquid Volume", "Vapor Volume", "Liquid Mass", "Vapor Mass", "Total Mass", "Liquid Density", "Vapor Density",
            "Liquid Height", "Wetted Area", "Heat Duty"}

        ''' <summary>Returns the property names of the sphere: the inputs, and the results for reading.</summary>
        Public Overrides Function GetProperties(ByVal proptype As Interfaces.Enums.PropertyType) As String()
            Select Case proptype
                Case PropertyType.RW, PropertyType.WR
                    Return InputNames
                Case PropertyType.RO
                    Return ResultNames
                Case Else
                    Return InputNames.Concat(ResultNames).ToArray()
            End Select
        End Function

        ''' <summary>Returns the value of a property in the units of <paramref name="su"/>.</summary>
        Public Overrides Function GetPropertyValue(ByVal prop As String, Optional ByVal su As Interfaces.IUnitsOfMeasure = Nothing) As Object
            If su Is Nothing Then su = New SystemsOfUnits.SI
            Select Case prop
                Case "Sphere Diameter" : Return SystemsOfUnits.Converter.ConvertFromSI(su.distance, SphereDiameter)
                Case "Fill Level" : Return FillFraction * 100.0
                Case "Storage Temperature" : Return SystemsOfUnits.Converter.ConvertFromSI(su.temperature, StorageTemperature)
                Case "Vapor Outlet Flow" : Return SystemsOfUnits.Converter.ConvertFromSI(su.massflow, VaporOutletFlow)
                Case "Design Pressure" : Return SystemsOfUnits.Converter.ConvertFromSI(su.pressure, DesignPressure)
                Case "Design Temperature" : Return SystemsOfUnits.Converter.ConvertFromSI(su.temperature, DesignTemperature)
                Case "Relief Set Pressure" : Return SystemsOfUnits.Converter.ConvertFromSI(su.pressure, ReliefSetPressure)
                Case "Maximum Fill Level" : Return MaximumFillFraction * 100.0
                Case "Number of Legs" : Return CDbl(LegCount)
                Case "Bottom Elevation" : Return SystemsOfUnits.Converter.ConvertFromSI(su.distance, BottomElevation)
                Case "Fireproofing Rating" : Return FireproofingRating
                Case "Insulation Thickness" : Return SystemsOfUnits.Converter.ConvertFromSI(su.distance, InsulationThickness)
                Case "Pressure" : Return SystemsOfUnits.Converter.ConvertFromSI(su.pressure, ContentPressure)
                Case "Bottom Pressure" : Return SystemsOfUnits.Converter.ConvertFromSI(su.pressure, BottomPressure)
                Case "Content Temperature" : Return SystemsOfUnits.Converter.ConvertFromSI(su.temperature, ContentTemperature)
                Case "Content Vapor Fraction" : Return ContentVaporFraction
                Case "Sphere Volume" : Return SystemsOfUnits.Converter.ConvertFromSI(su.volume, SphereVolume)
                Case "Liquid Volume" : Return SystemsOfUnits.Converter.ConvertFromSI(su.volume, StoredLiquidVolume)
                Case "Vapor Volume" : Return SystemsOfUnits.Converter.ConvertFromSI(su.volume, StoredVaporVolume)
                Case "Liquid Mass" : Return SystemsOfUnits.Converter.ConvertFromSI(su.mass, StoredLiquidMass)
                Case "Vapor Mass" : Return SystemsOfUnits.Converter.ConvertFromSI(su.mass, StoredVaporMass)
                Case "Total Mass" : Return SystemsOfUnits.Converter.ConvertFromSI(su.mass, StoredMass)
                Case "Liquid Density" : Return SystemsOfUnits.Converter.ConvertFromSI(su.density, StoredLiquidDensity)
                Case "Vapor Density" : Return SystemsOfUnits.Converter.ConvertFromSI(su.density, StoredVaporDensity)
                Case "Liquid Height" : Return SystemsOfUnits.Converter.ConvertFromSI(su.distance, LiquidHeight)
                Case "Wetted Area" : Return SystemsOfUnits.Converter.ConvertFromSI(su.area, WettedArea)
                Case "Heat Duty" : Return SystemsOfUnits.Converter.ConvertFromSI(su.heatflow, DeltaQ.GetValueOrDefault())
                Case Else : Return Nothing
            End Select
        End Function

        ''' <summary>Sets an input property from a value in the units of <paramref name="su"/>.</summary>
        Public Overrides Function SetPropertyValue(ByVal prop As String, ByVal propval As Object, Optional ByVal su As Interfaces.IUnitsOfMeasure = Nothing) As Boolean
            If su Is Nothing Then su = New SystemsOfUnits.SI
            Select Case prop
                Case "Sphere Diameter" : SphereDiameter = SystemsOfUnits.Converter.ConvertToSI(su.distance, propval)
                Case "Fill Level" : FillFraction = Convert.ToDouble(propval) / 100.0
                Case "Storage Temperature"
                    StorageTemperature = SystemsOfUnits.Converter.ConvertToSI(su.temperature, propval)
                    TemperatureFromInlet = False
                Case "Vapor Outlet Flow" : VaporOutletFlow = SystemsOfUnits.Converter.ConvertToSI(su.massflow, propval)
                Case "Design Pressure" : DesignPressure = SystemsOfUnits.Converter.ConvertToSI(su.pressure, propval)
                Case "Design Temperature" : DesignTemperature = SystemsOfUnits.Converter.ConvertToSI(su.temperature, propval)
                Case "Relief Set Pressure" : ReliefSetPressure = SystemsOfUnits.Converter.ConvertToSI(su.pressure, propval)
                Case "Maximum Fill Level" : MaximumFillFraction = Convert.ToDouble(propval) / 100.0
                Case "Number of Legs" : LegCount = Convert.ToInt32(propval)
                Case "Bottom Elevation" : BottomElevation = SystemsOfUnits.Converter.ConvertToSI(su.distance, propval)
                Case "Fireproofing Rating" : FireproofingRating = Convert.ToDouble(propval)
                Case "Insulation Thickness" : InsulationThickness = SystemsOfUnits.Converter.ConvertToSI(su.distance, propval)
                Case Else : Return False
            End Select
            Return True
        End Function

        ''' <summary>Returns the unit of a property in <paramref name="su"/>.</summary>
        Public Overrides Function GetPropertyUnit(ByVal prop As String, Optional ByVal su As Interfaces.IUnitsOfMeasure = Nothing) As String
            If su Is Nothing Then su = New SystemsOfUnits.SI
            Select Case prop
                Case "Sphere Diameter", "Bottom Elevation", "Insulation Thickness", "Liquid Height" : Return su.distance
                Case "Fill Level", "Maximum Fill Level" : Return "%"
                Case "Storage Temperature", "Design Temperature", "Content Temperature" : Return su.temperature
                Case "Vapor Outlet Flow" : Return su.massflow
                Case "Design Pressure", "Relief Set Pressure", "Pressure", "Bottom Pressure" : Return su.pressure
                Case "Fireproofing Rating" : Return "min"
                Case "Sphere Volume", "Liquid Volume", "Vapor Volume" : Return su.volume
                Case "Liquid Mass", "Vapor Mass", "Total Mass" : Return su.mass
                Case "Liquid Density", "Vapor Density" : Return su.density
                Case "Wetted Area" : Return su.area
                Case "Heat Duty" : Return su.heatflow
                Case Else : Return ""
            End Select
        End Function

        ''' <summary>Returns a description of a property.</summary>
        Public Overrides Function GetPropertyDescription(p As String) As String
            Select Case p
                Case "Sphere Diameter" : Return L10n.T("Inside diameter of the sphere.")
                Case "Fill Level" : Return L10n.T("Liquid as a percentage of the volume of the sphere.")
                Case "Storage Temperature" : Return L10n.T("Temperature of the content. Setting it stops the sphere from taking the temperature of its inlet.")
                Case "Vapor Outlet Flow" : Return L10n.T("Mass flow drawn through the vapor outlet at the top (zero for a closed equalization line).")
                Case "Design Pressure" : Return L10n.T("Design pressure of the sphere (zero when it isn't given).")
                Case "Design Temperature" : Return L10n.T("Design temperature of the sphere (zero when it isn't given).")
                Case "Relief Set Pressure" : Return L10n.T("Set pressure of the relief valve (zero when it isn't given).")
                Case "Maximum Fill Level" : Return L10n.T("Highest fill level allowed, as a percentage of the volume (zero when it isn't given).")
                Case "Number of Legs" : Return L10n.T("Number of support legs (zero lets the 3D model choose it from the diameter).")
                Case "Bottom Elevation" : Return L10n.T("Height of the bottom of the sphere above grade.")
                Case "Fireproofing Rating" : Return L10n.T("Fire rating of the fireproofing on the legs, in minutes (zero when it isn't given).")
                Case "Insulation Thickness" : Return L10n.T("Thickness of the insulation on the shell.")
                Case Else : Return p
            End Select
        End Function

#End Region

        ''' <summary>Returns the icon of the sphere.</summary>
        Public Overrides Function GetIconBitmapBytes() As Byte()
            Return GetBytesFromResource("DWSIM.UnitOperations.storage_sphere.png")
        End Function

        ''' <summary>Returns the display description.</summary>
        Public Overrides Function GetDisplayDescription() As String
            Return L10n.T("Pressurized storage sphere: a liquid stored under its own vapor, such as LPG")
        End Function

        ''' <summary>Returns the display name.</summary>
        Public Overrides Function GetDisplayName() As String
            Return L10n.T("Storage Sphere")
        End Function

        ''' <summary>Generates a plain-text report of the content of the sphere.</summary>
        Public Overrides Function GetReport(su As IUnitsOfMeasure, ci As Globalization.CultureInfo, numberformat As String) As String
            Dim str As New Text.StringBuilder
            str.AppendLine(L10n.T("Storage Sphere: {0}", GraphicObject.Tag))
            str.AppendLine(L10n.T("Property Package: {0}", PropertyPackage.ComponentName))
            str.AppendLine()
            For Each p In InputNames.Concat(ResultNames)
                Dim v = GetPropertyValue(p, su)
                If TypeOf v Is Double Then str.AppendLine("    " & L10n.T("{0}: {1} {2}", p, DirectCast(v, Double).ToString(numberformat, ci), GetPropertyUnit(p, su)))
            Next
            Return str.ToString()
        End Function

        ''' <summary>The sphere isn't offered on the mobile interfaces.</summary>
        Public Overrides ReadOnly Property MobileCompatible As Boolean
            Get
                Return False
            End Get
        End Property

    End Class

End Namespace
