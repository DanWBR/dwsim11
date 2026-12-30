Imports DWSIM.Drawing.SkiaSharp.GraphicObjects
Imports DWSIM.Interfaces.Enums.GraphicObjects
Imports DWSIM.DrawingTools.Point

Namespace GraphicObjects.Shapes

    ''' <summary>
    ''' Graphic object of the pressurized storage sphere: a sphere on legs with cross bracing. It keeps the connectors of
    ''' the two-phase vessel, whose model the sphere derives from (six inlets and the heat inlet; the vapor outlet at the
    ''' top, the liquid outlet at the bottom, a second liquid outlet, the relief valve at the top and the heat outlet), and
    ''' places them on the sphere.
    ''' </summary>
    Public Class StorageSphereGraphic

        Inherits VesselGraphic

        Private Sub Retype()
            Me.ObjectType = ObjectType.StorageSphere
            Me.Description = "Storage Sphere"
            EmbeddedResourceIconName = "storage_sphere.png"
            EmbeddedResourcePhotoName = ""
        End Sub

        Public Sub New()
            MyBase.New()
            Retype()
        End Sub

        Public Sub New(ByVal graphicPosition As SKPoint)
            MyBase.New(graphicPosition)
            Retype()
        End Sub

        Public Sub New(ByVal posX As Integer, ByVal posY As Integer)
            MyBase.New(posX, posY)
            Retype()
        End Sub

        Public Sub New(ByVal graphicPosition As SKPoint, ByVal graphicSize As SKSize)
            MyBase.New(graphicPosition, graphicSize)
            Retype()
        End Sub

        Public Sub New(ByVal posX As Integer, ByVal posY As Integer, ByVal graphicSize As SKSize)
            MyBase.New(posX, posY, graphicSize)
            Retype()
        End Sub

        Public Sub New(ByVal posX As Integer, ByVal posY As Integer, ByVal width As Integer, ByVal height As Integer)
            MyBase.New(posX, posY, width, height)
            Retype()
        End Sub

        ''' <summary>The centre and the radius of the sphere in the shape.</summary>
        Private Sub Geometry(ByRef cx As Single, ByRef cy As Single, ByRef r As Single)
            r = CSng(Math.Min(0.42 * Width, 0.36 * Height))
            cx = CSng(X + 0.5 * Width)
            cy = CSng(Y + 0.04 * Height + r)
        End Sub

        ''' <summary>The connectors of the vessel, placed on the sphere.</summary>
        Public Overrides Sub CreateConnectors(InCount As Integer, OutCount As Integer)

            MyBase.CreateConnectors(InCount, OutCount)
            If DrawMode = 2 Then Exit Sub

            Dim cx, cy, r As Single
            Geometry(cx, cy, r)

            For i = 0 To Math.Min(5, InputConnectors.Count - 1)
                Dim a = (-35.0 + 14.0 * i) * Math.PI / 180.0
                InputConnectors(i).Position = New Point(cx - r * Math.Cos(a), cy + r * Math.Sin(a))
                InputConnectors(i).Direction = ConDir.Right
            Next
            If InputConnectors.Count > 6 Then
                InputConnectors(6).Position = New Point(X + 0.2 * Width, Y + Height)
                InputConnectors(6).Direction = ConDir.Up
            End If

            If OutputConnectors.Count > 4 Then
                OutputConnectors(0).Position = New Point(cx, cy - r)
                OutputConnectors(0).Direction = ConDir.Up
                OutputConnectors(1).Position = New Point(cx, cy + r)
                OutputConnectors(1).Direction = ConDir.Down
                OutputConnectors(2).Position = New Point(cx + 0.35 * r, cy + r * Math.Sqrt(1 - 0.35 ^ 2))
                OutputConnectors(2).Direction = ConDir.Down
                OutputConnectors(3).Position = New Point(cx + 0.45 * r, cy - r * Math.Sqrt(1 - 0.45 ^ 2))
                OutputConnectors(3).Direction = ConDir.Up
                OutputConnectors(4).Position = New Point(cx + r, cy)
                OutputConnectors(4).Direction = ConDir.Right
                OutputConnectors(1).ConnectorName = "Liquid Outlet"
                OutputConnectors(2).ConnectorName = "Second Liquid Outlet"
            End If

        End Sub

        ''' <summary>Draws the sphere on its legs; the photo mode keeps the drawing of the vessel.</summary>
        Protected Overrides Sub DrawBody(canvas As SKCanvas)

            If DrawMode = 2 Then
                MyBase.DrawBody(canvas)
                Exit Sub
            End If

            Dim cx, cy, r As Single
            Geometry(cx, cy, r)

            Dim color = If(DrawMode = 1, SKColors.Black, LineColor)

            Using pen As New SKPaint()
                With pen
                    .Color = color
                    .StrokeWidth = LineWidth
                    .IsStroke = True
                    .IsAntialias = GlobalSettings.Settings.DrawingAntiAlias
                End With

                ' four legs from the equator to the ground, and the cross bracing between them
                Dim ground = CSng(Y + Height)
                Dim legs = {-0.95F, -0.35F, 0.35F, 0.95F}
                For Each f In legs
                    Dim lx = cx + f * r
                    Dim top = cy + r * CSng(Math.Sqrt(Math.Max(0.0, 1 - f * f))) * If(Math.Abs(f) > 0.9F, 0.0F, 1.0F)
                    canvas.DrawLine(lx, If(Math.Abs(f) > 0.9F, cy, top), lx, ground, pen)
                Next
                Dim braceTop = cy + 0.95F * r
                For k = 0 To legs.Length - 2
                    Dim xa = cx + legs(k) * r, xb = cx + legs(k + 1) * r
                    canvas.DrawLine(xa, braceTop, xb, ground, pen)
                    canvas.DrawLine(xb, braceTop, xa, ground, pen)
                Next

                If DrawMode = 0 Then
                    Using fill As New SKPaint()
                        With fill
                            .Color = LineColor.WithAlpha(50)
                            .IsStroke = False
                            .IsAntialias = GlobalSettings.Settings.DrawingAntiAlias
                        End With
                        canvas.DrawCircle(cx, cy, r, fill)
                    End Using
                End If
                canvas.DrawCircle(cx, cy, r, pen)

                ' the equator
                Using thin As New SKPaint()
                    With thin
                        .Color = color.WithAlpha(120)
                        .StrokeWidth = Math.Max(1.0F, LineWidth / 2)
                        .IsStroke = True
                        .IsAntialias = GlobalSettings.Settings.DrawingAntiAlias
                    End With
                    canvas.DrawOval(New SKRect(cx - r, cy - 0.18F * r, cx + r, cy + 0.18F * r), thin)
                End Using
            End Using

        End Sub

    End Class

End Namespace
