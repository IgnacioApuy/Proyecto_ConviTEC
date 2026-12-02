
using ConviTEC.Core.Estructuras;

namespace ConviTEC.Core.Pedidos;

// Agrupa los resultados de una operación distribuida.
public class ResultadoPlanReservas
{
    private readonly Lista<ResultadoOperacionSede>
        _resultados = new Lista<ResultadoOperacionSede>();

    public ResultadoOperacionSede[] Resultados =>
        _resultados.ToArray();

    public void Agregar(ResultadoOperacionSede resultado)
    {
        ArgumentNullException.ThrowIfNull(resultado);

        _resultados.Agregar(resultado);
    }

    public bool TodoExitoso
    {
        get
        {
            for (int i = 0; i < _resultados.Cantidad; i++)
            {
                if (!_resultados[i].Exitoso)
                    return false;
            }

            return true;
        }
    }

    public bool TieneResultadosDesconocidos
    {
        get
        {
            for (int i = 0; i < _resultados.Cantidad; i++)
            {
                if (_resultados[i].ResultadoDesconocido)
                    return true;
            }

            return false;
        }
    }

    public string[] ObtenerSedesFallidas()
    {
        Lista<string> sedes = new Lista<string>();

        for (int i = 0; i < _resultados.Cantidad; i++)
        {
            if (!_resultados[i].Exitoso)
            {
                sedes.Agregar(
                    _resultados[i].CodigoSede);
            }
        }

        return sedes.ToArray();
    }
}
