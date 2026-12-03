
namespace ConviTEC.Core.Mensajeria;

// Contenido completo del archivo de operaciones remotas.
internal class OperacionesRemotasDto
{
    public required OperacionProcesadaDto[] Operaciones
    {
        get;
        set;
    }

    public required ReservaRemotaDto[] Reservas
    {
        get;
        set;
    }
}
