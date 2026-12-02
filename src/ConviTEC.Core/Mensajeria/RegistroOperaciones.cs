
using ConviTEC.Core.Estructuras;

namespace ConviTEC.Core.Mensajeria;

// Administra las operaciones previamente procesadas.
internal class RegistroOperaciones
{
    private readonly Lista<OperacionProcesada> _operaciones =
        new Lista<OperacionProcesada>();

    private readonly object _candado = new object();

    // Busca una respuesta previamente generada.
    public Mensaje? BuscarRespuesta(Mensaje solicitud)
    {
        lock (_candado)
        {
            for (int i = 0; i < _operaciones.Cantidad; i++)
            {
                OperacionProcesada operacion =
                    _operaciones[i];

                Mensaje original = operacion.Solicitud;

                if (original.IdMensaje != solicitud.IdMensaje ||
                    original.SedeOrigen != solicitud.SedeOrigen)
                {
                    continue;
                }

                // Verificar que sea realmente la misma solicitud.
                if (original.Tipo != solicitud.Tipo ||
                    original.IdPedido != solicitud.IdPedido ||
                    original.CodigoProducto != solicitud.CodigoProducto ||
                    original.Cantidad != solicitud.Cantidad ||
                    original.SedeDestino != solicitud.SedeDestino ||
                    original.Datos != solicitud.Datos)
                {
                    throw new InvalidDataException(
                        "El identificador del mensaje fue reutilizado " +
                        "con información diferente.");
                }

                return operacion.Respuesta;
            }

            return null;
        }
    }

    // Registra una operación ejecutada correctamente.
    public void Registrar(
        Mensaje solicitud,
        Mensaje respuesta)
    {
        lock (_candado)
        {
            if (BuscarRespuesta(solicitud) != null)
                return;

            _operaciones.Agregar(
                new OperacionProcesada(
                    solicitud,
                    respuesta));
        }
    }

    public int Cantidad
    {
        get
        {
            lock (_candado)
            {
                return _operaciones.Cantidad;
            }
        }
    }
}
