// Ejecutar con mongosh en la base de datos autorizada antes de habilitar pedidos.
const pedidos = db.getCollection("pedidos");
pedidos.createIndex({ PagoId: 1 }, { name: "ix_pagoId", unique: true });
pedidos.createIndex({ UsuarioId: 1, FechaCreacion: -1 }, { name: "ix_usuarioId_fechaCreacion" });
