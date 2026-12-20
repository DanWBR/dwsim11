Imports System.Diagnostics
Imports System.Threading
Imports System.Threading.Tasks
Imports DWSIM.Interfaces
Imports DWSIM.SharedClasses.DataRegression.Engine
Imports DWSIM.SharedClasses.DataRegression.Models
Imports DWSIM.SharedClasses.DataRegression.Reporting

Namespace Global.DWSIM.SharedClasses.DataRegression.Study

    ''' <summary>A measured quantity that the regression compares with the model.</summary>
    Public Enum DeviationQuantity
        Temperature = 0
        Pressure = 1
        ''' <summary>The mole fraction of the first compound in the vapor.</summary>
        VaporFraction = 2
        ''' <summary>The mole fraction of the first compound in the liquid (VLE with T and P measured).</summary>
        LiquidFraction = 3
        ''' <summary>The mole fraction of the first compound in the first liquid (LLE).</summary>
        FirstLiquidFraction = 4
        ''' <summary>The mole fraction of the first compound in the second liquid (LLE).</summary>
        SecondLiquidFraction = 5
        LiquidusTemperature = 6
        SolidusTemperature = 7
        ''' <summary>The activity coefficient at infinite dilution of the first compound in the second.</summary>
        GammaInf1 = 8
        ''' <summary>The activity coefficient at infinite dilution of the second compound in the first.</summary>
        GammaInf2 = 9
    End Enum

    ''' <summary>How far the model is from the data for one quantity, over the points in use.</summary>
    Public Class DeviationItem
        Public Property Quantity As DeviationQuantity
        ''' <summary>The unit of the absolute deviations (the unit of the data), or empty for mole fractions.</summary>
        Public Property Unit As String = ""
        Public Property Count As Integer
        ''' <summary>The average absolute deviation.</summary>
        Public Property AAD As Double
        ''' <summary>The average absolute relative deviation, as a fraction.</summary>
        Public Property AARD As Double
        ''' <summary>The largest absolute deviation.</summary>
        Public Property MaxAbs As Double
        ''' <summary>The index of the point (in the whole table) with the largest deviation.</summary>
        Public Property MaxRow As Integer = -1
        ''' <summary>The average signed deviation (calculated minus measured).</summary>
        Public Property Bias As Double
    End Class

    Public Enum RegressionWarningKind
        ''' <summary>A parameter ended at its lower or upper bound.</summary>
        ParameterAtBound = 0
        ''' <summary>The optimizer used all the evaluations it was given.</summary>
        IterationLimit = 1
        ''' <summary>The model couldn't calculate some points.</summary>
        PointsFailed = 2
        ''' <summary>The deviation of a quantity is large.</summary>
        LargeDeviation = 3
        ''' <summary>There are fewer points than parameters to fit.</summary>
        NotEnoughPoints = 4
        ''' <summary>IPOPT didn't move from the initial values, and the study ran Limited Memory BFGS after it.</summary>
        OptimizerSwitched = 5
    End Enum

    Public Class RegressionWarning
        Public Property Kind As RegressionWarningKind
        Public Property Parameter As String = ""
        Public Property Count As Integer
        Public Property Value As Double
        Public Property Quantity As DeviationQuantity
        ''' <summary>The data set of a deviation warning: 0 for the main data, 1 for the first additional set.</summary>
        Public Property DataSet As Integer
    End Class

    ''' <summary>One evaluation of the objective function during a run.</summary>
    Public Class RegressionIteration
        Public Property Iteration As Integer
        Public Property Objective As Double
        Public Property Best As Double
        Public Property Parameters As Double() = New Double() {}
        ''' <summary>For a temperature-dependent run: the point being fitted (from 1) and the number of points.</summary>
        Public Property PointIndex As Integer
        Public Property PointCount As Integer
        ''' <summary>The parameters of the evaluation by the names that the property package editors use.</summary>
        Public Property Named As New Dictionary(Of String, Double)
    End Class

    ''' <summary>How the model compares with one data set: the main data (index 0) or an additional set.</summary>
    Public Class DataSetResult
        Public Property Index As Integer
        Public Property DataType As DataType
        Public Property Weight As Double = 1.0
        Public Property Deviations As New List(Of DeviationItem)
        ''' <summary>One row per point in use, measured and calculated values in the units of the data.</summary>
        Public Property Points As New List(Of RegressionStatsRow)
        ''' <summary>The index in the whole table of the set of each row of <see cref="Points"/>.</summary>
        Public Property PointRows As New List(Of Integer)
    End Class

    ''' <summary>The second-degree polynomials A + B T + C T² of a temperature-dependent run, with their R².</summary>
    Public Class TemperatureFit
        Public Property A12 As Double
        Public Property B12 As Double
        Public Property C12 As Double
        Public Property A21 As Double
        Public Property B21 As Double
        Public Property C21 As Double
        Public Property R2_12 As Double
        Public Property R2_21 As Double
        ''' <summary>The temperatures (K) of the points and the parameters fitted at each one.</summary>
        Public Property Temperatures As Double() = New Double() {}
        Public Property Values12 As Double() = New Double() {}
        Public Property Values21 As Double() = New Double() {}
        ''' <summary>1 for A + B T, 2 for A + B T + C T².</summary>
        Public Property Degree As Integer = 2
        ''' <summary>
        ''' True when the coefficients come from the fit to all the points at once. The R² then compares the polynomials
        ''' with the parameters fitted at each temperature, which were the starting point.
        ''' </summary>
        Public Property Direct As Boolean
    End Class

    Public Class RegressionResult
        ''' <summary>The parameters by the names that the property package editors use (kij, kji, A12, A21, alpha12, B12...).</summary>
        Public Property Parameters As New Dictionary(Of String, Double)
        ''' <summary>The values in the order of the parameter table of the model (for the initial values of the next run).</summary>
        Public Property Values As Double() = New Double() {}
        Public Property Objective As Double = Double.NaN
        Public Property Evaluations As Integer
        Public Property Cancelled As Boolean
        Public Property ErrorMessage As String
        ''' <summary>True for a single evaluation with the initial values, without optimization.</summary>
        Public Property IsEvaluation As Boolean
        Public Property TemperatureDependent As Boolean
        Public Property TemperatureFit As TemperatureFit
        Public Property Elapsed As TimeSpan
        Public Property Deviations As New List(Of DeviationItem)
        ''' <summary>One row per point in use, measured and calculated values in the units of the data.</summary>
        Public Property Points As New List(Of RegressionStatsRow)
        ''' <summary>The index in the whole table of each row of <see cref="Points"/>.</summary>
        Public Property PointRows As New List(Of Integer)
        Public Property Warnings As New List(Of RegressionWarning)
        Public Property History As New List(Of RegressionIteration)
        ''' <summary>The deviations and the points of each data set; the first one is the main data, as in <see cref="Points"/>.</summary>
        Public Property Sets As New List(Of DataSetResult)

        Public ReadOnly Property Succeeded As Boolean
            Get
                Return String.IsNullOrEmpty(ErrorMessage) AndAlso Not Cancelled AndAlso Parameters.Count > 0
            End Get
        End Property

        ''' <summary>The result as the property package editors and the user database take it.</summary>
        Public Function ToInteractionParameter(c As RegressionCase) As Thermodynamics.BaseClasses.InteractionParameter
            Dim ip As New Thermodynamics.BaseClasses.InteractionParameter With {
                .Comp1 = c.comp1, .Comp2 = c.comp2, .Model = c.model,
                .DataType = [Enum].GetName(GetType(DataType), c.datatype),
                .Description = c.description, .RegressionFile = If(c.filename, "")}
            For Each kv In Parameters
                ip.Parameters(kv.Key) = kv.Value
            Next
            Return ip
        End Function
    End Class

    ''' <summary>
    ''' Runs a regression case without any interface: the optimization, a single evaluation with the initial values,
    ''' or the temperature-dependent fit, on a worker thread that the caller can cancel. The result carries the best
    ''' parameters found, the deviations of the model from the data, the warnings, and the history of the objective.
    ''' </summary>
    Public Class RegressionStudy

        Public ReadOnly Property [Case] As RegressionCase
        Public ReadOnly Property Compounds As IDictionary(Of String, ICompoundConstantProperties)

        Public Property EnableParallel As Boolean = True
        Public Property MaxDegreeOfParallelism As Integer = Math.Max(1, Math.Min(8, Environment.ProcessorCount))

        ''' <summary>
        ''' True fits temperature-dependent parameters (UNIQUAC and NRTL, data with more than one temperature): the
        ''' polynomials in T of <see cref="TemperatureDegree"/> are fitted to all the points at once. When the data are a
        ''' single table, the parameters fitted at each temperature give the starting point.
        ''' </summary>
        Public Property TemperatureDependent As Boolean

        ''' <summary>1 for A + B T, 2 for A + B T + C T².</summary>
        Public Property TemperatureDegree As Integer = 2

        ''' <summary>An AARD above this share marks a large deviation of an activity coefficient at infinite dilution (10 %).</summary>
        Public Property LargeGammaDeviation As Double = 0.1

        ''' <summary>An AARD above this share marks a large deviation of a temperature or a pressure (2 %).</summary>
        Public Property LargeRelativeDeviation As Double = 0.02

        ''' <summary>An AAD above this marks a large deviation of a mole fraction (0.02).</summary>
        Public Property LargeFractionDeviation As Double = 0.02

        Public Sub New(c As RegressionCase, compounds As IDictionary(Of String, ICompoundConstantProperties))
            Me.Case = c
            Me.Compounds = compounds
        End Sub

        ''' <summary>True when the model and the data allow a temperature-dependent fit.</summary>
        Public Shared Function SupportsTemperatureDependence(c As RegressionCase) As Boolean
            Dim def = ModelRegistry.GetDefinition(c.model)
            If def Is Nothing OrElse Not def.AllowTDepRegression Then Return False
            If RegressionData.HasDataSets(c) Then
                Return Temperatures(c).Select(Function(t) Math.Round(t, 2)).Distinct().Count() >= 2
            End If
            Select Case c.datatype
                Case DataType.Txy, DataType.TPxy, DataType.Txx, DataType.TPxx
                    Return True
            End Select
            Return False
        End Function

        ''' <summary>The temperatures (K) of the points in use of all the data sets, one per point. SLE data don't count.</summary>
        Public Shared Function Temperatures(c As RegressionCase) As List(Of Double)
            Dim list As New List(Of Double)
            For Each s In RegressionData.AllSets(c)
                If RegressionData.IsSolid(s.datatype) Then Continue For
                Dim constantT = s.datatype = DataType.Pxy OrElse s.datatype = DataType.Pxx
                For i = 0 To s.x1p.Count - 1
                    If i < s.checkp.Count AndAlso Not CBool(s.checkp(i)) Then Continue For
                    Dim v = RegressionData.Value(s, DataColumn.T, If(constantT, 0, i))
                    If Double.IsNaN(v) Then Continue For
                    Dim k = SystemsOfUnits.Converter.ConvertToSI(s.tunit, v)
                    If k > 0 Then list.Add(k)
                Next
            Next
            Return list
        End Function

        Public Function RunAsync(progress As IProgress(Of RegressionIteration), token As CancellationToken) As Task(Of RegressionResult)
            Return Task.Run(Function() Run(progress, token))
        End Function

        Public Function EvaluateAsync(token As CancellationToken) As Task(Of RegressionResult)
            Return Task.Run(Function() Evaluate(token))
        End Function

        Private Function NewEngine() As RegressionEngine
            Return New RegressionEngine With {.EnableParallel = EnableParallel, .MaxDegreeOfParallelism = MaxDegreeOfParallelism, .Output = True}
        End Function

        ''' <summary>Calculates the points once with the initial values of the parameters.</summary>
        Public Function Evaluate(token As CancellationToken) As RegressionResult
            Dim sw = Stopwatch.StartNew()
            Dim result As New RegressionResult With {.IsEvaluation = True}
            Dim def = ModelRegistry.GetDefinition([Case].model)
            Try
                If def Is Nothing Then Throw New InvalidOperationException("Unknown regression model: " & [Case].model)
                Dim engine = NewEngine()
                engine.PreparePropertyPackage([Case], Compounds)
                Dim x = CaseAccessor.GetInitialVector([Case], def.ParameterCount)
                engine.EvaluateOnce([Case], x)
                result.Values = x
                For Each kv In engine.RegressedParameters
                    result.Parameters(kv.Key) = kv.Value
                Next
                result.Evaluations = 1
            Catch ex As Exception
                result.ErrorMessage = ex.Message
            End Try
            Finish(result, def, sw)
            Return result
        End Function

        ''' <summary>Runs the regression and returns the best parameters found.</summary>
        Public Function Run(progress As IProgress(Of RegressionIteration), token As CancellationToken) As RegressionResult
            Dim sw = Stopwatch.StartNew()
            Dim result As New RegressionResult With {.TemperatureDependent = TemperatureDependent AndAlso SupportsTemperatureDependence([Case])}
            [Case].tdependence = If(result.TemperatureDependent, If(TemperatureDegree = 1, 1, 2), 0)
            Dim def = ModelRegistry.GetDefinition([Case].model)
            Try
                If def Is Nothing Then Throw New InvalidOperationException("Unknown regression model: " & [Case].model)
                If result.TemperatureDependent Then
                    RunTemperatureDependent(def, result, progress, token)
                Else
                    Dim x = RunOnce(def, CaseAccessor.GetInitialVector([Case], def.ParameterCount), result, progress, token, 0, 0)
                    If x IsNot Nothing Then
                        Dim engine = NewEngine()
                        engine.Output = False
                        engine.PreparePropertyPackage([Case], Compounds)
                        engine.EvaluateOnce([Case], x)
                        result.Values = x
                        For Each kv In engine.RegressedParameters
                            result.Parameters(kv.Key) = kv.Value
                        Next
                    End If
                End If
                result.Cancelled = token.IsCancellationRequested
            Catch ex As Exception
                result.Cancelled = token.IsCancellationRequested
                If Not result.Cancelled Then result.ErrorMessage = ex.Message
            End Try
            Finish(result, def, sw)
            Return result
        End Function

        ''' <summary>
        ''' Runs the optimizer once from <paramref name="initial"/> and returns the parameters with the lowest objective
        ''' among all evaluations, or Nothing when no evaluation succeeded.
        ''' </summary>
        Private Function RunOnce(def As ModelDefinition, initial As Double(), result As RegressionResult,
                                 progress As IProgress(Of RegressionIteration), token As CancellationToken,
                                 pointIndex As Integer, pointCount As Integer,
                                 Optional lower As Double() = Nothing, Optional upper As Double() = Nothing,
                                 Optional fixedFlags As Boolean() = Nothing, Optional direct As DirectTemperatureFit = Nothing) As Double()
            Dim engine = NewEngine()
            engine.Direct = direct
            Dim best As Double = Double.MaxValue
            Dim bestX As Double() = Nothing
            Dim first As Double = Double.NaN
            Dim sawNaN As Boolean
            AddHandler engine.IterationCompleted,
                Sub(sender, e)
                    If e.IsException OrElse e.Parameters Is Nothing OrElse Double.IsNaN(e.FunctionValue) Then Return
                    If e.Parameters.Any(Function(v) Double.IsNaN(v) OrElse Double.IsInfinity(v)) Then
                        sawNaN = True
                        Return
                    End If
                    If Double.IsNaN(first) Then first = e.FunctionValue
                    result.Evaluations += 1
                    If e.FunctionValue < best Then
                        best = e.FunctionValue
                        bestX = e.Parameters
                    End If
                    Dim it As New RegressionIteration With {.Iteration = result.Evaluations, .Objective = e.FunctionValue, .Best = best,
                        .Parameters = e.Parameters, .PointIndex = pointIndex, .PointCount = pointCount,
                        .Named = New Dictionary(Of String, Double)(engine.RegressedParameters)}
                    SyncLock result.History
                        result.History.Add(it)
                    End SyncLock
                    progress?.Report(it)
                End Sub
            'IPOPT writes its answer into the vector it starts from
            Dim start = CType(initial.Clone(), Double())
            Using token.Register(Sub() engine.Cancel())
                engine.Run([Case], initial, Compounds, lower, upper, fixedFlags)
                'IPOPT sometimes stops at the initial values, or leaves them for NaN, when the objective is badly scaled; the
                'best point can then be one of the points of the gradient, next to the initial values
                If [Case].method = "IPOPT" AndAlso Not token.IsCancellationRequested AndAlso bestX IsNot Nothing AndAlso
                   Not Double.IsNaN(first) AndAlso (sawNaN OrElse best >= first * (1 - 0.000001) OrElse
                   Not MovedFrom(start, bestX, If(lower, CaseAccessor.GetLowerBoundVector([Case], start.Length)), If(upper, CaseAccessor.GetUpperBoundVector([Case], start.Length)))) Then
                    result.Warnings.Add(New RegressionWarning With {.Kind = RegressionWarningKind.OptimizerSwitched})
                    Dim method = [Case].method
                    Try
                        [Case].method = "Limited Memory BFGS"
                        engine.ResetCancel()
                        engine.Run([Case], bestX, Compounds, lower, upper, fixedFlags)
                    Finally
                        [Case].method = method
                    End Try
                End If
            End Using
            If bestX IsNot Nothing Then result.Objective = best
            Return bestX
        End Function

        ''' <summary>
        ''' Fits temperature-dependent parameters: A + B T (+ C T²) for A12 and A21, with alpha12 constant, to all the points
        ''' of all the data sets at once. When the data are a single table, the parameters fitted at each temperature and a
        ''' polynomial through them give the starting point; otherwise the fit starts from the initial values of the table
        ''' with B and C at zero, and A + B T + C T² starts from A + B T fitted first. The slopes and curvatures are bounded
        ''' so that, over the temperatures of the data, they can't move a parameter by more than the width of its limits.
        ''' </summary>
        ''' <summary>
        ''' True when a parameter of <paramref name="x"/> is farther from its initial value than the steps of the numerical
        ''' gradient (1 % of the value, or 1E-5 of the width of the limits at zero).
        ''' </summary>
        Private Shared Function MovedFrom(initial As Double(), x As Double(), lower As Double(), upper As Double()) As Boolean
            For i = 0 To Math.Min(initial.Length, x.Length) - 1
                Dim width = If(i < lower.Length AndAlso i < upper.Length, upper(i) - lower(i), 1.0)
                If width <= 0 OrElse Double.IsInfinity(width) OrElse Double.IsNaN(width) Then width = 1.0
                Dim stepSize = If(initial(i) <> 0.0, 0.01 * Math.Abs(initial(i)), 0.00001 * Math.Max(1.0, width))
                If Math.Abs(x(i) - initial(i)) > 1.5 * stepSize Then Return True
            Next
            Return False
        End Function

        Private Sub RunTemperatureDependent(def As ModelDefinition, result As RegressionResult,
                                            progress As IProgress(Of RegressionIteration), token As CancellationToken)
            Dim degree = If(TemperatureDegree = 1, 1, 2)
            Dim temps = Temperatures([Case])
            If temps.Count = 0 Then Throw New InvalidOperationException("A temperature-dependent fit needs points with temperatures.")
            Dim tref = temps.Average()
            Dim span = Math.Max(temps.Max() - temps.Min(), 10.0)
            Dim n = def.ParameterCount
            Dim init = CaseAccessor.GetInitialVector([Case], n)
            Dim lb = CaseAccessor.GetLowerBoundVector([Case], n)
            Dim ub = CaseAccessor.GetUpperBoundVector([Case], n)
            Dim fx = CaseAccessor.GetFixedVector([Case], n)
            Dim slopes = New Double() {0.0, 0.0}, curvatures = New Double() {0.0, 0.0}
            Dim fit As New TemperatureFit With {.Degree = degree, .Direct = True}

            If Not RegressionData.HasDataSets([Case]) Then
                Dim t As New List(Of Double), p12 As New List(Of Double), p21 As New List(Of Double), alphas As New List(Of Double)
                FitEachTemperature(def, result, progress, token, t, p12, p21, alphas)
                If token.IsCancellationRequested Then Return
                If t.Count >= degree + 1 Then
                    fit.Temperatures = t.ToArray()
                    fit.Values12 = p12.ToArray()
                    fit.Values21 = p21.ToArray()
                    Dim r2 As Double
                    For pair = 0 To 1
                        Dim c = FitPolynomial(fit.Temperatures, If(pair = 0, fit.Values12, fit.Values21), degree, r2)
                        'the same polynomial around the temperature of reference: a + b (T - Tref) + c (T - Tref)²
                        init(pair) = c(0) + c(1) * tref + c(2) * tref * tref
                        slopes(pair) = (c(1) + 2 * c(2) * tref) * span
                        curvatures(pair) = c(2) * span * span
                    Next
                    If alphas.Count > 0 AndAlso n > 2 AndAlso Not fx(2) Then init(2) = alphas.Average()
                End If
            End If

            'a parabola starts from the line fitted first, unless the parameters fitted at each temperature give the start
            Dim x As Double() = Nothing
            Dim direct As DirectTemperatureFit = Nothing
            For Each deg In If(degree = 2 AndAlso fit.Temperatures.Length = 0, {1, 2}, {degree})
                Dim count = n + 2 * deg
                Dim x0(count - 1), lo(count - 1), hi(count - 1) As Double
                Dim fixed(count - 1) As Boolean
                For i = 0 To n - 1
                    x0(i) = init(i)
                    lo(i) = Math.Min(lb(i), init(i))
                    hi(i) = Math.Max(ub(i), init(i))
                    fixed(i) = fx(i)
                Next
                For pair = 0 To 1
                    'over the span of the data, the slope and the curvature move a parameter by at most the width of its limits
                    Dim width = Math.Max(hi(pair) - lo(pair), 1.0)
                    Dim ib = n + pair
                    lo(ib) = -width : hi(ib) = width
                    x0(ib) = If(fx(pair), 0.0, Math.Min(Math.Max(slopes(pair), lo(ib)), hi(ib)))
                    fixed(ib) = fx(pair)
                    If deg > 1 Then
                        Dim ic = n + 2 + pair
                        lo(ic) = -width : hi(ic) = width
                        x0(ic) = If(fx(pair), 0.0, Math.Min(Math.Max(curvatures(pair), lo(ic)), hi(ic)))
                        fixed(ic) = fx(pair)
                    End If
                Next
                direct = New DirectTemperatureFit With {.Degree = deg, .TRef = tref, .Span = span, .BaseCount = n}
                x = RunOnce(def, x0, result, progress, token, 0, 0, lo, hi, fixed, direct)
                If x Is Nothing OrElse token.IsCancellationRequested Then Return
                For i = 0 To n - 1
                    init(i) = x(i)
                Next
                slopes(0) = x(n) : slopes(1) = x(n + 1)
            Next

            'the points with the parameters found
            Dim engine = NewEngine()
            engine.Output = False
            engine.Direct = direct
            engine.PreparePropertyPackage([Case], Compounds)
            engine.FunctionValue(x)
            For Each kv In engine.RegressedParameters
                result.Parameters(kv.Key) = kv.Value
            Next

            Dim c12 = direct.Coefficients(x, 0), c21 = direct.Coefficients(x, 1)
            fit.A12 = c12(0) : fit.B12 = c12(1) : fit.C12 = c12(2)
            fit.A21 = c21(0) : fit.B21 = c21(1) : fit.C21 = c21(2)
            fit.R2_12 = RSquared(fit.Temperatures, fit.Values12, c12)
            fit.R2_21 = RSquared(fit.Temperatures, fit.Values21, c21)
            result.TemperatureFit = fit
            'A12 and A21 at the temperature of reference, and alpha12
            result.Values = x.Take(n).ToArray()
        End Sub

        ''' <summary>
        ''' Fits the parameters to each point of the main table alone, and returns the temperatures (K) of the points that
        ''' converged with the parameters fitted at each one.
        ''' </summary>
        Private Sub FitEachTemperature(def As ModelDefinition, result As RegressionResult,
                                       progress As IProgress(Of RegressionIteration), token As CancellationToken,
                                       temps As List(Of Double), p12 As List(Of Double), p21 As List(Of Double), alphas As List(Of Double))
            Dim used As New List(Of Integer)
            For i = 0 To [Case].checkp.Count - 1
                If CBool([Case].checkp(i)) Then used.Add(i)
            Next
            Dim original = [Case].checkp.Cast(Of Object).ToList()
            Dim initial = CaseAccessor.GetInitialVector([Case], def.ParameterCount)
            Try
                For k = 0 To used.Count - 1
                    If token.IsCancellationRequested Then Exit For
                    For i = 0 To [Case].checkp.Count - 1
                        [Case].checkp(i) = (i = used(k))
                    Next
                    Dim x = RunOnce(def, initial, result, progress, token, k + 1, used.Count)
                    If x Is Nothing Then Continue For
                    temps.Add(SystemsOfUnits.Converter.ConvertToSI([Case].tunit, CDbl([Case].tp(used(k)))))
                    p12.Add(x(0))
                    p21.Add(x(1))
                    If x.Length > 2 Then alphas.Add(x(2))
                    initial = x
                Next
            Finally
                For i = 0 To original.Count - 1
                    [Case].checkp(i) = original(i)
                Next
            End Try
        End Sub

        ''' <summary>The R² of the polynomial A + B T + C T² against the values, or NaN without values.</summary>
        Private Shared Function RSquared(t As Double(), y As Double(), c As Double()) As Double
            If t Is Nothing OrElse t.Length < 2 Then Return Double.NaN
            Dim ym = y.Average(), ssr = 0.0, sst = 0.0
            For i = 0 To t.Length - 1
                Dim f = c(0) + c(1) * t(i) + c(2) * t(i) * t(i)
                ssr += (y(i) - f) ^ 2
                sst += (y(i) - ym) ^ 2
            Next
            Return If(sst > 0, 1 - ssr / sst, 1.0)
        End Function

        ''' <summary>A line (degree 1) or a parabola (degree 2) through the points, as A, B and C of A + B T + C T², with its R².</summary>
        Public Shared Function FitPolynomial(t As Double(), y As Double(), degree As Integer, ByRef r2 As Double) As Double()
            If degree > 1 Then Return FitQuadratic(t, y, r2)
            Dim n = t.Length
            Dim tm = t.Average(), ym = y.Average()
            Dim sxy = 0.0, sxx = 0.0
            For i = 0 To n - 1
                sxy += (t(i) - tm) * (y(i) - ym)
                sxx += (t(i) - tm) ^ 2
            Next
            Dim b = If(sxx > 0, sxy / sxx, 0.0)
            Dim c = New Double() {ym - b * tm, b, 0.0}
            r2 = RSquared(t, y, c)
            Return c
        End Function

        ''' <summary>
        ''' Calculates the model with the parameters <paramref name="values"/> along a grid of compositions of the first
        ''' compound, at the constant temperature or pressure of the data, for the curves of a phase diagram: bubble points
        ''' and vapor compositions of T-x-y and P-x-y data, liquidus and solidus temperatures of SLE data. Returns a case
        ''' whose rows are the grid and whose calculated values are filled, or Nothing for the other data types. A point
        ''' that the model can't calculate keeps 0.
        ''' </summary>
        Public Function Curve(values As Double(), Optional fit As TemperatureFit = Nothing, Optional count As Integer = 41) As RegressionCase
            Dim dt = [Case].datatype
            If dt <> DataType.Txy AndAlso dt <> DataType.Pxy AndAlso dt <> DataType.TTxSE AndAlso dt <> DataType.TTxSS Then Return Nothing
            Dim c = Files.RegressionCaseFile.Read(New IO.MemoryStream(Text.Encoding.UTF8.GetBytes(Files.RegressionCaseFile.ToJson([Case]))))
            c.datasets.Clear()
            Dim mean = Function(list As ArrayList) As Double
                           Dim vals As New List(Of Double)
                           For i = 0 To list.Count - 1
                               If i < [Case].checkp.Count AndAlso Not CBool([Case].checkp(i)) Then Continue For
                               Dim v = Convert.ToDouble(list(i))
                               If Not Double.IsNaN(v) AndAlso v <> 0 Then vals.Add(v)
                           Next
                           Return If(vals.Count > 0, vals.Average(), Double.NaN)
                       End Function
            Dim t0 = If([Case].tp.Count > 0, Convert.ToDouble([Case].tp(0)), Double.NaN)
            Dim p0 = If([Case].pp.Count > 0, Convert.ToDouble([Case].pp(0)), Double.NaN)
            Dim tMean = mean([Case].tp), pMean = mean([Case].pp), tlMean = mean([Case].tl), tsMean = mean([Case].ts)
            For Each list In {c.tp, c.pp, c.x1p, c.x2p, c.yp, c.tl, c.ts, c.g1p, c.g2p, c.checkp, c.calct, c.calcp, c.calcy, c.calcx1l1, c.calcx1l2, c.calctl, c.calcts, c.calcg1, c.calcg2}
                list.Clear()
            Next
            For i = 0 To count - 1
                Dim x = 0.001 + i * 0.998 / (count - 1)
                c.x1p.Add(x)
                c.x2p.Add(Double.NaN)
                c.yp.Add(Double.NaN)
                c.g1p.Add(Double.NaN)
                c.g2p.Add(Double.NaN)
                c.checkp.Add(True)
                Select Case dt
                    Case DataType.Txy
                        c.tp.Add(tMean) : c.pp.Add(p0)
                    Case DataType.Pxy
                        c.tp.Add(t0) : c.pp.Add(pMean)
                    Case Else
                        c.tp.Add(Double.NaN) : c.pp.Add(p0)
                End Select
                c.tl.Add(If(Double.IsNaN(tlMean), tsMean, tlMean))
                c.ts.Add(If(Double.IsNaN(tsMean), tlMean, tsMean))
            Next
            Dim engine = NewEngine()
            engine.Output = False
            engine.PreparePropertyPackage(c, Compounds)
            If fit IsNot Nothing Then
                engine.TDep.Enabled = True
                engine.TDep.A12 = fit.A12 : engine.TDep.B12 = fit.B12 : engine.TDep.C12 = fit.C12
                engine.TDep.A21 = fit.A21 : engine.TDep.B21 = fit.B21 : engine.TDep.C21 = fit.C21
            End If
            engine.EvaluateOnce(c, values)
            Return c
        End Function

        ''' <summary>Least squares of a + b T + c T² through the points, by the normal equations, with the R² of the fit.</summary>
        Public Shared Function FitQuadratic(t As Double(), y As Double(), ByRef r2 As Double) As Double()
            Dim n = t.Length
            Dim tm = t.Average()
            'centred temperatures keep the normal equations well conditioned
            Dim s0 = n, s1 = 0.0, s2 = 0.0, s3 = 0.0, s4 = 0.0, b0 = 0.0, b1 = 0.0, b2 = 0.0
            For i = 0 To n - 1
                Dim u = t(i) - tm
                s1 += u : s2 += u * u : s3 += u * u * u : s4 += u * u * u * u
                b0 += y(i) : b1 += u * y(i) : b2 += u * u * y(i)
            Next
            Dim m = New Double(,) {{s0, s1, s2}, {s1, s2, s3}, {s2, s3, s4}}
            Dim c = Solve3(m, New Double() {b0, b1, b2})
            If c Is Nothing Then
                'a line, or a constant, when the temperatures are too close for a parabola
                Dim den = s0 * s2 - s1 * s1
                c = If(Math.Abs(den) > 0, New Double() {(b0 * s2 - s1 * b1) / den, (s0 * b1 - s1 * b0) / den, 0.0}, New Double() {b0 / n, 0.0, 0.0})
            End If
            Dim ym = y.Average(), ssr = 0.0, sst = 0.0
            For i = 0 To n - 1
                Dim u = t(i) - tm
                Dim f = c(0) + c(1) * u + c(2) * u * u
                ssr += (y(i) - f) ^ 2
                sst += (y(i) - ym) ^ 2
            Next
            r2 = If(sst > 0, 1 - ssr / sst, 1.0)
            'back from the centred form: a + b (T - Tm) + c (T - Tm)²
            Return New Double() {c(0) - c(1) * tm + c(2) * tm * tm, c(1) - 2 * c(2) * tm, c(2)}
        End Function

        Private Shared Function Solve3(m As Double(,), b As Double()) As Double()
            Dim a(2, 3) As Double
            For i = 0 To 2
                For j = 0 To 2
                    a(i, j) = m(i, j)
                Next
                a(i, 3) = b(i)
            Next
            For col = 0 To 2
                Dim piv = col
                For r = col + 1 To 2
                    If Math.Abs(a(r, col)) > Math.Abs(a(piv, col)) Then piv = r
                Next
                If Math.Abs(a(piv, col)) < 0.000000000001 * Math.Max(1.0, Math.Abs(m(0, 0))) Then Return Nothing
                For j = 0 To 3
                    Dim tmp = a(col, j) : a(col, j) = a(piv, j) : a(piv, j) = tmp
                Next
                For r = 0 To 2
                    If r = col Then Continue For
                    Dim f = a(r, col) / a(col, col)
                    For j = col To 3
                        a(r, j) -= f * a(col, j)
                    Next
                Next
            Next
            Return New Double() {a(0, 3) / a(0, 0), a(1, 3) / a(1, 1), a(2, 3) / a(2, 2)}
        End Function

        Private Sub Finish(result As RegressionResult, def As ModelDefinition, sw As Stopwatch)
            result.Elapsed = sw.Elapsed
            If def Is Nothing Then Return
            Dim sets = RegressionData.AllSets([Case])
            result.Sets.Clear()
            For k = 0 To sets.Count - 1
                Dim s = sets(k)
                Dim rows = RegressionStatsBuilder.Build(s)
                Dim pointRows As New List(Of Integer)
                For i = 0 To s.checkp.Count - 1
                    If CBool(s.checkp(i)) Then pointRows.Add(i)
                Next
                If pointRows.Count > rows.Count Then pointRows = pointRows.Take(rows.Count).ToList()
                result.Sets.Add(New DataSetResult With {.Index = k, .DataType = s.datatype, .Weight = s.weight,
                                .Points = rows, .PointRows = pointRows, .Deviations = Deviations(s, rows, pointRows)})
            Next
            Dim main = result.Sets(0)
            result.Points = main.Points
            result.PointRows = main.PointRows
            result.Deviations = main.Deviations

            Dim used = result.Sets.Sum(Function(r) r.PointRows.Count)
            Dim free = Enumerable.Range(0, def.ParameterCount).Count(Function(i) Not CaseAccessor.GetFixed([Case], i))
            If result.TemperatureDependent Then
                Dim degree = If(result.TemperatureFit IsNot Nothing, result.TemperatureFit.Degree, If(TemperatureDegree = 1, 1, 2))
                free += degree * Enumerable.Range(0, Math.Min(2, def.ParameterCount)).Count(Function(i) Not CaseAccessor.GetFixed([Case], i))
            End If
            If used < free Then result.Warnings.Add(New RegressionWarning With {.Kind = RegressionWarningKind.NotEnoughPoints, .Count = used, .Value = free})
            If result.Parameters.Count = 0 OrElse result.IsEvaluation Then
                AddFailedPoints(result)
                Return
            End If

            'parameters that ended at a bound
            If Not result.TemperatureDependent Then
                For i = 0 To Math.Min(def.ParameterCount, result.Values.Length) - 1
                    If CaseAccessor.GetFixed([Case], i) Then Continue For
                    Dim lo = CaseAccessor.GetLowerBound([Case], i), hi = CaseAccessor.GetUpperBound([Case], i)
                    Dim tol = 0.001 * Math.Max(Math.Abs(hi - lo), 0.000001)
                    If Math.Abs(result.Values(i) - lo) <= tol OrElse Math.Abs(result.Values(i) - hi) <= tol Then
                        result.Warnings.Add(New RegressionWarning With {.Kind = RegressionWarningKind.ParameterAtBound, .Parameter = def.DefaultRows(i).Label, .Value = result.Values(i)})
                    End If
                Next
            End If
            If Not result.Cancelled AndAlso [Case].maxits > 0 AndAlso [Case].method <> "IPOPT" AndAlso result.Evaluations >= [Case].maxits Then
                result.Warnings.Add(New RegressionWarning With {.Kind = RegressionWarningKind.IterationLimit, .Count = result.Evaluations})
            End If
            AddFailedPoints(result)
            For Each set1 In result.Sets
                For Each d In set1.Deviations
                    Dim large As Boolean
                    Select Case d.Quantity
                        Case DeviationQuantity.Temperature, DeviationQuantity.Pressure, DeviationQuantity.LiquidusTemperature, DeviationQuantity.SolidusTemperature
                            large = d.AARD > LargeRelativeDeviation
                        Case DeviationQuantity.GammaInf1, DeviationQuantity.GammaInf2
                            large = d.AARD > LargeGammaDeviation
                        Case Else
                            large = d.AAD > LargeFractionDeviation
                    End Select
                    If large Then
                        result.Warnings.Add(New RegressionWarning With {.Kind = RegressionWarningKind.LargeDeviation, .Quantity = d.Quantity,
                                            .Value = If(d.Unit = "", d.AAD, d.AARD), .DataSet = set1.Index})
                    End If
                Next
            Next
        End Sub

        ''' <summary>Counts the points of all the data sets that the model couldn't calculate.</summary>
        Private Sub AddFailedPoints(result As RegressionResult)
            Dim failed = 0
            Dim sets = RegressionData.AllSets([Case])
            For Each sr In result.Sets
                Dim qs = MeasuredQuantities(sets(sr.Index))
                For Each r In sr.Points
                    For Each q In qs
                        Dim v = CalcValue(r, q)
                        If Double.IsNaN(v) OrElse Double.IsInfinity(v) OrElse (q <> DeviationQuantity.VaporFraction AndAlso q <> DeviationQuantity.LiquidFraction AndAlso
                            q <> DeviationQuantity.FirstLiquidFraction AndAlso q <> DeviationQuantity.SecondLiquidFraction AndAlso v <= 0) Then
                            failed += 1
                            Exit For
                        End If
                    Next
                Next
            Next
            If failed > 0 Then result.Warnings.Add(New RegressionWarning With {.Kind = RegressionWarningKind.PointsFailed, .Count = failed})
        End Sub

        ''' <summary>The quantities that the data of a case measures and the model calculates.</summary>
        Public Shared Function MeasuredQuantities(c As RegressionCase) As List(Of DeviationQuantity)
            Select Case c.datatype
                Case DataType.Txy
                    Return New List(Of DeviationQuantity) From {DeviationQuantity.Temperature, DeviationQuantity.VaporFraction}
                Case DataType.Pxy
                    Return New List(Of DeviationQuantity) From {DeviationQuantity.Pressure, DeviationQuantity.VaporFraction}
                Case DataType.TPxy
                    Return New List(Of DeviationQuantity) From {DeviationQuantity.LiquidFraction, DeviationQuantity.VaporFraction}
                Case DataType.Txx, DataType.Pxx, DataType.TPxx
                    Return New List(Of DeviationQuantity) From {DeviationQuantity.FirstLiquidFraction, DeviationQuantity.SecondLiquidFraction}
                Case DataType.TTxSE, DataType.TTxSS
                    Dim l As New List(Of DeviationQuantity)
                    If c.useTLdata Then l.Add(DeviationQuantity.LiquidusTemperature)
                    If c.useTSdata Then l.Add(DeviationQuantity.SolidusTemperature)
                    Return l
                Case DataType.GammaInf
                    Return New List(Of DeviationQuantity) From {DeviationQuantity.GammaInf1, DeviationQuantity.GammaInf2}
                Case DataType.Azeotrope
                    Return New List(Of DeviationQuantity) From {DeviationQuantity.Temperature, DeviationQuantity.VaporFraction}
            End Select
            Return New List(Of DeviationQuantity)
        End Function

        Public Shared Function ExpValue(r As RegressionStatsRow, q As DeviationQuantity, c As RegressionCase, row As Integer) As Double
            Select Case q
                Case DeviationQuantity.Temperature : Return r.TExp
                Case DeviationQuantity.Pressure : Return r.PExp
                Case DeviationQuantity.VaporFraction : Return r.Y1Exp
                Case DeviationQuantity.LiquidFraction, DeviationQuantity.FirstLiquidFraction : Return r.X1L1Exp
                Case DeviationQuantity.SecondLiquidFraction : Return r.X1L2Exp
                Case DeviationQuantity.LiquidusTemperature : Return ToDouble(c.tl, row)
                Case DeviationQuantity.SolidusTemperature : Return ToDouble(c.ts, row)
                Case DeviationQuantity.GammaInf1 : Return r.G1Exp
                Case DeviationQuantity.GammaInf2 : Return r.G2Exp
            End Select
            Return Double.NaN
        End Function

        Public Shared Function CalcValue(r As RegressionStatsRow, q As DeviationQuantity) As Double
            Select Case q
                Case DeviationQuantity.Temperature : Return r.TCalc
                Case DeviationQuantity.Pressure : Return r.PCalc
                Case DeviationQuantity.VaporFraction : Return r.Y1Calc
                Case DeviationQuantity.LiquidFraction, DeviationQuantity.FirstLiquidFraction : Return r.X1L1Calc
                Case DeviationQuantity.SecondLiquidFraction : Return r.X1L2Calc
                Case DeviationQuantity.LiquidusTemperature : Return r.TLCalc
                Case DeviationQuantity.SolidusTemperature : Return r.TSCalc
                Case DeviationQuantity.GammaInf1 : Return r.G1Calc
                Case DeviationQuantity.GammaInf2 : Return r.G2Calc
            End Select
            Return Double.NaN
        End Function

        Private Shared Function ToDouble(list As ArrayList, i As Integer) As Double
            If list Is Nothing OrElse i < 0 OrElse i >= list.Count OrElse list(i) Is Nothing Then Return Double.NaN
            Try
                Return Convert.ToDouble(list(i))
            Catch
                Return Double.NaN
            End Try
        End Function

        Public Shared Function Deviations(c As RegressionCase, rows As List(Of RegressionStatsRow), pointRows As List(Of Integer)) As List(Of DeviationItem)
            Dim list As New List(Of DeviationItem)
            For Each q In MeasuredQuantities(c)
                Dim d As New DeviationItem With {.Quantity = q}
                Select Case q
                    Case DeviationQuantity.Temperature, DeviationQuantity.LiquidusTemperature, DeviationQuantity.SolidusTemperature
                        d.Unit = c.tunit
                    Case DeviationQuantity.Pressure
                        d.Unit = c.punit
                End Select
                Dim sumAbs = 0.0, sumRel = 0.0, sum = 0.0, nRel = 0
                For k = 0 To rows.Count - 1
                    Dim row = If(k < pointRows.Count, pointRows(k), k)
                    Dim e = ExpValue(rows(k), q, c, row), v = CalcValue(rows(k), q)
                    If Double.IsNaN(e) OrElse Double.IsNaN(v) OrElse Double.IsInfinity(v) Then Continue For
                    Dim dev = v - e
                    d.Count += 1
                    sumAbs += Math.Abs(dev)
                    sum += dev
                    If Math.Abs(dev) > d.MaxAbs Then
                        d.MaxAbs = Math.Abs(dev)
                        d.MaxRow = row
                    End If
                    'relative deviations of temperatures go on the absolute scale, so that 0 °C doesn't divide by zero
                    Dim refValue = e
                    If d.Unit = c.tunit AndAlso Not String.IsNullOrEmpty(c.tunit) Then refValue = SystemsOfUnits.Converter.ConvertToSI(c.tunit, e)
                    If d.Unit = c.punit AndAlso q = DeviationQuantity.Pressure Then refValue = SystemsOfUnits.Converter.ConvertToSI(c.punit, e)
                    Dim absDev = If(d.Unit = "", Math.Abs(dev), Math.Abs(SystemsOfUnits.Converter.ConvertToSI(d.Unit, v) - SystemsOfUnits.Converter.ConvertToSI(d.Unit, e)))
                    If Math.Abs(refValue) > 0 Then
                        sumRel += absDev / Math.Abs(refValue)
                        nRel += 1
                    End If
                Next
                If d.Count > 0 Then
                    d.AAD = sumAbs / d.Count
                    d.Bias = sum / d.Count
                    d.AARD = If(nRel > 0, sumRel / nRel, Double.NaN)
                    list.Add(d)
                End If
            Next
            Return list
        End Function

    End Class

End Namespace
