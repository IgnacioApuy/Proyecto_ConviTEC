using ConviTEC.Core.Rutas;

namespace ConviTEC.Core.Contratos;

public interface IGestorRutas
{
    string[] ObtenerDestinos();
    bool EsAlcanzable(string origen, string destino);
    int TiempoMinimo(string origen, string destino);
    ResultadoRuta CalcularRuta(string origen, string destino);
    ResultadoRecorrido PlanificarRecorrido(string origen, EntregaPendiente[] entregas);
}