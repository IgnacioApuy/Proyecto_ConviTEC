
using ConviTEC.Core.Contratos;

namespace ConviTEC.Core.Mensajeria;

// Permite guardar y recuperar las operaciones remotas.
public class PersistenciaOperacionesRemotas : IPersistible
{
    private readonly ProcesadorMensajes _procesador;

    public PersistenciaOperacionesRemotas(
        ProcesadorMensajes procesador)
    {
        ArgumentNullException.ThrowIfNull(procesador);

        _procesador = procesador;
    }

    public string NombreArchivo =>
        "operaciones-remotas.json";

    public string Serializar()
    {
        return _procesador.SerializarOperaciones();
    }

    public void Reconstruir(string json)
    {
        _procesador.ReconstruirOperaciones(json);
    }
}
