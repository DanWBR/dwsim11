Public Interface IEnergyStream

    Function GetEnergyFlow() As Double

    Sub SetEnergyFlow(value As Double)

    ''' <summary>
    ''' Temperature at which the stream carries its heat (the temperature of the heating or cooling medium), in K;
    ''' 0 when it isn't set. The exergy analysis uses it for the exergy of the heat, Q (1 - T0/T).
    ''' </summary>
    Property Temperature As Double

End Interface
