using ConviTEC.Core.Rutas;

namespace ConviTEC.Tests;

public class RutasTests
{
    [Fact]
    public void Dijkstra_EncuentraCaminoMinimoYReconstruyeRutaDe80Minutos()
    {
        GestorRutas gestor = GestorRutas.Cargar(BuscarArchivoRutas());

        ResultadoRuta resultado = gestor.CalcularRuta("Alajuela", "Cartago");

        Assert.Equal(80, resultado.TiempoMinutos);
        Assert.Equal(new[] { "Alajuela", "San José", "Cartago" }, resultado.Camino);
        Assert.Equal("Alajuela", resultado.Origen);
        Assert.Equal("Cartago", resultado.Destino);
    }

    [Fact]
    public void Dijkstra_DevuelveCeroParaMismoOrigenYDestino()
    {
        Grafo grafo = Grafo.CargarJson("""
            {
              "vertices": ["Alajuela", "Heredia"],
              "rutas": [
                { "origen": "Alajuela", "destino": "Heredia", "tiempoMinutos": 20 }
              ]
            }
            """);

        ResultadoRuta resultado = grafo.CalcularRuta("Alajuela", "Alajuela");

        Assert.Equal(0, resultado.TiempoMinutos);
        Assert.Equal(new[] { "Alajuela" }, resultado.Camino);
    }

    [Fact]
    public void DestinosDeGuanacasteQuedanInalcanzablesDesdeElRestoDeLaRed()
    {
        GestorRutas gestor = GestorRutas.Cargar(BuscarArchivoRutas());

        Assert.False(gestor.EsAlcanzable("Alajuela", "Liberia"));
        Assert.Equal(-1, gestor.TiempoMinimo("San José", "Cañas"));
        Assert.True(gestor.EsAlcanzable("Liberia", "Cañas"));
    }

    [Fact]
    public void CargarJson_AdmiteGrafoVacio()
    {
        Grafo grafo = Grafo.CargarJson("""{"vertices":[],"rutas":[]}""");

        Assert.Equal(0, grafo.CantidadVertices);
        Assert.Empty(grafo.ObtenerVertices());
    }

    [Theory]
    [InlineData("""{"vertices":["A","B"],"rutas":[{"origen":"A","destino":"B","tiempoMinutos":-1}]}""")]
    [InlineData("""{"vertices":["A","B"],"rutas":[{"origen":"A","destino":"B","tiempoMinutos":0}]}""")]
    [InlineData("""{"vertices":["A","B"],"rutas":[{"origen":"A","destino":"B","tiempoMinutos":5},{"origen":"B","destino":"A","tiempoMinutos":6}]}""")]
    [InlineData("""{"vertices":["A","B"],"rutas":[{"origen":"A","destino":"C","tiempoMinutos":5}]}""")]
    [InlineData("""{"vertices":["A","A"],"rutas":[]}""")]
    [InlineData("""{"vertices":["A","B"],"rutas":[{"origen":"A","destino":"B"}]}""")]
    public void CargarJson_RechazaDatosInvalidos(string json)
    {
        Assert.Throws<InvalidDataException>(() => Grafo.CargarJson(json));
    }

    [Fact]
    public void CargarJson_RechazaDuplicadoDeRutaAunqueCambieLaDireccion()
    {
        const string json = """
            {
              "vertices": ["A", "B"],
              "rutas": [
                { "origen": "A", "destino": "B", "tiempoMinutos": 5 },
                { "origen": "B", "destino": "A", "tiempoMinutos": 5 }
              ]
            }
            """;

        InvalidDataException error = Assert.Throws<InvalidDataException>(() => Grafo.CargarJson(json));
        Assert.Contains("duplicada", error.Message);
    }

    [Fact]
    public void CargarJson_RechazaVerticesDuplicadosSinDistinguirMayusculasNiEspacios()
    {
        const string json = """{"vertices":["Alajuela"," alajuela "],"rutas":[]}""";

        Assert.Throws<InvalidDataException>(() => Grafo.CargarJson(json));
    }

    [Fact]
    public void Dijkstra_RechazaTiempoMinimoQueExcedeElRangoDeEnteros()
    {
        Grafo grafo = Grafo.CargarJson("""
            {
              "vertices": ["A", "B", "C"],
              "rutas": [
                { "origen": "A", "destino": "B", "tiempoMinutos": 2147483647 },
                { "origen": "B", "destino": "C", "tiempoMinutos": 1 }
              ]
            }
            """);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            grafo.CalcularRuta("A", "C"));
        Assert.Contains("excede", error.Message);
    }

    [Fact]
    public void Constructor_RechazaMatrizNoSimetrica()
    {
        Assert.Throws<ArgumentException>(() => new Grafo(
            new[] { "A", "B" },
            new[,]
            {
                { 0, 5 },
                { 0, 0 }
            }));
    }

    [Fact]
    public void PlanificarRecorrido_EligeDestinoCercanoAgrupaYPoneTiempoPorPedido()
    {
        var gestor = new GestorRutas(Grafo.CargarJson("""
            {
              "vertices": ["Alajuela", "San José", "Heredia", "Cartago"],
              "rutas": [
                { "origen": "Alajuela", "destino": "San José", "tiempoMinutos": 35 },
                { "origen": "Alajuela", "destino": "Heredia", "tiempoMinutos": 20 },
                { "origen": "Heredia", "destino": "San José", "tiempoMinutos": 20 },
                { "origen": "San José", "destino": "Cartago", "tiempoMinutos": 45 }
              ]
            }
            """));

        ResultadoRecorrido resultado = gestor.PlanificarRecorrido("Alajuela", new[]
        {
            new EntregaPendiente("PED-C", "Cartago"),
            new EntregaPendiente("PED-H1", "Heredia"),
            new EntregaPendiente("PED-H2", "Heredia")
        });

        Assert.Equal(2, resultado.Paradas.Length);
        Assert.Equal(85, resultado.TiempoTotalMinutos);
        Assert.Equal("Heredia", resultado.Paradas[0].Destino);
        Assert.Equal(20, resultado.Paradas[0].TiempoAcumuladoMinutos);
        Assert.Equal(new[] { "PED-H1", "PED-H2" }, resultado.Paradas[0].Pedidos);
        Assert.All(resultado.Paradas[0].Entregas, entrega =>
            Assert.Equal(20, entrega.TiempoTrasladoMinutos));
        Assert.Equal(new[] { "Heredia", "San José", "Cartago" }, resultado.Paradas[1].Ruta);
        Assert.Equal(65, resultado.Paradas[1].TiempoMinutos);
        Assert.Equal(85, resultado.Paradas[1].Entregas[0].TiempoTrasladoMinutos);
    }

    [Fact]
    public void PlanificarRecorrido_RechazaPendienteInalcanzableConOrigenYDestino()
    {
        GestorRutas gestor = GestorRutas.Cargar(BuscarArchivoRutas());

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() =>
            gestor.PlanificarRecorrido("Alajuela", new[]
            {
                new EntregaPendiente("PED-1", "Liberia")
            }));

        Assert.Contains("Alajuela", error.Message);
        Assert.Contains("Liberia", error.Message);
    }

    [Fact]
    public void PlanificarRecorrido_RechazaIdsDuplicadosSinDistinguirMayusculas()
    {
        GestorRutas gestor = GestorRutas.Cargar(BuscarArchivoRutas());

        Assert.Throws<ArgumentException>(() =>
            gestor.PlanificarRecorrido("Alajuela", new[]
            {
                new EntregaPendiente("PED-1", "Heredia"),
                new EntregaPendiente("ped-1", "Cartago")
            }));
    }

    [Fact]
    public void PlanificarRecorrido_SinPendientesDevuelveResultadoVacio()
    {
        GestorRutas gestor = GestorRutas.Cargar(BuscarArchivoRutas());

        ResultadoRecorrido resultado = gestor.PlanificarRecorrido("Alajuela", Array.Empty<EntregaPendiente>());

        Assert.Empty(resultado.Paradas);
        Assert.Equal(0, resultado.TiempoTotalMinutos);
    }

    [Fact]
    public void PlanificarRecorrido_SinPendientesRechazaOrigenInexistente()
    {
        var gestor = new GestorRutas(Grafo.CargarJson("""{"vertices":[],"rutas":[]}"""));

        Assert.Throws<ArgumentException>(() =>
            gestor.PlanificarRecorrido("Alajuela", Array.Empty<EntregaPendiente>()));
    }

    [Theory]
    [InlineData(10, 59, 11, 0, 0)]
    [InlineData(11, 0, 11, 0, 0)]
    [InlineData(11, 1, 15, 0, 0)]
    [InlineData(15, 0, 15, 0, 0)]
    [InlineData(15, 1, 11, 1, 0)]
    public void HorarioSalidas_CalculaProximaSalida(int hora, int minuto, int horaEsperada, int diasDespues, int minutoEsperado)
    {
        var ahora = new DateTime(2026, 11, 30, hora, minuto, 0);

        DateTime proxima = HorarioSalidas.ProximaSalida(ahora);

        Assert.Equal(horaEsperada, proxima.Hour);
        Assert.Equal(minutoEsperado, proxima.Minute);
        Assert.Equal(ahora.Date.AddDays(diasDespues), proxima.Date);
    }

    [Theory]
    [InlineData(11, 0, true)]
    [InlineData(15, 0, true)]
    [InlineData(11, 1, false)]
    [InlineData(15, 1, false)]
    public void HorarioSalidas_ValidaSoloLasDosSalidasProgramadas(int hora, int minuto, bool esSalida)
    {
        var fechaHora = new DateTime(2026, 11, 30, hora, minuto, 0);

        Assert.Equal(esSalida, HorarioSalidas.EsHoraDeSalida(fechaHora));
    }

    private static string BuscarArchivoRutas()
    {
        DirectoryInfo? directorio = new(AppContext.BaseDirectory);
        while (directorio != null)
        {
            string ruta = Path.Combine(directorio.FullName, "data", "rutas.json");
            if (File.Exists(ruta))
                return ruta;
            directorio = directorio.Parent;
        }

        throw new FileNotFoundException("No se encontró data/rutas.json desde la carpeta de pruebas.");
    }
}