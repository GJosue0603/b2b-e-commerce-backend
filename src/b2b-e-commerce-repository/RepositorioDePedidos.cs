using b2b_e_commerce_models;
using Microsoft.Extensions.Configuration;
using MongoDB.Driver;

namespace b2b_e_commerce_repository
{
    public interface IRepositorioDePedidos
    {
        Task InsertarPedido(IClientSessionHandle sesion, Pedido pedido);
    }

    public class RepositorioDePedidos : IRepositorioDePedidos
    {
        private const string NOMBRE_COLECCION = "pedidos";
        private readonly IMongoCollection<Pedido> _coleccion;

        public RepositorioDePedidos(IMongoClient cliente, IConfiguration configuracion)
        {
            var baseDeDatos = configuracion["Mongo:Database"];
            if (string.IsNullOrWhiteSpace(baseDeDatos))
            {
                throw new InvalidOperationException("El nombre de la base de datos de MongoDB no está configurado.");
            }

            _coleccion = cliente.GetDatabase(baseDeDatos).GetCollection<Pedido>(NOMBRE_COLECCION);
        }

        public Task InsertarPedido(IClientSessionHandle sesion, Pedido pedido)
        {
            return _coleccion.InsertOneAsync(sesion, pedido);
        }
    }
}
