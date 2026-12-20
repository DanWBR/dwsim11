Namespace Global.DWSIM.SharedClasses.DataRegression.Models

    <System.Serializable()> Public Class RegressionCase
        Public comp1, comp2, comp3 As String
        Public filename As String = ""
        Public databasepath As String = ""
        Public model As String = "Peng-Robinson"
        Public datatype As DataType = DataType.Pxy
        Public tp, x1p, x2p, yp, pp, calct, calcp, calcy, calcx1l1, calcx1l2, checkp, ts, tl, calcts, calctl As New ArrayList
        ''' <summary>The activity coefficients at infinite dilution of compound 1 in compound 2 and of compound 2 in compound 1, measured and calculated.</summary>
        Public g1p, g2p, calcg1, calcg2 As New ArrayList
        Public method As String = "IPOPT"
        Public objfunction As String = "Least Squares (min T/P)"
        Public includesd As Boolean = False
        Public results As String = ""
        Public advsettings As Object = Nothing
        Public tunit As String = "C"
        Public punit As String = "bar"
        Public cunit As String = ""
        Public tolerance As Double = 0.00001
        Public maxits As Double = 250
        Public iepar1 As Double = 0.0#
        Public iepar2 As Double = 0.0#
        Public iepar3 As Double = 0.0#
        Public llim1 As Double = 0.0#
        Public llim2 As Double = 0.0#
        Public llim3 As Double = 0.0#
        Public ulim1 As Double = 0.0#
        Public ulim2 As Double = 0.0#
        Public ulim3 As Double = 0.0#
        Public fixed1 As Boolean = False
        Public fixed2 As Boolean = False
        Public fixed3 As Boolean = False
        Public title As String = ""
        Public description As String = ""
        Public idealvapormodel As Boolean = True
        Public useTLdata As Boolean = True
        Public useTSdata As Boolean = True
        ''' <summary>
        ''' The temperature dependence of the interaction parameters: 0 for constant parameters, 1 for A + B T and 2 for
        ''' A + B T + C T².
        ''' </summary>
        Public tdependence As Integer = 0
        ''' <summary>
        ''' The weight of the data of this case in a regression with more than one data set. The objective adds the mean
        ''' squared deviation of each set times its weight.
        ''' </summary>
        Public weight As Double = 1.0
        ''' <summary>
        ''' The other data sets that the regression fits together with the data of this case. Each one keeps its own data
        ''' type, points and weight; the compounds, the model, the parameters and the options are those of this case.
        ''' </summary>
        Public datasets As New List(Of RegressionCase)
    End Class

    Public Enum DataType
        Txy = 0
        Pxy = 1
        TPxy = 2
        Txx = 3
        Pxx = 4
        TPxx = 5
        TTxSE = 6
        TTxSS = 7
        ''' <summary>Activity coefficients at infinite dilution: T, γ∞ of compound 1 in compound 2 and γ∞ of compound 2 in compound 1.</summary>
        GammaInf = 8
        ''' <summary>Azeotropes: T, P and the composition of the azeotrope.</summary>
        Azeotrope = 9
    End Enum

End Namespace
