
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Mensajeria;
using Xunit;

namespace ConviTEC.Tests;

public class GestorSolicitudesTests : IDisposable
{
    private readonly Inventario _inventarioSJO;

    private readonly MensajeriaSimulada _mensajeriaALA;
    private readonly MensajeriaSimulada _mensajeriaSJO;

    private readonly GestorSolicitudes _gestorALA;

    public GestorSolicitudesTests()
    {
        Inventario inventarioALA = new Inventario(
            new Sede("ALA", "Alajuela", "Alajuela"));

        _inventarioSJO = new Inventario(
            new Sede("SJO", "San José", "San José"));

        _inventarioSJO.AgregarProducto(
            new Producto(
                "P1", "Leche", "", "General", 1000m),
            10);

        _mensajeriaALA = new MensajeriaSimulada();
        _mensajeriaSJO = new MensajeriaSimulada();

        ProcesadorMensajes procesadorALA =
            new ProcesadorMensajes(
                inventarioALA,
                _mensajeriaALA,
                "ALA");

        ProcesadorMensajes procesadorSJO =
            new ProcesadorMensajes(
                _inventarioSJO,
                _mensajeriaSJO,
                "SJO");

        _gestorALA = new GestorSolicitudes(
            _mensajeriaALA,
            procesadorALA,
            "ALA");

        procesadorALA.Iniciar();
        procesadorSJO.Iniciar();

        // Conectar las dos sedes virtuales.
        _mensajeriaALA.AlEnviar =
            mensaje => _mensajeriaSJO.Recibir(mensaje);

        _mensajeriaSJO.AlEnviar =
            mensaje => _mensajeriaALA.Recibir(mensaje);
    }

    private static Mensaje CrearReserva()
    {
        return new Mensaje
        {
            Tipo = TipoMensaje.SolicitarReserva,
            SedeOrigen = "ALA",
            SedeDestino = "SJO",
            IdPedido = "ALA-PED-001",
            CodigoProducto = "P1",
            Cantidad = 6
        };
    }

    [Fact]
    public async Task ConsultaRemota_DevuelveDisponibilidad()
    {
        Mensaje respuesta =
            await _gestorALA.ConsultarInventarioAsync(
                "SJO", "P1");

        Assert.True(respuesta.Exitoso == true);
        Assert.Equal(10, respuesta.Cantidad);
        Assert.Equal(0, _gestorALA.CantidadPendientes);
    }

    [Fact]
    public async Task ReservaRemota_SeRealizaCorrectamente()
    {
        Mensaje respuesta =
            await _gestorALA.ReservarAsync(
                "SJO", "ALA-PED-001", "P1", 6);

        Assert.True(respuesta.Exitoso == true);

        Assert.Equal(
            4, _inventarioSJO.Disponibilidad("P1"));

        Assert.Equal(
            10, _inventarioSJO.Existencias("P1"));
    }

    [Fact]
    public async Task ConfirmacionRemota_DescuentaExistencias()
    {
        await _gestorALA.ReservarAsync(
            "SJO", "ALA-PED-001", "P1", 6);

        Mensaje respuesta =
            await _gestorALA.ConfirmarAsync(
                "SJO", "ALA-PED-001");

        Assert.True(respuesta.Exitoso == true);

        Assert.Equal(
            4, _inventarioSJO.Existencias("P1"));
    }

    [Fact]
    public async Task LiberacionRemota_RestauraDisponibilidad()
    {
        await _gestorALA.ReservarAsync(
            "SJO", "ALA-PED-001", "P1", 6);

        Mensaje respuesta =
            await _gestorALA.LiberarAsync(
                "SJO", "ALA-PED-001");

        Assert.True(respuesta.Exitoso == true);

        Assert.Equal(
            10, _inventarioSJO.Disponibilidad("P1"));
    }

    [Fact]
    public async Task SinRespuesta_LanzaTimeout()
    {
        // Simular una sede que no recibe mensajes.
        _mensajeriaALA.AlEnviar = null;

        Mensaje solicitud = CrearReserva();

        await Assert.ThrowsAsync<TimeoutException>(
            () => _gestorALA.SolicitarAsync(
                solicitud,
                TimeSpan.FromMilliseconds(50),
                maxIntentos: 2));

        Assert.Equal(2, _mensajeriaALA.Enviados.Length);
        Assert.Equal(0, _gestorALA.CantidadPendientes);
    }

    [Fact]
    public async Task Reintentos_ConservanIdentificador()
    {
        _mensajeriaALA.AlEnviar = null;

        Mensaje solicitud = CrearReserva();

        await Assert.ThrowsAsync<TimeoutException>(
            () => _gestorALA.SolicitarAsync(
                solicitud,
                TimeSpan.FromMilliseconds(50),
                maxIntentos: 3));

        Assert.Equal(3, _mensajeriaALA.Enviados.Length);

        foreach (Mensaje enviado in _mensajeriaALA.Enviados)
        {
            Assert.Equal(
                solicitud.IdMensaje,
                enviado.IdMensaje);
        }
    }

    [Fact]
    public async Task RespuestaPerdida_ReintentoNoDuplicaReserva()
    {
        int respuestas = 0;

        // Descartar únicamente la primera respuesta.
        _mensajeriaSJO.AlEnviar = mensaje =>
        {
            respuestas++;

            if (respuestas > 1)
                _mensajeriaALA.Recibir(mensaje);
        };

        Mensaje respuesta =
            await _gestorALA.SolicitarAsync(
                CrearReserva(),
                TimeSpan.FromMilliseconds(50),
                maxIntentos: 3);

        Assert.True(respuesta.Exitoso == true);
        Assert.Equal(2, respuestas);

        Assert.Equal(
            4, _inventarioSJO.Disponibilidad("P1"));

        Assert.Equal(
            10, _inventarioSJO.Existencias("P1"));

        Assert.Equal(0, _gestorALA.CantidadPendientes);
    }

    [Fact]
    public async Task CorrelacionIncorrecta_SeIgnora()
    {
        _mensajeriaALA.AlEnviar = solicitud =>
        {
            Mensaje respuestaIncorrecta = new Mensaje
            {
                Tipo = TipoMensaje.RespuestaReserva,
                SedeOrigen = "SJO",
                SedeDestino = "ALA",
                IdCorrelacion = "ID-INCORRECTO",
                IdPedido = solicitud.IdPedido,
                CodigoProducto = solicitud.CodigoProducto,
                Exitoso = true
            };

            _mensajeriaALA.Recibir(respuestaIncorrecta);
        };

        await Assert.ThrowsAsync<TimeoutException>(
            () => _gestorALA.SolicitarAsync(
                CrearReserva(),
                TimeSpan.FromMilliseconds(50),
                maxIntentos: 1));

        Assert.Equal(0, _gestorALA.CantidadPendientes);
    }

    [Fact]
    public async Task Cancelacion_LimpiaSolicitudPendiente()
    {
        _mensajeriaALA.AlEnviar = null;

        using CancellationTokenSource cts =
            new CancellationTokenSource();

        cts.CancelAfter(50);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => _gestorALA.SolicitarAsync(
                CrearReserva(),
                TimeSpan.FromSeconds(5),
                maxIntentos: 3,
                cancellationToken: cts.Token));

        Assert.Equal(0, _gestorALA.CantidadPendientes);
    }

    public void Dispose()
    {
        _gestorALA.Dispose();
    }
}
