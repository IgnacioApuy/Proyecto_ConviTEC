namespace ConviTEC.Core.Inventarios;

public class Reserva
{
    public string IdPedido { get; }
    public string Codigo { get; }
    public int Cantidad { get; }

    public Reserva(string idPedido, string codigo, int cantidad)
    {
        IdPedido = idPedido;
        Codigo = codigo;
        Cantidad = cantidad;
    }
}
