
using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Mensajeria;
using Xunit;

namespace ConviTEC.Tests;

public class SincronizadorInventarioTests
{
    private readonly Inventario _inventarioALA;
    private readonly Inventario _inventarioSJO;

    private readonly CatalogoGlobal _catalogoALA =
        new CatalogoGlobal();

    private readonly CatalogoGlobal _catalogoSJO =
        new CatalogoGlobal();

    private readonly MensajeriaSimulada _mensajeriaALA =
        new MensajeriaSimulada();

    private readonly MensajeriaSimulada _mensajeriaSJO =
        new MensajeriaSimulada();

    private readonly SincronizadorInventario _syncALA;
    private readonly SincronizadorInventario _syncSJO;

    public SincronizadorInventarioTests()
    {
        _inventarioALA = new Inventario(
            new Sede("ALA", "Alajuela", "Alajuela"));

        _inventarioSJO = new Inventario(
            new Sede("SJO", "San José", "San José"));

        _inventarioALA.AgregarProducto(
            new Producto(
                "P1", "Leche", "", "General", 1000m),
            10);

        _inventarioSJO.AgregarProducto(
            new Producto(
                "P2", "Pan", "", "General", 500m),
            20);

        _syncALA = new SincronizadorInventario(
            _inventarioALA,
            _catalogoALA,
            _mensajeriaALA,
            "ALA");

        _syncSJO = new SincronizadorInventario(
            _inventarioSJO,
            _catalogoSJO,
            _mensajeriaSJO,
            "SJO");

        ProcesadorMensajes procesadorALA =
            new ProcesadorMensajes(
                _inventarioALA,
                _mensajeriaALA,
                "ALA",
                _syncALA);

        ProcesadorMensajes procesadorSJO =
            new ProcesadorMensajes(
                _inventarioSJO,
                _mensajeriaSJO,
                "SJO",
                _syncSJO);

        procesadorALA.Iniciar();
        procesadorSJO.Iniciar();

        _mensajeriaALA.AlEnviar = mensaje =>
        {
            if (mensaje.SedeDestino == "SJO")
                _mensajeriaSJO.Recibir(mensaje);
        };

        _mensajeriaSJO.AlEnviar = mensaje =>
        {
            if (mensaje.SedeDestino == "ALA")
                _mensajeriaALA.Recibir(mensaje);
        };
    }

    [Fact]
    public void CatalogoLocal_SeActualiza()
    {
        _syncALA.ActualizarCatalogoLocal();

        Assert.Equal(
            10,
            _catalogoALA.DisponibilidadEn("P1", "ALA"));
    }

    [Fact]
    public void InventarioRemoto_SeRecibe()
    {
        _syncALA.EnviarInventario("SJO");

        Assert.NotNull(
            _catalogoSJO.BuscarProducto("P1"));

        Assert.Equal(
            10,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));
    }

    [Fact]
    public void SolicitudInventario_RecibeRespuesta()
    {
        _syncALA.SolicitarInventario("SJO");

        Assert.NotNull(
            _catalogoALA.BuscarProducto("P2"));

        Assert.Equal(
            20,
            _catalogoALA.DisponibilidadEn("P2", "SJO"));
    }

    [Fact]
    public void Reserva_ActualizaDisponibilidad()
    {
        Assert.True(
            _inventarioALA.Reservar("PED1", "P1", 4));

        _syncALA.EnviarInventario("SJO");

        Assert.Equal(
            6,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));
    }

    [Fact]
    public void Confirmacion_ActualizaCatalogo()
    {
        Assert.True(
            _inventarioALA.Reservar("PED1", "P1", 4));

        Assert.True(
            _inventarioALA.Confirmar("PED1"));

        _syncALA.EnviarInventario("SJO");

        Assert.Equal(
            6,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));

        Assert.Equal(
            6,
            _inventarioALA.Existencias("P1"));
    }

    [Fact]
    public void Liberacion_RestauraDisponibilidad()
    {
        Assert.True(
            _inventarioALA.Reservar("PED1", "P1", 4));

        _syncALA.EnviarInventario("SJO");

        Assert.Equal(
            6,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));

        _inventarioALA.Liberar("PED1");

        _syncALA.EnviarInventario("SJO");

        Assert.Equal(
            10,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));
    }

    [Fact]
    public void Sincronizacion_NoModificaInventarioLocal()
    {
        _syncALA.EnviarInventario("SJO");

        Assert.Null(
            _inventarioSJO.BuscarProducto("P1"));

        Assert.NotNull(
            _catalogoSJO.BuscarProducto("P1"));

        Assert.Equal(
            20,
            _inventarioSJO.Existencias("P2"));
    }

    [Fact]
    public void ActualizacionDuplicada_NoDuplicaExistencias()
    {
        _syncALA.EnviarInventario("SJO");

        _syncALA.EnviarInventario("SJO");

        Assert.Equal(
            10,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));
    }

    [Fact]
    public void SincronizacionInicial_IntercambiaInventarios()
    {
        _syncALA.SincronizarAlInicio();

        Assert.Equal(
            20,
            _catalogoALA.DisponibilidadEn("P2", "SJO"));

        Assert.Equal(
            10,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));
    }

    [Fact]
    public void ReservaRemota_DifundeAutomaticamente()
    {
        Mensaje solicitud = new Mensaje
        {
            Tipo = TipoMensaje.SolicitarReserva,
            SedeOrigen = "SJO",
            SedeDestino = "ALA",
            IdPedido = "SJO-PED-001",
            CodigoProducto = "P1",
            Cantidad = 4
        };

        _mensajeriaSJO.Enviar("ALA", solicitud);

        Assert.Equal(
            6,
            _catalogoSJO.DisponibilidadEn("P1", "ALA"));

        Assert.Equal(
            6,
            _inventarioALA.Disponibilidad("P1"));
    }
}
