using ConviTEC.Core.Inventarios;
using ConviTEC.Core.Modelo;
using ConviTEC.Core.Persistencia;
using Xunit;

namespace ConviTEC.Tests;

/// <summary>Pruebas de integración de mis módulos con el ServicioPersistencia y el GestorArchivos de Ignacio.</summary>
public class PersistenciaInventarioTests : IDisposable
{
    private readonly string _carpeta = Path.Combine(Path.GetTempPath(), "convitec_inv_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_carpeta))
            Directory.Delete(_carpeta, true);
    }

    private static Producto P(string codigo, string nombre = "Producto", decimal precio = 100m) =>
        new Producto(codigo, nombre, "", "General", precio);

    // Arranca una "sede" como lo hará Program.cs: crea el servicio, crea los módulos y los registra.
    private (ServicioPersistencia servicio, Inventario inventario, CatalogoGlobal global, HistorialVentas ventas) ArrancarSede()
    {
        var servicio = new ServicioPersistencia(new GestorArchivos(_carpeta));
        var inventario = new Inventario(new Sede("ALA", "Alajuela", "Alajuela"), servicio);
        var global = new CatalogoGlobal(servicio);
        var ventas = new HistorialVentas("ALA", servicio);

        servicio.Registrar(global);
        servicio.Registrar(inventario);
        servicio.Registrar(ventas);

        return (servicio, inventario, global, ventas);
    }

    [Fact]
    public void LosModulos_TienenNombresDeArchivoDistintos()
    {
        var (_, inventario, global, ventas) = ArrancarSede();

        Assert.Equal("inventario.json", inventario.NombreArchivo);
        Assert.Equal("catalogo-global.json", global.NombreArchivo);
        Assert.Equal("ventas.json", ventas.NombreArchivo);
    }

    [Fact]
    public void PrimerArranque_SinArchivos_TodoQuedaVacio()
    {
        var (servicio, inventario, global, ventas) = ArrancarSede();

        ResultadoCarga[] resultados = servicio.CargarTodo();

        Assert.Equal(3, resultados.Length);
        foreach (ResultadoCarga r in resultados)
            Assert.Equal(EstadoCarga.SinArchivo, r.Estado);

        Assert.Equal(0, inventario.CantidadProductos);
        Assert.Equal(0, global.Cantidad);
        Assert.Equal(0, ventas.Cantidad);
    }

    [Fact]
    public void CadaCambio_SeGuardaEnDisco()
    {
        var (_, inventario, global, ventas) = ArrancarSede();

        inventario.AgregarProducto(P("P1"), 10);
        Assert.True(File.Exists(Path.Combine(_carpeta, "inventario.json")));

        global.ActualizarDisponibilidad("SJO", P("P1"), 4);
        Assert.True(File.Exists(Path.Combine(_carpeta, "catalogo-global.json")));

        ventas.Registrar(new Venta("PED-1", DateTime.Now, "ALA", 30, new[] { new DetalleVenta("P1", "Producto", 1, 100m) }));
        Assert.True(File.Exists(Path.Combine(_carpeta, "ventas.json")));

        // Una reserva también debe quedar guardada sin llamar a nada más.
        inventario.Reservar("PED-1", "P1", 3);
        Assert.Contains("PED-1", File.ReadAllText(Path.Combine(_carpeta, "inventario.json")));
    }

    [Fact]
    public void ReiniciarLaSede_RecuperaInventarioReservasCatalogoGlobalYVentas()
    {
        var (_, inventario, global, ventas) = ArrancarSede();
        inventario.AgregarProducto(P("P1", "Leche", 1000m), 10);
        inventario.AgregarProducto(P("P2", "Pan", 500m), 5);
        inventario.Reservar("PED-1", "P1", 3);
        inventario.Reservar("PED-2", "P2", 2);
        inventario.Confirmar("PED-2");            // descuenta 2 de P2 y queda guardado
        global.AplicarSincronizacion("ALA", inventario.ObtenerLineas());
        global.ActualizarDisponibilidad("SJO", P("P1", "Leche", 1000m), 8);
        ventas.Registrar(new Venta("PED-2", new DateTime(2026, 11, 27, 11, 0, 0), "ALA", 55,
            new[] { new DetalleVenta("P2", "Pan", 2, 500m) }));

        // "Se cierra y se vuelve a abrir": módulos nuevos y vacíos sobre la misma carpeta de datos.
        var (servicio2, inventario2, global2, ventas2) = ArrancarSede();
        ResultadoCarga[] resultados = servicio2.CargarTodo();

        foreach (ResultadoCarga r in resultados)
            Assert.Equal(EstadoCarga.Cargado, r.Estado);

        Assert.Equal(2, inventario2.CantidadProductos);
        Assert.Equal(10, inventario2.Existencias("P1"));
        Assert.Equal(3, inventario2.Reservado("P1"));
        Assert.Equal(7, inventario2.Disponibilidad("P1"));
        Assert.Equal(3, inventario2.Existencias("P2"));      // 5 - 2 confirmados
        Assert.Equal(0, inventario2.Reservado("P2"));
        Assert.Equal(7, global2.DisponibilidadEn("P1", "ALA"));
        Assert.Equal(8, global2.DisponibilidadEn("P1", "SJO"));
        Assert.Equal(1, ventas2.Cantidad);
        Assert.Equal(1000m, ventas2.BuscarPorPedido("PED-2")!.MontoTotal);
        Assert.False(ventas2.Registrar(ventas2.BuscarPorPedido("PED-2")!)); // el pedido ya estaba registrado
    }

    [Fact]
    public void ArchivoCorrupto_LaSedeNoArranca_YNoSeSobrescribeElArchivo()
    {
        var (_, inventario, _, _) = ArrancarSede();
        inventario.AgregarProducto(P("P1"), 10);
        string ruta = Path.Combine(_carpeta, "inventario.json");
        File.WriteAllText(ruta, "{esto está dañado");

        var (servicio2, _, _, _) = ArrancarSede();

        Assert.Throws<InvalidDataException>(() => servicio2.CargarTodo());
        Assert.Equal("{esto está dañado", File.ReadAllText(ruta));
    }

    [Fact]
    public void ArchivoConReservasMayoresQueLasExistencias_LaSedeNoArranca()
    {
        var (_, inventario, _, _) = ArrancarSede();
        inventario.AgregarProducto(P("P1"), 10);
        inventario.Reservar("PED-1", "P1", 5);
        string ruta = Path.Combine(_carpeta, "inventario.json");
        string bueno = File.ReadAllText(ruta);
        string malo = bueno.Replace("\"Existencias\": 10", "\"Existencias\": 2");
        Assert.NotEqual(bueno, malo);
        File.WriteAllText(ruta, malo);

        var (servicio2, _, _, _) = ArrancarSede();

        Assert.Throws<InvalidDataException>(() => servicio2.CargarTodo());
    }

    [Fact]
    public void ModuloConServicio_PeroSinRegistrar_FallaAlGuardar()
    {
        // Program.cs debe llamar persistencia.Registrar(modulo) ANTES de usarlo: así se detecta el olvido.
        var servicio = new ServicioPersistencia(new GestorArchivos(_carpeta));
        var inventario = new Inventario(new Sede("ALA", "Alajuela", "Alajuela"), servicio);

        Assert.Throws<InvalidOperationException>(() => inventario.AgregarProducto(P("P1"), 1));
    }
}
