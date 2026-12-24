Imports System.Linq
Imports DWSIM.Interfaces
Imports DWSIM.Interfaces.Enums.GraphicObjects

''' <summary>
''' Connects an object that was just added to the flowsheet: a block to the streams around it and to new streams on the
''' ports that stay free, and a stream to the blocks beside it. The ports, their kinds and their places come from the
''' connectors of the block, so a new block works without an entry here. A port that the block doesn't need to calculate
''' has "(Optional)" in its name and doesn't get a new stream.
''' </summary>
Public Class AutoConnector

    ''' <summary>How far from the block or the stream the smart mode looks for something to connect, in flowsheet units.</summary>
    Private Const Reach As Integer = 250

    ''' <summary>Gap between the block and the new streams, and the smallest distance between two of them.</summary>
    Private Const Gap As Integer = 60, Spacing As Integer = 40

    Private Const StreamSize As Integer = 20

    ''' <summary>Numbered ports of a kind (the inlets of a mixer): how many get a stream, and how many the streams nearby can fill.</summary>
    Private Const NumberedPorts As Integer = 2, NumberedPortsNearby As Integer = 3

    ''' <summary>A block with more numbered ports than this one is a container, like the pipe network: only its first ports get a stream.</summary>
    Private Const LargestNumberedGroup As Integer = 6

    Private Class Port
        Public Point As IConnectionPoint
        Public Index As Integer
        Public IsInlet, IsEnergy As Boolean
        ''' <summary>False for the ports that only a stream nearby takes: the optional ones and the rest of a numbered group.</summary>
        Public Main As Boolean = True
        Public X, Y As Double
    End Class

    Private ReadOnly fs As IFlowsheet
    Private ReadOnly addStream As Func(Of ObjectType, Integer, Integer, String)
    Private ReadOnly deleteObject As Action(Of String)

    Private Sub New(flowsheet As IFlowsheet, add As Func(Of ObjectType, Integer, Integer, String), delete As Action(Of String))
        fs = flowsheet
        addStream = add
        deleteObject = delete
    End Sub

    ''' <summary>Connects <paramref name="obj"/>, which the user just added.</summary>
    ''' <param name="smart">True to take the streams and the blocks nearby first; False to put a new stream on each main port of a block.</param>
    ''' <param name="add">Adds a stream of a type at x and y without connecting it, and returns its name.</param>
    ''' <param name="delete">Deletes the object with a name, without asking.</param>
    Public Shared Sub Connect(flowsheet As IFlowsheet, obj As ISimulationObject, smart As Boolean,
                              add As Func(Of ObjectType, Integer, Integer, String), delete As Action(Of String))
        Dim c As New AutoConnector(flowsheet, add, delete)
        If IsStream(obj.GraphicObject) Then
            If smart Then c.ConnectStream(obj.GraphicObject)
        Else
            c.ConnectBlock(obj.GraphicObject, smart)
        End If
    End Sub

#Region "    Ports"

    Private Shared Function IsStream(g As IGraphicObject) As Boolean
        Return g.ObjectType = ObjectType.MaterialStream OrElse g.ObjectType = ObjectType.EnergyStream
    End Function

    ''' <summary>The free ports of a block that can take a stream, the main ones first.</summary>
    Private Shared Function FreePorts(g As IGraphicObject) As List(Of Port)

        Dim ports As New List(Of Port)
        For i = 0 To g.InputConnectors.Count - 1
            ports.Add(NewPort(g.InputConnectors(i), i, True, g.InputConnectors(i).Type = ConType.ConEn))
        Next
        For i = 0 To g.OutputConnectors.Count - 1
            ports.Add(NewPort(g.OutputConnectors(i), i, False, g.OutputConnectors(i).Type = ConType.ConEn))
        Next
        ' the energy connector of its own that some blocks have beside the list of outlets
        Dim ec = g.EnergyConnector
        If ec IsNot Nothing AndAlso ec.Active AndAlso Not String.IsNullOrWhiteSpace(ec.ConnectorName) AndAlso
            g.ObjectType <> ObjectType.Filter Then ports.Add(NewPort(ec, 0, False, True))

        Dim column = False
        Select Case g.ObjectType
            Case ObjectType.DistillationColumn, ObjectType.AbsorptionColumn, ObjectType.RefluxedAbsorber, ObjectType.ReboiledAbsorber
                ' the feeds and the two products; the other feeds and the side draws belong to stages that the user picks
                column = True
                Dim feeds = If(g.ObjectType = ObjectType.AbsorptionColumn, 2, 1)
                ports.RemoveAll(Function(p) Not p.IsEnergy AndAlso p.Index >= If(p.IsInlet, feeds, 2))
            Case ObjectType.Vessel
                ports.RemoveAll(Function(p) p.IsEnergy OrElse (Not p.IsInlet AndAlso p.Index > 1))
                For Each p In ports.Where(Function(x) x.IsInlet AndAlso x.Index > 0)
                    p.Main = False
                Next
            Case ObjectType.RCT_Conversion
                ports.RemoveAll(Function(p) p.IsInlet AndAlso p.IsEnergy)
            Case ObjectType.CustomUO, ObjectType.ExcelUO, ObjectType.FlowsheetUO, ObjectType.CapeOpenUO
                KeepFirstPorts(ports)
        End Select

        For Each p In ports
            If IsOptional(p) OrElse NameHas(p, "(Secondary)") Then p.Main = False
        Next

        If Not column AndAlso g.ObjectType <> ObjectType.Vessel Then
            Dim groups = ports.GroupBy(Function(p) (p.IsInlet, p.IsEnergy, NameWithoutNumbers(p.Point.ConnectorName))).
                               Where(Function(x) x.Count() > 2).ToList()
            If groups.Any(Function(x) x.Count() > LargestNumberedGroup) Then
                KeepFirstPorts(ports)
            Else
                For Each group In groups
                    For Each p In group.Skip(NumberedPorts)
                        p.Main = False
                    Next
                Next
            End If
        End If

        Return ports.Where(Function(p) Not p.Point.IsAttached).OrderBy(Function(p) If(p.Main, 0, 1)).ToList()

    End Function

    Private Shared Function NewPort(c As IConnectionPoint, index As Integer, inlet As Boolean, energy As Boolean) As Port
        Dim p As New Port With {.Point = c, .Index = index, .IsInlet = inlet, .IsEnergy = energy}
        If c.Position IsNot Nothing Then
            p.X = c.Position.X
            p.Y = c.Position.Y
        End If
        Return p
    End Function

    ''' <summary>Leaves the first material inlet and the first material outlet as the main ports.</summary>
    Private Shared Sub KeepFirstPorts(ports As List(Of Port))
        For Each p In ports
            p.Main = Not p.IsEnergy AndAlso p Is ports.FirstOrDefault(Function(x) x.IsInlet = p.IsInlet AndAlso Not x.IsEnergy)
        Next
    End Sub

    Private Shared Function IsOptional(p As Port) As Boolean
        Return NameHas(p, "(Optional)")
    End Function

    Private Shared Function NameHas(p As Port, text As String) As Boolean
        Return p.Point.ConnectorName IsNot Nothing AndAlso p.Point.ConnectorName.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0
    End Function

    Private Shared Function NameWithoutNumbers(name As String) As String
        Return New String(If(name, "").Where(Function(c) Not Char.IsDigit(c) AndAlso c <> "#"c).ToArray()).Trim()
    End Function

#End Region

#Region "    A new block"

    Private Sub ConnectBlock(g As IGraphicObject, smart As Boolean)

        g.PositionConnectors()

        If smart Then
            For Each energy In {False, True}
                For Each inlet In {True, False}
                    TakeStreamsNearby(g, inlet, energy)
                Next
            Next
        End If

        Dim left As New List(Of Port), right As New List(Of Port)
        For Each p In FreePorts(g).Where(Function(x) x.Main)
            If OnLeft(g, p) Then left.Add(p) Else right.Add(p)
        Next
        AddStreams(g, left, True)
        AddStreams(g, right, False)

    End Sub

    ''' <summary>
    ''' The side of the block where the stream of a port goes: inlets on the left and outlets on the right, except for an
    ''' energy port that sits on the other side of the block, like the reboiler of a column.
    ''' </summary>
    Private Shared Function OnLeft(g As IGraphicObject, p As Port) As Boolean
        If p.IsEnergy Then
            If p.X > g.X + 0.75 * g.Width Then Return False
            If p.X < g.X + 0.25 * g.Width Then Return True
        End If
        Return p.IsInlet
    End Function

    Private Sub TakeStreamsNearby(g As IGraphicObject, inlet As Boolean, energy As Boolean)

        Dim ports = FreePorts(g).Where(Function(p) p.IsInlet = inlet AndAlso p.IsEnergy = energy).ToList()
        Dim streams = fs.SimulationObjects.Values.Select(Function(o) o.GraphicObject).
            Where(Function(s) s IsNot Nothing AndAlso s.ObjectType = If(energy, ObjectType.EnergyStream, ObjectType.MaterialStream)).
            Where(Function(s) Not FreeEnd(s, inlet).IsAttached AndAlso Not Touches(s, g) AndAlso Near(s, g)).
            OrderBy(Function(s) Math.Abs(CenterX(s) - CenterX(g)) + Math.Abs(CenterY(s) - CenterY(g))).ToList()
        If Not energy Then streams = streams.Where(Function(s) CenterX(s) < CenterX(g) = inlet).ToList()

        ' the extra ports take streams only up to the limit of a numbered group
        Dim main = ports.Where(Function(p) p.Main).ToList()
        Dim extra = ports.Where(Function(p) Not p.Main AndAlso Not IsOptional(p) AndAlso g.ObjectType <> ObjectType.Vessel).
            Take(If(main.Count >= NumberedPorts, NumberedPortsNearby - main.Count, 0)).ToList()
        ports = main.Concat(extra).ToList()

        If inlet AndAlso Not energy Then
            ' the closest streams go to the first inlets, from top to bottom, so that the lines don't cross
            streams = streams.Take(ports.Count).OrderBy(Function(s) CenterY(s)).ToList()
            ports = ports.Take(streams.Count).OrderBy(Function(p) p.Y).ToList()
            For i = 0 To streams.Count - 1
                Join(g, ports(i), streams(i))
            Next
        Else
            Dim pairs = (From p In ports From s In streams
                         Where Not energy OrElse CenterX(s) < CenterX(g) = OnLeft(g, p)
                         Order By Distance(p, s), p.Index Select p, s).ToList()
            Dim used As New HashSet(Of Object)
            For Each pair In pairs
                If used.Contains(pair.p) OrElse used.Contains(pair.s) Then Continue For
                used.Add(pair.p)
                used.Add(pair.s)
                Join(g, pair.p, pair.s)
            Next
        End If

    End Sub

    ''' <summary>Puts a new stream on each port of one side of the block, level with the port and clear of the other objects.</summary>
    Private Sub AddStreams(g As IGraphicObject, ports As List(Of Port), left As Boolean)

        If ports.Count = 0 Then Return
        ports = ports.OrderBy(Function(p) p.Y).ToList()

        Dim y(ports.Count - 1) As Double
        For i = 0 To ports.Count - 1
            y(i) = ports(i).Y - StreamSize / 2
            If i > 0 Then y(i) = Math.Max(y(i), y(i - 1) + Spacing)
        Next
        Dim shift = Enumerable.Range(0, ports.Count).Average(Function(i) y(i) - (ports(i).Y - StreamSize / 2))
        For i = 0 To ports.Count - 1
            y(i) -= shift
        Next

        Dim x = If(left, g.X - Gap, g.X + g.Width + Gap)
        Dim others = fs.SimulationObjects.Values.Select(Function(o) o.GraphicObject).Where(Function(o) o IsNot Nothing AndAlso o IsNot g).ToList()
        For attempt = 1 To 5
            Dim column = x
            If Not y.Any(Function(yi) others.Any(Function(o) column < o.X + o.Width + 10 AndAlso o.X < column + StreamSize + 10 AndAlso
                                                    yi < o.Y + o.Height + 15 AndAlso o.Y < yi + StreamSize + 15)) Then Exit For
            x += If(left, -Spacing, Spacing)
        Next

        For i = 0 To ports.Count - 1
            Dim name = addStream(If(ports(i).IsEnergy, ObjectType.EnergyStream, ObjectType.MaterialStream), CInt(x), CInt(y(i)))
            If Not Join(g, ports(i), fs.SimulationObjects(name).GraphicObject) Then deleteObject(name)
        Next

    End Sub

#End Region

#Region "    A new stream"

    ''' <summary>Connects a stream to the outlet of the closest block on its left and to the inlet of the closest block on its right.</summary>
    Private Sub ConnectStream(s As IGraphicObject)

        s.PositionConnectors()
        Dim energy = s.ObjectType = ObjectType.EnergyStream

        For Each inlet In {False, True}
            If FreeEnd(s, inlet).IsAttached Then Continue For
            Dim wanted = inlet
            Dim blocks = fs.SimulationObjects.Values.Select(Function(o) o.GraphicObject).
                Where(Function(g) g IsNot Nothing AndAlso Not IsStream(g) AndAlso Not Touches(s, g) AndAlso Near(s, g)).
                Where(Function(g) CenterX(g) > CenterX(s) = wanted).
                OrderBy(Function(g) Math.Abs(CenterX(s) - CenterX(g)) + Math.Abs(CenterY(s) - CenterY(g))).ToList()
            For Each g In blocks
                g.PositionConnectors()
                Dim port = FreePorts(g).Where(Function(p) p.IsInlet = wanted AndAlso p.IsEnergy = energy).
                    OrderBy(Function(p) If(p.Main, 0, 1)).ThenBy(Function(p) If(wanted, p.Index, Distance(p, s))).FirstOrDefault()
                If port IsNot Nothing AndAlso Join(g, port, s) Then Exit For
            Next
        Next

    End Sub

#End Region

#Region "    Shared steps"

    ''' <summary>The connector of a stream that goes to an inlet of a block (its outlet) or to an outlet of a block (its inlet).</summary>
    Private Shared Function FreeEnd(s As IGraphicObject, inlet As Boolean) As IConnectionPoint
        Return If(inlet, s.OutputConnectors(0), s.InputConnectors(0))
    End Function

    ''' <summary>True when the stream is already connected to the block, on either end.</summary>
    Private Shared Function Touches(s As IGraphicObject, g As IGraphicObject) As Boolean
        Dim from = s.InputConnectors(0), goes = s.OutputConnectors(0)
        Return (from.IsAttached AndAlso from.AttachedConnector.AttachedFrom Is g) OrElse
            (goes.IsAttached AndAlso goes.AttachedConnector.AttachedTo Is g)
    End Function

    Private Shared Function Near(s As IGraphicObject, g As IGraphicObject) As Boolean
        Return CenterX(s) > g.X - Reach AndAlso CenterX(s) < g.X + g.Width + Reach AndAlso
            CenterY(s) > g.Y - Reach AndAlso CenterY(s) < g.Y + g.Height + Reach
    End Function

    Private Shared Function CenterX(g As IGraphicObject) As Double
        Return g.X + g.Width / 2
    End Function

    Private Shared Function CenterY(g As IGraphicObject) As Double
        Return g.Y + g.Height / 2
    End Function

    Private Shared Function Distance(p As Port, s As IGraphicObject) As Double
        Return Math.Abs(p.X - CenterX(s)) + Math.Abs(p.Y - CenterY(s))
    End Function

    ''' <summary>Connects a stream to a port. Returns False when the flowsheet refuses the connection.</summary>
    Private Function Join(g As IGraphicObject, p As Port, s As IGraphicObject) As Boolean
        Try
            If p.IsInlet Then fs.ConnectObjects(s, g, 0, p.Index) Else fs.ConnectObjects(g, s, p.Index, 0)
        Catch ex As Exception
        End Try
        Return p.Point.IsAttached
    End Function

#End Region

End Class
