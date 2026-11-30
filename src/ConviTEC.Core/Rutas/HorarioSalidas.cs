namespace ConviTEC.Core.Rutas;

public static class HorarioSalidas
{
    private static readonly TimeSpan SalidaManana = new(11, 0, 0);
    private static readonly TimeSpan SalidaTarde = new(15, 0, 0);

    public static DateTime ProximaSalida(DateTime ahora)
    {
        DateTime fecha = ahora.Date;
        if (ahora.TimeOfDay <= SalidaManana)
            return fecha.Add(SalidaManana);
        if (ahora.TimeOfDay <= SalidaTarde)
            return fecha.Add(SalidaTarde);
        return fecha.AddDays(1).Add(SalidaManana);
    }

    public static bool EsHoraDeSalida(DateTime fechaHora) =>
        fechaHora.TimeOfDay == SalidaManana || fechaHora.TimeOfDay == SalidaTarde;
}
