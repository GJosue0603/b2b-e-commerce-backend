using b2b_e_commerce_models;

namespace b2b_e_commerce_utilities
{
    public static class MapeadorDeCategorias
    {
        public static RespuestaDeCategoria ARespuestaDeCategoria(Categoria categoria)
        {
            return new RespuestaDeCategoria
            {
                Id = categoria.Id,
                Nombre = categoria.Nombre,
                Descripcion = categoria.Descripcion
            };
        }
    }
}
