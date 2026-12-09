using b2b_e_commerce_models;

namespace b2b_e_commerce_utilities
{
    public static class UtilidadesPaginacion
    {
        public static bool EsValida(int numeroDePagina, int cantidadPorPagina)
        {
            return numeroDePagina >= 1 && cantidadPorPagina is >= 1 and <= Constantes.MAXIMO_RESULTADOS_POR_PAGINA
                && ((long)numeroDePagina - 1) * cantidadPorPagina <= int.MaxValue;
        }
    }
}
