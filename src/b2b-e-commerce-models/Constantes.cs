namespace b2b_e_commerce_models
{
    public struct Constantes
    {
        public const string ADMINISTRADOR = "ADMINISTRADOR";
        public const string VENDEDOR = "VENDEDOR";
        public const string COMPRADOR = "COMPRADOR";
        public const string PLANTILLA_VERIFICACION_REGISTRO = "VerificacionRegistro.html";
        public const int LIMITE_INTENTOS_FALLIDOS = 5;
        public const int MAXIMO_CANTIDAD_POR_PRODUCTO = 1000;
        public const int MAXIMO_PRODUCTOS_DISTINTOS_EN_CARRITO = 50;
        public const int MAXIMO_BYTES_CONSTANCIA_PYME = 10_000_000;
        public const string ROLES_DE_GESTION_DE_PRODUCTOS = ADMINISTRADOR + "," + VENDEDOR;
        public const int MAXIMO_IMAGENES_POR_PRODUCTO = 6;
        public const int MAXIMO_BYTES_POR_IMAGEN_DE_PRODUCTO = 5 * 1024 * 1024;
        public const int MAXIMO_BYTES_CARGA_DE_IMAGENES_DE_PRODUCTO = MAXIMO_IMAGENES_POR_PRODUCTO * MAXIMO_BYTES_POR_IMAGEN_DE_PRODUCTO + 65536;
        public const int MAXIMO_RESULTADOS_POR_PAGINA = 100;
        public const int MAXIMO_CARACTERES_BUSQUEDA_DE_PRODUCTOS = 100;
        // JWT Claims
        public const string ROL_CLAIM = "rol";
        public const string ACTIVO_CLAIM = "activo";
    }
}
