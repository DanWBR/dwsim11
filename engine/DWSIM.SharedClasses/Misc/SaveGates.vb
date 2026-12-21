Imports System.Xml.Linq
Imports DWSIM.Interfaces
Imports DWSIM.Localization

''' <summary>What <see cref="Utility.HandleSaveAboveLevel"/> did with a save.</summary>
Public Enum SaveAboveLevelResult
    ''' <summary>The user has the level that the simulation needs, or validated a key of that level in the window: the interface saves it as usual.</summary>
    NotNeeded
    ''' <summary>DWSIM saved a protected copy of the simulation; the interface doesn't save it.</summary>
    ProtectedCopySaved
    ''' <summary>The user closed the window without a protected copy: the simulation isn't saved.</summary>
    NotSaved
End Enum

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

    ''' <summary>
    ''' The membership level that saving <paramref name="fs"/> needs: the highest level that one of its blocks or property
    ''' packages declares, or 0 when anyone can save it. <paramref name="names"/>, when given, gets the blocks and property
    ''' packages whose level is above <paramref name="userLevel"/>.
    ''' </summary>
    Public Shared Function LevelToSave(fs As IFlowsheet, userLevel As Integer, Optional names As List(Of String) = Nothing) As Integer
        If fs Is Nothing Then Return 0
        Dim level = 0
        For Each o In fs.SimulationObjects.Values.ToList()
            Dim l = GetRequiredAccessLevel(o)
            level = Math.Max(level, l)
            If l > userLevel AndAlso names IsNot Nothing Then
                Dim tag = If(o.GraphicObject?.Tag, o.Name)
                Dim kind = ""
                Try
                    kind = o.GetDisplayName()
                Catch
                End Try
                names.Add(If(String.IsNullOrEmpty(kind), tag, tag & " (" & kind & ")"))
            End If
        Next
        For Each pp In fs.PropertyPackages.Values.ToList()
            Dim l = GetRequiredAccessLevel(pp)
            level = Math.Max(level, l)
            If l > userLevel AndAlso names IsNot Nothing Then names.Add(pp.Tag)
        Next
        Dim checks As List(Of Func(Of IFlowsheet, IList(Of String), Integer))
        SyncLock _saveLevels
            checks = _saveLevels.ToList()
        End SyncLock
        For Each check In checks
            Dim found As New List(Of String)
            Dim l = 0
            Try
                l = check.Invoke(fs, found)
            Catch
            End Try
            level = Math.Max(level, l)
            If l > userLevel AndAlso names IsNot Nothing Then names.AddRange(found)
        Next
        Return level
    End Function

    Private Shared ReadOnly _saveLevels As New List(Of Func(Of IFlowsheet, IList(Of String), Integer))

    ''' <summary>
    ''' Registers a part of a pack that raises the level that saving a flowsheet needs, besides the levels that the blocks
    ''' and the property packages declare (a column solver, say). The check returns that level for the flowsheet, or 0, and
    ''' adds the items that need it to the list.
    ''' </summary>
    Public Shared Sub RegisterSaveLevel(check As Func(Of IFlowsheet, IList(Of String), Integer))
        If check Is Nothing Then Return
        SyncLock _saveLevels
            _saveLevels.Add(check)
        End SyncLock
    End Sub

    ''' <summary>The extension that DWSIM adds to a protected simulation file (name.dwxmz.locked).</summary>
    Public Const ProtectedFileExtension As String = ".locked"

    ''' <summary>
    ''' Shows the window of a save that needs a membership level above the user's, which offers the membership and a
    ''' protected copy of the simulation. Arguments: the owner window, the flowsheet, the path that the user saves to, the
    ''' level and the items that need it, and the routine that writes the simulation file to a path. Returns 1 when DWSIM
    ''' saved the protected copy, 2 when the user validated a license key of the level in the window, and 0 otherwise.
    ''' Assigned by the Support layer; Nothing in the open edition.
    ''' </summary>
    Public Shared SaveAboveLevel As Func(Of Object, Object, String, Integer, IList(Of String), Action(Of String), Integer) = Nothing

    ''' <summary>
    ''' Called by the interfaces before they write a simulation file. When the flowsheet needs a membership level above the
    ''' user's, it shows the window of <see cref="SaveAboveLevel"/>, and the interface doesn't save.
    ''' </summary>
    Public Shared Function HandleSaveAboveLevel(owner As Object, fs As IFlowsheet, path As String, writer As Action(Of String)) As SaveAboveLevelResult
        If SaveAboveLevel Is Nothing OrElse UserAccessLevel Is Nothing OrElse fs Is Nothing Then Return SaveAboveLevelResult.NotNeeded
        Dim user = GetUserAccessLevel()
        Dim names As New List(Of String)
        Dim level = LevelToSave(fs, user, names)
        If level <= user Then Return SaveAboveLevelResult.NotNeeded
        Select Case SaveAboveLevel.Invoke(owner, fs, path, level, names, writer)
            Case 1
                Return SaveAboveLevelResult.ProtectedCopySaved
            Case 2
                ' a license key of the level was validated in the window: the interface saves as usual
                If LevelToSave(fs, GetUserAccessLevel()) <= GetUserAccessLevel() Then Return SaveAboveLevelResult.NotNeeded
                Return SaveAboveLevelResult.NotSaved
            Case Else
                Return SaveAboveLevelResult.NotSaved
        End Select
    End Function

    ''' <summary>
    ''' Opens a protected simulation file: returns the path of a temporary simulation file with its contents, or Nothing
    ''' when it can't be opened, after the Support layer told the user why. Arguments: the protected file and the owner
    ''' window. Assigned by the Support layer; Nothing in the open edition.
    ''' </summary>
    Public Shared OpenProtectedFile As Func(Of String, Object, String) = Nothing

    ''' <summary>True when <paramref name="path"/> is a protected simulation file.</summary>
    Public Shared Function IsProtectedFile(path As String) As Boolean
        Return Not String.IsNullOrEmpty(path) AndAlso path.EndsWith(ProtectedFileExtension, StringComparison.OrdinalIgnoreCase)
    End Function

End Class
