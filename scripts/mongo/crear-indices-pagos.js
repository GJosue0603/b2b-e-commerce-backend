// Ejecutar con mongosh en la base de datos autorizada antes de habilitar pagos.
const pagos = db.getCollection("pagos");
pagos.createIndex({ UsuarioId: 1, ClaveIdempotencia: 1 }, { name: "ix_usuarioId_claveIdempotencia", unique: true });
pagos.createIndex({ OrdenPayPalId: 1 }, { name: "ix_ordenPayPalId", unique: true, partialFilterExpression: { OrdenPayPalId: { $type: "string" } } });
pagos.createIndex({ CapturaPayPalId: 1 }, { name: "ix_capturaPayPalId", unique: true, partialFilterExpression: { CapturaPayPalId: { $type: "string" } } });
