'    DWSIM Dynamics Library
'    Copyright 2020 Daniel Wagner O. de Medeiros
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

Imports DWSIM.Interfaces
Imports OxyPlot
Imports OxyPlot.Annotations
Imports OxyPlot.Axes
Imports OxyPlot.Series

''' <summary>
''' The layout of a chart of monitored variables, for the chart object of the flowsheet and for the live
''' view of the integrator: a stack of panes, one for each unit, that share the time axis.
''' </summary>
Public Class MonitoredVariablePanes

    ''' <summary>The part of the height that stays empty between two panes.</summary>
    Private Const Gap As Double = 0.025

    ''' <summary>With more variables than this, the legend is a list at the right side.</summary>
    Private Const MaximumLegendAtBottom As Integer = 4

    ''' <summary>
    ''' Adds one value axis for each pane to the model. The variables of the same unit share a pane, unless
    ''' they have different axis limits. The variables without a unit are split between those that stay
    ''' within 0 and 1 (fractions) and the others (such as valve openings in %).
    ''' </summary>
    ''' <param name="values">The values that each variable has so far, in the order of the variables.</param>
    ''' <returns>The key of the axis of each variable, in the order of the variables.</returns>
    Public Shared Function AddAxes(model As PlotModel, variables As IList(Of IDynamicsMonitoredVariable),
                                   values As IList(Of List(Of Double)), fontsize As Double) As List(Of String)

        Dim groups = Enumerable.Range(0, variables.Count).
            GroupBy(Function(i) PaneOf(variables(i), values(i))).ToList()

        Dim keys(variables.Count - 1) As String
        Dim height = 1.0 / Math.Max(groups.Count, 1)

        For p = 0 To groups.Count - 1

            Dim members = groups(p).ToList()
            Dim first = variables(members(0))
            Dim units = If(first.PropertyUnits, "").Trim()

            ' the first pane is at the top, and the positions count from the bottom
            Dim axis As New LinearAxis() With {
                .MajorGridlineStyle = LineStyle.Dash,
                .MinorGridlineStyle = LineStyle.None,
                .Position = AxisPosition.Left,
                .FontSize = fontsize,
                .Key = first.ID,
                .AxislineStyle = LineStyle.Solid,
                .StartPosition = 1.0 - (p + 1) * height + If(p < groups.Count - 1, Gap, 0.0),
                .EndPosition = 1.0 - p * height,
                .IntervalLength = If(groups.Count > 2, 1.5 * fontsize, 60.0)
            }

            If members.Count = 1 AndAlso groups.Count <= 2 Then
                axis.Title = first.Description + If(units <> "", " (" + units + ")", "")
            Else
                axis.Title = If(units <> "", units, "-")
            End If

            If HasLimits(first) Then
                axis.Minimum = first.MinimumChartAxisValue
                axis.Maximum = first.MaximumChartAxisValue
            End If

            If groups.Count > 2 Then axis.MinorTickSize = 0.0

            model.Axes.Add(axis)

            ' a light band behind every second pane shows where a pane ends
            If p Mod 2 = 1 Then
                model.Annotations.Add(New RectangleAnnotation() With {
                    .YAxisKey = axis.Key,
                    .Fill = OxyColor.FromAColor(28, OxyColors.Gray),
                    .Layer = AnnotationLayer.BelowAxes
                })
            End If

            For Each i In members
                keys(i) = first.ID
            Next

        Next

        If variables.Count > MaximumLegendAtBottom Then
            model.LegendOrientation = LegendOrientation.Vertical
            model.LegendPosition = LegendPosition.RightTop
            model.LegendFontSize = Math.Min(model.LegendFontSize, 10.0)
        End If

        Return keys.ToList()

    End Function

    ''' <summary>Gives the series a line style of their own once the colors of the model repeat.</summary>
    Public Shared Sub SetLineStyles(model As PlotModel)

        Dim styles = {LineStyle.Solid, LineStyle.Dash, LineStyle.Dot, LineStyle.DashDot}
        Dim i = 0
        For Each s In model.Series.OfType(Of LineSeries)()
            s.LineStyle = styles((i \ model.DefaultColors.Count) Mod styles.Length)
            i += 1
        Next

    End Sub

    ''' <summary>The number that the integrator stored for a variable, or NaN if it isn't a number.</summary>
    Public Shared Function ValueOf(v As IDynamicsMonitoredVariable) As Double
        Dim y As Double
        If Double.TryParse(v.PropertyValue, Globalization.NumberStyles.Any, Globalization.CultureInfo.InvariantCulture, y) Then Return y
        Return Double.NaN
    End Function

    Private Shared Function PaneOf(v As IDynamicsMonitoredVariable, values As List(Of Double)) As String

        Dim units = If(v.PropertyUnits, "").Trim()

        If HasLimits(v) Then
            Return String.Format(Globalization.CultureInfo.InvariantCulture, "{0}|{1:R}|{2:R}",
                                 units, v.MinimumChartAxisValue, v.MaximumChartAxisValue)
        End If

        If units = "" AndAlso values.Any(Function(y) Math.Abs(y) > 1.0) Then Return "|other"

        Return units

    End Function

    Private Shared Function HasLimits(v As IDynamicsMonitoredVariable) As Boolean
        Return v.MinimumChartAxisValue <> 0.0 Or v.MaximumChartAxisValue <> 0.0
    End Function

End Class
