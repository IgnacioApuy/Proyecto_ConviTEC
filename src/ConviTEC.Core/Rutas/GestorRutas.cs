using ConviTEC.Core.Contratos;

namespace ConviTEC.Core.Rutas;

public sealed record EntregaPendiente(string IdPedido, string Destino);

public sealed record ParadaEntrega(
    string UbicacionActual,
    string Destino,
    int TiempoMinutos,
    int TiempoAcumuladoMinutos,
    string[] Ruta,
    string[] Pedidos,
    EntregaPlanificada[] Entregas);

public sealed record EntregaPlanificada(string IdPedido, string Destino, int TiempoTrasladoMinutos);
public sealed record ResultadoRecorrido(ParadaEntrega[] Paradas, int TiempoTotalMinutos);

/// <summary>Operaciones de consulta de rutas sobre el grafo de distribución.</summary>
public sealed class GestorRutas : IGestorRutas
{
    private readonly Grafo _grafo;

    public GestorRutas(Grafo grafo)
    {
        ArgumentNullException.ThrowIfNull(grafo);
        _grafo = grafo;
    }

    public static GestorRutas Cargar(string rutaArchivo)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rutaArchivo);
        string json = File.ReadAllText(rutaArchivo);
        return new GestorRutas(Grafo.CargarJson(json));
    }

    public ResultadoRuta CalcularRuta(string origen, string destino) =>
        _grafo.CalcularRuta(origen, destino);

    public string[] ObtenerDestinos() => _grafo.ObtenerVertices();

    public bool EsAlcanzable(string origen, string destino) =>
        CalcularRuta(origen, destino).TiempoMinutos >= 0;

    public int TiempoMinimo(string origen, string destino) =>
        CalcularRuta(origen, destino).TiempoMinutos;

    public ResultadoRecorrido PlanificarRecorrido(string origen, EntregaPendiente[] entregas)
    {
        ArgumentNullException.ThrowIfNull(entregas);
        if (entregas.Length == 0)
        {
            _ = CalcularRuta(origen, origen);
            return new ResultadoRecorrido(Array.Empty<ParadaEntrega>(), 0);
        }

        var pendientes = new bool[entregas.Length];
        var destinos = new string[entregas.Length];
        var ids = new string[entregas.Length];
        for (int i = 0; i < entregas.Length; i++)
        {
            if (entregas[i] == null)
                throw new ArgumentException($"La entrega #{i + 1} no puede ser nula.", nameof(entregas));
            if (string.IsNullOrWhiteSpace(entregas[i].IdPedido))
                throw new ArgumentException($"La entrega #{i + 1} no tiene identificador.", nameof(entregas));
            if (string.IsNullOrWhiteSpace(entregas[i].Destino))
                throw new ArgumentException($"La entrega #{i + 1} no tiene destino.", nameof(entregas));

            ids[i] = entregas[i].IdPedido.Trim();
            destinos[i] = entregas[i].Destino.Trim();
            pendientes[i] = true;

            for (int anterior = 0; anterior < i; anterior++)
            {
                if (string.Equals(ids[i], ids[anterior], StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException($"El pedido '{ids[i]}' está repetido.", nameof(entregas));
            }
        }

        var paradas = new ParadaEntrega[entregas.Length];
        int cantidadParadas = 0;
        int tiempoTotal = 0;
        string ubicacionActual = origen;

        while (cantidadParadas < entregas.Length)
        {
            int indiceMasCercano = -1;
            ResultadoRuta? rutaMasCercana = null;

            for (int i = 0; i < entregas.Length; i++)
            {
                if (!pendientes[i] || TieneDestinoPendienteAnterior(i, pendientes, destinos))
                    continue;

                ResultadoRuta ruta = CalcularRuta(ubicacionActual, destinos[i]);
                if (ruta.TiempoMinutos < 0)
                    throw new InvalidOperationException(
                        $"No existe ruta desde '{ubicacionActual}' hasta el destino pendiente '{destinos[i]}'.");

                if (rutaMasCercana == null || ruta.TiempoMinutos < rutaMasCercana.TiempoMinutos)
                {
                    indiceMasCercano = i;
                    rutaMasCercana = ruta;
                }
            }

            if (indiceMasCercano < 0 || rutaMasCercana == null)
                break;

            int cantidadPedidos = 0;
            for (int i = 0; i < entregas.Length; i++)
            {
                if (pendientes[i] &&
                    string.Equals(destinos[i], destinos[indiceMasCercano], StringComparison.OrdinalIgnoreCase))
                    cantidadPedidos++;
            }

            var pedidos = new string[cantidadPedidos];
            var entregasPlanificadas = new EntregaPlanificada[cantidadPedidos];
            int posicionPedido = 0;
            tiempoTotal = checked(tiempoTotal + rutaMasCercana.TiempoMinutos);
            for (int i = 0; i < entregas.Length; i++)
            {
                if (!pendientes[i] ||
                    !string.Equals(destinos[i], destinos[indiceMasCercano], StringComparison.OrdinalIgnoreCase))
                    continue;

                pedidos[posicionPedido++] = ids[i];
                entregasPlanificadas[posicionPedido - 1] = new EntregaPlanificada(
                    ids[i],
                    destinos[i],
                    tiempoTotal);
                pendientes[i] = false;
            }

            paradas[cantidadParadas++] = new ParadaEntrega(
                rutaMasCercana.Origen,
                rutaMasCercana.Destino,
                rutaMasCercana.TiempoMinutos,
                tiempoTotal,
                rutaMasCercana.Camino,
                pedidos,
                entregasPlanificadas);
            ubicacionActual = rutaMasCercana.Destino;
        }

        var resultado = new ParadaEntrega[cantidadParadas];
        Array.Copy(paradas, resultado, cantidadParadas);
        return new ResultadoRecorrido(resultado, tiempoTotal);
    }

    private static bool TieneDestinoPendienteAnterior(int indice, bool[] pendientes, string[] destinos)
    {
        for (int i = 0; i < indice; i++)
        {
            if (pendientes[i] &&
                string.Equals(destinos[i], destinos[indice], StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
}