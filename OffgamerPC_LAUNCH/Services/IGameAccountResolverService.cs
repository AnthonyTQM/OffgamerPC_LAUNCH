namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Define el contrato que traduce un juego detectado en la cuenta de Steam mas probable propietaria o asociada.
    /// </summary>
    public interface IGameAccountResolverService
    {
        /// <summary>
        /// Fuerza la recarga del cache heuristico asociado a una instalacion concreta de Steam.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam o <see langword="null"/> para invalidar el contexto actual.</param>
        void RefreshCache(string? steamPath);

        /// <summary>
        /// Resuelve la cuenta mas probable para un juego usando metadatos del manifiesto y datos locales de usuarios.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="manifestText">Contenido textual del manifiesto appmanifest correspondiente.</param>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <returns>Tupla con SteamId resuelto y una etiqueta descriptiva de confianza.</returns>
        (string steamId, string confidence) ResolveAccount(string appId, string manifestText, string steamPath);

        /// <summary>
        /// Guarda una asociacion manual que debe tener prioridad sobre las heuristicas automaticas.
        /// </summary>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="steamId">SteamId elegido manualmente.</param>
        void SaveManualAssociation(string appId, string steamId);

        /// <summary>
        /// Elimina una asociacion manual previamente guardada para un juego.
        /// </summary>
        /// <param name="appId">AppId cuyo vinculo manual debe borrarse.</param>
        void ClearManualAssociation(string appId);

        /// <summary>
        /// Elimina todas las asociaciones manuales que apuntan a una cuenta determinada.
        /// </summary>
        /// <param name="steamId">SteamId cuyas relaciones manuales deben limpiarse.</param>
        /// <returns>Cantidad de asociaciones eliminadas.</returns>
        int ClearManualAssociationsForSteamId(string steamId);
    }
}
