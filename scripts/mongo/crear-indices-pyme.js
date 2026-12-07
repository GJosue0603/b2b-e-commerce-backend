// Ejecutar con mongosh conectado a la base de datos que usa la API antes de habilitar las solicitudes PYME.
const solicitudes = db.getCollection("solicitudes_pyme");
const acreditaciones = db.getCollection("acreditaciones_pyme");

solicitudes.createIndex(
    { UsuarioId: 1 },
    { name: "ix_usuarioId_pendiente", unique: true, partialFilterExpression: { Estado: "Pendiente" } }
);
solicitudes.createIndex(
    { UsuarioId: 1, FechaCreacion: -1, _id: -1 },
    { name: "ix_usuarioId_fechaCreacion" }
);
acreditaciones.createIndex({ SolicitudId: 1 }, { name: "ix_solicitudId", unique: true });
acreditaciones.createIndex({ UsuarioId: 1, FechaFinVigencia: -1 }, { name: "ix_usuarioId_fechaFinVigencia" });
