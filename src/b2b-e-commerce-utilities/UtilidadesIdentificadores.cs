using MongoDB.Bson;

namespace b2b_e_commerce_utilities
{
    public static class UtilidadesIdentificadores
    {
        public static string? NormalizarObjectId(string? valor)
        {
            return ObjectId.TryParse(valor, out var id) ? id.ToString() : null;
        }
    }
}
