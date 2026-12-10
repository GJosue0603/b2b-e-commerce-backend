using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using b2b_e_commerce_utilities.Excepciones;

namespace b2b_e_commerce_utilities
{
    public static class UtilidadesUsuario
    {
        public static string? ObtenerIdUsuarioEnBaseAJWT(ClaimsPrincipal usuario)
        {
            return usuario.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? usuario.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
        }

        public static string ObtenerIdUsuarioAutenticado(ClaimsPrincipal usuario)
        {
            var id = usuario.Identity?.IsAuthenticated == true ? ObtenerIdUsuarioEnBaseAJWT(usuario) : null;
            return UtilidadesIdentificadores.NormalizarObjectId(id) ?? throw new CredencialesInvalidasException();
        }

        public static string? ObtenerIdUsuarioOpcional(ClaimsPrincipal usuario)
        {
            return usuario.Identity?.IsAuthenticated == true ? ObtenerIdUsuarioAutenticado(usuario) : null;
        }
    }
}
