
using ConviTEC.Core.Contratos;
using ConviTEC.Core.Estructuras;
using ConviTEC.Core.Mensajeria;

namespace ConviTEC.Tests;

// Simula el transporte de mensajes sin utilizar RabbitMQ.
internal class MensajeriaSimulada : IMensajeria
{
    private readonly Lista<Mensaje> _enviados =
        new Lista<Mensaje>();

    private Action<Mensaje>? _receptor;

    public Action<Mensaje>? AlEnviar { get; set; }

    public Mensaje[] Enviados => _enviados.ToArray();

    public void Enviar(
        string sedeDestino,
        Mensaje mensaje)
    {
        if (mensaje.SedeDestino != sedeDestino)
            throw new ArgumentException(
                "El destino del mensaje no coincide.");

        _enviados.Agregar(mensaje);

        AlEnviar?.Invoke(mensaje);
    }

    public void SuscribirRecepcion(
        Action<Mensaje> alRecibir)
    {
        ArgumentNullException.ThrowIfNull(alRecibir);

        _receptor = alRecibir;
    }

    // Simula la llegada de un mensaje.
    public void Recibir(Mensaje mensaje)
    {
        if (_receptor == null)
            throw new InvalidOperationException(
                "No existe un receptor registrado.");

        _receptor(mensaje);
    }

    public void Limpiar()
    {
        _enviados.Limpiar();
    }
}
