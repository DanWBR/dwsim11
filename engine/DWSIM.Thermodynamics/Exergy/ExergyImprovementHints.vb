'    Exergy Analysis: sources of irreversibility and ways to reduce them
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

Imports DWSIM.Interfaces.Enums.GraphicObjects
Imports DWSIM.Localization

Namespace Exergy

    ''' <summary>
    ''' The usual sources of irreversibility of each kind of unit operation and the usual ways to
    ''' reduce them, from Table 3 of Ghannadzadeh et al., "General methodology for exergy balance in
    ''' ProSimPlus process simulator", Energy 44 (2012) 38-59, which collects them from Kotas,
    ''' Szargut et al. and other sources.
    ''' </summary>
    Public Class ExergyImprovementHints

        ''' <summary>Pairs of (source of irreversibility, way to reduce it) for a kind of unit; empty
        ''' when the table doesn't cover it.</summary>
        Public Shared Function [For](type As ObjectType) As List(Of Tuple(Of String, String))

            Dim h As New List(Of Tuple(Of String, String))
            Dim Add = Sub(source As String, way As String) h.Add(Tuple.Create(source, way))

            Select Case type
                Case ObjectType.RCT_Conversion, ObjectType.RCT_Equilibrium, ObjectType.RCT_Gibbs, ObjectType.RCT_CSTR,
                     ObjectType.RCT_PFR, ObjectType.RCT_GibbsReaktoro, ObjectType.RCT_Polymerization
                    Add(L10n.T("Low conversion"), L10n.T("Recycle the feed that didn't convert."))
                    Add(L10n.T("Exothermic reaction"), L10n.T("Raise the temperature."))
                    Add(L10n.T("Endothermic reaction"), L10n.T("Reduce the temperature."))
                    Add(L10n.T("Temperature difference between the cold feed and the hot reaction medium"), L10n.T("Preheat the feed."))
                    Add(L10n.T("Concentration gradients"), L10n.T("Increase the number of reaction stages as much as possible."))
                    Add(L10n.T("Mixing of streams"), L10n.T("Mix as uniformly as possible."))
                Case ObjectType.DistillationColumn, ObjectType.AbsorptionColumn, ObjectType.RefluxedAbsorber,
                     ObjectType.ReboiledAbsorber, ObjectType.ShortcutColumn
                    Add(L10n.T("Concentration gradients"), L10n.T("Use an intermediate reboiler, and partition the driving force equally."))
                    Add(L10n.T("Improper separation sequence"), L10n.T("Optimize the distillation sequence."))
                    Add(L10n.T("Pressure drop and mechanical friction"), L10n.T("Optimize the hydraulics of the column."))
                    Add(L10n.T("Mass transfer between bubbles and liquid on the tray"), L10n.T("Optimize the hydraulics of the column."))
                    Add(L10n.T("Thermal gradients"), L10n.T("Introduce the feed on the proper tray, or split the feed."))
                Case ObjectType.HeatExchanger, ObjectType.Heater
                    Add(L10n.T("Temperature difference"), L10n.T("Use as low a driving force as possible."))
                    Add(L10n.T("Non-uniform gradient"), L10n.T("Use a uniform gradient."))
                    Add(L10n.T("Pressure drop"), L10n.T("Reduce the number of baffles."))
                Case ObjectType.Cooler, ObjectType.AirCooler2, ObjectType.HeaterCooler
                    Add(L10n.T("Low heat transfer"), L10n.T("Optimize the flow velocity."))
                    Add(L10n.T("Refrigeration"), L10n.T("Minimize the use of sub-ambient systems, and replace them with cooling water."))
                    Add(L10n.T("Thermal difference"), L10n.T("Use a level as high as possible."))
                    Add(L10n.T("Use of external utilities"), L10n.T("Maximize the generation of process steam."))
                Case ObjectType.Valve
                    Add(L10n.T("Pressure drop"), L10n.T("Replace the valve with a steam turbine, when the temperature is above the ambient one."))
                Case ObjectType.Compressor
                    Add(L10n.T("Hot inlet streams"), L10n.T("Lower the temperature of the inlet streams, or between the stages with an intercooler."))
                Case ObjectType.Expander
                    Add(L10n.T("Low temperature of the steam"), L10n.T("Use an inter-heater (super-heater) between the stages."))
                Case ObjectType.Pump
                    Add(L10n.T("Hydraulic friction"), L10n.T("Optimize the hydraulics of the system."))
                Case ObjectType.Mixer
                    Add(L10n.T("Temperature difference"), L10n.T("Mix at the same temperature."))
                    Add(L10n.T("Pressure difference"), L10n.T("Mix at the same pressure."))
                    Add(L10n.T("Composition difference"), L10n.T("Mix streams of compositions as close as possible."))
            End Select

            Return h

        End Function

    End Class

End Namespace
