// mongosh <URI con base seleccionada> --file scripts/mongo/completar-usuarios.js
// Simula por defecto. Para escribir, define APLICAR_PERFILES con el nombre exacto de la base.
// Copia el perfil ACTUAL, no reconstruye los datos históricos. Ejecutar tras actualizar la API.
const aplicar = process.env.APLICAR_PERFILES === db.getName()
const campos = {
  _id: 1, Nombre: 1, Apellido1: 1, Apellido2: 1, Correo: 1, Telefono: 1,
  Rol: 1, Activo: 1, FechaCreacion: 1, FechaModificacion: 1,
}

for (const nombre of ['pagos', 'pedidos', 'solicitudes_pyme', 'acreditaciones_pyme', 'carritos']) {
  const coleccion = db.getCollection(nombre)
  let encontrados = 0, actualizados = 0, sinPerfil = 0
  const cursor = coleccion.find({ Usuario: null }, { _id: 1, UsuarioId: 1 })
  while (cursor.hasNext()) {
    const documento = cursor.next()
    const id = nombre === 'carritos' ? documento._id : documento.UsuarioId
    if (!/^[a-f0-9]{24}$/i.test(String(id))) { sinPerfil++; continue }
    const usuario = db.usuarios.findOne({ _id: new ObjectId(String(id)) }, campos)
    if (!usuario) { sinPerfil++; continue }
    encontrados++
    if (!aplicar) continue
    // RespuestaDeUsuario.Id se serializa como _id de tipo string.
    usuario._id = String(usuario._id)
    const filtro = { _id: documento._id, Usuario: null }
    if (nombre !== 'carritos') filtro.UsuarioId = id
    actualizados += coleccion.updateOne(filtro, { $set: { Usuario: usuario } }).modifiedCount
  }
  printjson({ nombre, aplicar, encontrados, actualizados, sinPerfil })
}
