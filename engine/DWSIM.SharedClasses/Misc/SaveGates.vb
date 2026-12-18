Imports System.Xml.Linq
Imports DWSIM.Interfaces
Imports DWSIM.Localization

Partial Public Class Utility

    ''' <summary>
    ''' Flowsheet data (an entry of the flowsheet's ExtraProperties) that only a membership level may write to a
    ''' simulation file. Below that level the tool that owns the data opens and runs, but the data is left out of
    ''' the file when the user saves it.
    ''' </summary>
    Public NotInheritable Class SaveGate
        ''' <summary>The membership level that may save the data.</summary>
        Public Property Level As Integer
        ''' <summary>Returns the name of the tool that owns the data, in the user's language.</summary>
        Public Property Feature As Func(Of String)
        ''' <summary>True for the names of the ExtraProperties entries that belong to the tool.</summary>
        Public Property Matches As Func(Of String, Boolean)
    End Class

    Private Shared ReadOnly _saveGates As New List(Of SaveGate)

    ''' <summary>
    ''' Registers the flowsheet data of a tool that only <paramref name="level"/> may save. Called by the tool
    ''' when it loads.
    ''' </summary>
    Public Shared Sub RegisterSaveGate(level As Integer, feature As Func(Of String), matches As Func(Of String, Boolean))
        If feature Is Nothing OrElse matches Is Nothing Then Return
        SyncLock _saveGates
            _saveGates.Add(New SaveGate With {.Level = level, .Feature = feature, .Matches = matches})
        End SyncLock
    End Sub

    Private Shared ReadOnly _saveChecks As New List(Of Func(Of XDocument, String))

    ''' <summary>
    ''' Registers a check that runs before a simulation file is written. The check returns the reason why the file
    ''' can't be saved at the user's level (a block or a solver above it), or Nothing; a reason stops the save, the same
    ''' way the Plus blocks do.
    ''' </summary>
    Public Shared Sub RegisterSaveCheck(check As Func(Of XDocument, String))
        If check Is Nothing Then Return
        SyncLock _saveChecks
            _saveChecks.Add(check)
        End SyncLock
    End Sub

    ''' <summary>
    ''' Runs the save checks, then removes from a simulation document the flowsheet data of the tools whose level is above the user's, and
    ''' writes a warning to the flowsheet log for each tool. It doesn't do anything in the open edition, where the
    ''' Support layer doesn't give a level. The interfaces call it just before they write a simulation file.
    ''' </summary>
    Public Shared Sub RemoveGatedSaveData(xdoc As XDocument, fs As IFlowsheet)
        If UserAccessLevel Is Nothing OrElse xdoc Is Nothing OrElse xdoc.Root Is Nothing Then Return
        Dim checks As List(Of Func(Of XDocument, String))
        SyncLock _saveChecks
            checks = _saveChecks.ToList()
        End SyncLock
        For Each check In checks
            Dim reason = check.Invoke(xdoc)
            If Not String.IsNullOrEmpty(reason) Then Throw New Exception(reason)
        Next
        Dim level = GetUserAccessLevel()
        Dim gates As List(Of SaveGate)
        SyncLock _saveGates
            gates = _saveGates.Where(Function(g) g.Level > level).ToList()
        End SyncLock
        If gates.Count = 0 Then Return
        Dim props = xdoc.Root.Element("DynamicProperties")
        If props Is Nothing Then Return
        Dim dropped As New List(Of SaveGate)
        For Each p In props.Elements("Property").ToList()
            Dim name = p.Element("Name")?.Value
            If String.IsNullOrEmpty(name) Then Continue For
            Dim gate = gates.FirstOrDefault(Function(g)
                                                Try
                                                    Return g.Matches.Invoke(name)
                                                Catch
                                                    Return False
                                                End Try
                                            End Function)
            If gate Is Nothing Then Continue For
            p.Remove()
            If Not dropped.Contains(gate) Then dropped.Add(gate)
        Next
        If fs Is Nothing Then Return
        For Each gate In dropped
            Dim feature As String
            Try
                feature = gate.Feature.Invoke()
            Catch
                feature = "?"
            End Try
            fs.ShowMessage(L10n.T("The {0} data wasn't saved in the file, because saving it needs the level {1} membership.", feature, gate.Level), IFlowsheet.MessageType.Warning)
        Next
    End Sub

    ''' <summary>
    ''' Shows the notice of a block whose level is above the user's (the block, its level and the owner window). Assigned by
    ''' the Support layer; Nothing in the open edition.
    ''' </summary>
    Public Shared BlockAboveLevelNotice As Action(Of Object, Integer, Object) = Nothing

    ''' <summary>
    ''' True when the user has hidden the notice of a block (the box "Don't show this message again"). Assigned by the
    ''' Support layer; Nothing in the open edition.
    ''' </summary>
    Public Shared BlockNoticeHidden As Func(Of Object, Boolean) = Nothing

    ''' <summary>
    ''' For objects that another window added to the flowsheet (the DWSIM 3D window): when one of them needs a membership
    ''' level above the user's to be saved, and the user hasn't hidden its notice, DWSIM shows the notice in the flowsheet's
    ''' window once the command has answered. Returns True when the notice is coming, so that the other window can point to it.
    ''' </summary>
    Public Shared Function NotifyObjectsAddedLater(objects As IList(Of Object), fs As IFlowsheet) As Boolean
        If UserAccessLevel Is Nothing OrElse BlockAboveLevelNotice Is Nothing OrElse objects Is Nothing OrElse fs Is Nothing Then Return False
        Dim user = GetUserAccessLevel()
        Dim due = False
        For Each o In objects
            If o IsNot Nothing AndAlso GetRequiredAccessLevel(o) > user Then
                Dim hidden = False
                Try
                    hidden = BlockNoticeHidden IsNot Nothing AndAlso BlockNoticeHidden.Invoke(o)
                Catch
                End Try
                If Not hidden Then due = True
                Exit For
            End If
        Next
        If Not due Then Return False
        Threading.Tasks.Task.Run(Sub()
                                     Try
                                         fs.RunCodeOnUIThread(Sub() NotifyObjectsAdded(objects, fs))
                                     Catch
                                     End Try
                                 End Sub)
        Return True
    End Function

    ''' <summary>
    ''' Called by the interfaces after the user adds objects to the flowsheet from the palette: tells the user, once, when one
    ''' of them needs a membership level above the user's to be saved.
    ''' </summary>
    Public Shared Sub NotifyObjectsAdded(objects As IEnumerable(Of Object), owner As Object)
        If UserAccessLevel Is Nothing OrElse BlockAboveLevelNotice Is Nothing OrElse objects Is Nothing Then Return
        Dim user = GetUserAccessLevel()
        For Each o In objects
            Dim level = GetRequiredAccessLevel(o)
            If level > user Then
                Try
                    BlockAboveLevelNotice.Invoke(o, level, owner)
                Catch
                End Try
                Return
            End If
        Next
    End Sub

End Class
