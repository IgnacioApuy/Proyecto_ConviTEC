
using ConviTEC.Core.Mensajeria;

namespace ConviTEC.Core.Contratos;

// Define el contrato de comunicación entre sedes.
public interface IMensajeria
{
    // Envía un mensaje a otra sede.
    void Enviar(string sedeDestino, Mensaje mensaje);

    // Registra el método que procesará los mensajes recibidos.
    void SuscribirRecepcion(Action<Mensaje> alRecibir);
}
