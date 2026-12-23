Namespace PropertyPackages.Auxiliary

    ''' <summary>What the binary parameter tables of the activity coefficient models have in common.</summary>
    Friend Module ParameterTables

        ''' <summary>
        ''' The sets of a table with only the first one of each pair. A table can have two sets for the same pair, one in
        ''' each order (acetone/ethanol and ethanol/acetone), from different fits. The models look a pair up in both
        ''' orders, so with the two sets they would take one value from each, and the activity coefficients would not be
        ''' consistent with each other. <paramref name="dropped"/> receives the sets that are left out.
        ''' </summary>
        Public Function OneSetPerPair(Of T)(sets As IEnumerable(Of T), ids As Func(Of T, (Object, Object)), dropped As Action(Of T)) As List(Of T)
            Dim seen As New HashSet(Of (String, String))
            Dim kept As New List(Of T)
            For Each s In sets
                Dim id = ids(s)
                Dim a = CStr(id.Item1), b = CStr(id.Item2)
                If seen.Contains((b, a)) Then
                    dropped(s)
                Else
                    seen.Add((a, b))
                    kept.Add(s)
                End If
            Next
            Return kept
        End Function

    End Module

End Namespace
