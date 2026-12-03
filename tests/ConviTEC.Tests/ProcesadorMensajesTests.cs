
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Mensajeria;
using Xunit;

namespace ConviTEC.Tests;

public class ProcesadorMensajesTests
{
    private readonly Inventario _inventario;
    private readonly MensajeriaSimulada _mensajeria;
    private readonly ProcesadorMensajes _procesador;

    public ProcesadorMensajesTests()
    {
        Sede sede = new Sede(
            "SJO", "San José", "San José");

        _inventario = new Inventario(sede);

        _inventario.AgregarProducto(
            new Producto(
                "P1", "Leche", "", "General", 1000m),
            10);

        _mensajeria = new MensajeriaSimulada();

        _procesador = new ProcesadorMensajes(
            _inventario,
            _mensajeria,
            "SJO");

        _procesador.Iniciar();
    }

    private static Mensaje CrearSolicitud(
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
        Mensaje[] enviados = _mensajeria.Enviados;

        return enviados[enviados.Length - 1];
    }

    [Fact]
    public void ConsultaInventario_DevuelveDisponibilidad()
    {
        Mensaje solicitud = CrearSolicitud(
            TipoMensaje.ConsultarInventario, "P1");

        _mensajeria.Recibir(solicitud);

        Mensaje respuesta = UltimaRespuesta();

        Assert.Equal(
            TipoMensaje.RespuestaInventario,
            respuesta.Tipo);

        Assert.True(respuesta.Exitoso == true);
        Assert.Equal(10, respuesta.Cantidad);

        Assert.Equal(
            solicitud.IdMensaje,
            respuesta.IdCorrelacion);

        Assert.Equal("SJO", respuesta.SedeOrigen);
        Assert.Equal("ALA", respuesta.SedeDestino);
    }

    [Fact]
    public void ConsultaProductoInexistente_SeRechaza()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConsultarInventario, "P99"));

        Assert.False(UltimaRespuesta().Exitoso == true);
        Assert.Equal(0, UltimaRespuesta().Cantidad);
    }

    [Fact]
    public void ReservaValida_ReduceDisponibilidad()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 6));

        Assert.True(UltimaRespuesta().Exitoso == true);

        Assert.Equal(10, _inventario.Existencias("P1"));
        Assert.Equal(4, _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void ReservaInsuficiente_SeRechaza()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 15));

        Assert.False(UltimaRespuesta().Exitoso == true);

        Assert.Equal(10, _inventario.Existencias("P1"));
        Assert.Equal(10, _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void Confirmacion_DescuentaExistencias()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 6));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConfirmarReserva));

        Assert.True(UltimaRespuesta().Exitoso == true);

        Assert.Equal(4, _inventario.Existencias("P1"));
        Assert.Equal(4, _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void Liberacion_RestauraDisponibilidad()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 6));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.LiberarReserva));

        Assert.True(UltimaRespuesta().Exitoso == true);

        Assert.Equal(10, _inventario.Existencias("P1"));
        Assert.Equal(10, _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void ReservaDuplicada_NoReservaDosVeces()
    {
        Mensaje solicitud = CrearSolicitud(
            TipoMensaje.SolicitarReserva, "P1", 3);

        _mensajeria.Recibir(solicitud);

        Mensaje primera = UltimaRespuesta();

        _mensajeria.Recibir(solicitud);

        Mensaje segunda = UltimaRespuesta();

        Assert.True(primera.Exitoso == true);
        Assert.True(segunda.Exitoso == true);

        Assert.Equal(
            primera.IdMensaje,
            segunda.IdMensaje);

        Assert.Equal(10, _inventario.Existencias("P1"));
        Assert.Equal(7, _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void ConfirmacionDuplicada_NoDescuentaDosVeces()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 3));

        Mensaje confirmacion = CrearSolicitud(
            TipoMensaje.ConfirmarReserva);

        _mensajeria.Recibir(confirmacion);
        _mensajeria.Recibir(confirmacion);

        Assert.True(UltimaRespuesta().Exitoso == true);
        Assert.Equal(7, _inventario.Existencias("P1"));
    }

    [Fact]
    public void ConfirmacionConNuevoId_NoDescuentaDosVeces()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 3));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConfirmarReserva));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConfirmarReserva));

        Assert.True(UltimaRespuesta().Exitoso == true);
        Assert.Equal(7, _inventario.Existencias("P1"));
    }

    [Fact]
    public void ReservaPosteriorALiberacion_SeRechaza()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.LiberarReserva));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 6));

        Assert.False(UltimaRespuesta().Exitoso == true);
        Assert.Equal(10, _inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void LiberacionPosteriorAConfirmacion_SeRechaza()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 3));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConfirmarReserva));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.LiberarReserva));

        Assert.False(UltimaRespuesta().Exitoso == true);
        Assert.Equal(7, _inventario.Existencias("P1"));
    }

    [Fact]
    public void ConsultaEstado_DevuelveEstadoConfirmado()
    {
        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.SolicitarReserva, "P1", 3));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConfirmarReserva));

        _mensajeria.Recibir(
            CrearSolicitud(
                TipoMensaje.ConsultarEstadoReserva));

        Assert.Equal(
            TipoMensaje.RespuestaEstadoReserva,
            UltimaRespuesta().Tipo);

        Assert.Equal(
            "Confirmada",
            UltimaRespuesta().Datos);
    }

    [Fact]
    public void IdReutilizadoConDatosDiferentes_LanzaExcepcion()
    {
        Mensaje original = CrearSolicitud(
            TipoMensaje.SolicitarReserva, "P1", 3);

        _mensajeria.Recibir(original);

        Mensaje modificado = new Mensaje
        {
            IdMensaje = original.IdMensaje,
            Tipo = original.Tipo,
            SedeOrigen = original.SedeOrigen,
            SedeDestino = original.SedeDestino,
            IdPedido = original.IdPedido,
            CodigoProducto = original.CodigoProducto,
            Cantidad = 8
        };

        Assert.Throws<InvalidDataException>(
            () => _mensajeria.Recibir(modificado));

        Assert.Equal(7, _inventario.Disponibilidad("P1"));
    }
}
