Imports DWSIM.Interfaces

''' <summary>
''' Events of the simulation file that the interfaces and the automation raise, so that an extension can keep data next
''' to the file (the fields of the Consequence Studies, for instance) in step with it.
''' </summary>
Public NotInheritable Class FlowsheetFileEvents

    Private Sub New()
    End Sub

    ''' <summary>
    ''' A flowsheet is about to be written to a simulation file (its full path). A handler may still change the data the
    ''' flowsheet keeps (its extra properties), and DWSIM writes them to the file. Backups and protected copies don't
    ''' raise it.
    ''' </summary>
    Public Shared Event Saving(flowsheet As IFlowsheet, path As String)

    ''' <summary>Raises <see cref="Saving"/>. A handler that fails doesn't stop the save; its error goes to the log of the flowsheet.</summary>
    Public Shared Sub RaiseSaving(flowsheet As IFlowsheet, path As String)
        If flowsheet Is Nothing OrElse String.IsNullOrEmpty(path) Then Exit Sub
        If path.EndsWith(".dwbcs", StringComparison.OrdinalIgnoreCase) Then Exit Sub
        Try
            RaiseEvent Saving(flowsheet, path)
        Catch ex As Exception
            Try
                flowsheet.ShowMessage(ex.Message, IFlowsheet.MessageType.Warning)
            Catch
            End Try
        End Try
    End Sub

End Class
