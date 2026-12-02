
using System.Text.Json;
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Mensajeria;
using ConviTEC.Core.Persistencia;
using Xunit;

namespace ConviTEC.Tests;

public class OperacionesRemotasPersistenciaTests : IDisposable
{
    private readonly string _carpetaDatos;

    private Inventario _inventario = null!;

    private MensajeriaSimulada _mensajeria = null!;

    private ProcesadorMensajes _procesador = null!;

    private ServicioPersistencia _persistencia = null!;

    public OperacionesRemotasPersistenciaTests()
    {
        _carpetaDatos = Path.Combine(
            Path.GetTempPath(),
            "ConviTEC-Operaciones-" +
            Guid.NewGuid().ToString("N"));

        Directory.CreateDirectory(_carpetaDatos);

        CrearInstancia();

        _inventario.AgregarProducto(
            new Producto(
                "P1",
                "Leche",
                "",
                "General",
                1000m),
            10);

        _persistencia.Guardar(_inventario);
    }

    // Crea una nueva instancia de la sede.
    private void CrearInstancia()
    {
        GestorArchivos archivos =
            new GestorArchivos(_carpetaDatos);

        _persistencia =
            new ServicioPersistencia(archivos);

        Sede sede = new Sede(
            "SJO",
            "San José",
            "San José");

        _inventario = new Inventario(
            sede,
            _persistencia);

        _mensajeria = new MensajeriaSimulada();

        _procesador = new ProcesadorMensajes(
            _inventario,
            _mensajeria,
            "SJO",
            persistencia: _persistencia);

        _persistencia.Registrar(_inventario);

        _persistencia.Registrar(
            _procesador.PersistenciaRemota);

        _persistencia.CargarTodo();

        _procesador.Iniciar();
    }

    // Simula el reinicio de la aplicación.
    private void ReiniciarSede()
    {
        CrearInstancia();
    }

    private Mensaje CrearSolicitud(
        TipoMensaje tipo,
        string? codigo = null,
        int cantidad = 0)
    {
        return new Mensaje
        {
            Tipo = tipo,
            SedeOrigen = "ALA",
            SedeDestino = "SJO",
            IdPedido = "ALA-PED-001",
            CodigoProducto = codigo,
            Cantidad = cantidad
        };
    }

    private Mensaje UltimaRespuesta()
    {
        Mensaje[] enviados =
            _mensajeria.Enviados;

        Assert.NotEmpty(enviados);

        return enviados[enviados.Length - 1];
    }

    private void ReservarProducto()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva,
                "P1",
                4));

        Assert.True(
            UltimaRespuesta().Exitoso == true);
    }

    private string? ConsultarEstado()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConsultarEstadoReserva));

        return UltimaRespuesta().Datos;
    }

    [Fact]
    public void Persistencia_RecuperaReserva()
    {
        ReservarProducto();

        ReiniciarSede();

        Assert.Equal(
            "Reservada",
            ConsultarEstado());

        Assert.Equal(
            6,
            _inventario.Disponibilidad("P1"));

        Assert.Equal(
            10,
            _inventario.Existencias("P1"));
    }

    [Fact]
    public void Persistencia_RecuperaConfirmacion()
    {
        ReservarProducto();

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConfirmarReserva));

        Assert.True(
            UltimaRespuesta().Exitoso == true);

        ReiniciarSede();

        Assert.Equal(
            "Confirmada",
            ConsultarEstado());

        Assert.Equal(
            6,
            _inventario.Existencias("P1"));
    }

    [Fact]
    public void Persistencia_RecuperaLiberacion()
    {
        ReservarProducto();

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.LiberarReserva));

        ReiniciarSede();

        Assert.Equal(
            "Liberada",
            ConsultarEstado());

        Assert.Equal(
            10,
            _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void ConfirmacionDuplicada_NoDescuentaTrasReinicio()
    {
        ReservarProducto();

        Mensaje confirmacion =
            CrearSolicitud(
                TipoMensaje.ConfirmarReserva);

        _mensajeria.Recibir(confirmacion);

        Mensaje respuestaOriginal =
            UltimaRespuesta();

        Assert.Equal(
            6,
            _inventario.Existencias("P1"));

        ReiniciarSede();

        _mensajeria.Recibir(confirmacion);

        Mensaje respuestaRecuperada =
            UltimaRespuesta();

        Assert.True(
            respuestaRecuperada.Exitoso == true);

        Assert.Equal(
            respuestaOriginal.IdMensaje,
            respuestaRecuperada.IdMensaje);

        Assert.Equal(
            6,
            _inventario.Existencias("P1"));
    }

    [Fact]
    public void ReservaDuplicada_NoReservaTrasReinicio()
    {
        Mensaje reserva =
            CrearSolicitud(
                TipoMensaje.SolicitarReserva,
                "P1",
                4);

        _mensajeria.Recibir(reserva);

        Mensaje respuestaOriginal =
            UltimaRespuesta();

        ReiniciarSede();

        _mensajeria.Recibir(reserva);

        Mensaje respuestaRecuperada =
            UltimaRespuesta();

        Assert.True(
            respuestaRecuperada.Exitoso == true);

        Assert.Equal(
            respuestaOriginal.IdMensaje,
            respuestaRecuperada.IdMensaje);

        Assert.Equal(
            6,
            _inventario.Disponibilidad("P1"));

        Assert.Equal(
            10,
            _inventario.Existencias("P1"));
    }

    [Fact]
    public void ReservaPosteriorALiberacion_SeRechaza()
    {
        ReservarProducto();

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.LiberarReserva));

        ReiniciarSede();

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva,
                "P1",
                2));

        Assert.False(
            UltimaRespuesta().Exitoso == true);

        Assert.Equal(
            10,
            _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void Persistencia_JsonInvalido_LanzaExcepcion()
    {
        Assert.ThrowsAny<JsonException>(() =>
            _procesador.PersistenciaRemota
                .Reconstruir("{ JSON incorrecto"));
    }

    [Fact]
    public void Persistencia_RegistroVacio_SeRecupera()
    {
        string json =
            _procesador.PersistenciaRemota
                .Serializar();

        _procesador.PersistenciaRemota
            .Reconstruir(json);

        Assert.Equal(
            "NoRegistrada",
            ConsultarEstado());
    }

    public void Dispose()
    {
        if (Directory.Exists(_carpetaDatos))
        {
            Directory.Delete(
                _carpetaDatos,
                recursive: true);
        }
    }
}
