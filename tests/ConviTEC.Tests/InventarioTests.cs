using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using Xunit;

namespace ConviTEC.Tests;

public class InventarioTests
{
    private static Sede SedeAlajuela() => new Sede("ALA", "Alajuela", "Alajuela");

    private static Producto P(string codigo, string nombre = "Producto", decimal precio = 100m) =>
        new Producto(codigo, nombre, "", "General", precio);

    /// <summary>Inventario de prueba: P1 con 10 unidades y P2 con 5.</summary>
    private static Inventario Crear()
    {
        var inventario = new Inventario(SedeAlajuela());
        inventario.AgregarProducto(P("P1", "Leche", 1000m), 10);
        inventario.AgregarProducto(P("P2", "Pan", 500m), 5);
        return inventario;
    }

    // ----------------------------------------------------------- Catálogo y existencias

    [Fact]
    public void InventarioVacio_Consultas_DevuelvenCeroONulo()
    {
        var inventario = new Inventario(SedeAlajuela());

        Assert.Equal(0, inventario.CantidadProductos);
        Assert.Equal(0, inventario.Disponibilidad("P1"));
        Assert.Equal(0, inventario.Existencias("P1"));
        Assert.Null(inventario.BuscarProducto("P1"));
        Assert.Empty(inventario.ObtenerCatalogo());
        Assert.Empty(inventario.ObtenerLineas());
        Assert.False(inventario.Confirmar("PED-1"));
    }

    [Fact]
    public void Constructor_SedeNula_LanzaArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new Inventario(null!));
    }

    [Fact]
    public void AgregarProducto_RegistraCatalogoYExistencias()
    {
        var inventario = Crear();

        Assert.Equal(2, inventario.CantidadProductos);
        Assert.Equal("Leche", inventario.BuscarProducto("P1")!.Nombre);
        Assert.Equal(10, inventario.Existencias("P1"));
        Assert.Equal(10, inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void AgregarProducto_CodigoDuplicado_SeRechazaYNoCambiaLasExistencias()
    {
        var inventario = Crear();

        Assert.False(inventario.AgregarProducto(P("P1", "Otro"), 99));

        Assert.Equal("Leche", inventario.BuscarProducto("P1")!.Nombre);
        Assert.Equal(10, inventario.Existencias("P1"));
    }

    [Fact]
    public void AgregarProducto_ExistenciasNegativas_LanzaArgumentOutOfRange()
    {
        var inventario = new Inventario(SedeAlajuela());

        Assert.Throws<ArgumentOutOfRangeException>(() => inventario.AgregarProducto(P("P1"), -1));
        Assert.Equal(0, inventario.CantidadProductos);
    }

    [Fact]
    public void ActualizarProducto_CambiaLosDatosPeroNoLasExistencias()
    {
        var inventario = Crear();

        Assert.True(inventario.ActualizarProducto(P("P1", "Leche light", 1300m)));
        Assert.False(inventario.ActualizarProducto(P("P9")));

        Assert.Equal(1300m, inventario.BuscarProducto("P1")!.Precio);
        Assert.Equal(10, inventario.Existencias("P1"));
    }

    [Fact]
    public void IncorporarUnidades_SumaAlExistente()
    {
        var inventario = Crear();

        Assert.True(inventario.IncorporarUnidades("P1", 7));

        Assert.Equal(17, inventario.Existencias("P1"));
    }

    [Fact]
    public void IncorporarUnidades_ProductoInexistente_DevuelveFalse()
    {
        var inventario = Crear();

        Assert.False(inventario.IncorporarUnidades("P9", 5));
    }

    [Fact]
    public void IncorporarUnidades_CantidadInvalida_LanzaExcepcion()
    {
        var inventario = Crear();

        Assert.Throws<ArgumentOutOfRangeException>(() => inventario.IncorporarUnidades("P1", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => inventario.IncorporarUnidades("P1", -3));
        Assert.Throws<ArgumentException>(() => inventario.IncorporarUnidades("", 3));
    }

    [Fact]
    public void Descontar_RebajaLasExistencias()
    {
        var inventario = Crear();

        Assert.True(inventario.Descontar("P1", 4));

        Assert.Equal(6, inventario.Existencias("P1"));
    }

    [Fact]
    public void Descontar_NoPermiteTocarLoReservadoNiPasarseDelStock()
    {
        var inventario = Crear();
        inventario.Reservar("PED-1", "P1", 8); // quedan 2 libres

        Assert.False(inventario.Descontar("P1", 3));   // pide más de lo libre
        Assert.False(inventario.Descontar("P9", 1));   // no existe
        Assert.True(inventario.Descontar("P1", 2));    // justo lo libre

        Assert.Equal(8, inventario.Existencias("P1"));
        Assert.Equal(0, inventario.Disponibilidad("P1"));
    }

    // ----------------------------------------------------------- Reservas

    [Fact]
    public void Reservar_RebajaLaDisponibilidadPeroNoLasExistencias()
    {
        var inventario = Crear();

        Assert.True(inventario.Reservar("PED-1", "P1", 4));

        Assert.Equal(10, inventario.Existencias("P1"));
        Assert.Equal(4, inventario.Reservado("P1"));
        Assert.Equal(6, inventario.Disponibilidad("P1"));
        Assert.True(inventario.TieneReservas("PED-1"));
    }

    [Fact]
    public void Reservar_TodoElStock_EsValidoYLuegoNoQuedaNada()
    {
        var inventario = Crear();

        Assert.True(inventario.Reservar("PED-1", "P2", 5));
        Assert.False(inventario.Reservar("PED-2", "P2", 1));

        Assert.Equal(0, inventario.Disponibilidad("P2"));
    }

    [Fact]
    public void Reservar_MasDeLoDisponible_DevuelveFalseYNoReservaNada()
    {
        var inventario = Crear();

        Assert.False(inventario.Reservar("PED-1", "P1", 11));

        Assert.Equal(0, inventario.Reservado("P1"));
        Assert.False(inventario.TieneReservas("PED-1"));
    }

    [Fact]
    public void Reservar_ProductoInexistente_DevuelveFalse()
    {
        var inventario = Crear();

        Assert.False(inventario.Reservar("PED-1", "P9", 1));
    }

    [Fact]
    public void Reservar_MismoPedidoYProductoDosVeces_SeRechazaLaSegunda()
    {
        var inventario = Crear();

        Assert.True(inventario.Reservar("PED-1", "P1", 2));
        Assert.False(inventario.Reservar("PED-1", "P1", 2));

        Assert.Equal(2, inventario.Reservado("P1"));
    }

    [Fact]
    public void Reservar_VariosPedidosYProductos_LlevaLaCuentaPorSeparado()
    {
        var inventario = Crear();

        Assert.True(inventario.Reservar("PED-1", "P1", 3));
        Assert.True(inventario.Reservar("PED-1", "P2", 1));
        Assert.True(inventario.Reservar("PED-2", "P1", 4));

        Assert.Equal(7, inventario.Reservado("P1"));
        Assert.Equal(3, inventario.Disponibilidad("P1"));
        Assert.Equal(1, inventario.Reservado("P2"));
    }

    [Fact]
    public void Reservar_ArgumentosInvalidos_LanzaExcepcion()
    {
        var inventario = Crear();

        Assert.Throws<ArgumentException>(() => inventario.Reservar("", "P1", 1));
        Assert.Throws<ArgumentException>(() => inventario.Reservar("PED-1", " ", 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => inventario.Reservar("PED-1", "P1", 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => inventario.Reservar("PED-1", "P1", -2));
    }

    [Fact]
    public void Liberar_DevuelveLasUnidadesATodosLosProductosDelPedido()
    {
        var inventario = Crear();
        inventario.Reservar("PED-1", "P1", 3);
        inventario.Reservar("PED-1", "P2", 2);
        inventario.Reservar("PED-2", "P1", 1);

        inventario.Liberar("PED-1");

        Assert.False(inventario.TieneReservas("PED-1"));
        Assert.True(inventario.TieneReservas("PED-2"));
        Assert.Equal(9, inventario.Disponibilidad("P1")); // solo queda la reserva de PED-2
        Assert.Equal(5, inventario.Disponibilidad("P2"));
        Assert.Equal(10, inventario.Existencias("P1"));   // las existencias no se tocan
    }

    [Fact]
    public void Liberar_PedidoSinReservasOVacio_NoHaceNada()
    {
        var inventario = Crear();
        inventario.Reservar("PED-1", "P1", 3);

        inventario.Liberar("PED-9");
        inventario.Liberar("");
        inventario.Liberar(null!);

        Assert.Equal(3, inventario.Reservado("P1"));
    }

    [Fact]
    public void Confirmar_DescuentaLasExistenciasYQuitaLasReservas()
    {
        var inventario = Crear();
        inventario.Reservar("PED-1", "P1", 3);
        inventario.Reservar("PED-1", "P2", 2);

        Assert.True(inventario.Confirmar("PED-1"));

        Assert.Equal(7, inventario.Existencias("P1"));
        Assert.Equal(3, inventario.Existencias("P2"));
        Assert.Equal(0, inventario.Reservado("P1"));
        Assert.Equal(7, inventario.Disponibilidad("P1"));
        Assert.False(inventario.TieneReservas("PED-1"));
    }

    [Fact]
    public void Confirmar_PedidoSinReservas_DevuelveFalse_YNoSePuedeConfirmarDosVeces()
    {
        var inventario = Crear();
        inventario.Reservar("PED-1", "P1", 3);

        Assert.False(inventario.Confirmar("PED-9"));
        Assert.True(inventario.Confirmar("PED-1"));
        Assert.False(inventario.Confirmar("PED-1")); // la segunda vez ya no hay nada que descontar

        Assert.Equal(7, inventario.Existencias("P1"));
    }

    [Fact]
    public void Confirmar_NoAfectaLasReservasDeOtrosPedidos()
    {
        var inventario = Crear();
        inventario.Reservar("PED-1", "P1", 3);
        inventario.Reservar("PED-2", "P1", 4);

        inventario.Confirmar("PED-1");

        Assert.Equal(7, inventario.Existencias("P1"));
        Assert.Equal(4, inventario.Reservado("P1"));
        Assert.Equal(3, inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void SobreventaSimultanea_Con100Pedidos_SoloSeReservaElStockReal()
    {
        var inventario = new Inventario(SedeAlajuela());
        inventario.AgregarProducto(P("P1"), 10);
        int exitos = 0;

        Parallel.For(0, 100, i =>
        {
            if (inventario.Reservar($"PED-{i}", "P1", 1))
                Interlocked.Increment(ref exitos);
        });

        Assert.Equal(10, exitos);
        Assert.Equal(10, inventario.Reservado("P1"));
        Assert.Equal(0, inventario.Disponibilidad("P1"));
    }

    [Fact]
    public void ReservarYLiberarEnParalelo_DejaElInventarioIntacto()
    {
        var inventario = new Inventario(SedeAlajuela());
        inventario.AgregarProducto(P("P1"), 50);

        Parallel.For(0, 200, i =>
        {
            string id = $"PED-{i}";
            if (inventario.Reservar(id, "P1", 1))
                inventario.Liberar(id);
        });

        Assert.Equal(50, inventario.Existencias("P1"));
        Assert.Equal(0, inventario.Reservado("P1"));
    }

    // ----------------------------------------------------------- Consulta "Inventario local"

    [Fact]
    public void ObtenerLineas_DevuelveProductoExistenciasYReservado_OrdenadoPorCodigo()
    {
        var inventario = Crear();
        inventario.Reservar("PED-1", "P2", 2);

        LineaInventario[] lineas = inventario.ObtenerLineas();

        Assert.Equal(2, lineas.Length);
        Assert.Equal("P1", lineas[0].Producto.Codigo);
        Assert.Equal(10, lineas[0].Existencias);
        Assert.Equal(10, lineas[0].Disponible);
        Assert.Equal("P2", lineas[1].Producto.Codigo);
        Assert.Equal(5, lineas[1].Existencias);
        Assert.Equal(2, lineas[1].Reservado);
        Assert.Equal(3, lineas[1].Disponible);
    }

    // ----------------------------------------------------------- Persistencia

    [Fact]
    public void SerializarYReconstruir_ConservaCatalogoExistenciasYReservas()
    {
        var original = Crear();
        original.Reservar("PED-1", "P1", 3);
        original.Reservar("PED-1", "P2", 2);
        string json = original.Serializar();

        var copia = new Inventario(SedeAlajuela());
        copia.Reconstruir(json);

        Assert.Equal(2, copia.CantidadProductos);
        Assert.Equal("Leche", copia.BuscarProducto("P1")!.Nombre);
        Assert.Equal(1000m, copia.BuscarProducto("P1")!.Precio);
        Assert.Equal(10, copia.Existencias("P1"));
        Assert.Equal(3, copia.Reservado("P1"));
        Assert.Equal(7, copia.Disponibilidad("P1"));
        Assert.True(copia.TieneReservas("PED-1"));

        // La copia debe funcionar igual que el original.
        Assert.True(copia.Confirmar("PED-1"));
        Assert.Equal(7, copia.Existencias("P1"));
    }

    [Fact]
    public void Reconstruir_ReemplazaElEstadoAnterior()
    {
        var origen = Crear();
        string json = origen.Serializar();

        var destino = new Inventario(SedeAlajuela());
        destino.AgregarProducto(P("X9"), 99);
        destino.Reconstruir(json);

        Assert.Null(destino.BuscarProducto("X9"));
        Assert.Equal(2, destino.CantidadProductos);
    }

    [Fact]
    public void Reconstruir_InventarioVacio_FuncionaYQuedaVacio()
    {
        string json = new Inventario(SedeAlajuela()).Serializar();

        var destino = Crear();
        destino.Reconstruir(json);

        Assert.Equal(0, destino.CantidadProductos);
    }

    [Fact]
    public void Reconstruir_JsonMalformadoOVacio_Lanza_YNoCambiaElEstado()
    {
        var inventario = Crear();

        Assert.Throws<InvalidDataException>(() => inventario.Reconstruir("{esto no es json"));
        Assert.Throws<InvalidDataException>(() => inventario.Reconstruir("null"));
        Assert.Throws<ArgumentException>(() => inventario.Reconstruir(""));

        Assert.Equal(2, inventario.CantidadProductos);
        Assert.Equal(10, inventario.Existencias("P1"));
    }

    [Fact]
    public void Reconstruir_ArchivoDeOtraSede_SeRechaza()
    {
        string json = Crear().Serializar();
        var otraSede = new Inventario(new Sede("LIM", "Limón", "Limón"));

        Assert.Throws<InvalidDataException>(() => otraSede.Reconstruir(json));
        Assert.Equal(0, otraSede.CantidadProductos);
    }

    [Fact]
    public void Reconstruir_ReservasMayoresQueLasExistencias_SeRechazaYNoCambiaElEstado()
    {
        var origen = Crear();
        origen.Reservar("PED-1", "P1", 5);
        string bueno = origen.Serializar();
        string malo = bueno.Replace("\"Existencias\": 10", "\"Existencias\": 3");
        Assert.NotEqual(bueno, malo); // la prueba de verdad modificó el JSON

        var destino = Crear();

        Assert.Throws<InvalidDataException>(() => destino.Reconstruir(malo));
        Assert.Equal(10, destino.Existencias("P1")); // el estado anterior sigue intacto
    }

    [Fact]
    public void Reconstruir_CodigoDeProductoDuplicado_SeRechaza()
    {
        string json = """
        {
          "CodigoSede": "ALA",
          "Productos": [
            { "Producto": { "Codigo": "P1", "Nombre": "A", "Descripcion": "", "Categoria": "C", "Precio": 1 }, "Existencias": 1 },
            { "Producto": { "Codigo": "P1", "Nombre": "B", "Descripcion": "", "Categoria": "C", "Precio": 2 }, "Existencias": 2 }
          ],
          "Reservas": []
        }
        """;

        Assert.Throws<InvalidDataException>(() => new Inventario(SedeAlajuela()).Reconstruir(json));
    }

    [Fact]
    public void Reconstruir_ReservaDeProductoInexistente_ExistenciasNegativasOProductoInvalido_SeRechaza()
    {
        string reservaHuerfana = """
        { "CodigoSede": "ALA", "Productos": [],
          "Reservas": [ { "IdPedido": "PED-1", "Codigo": "P9", "Cantidad": 1 } ] }
        """;
        string existenciasNegativas = """
        { "CodigoSede": "ALA",
          "Productos": [ { "Producto": { "Codigo": "P1", "Nombre": "A", "Descripcion": "", "Categoria": "C", "Precio": 1 }, "Existencias": -4 } ],
          "Reservas": [] }
        """;
        string productoInvalido = """
        { "CodigoSede": "ALA",
          "Productos": [ { "Producto": { "Codigo": "", "Nombre": "A", "Descripcion": "", "Categoria": "C", "Precio": 1 }, "Existencias": 4 } ],
          "Reservas": [] }
        """;

        var inventario = new Inventario(SedeAlajuela());

        Assert.Throws<InvalidDataException>(() => inventario.Reconstruir(reservaHuerfana));
        Assert.Throws<InvalidDataException>(() => inventario.Reconstruir(existenciasNegativas));
        Assert.Throws<InvalidDataException>(() => inventario.Reconstruir(productoInvalido));
    }
}
