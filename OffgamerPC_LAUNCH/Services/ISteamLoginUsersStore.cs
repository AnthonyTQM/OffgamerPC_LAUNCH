using System;
using System.Collections.Generic;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Abstrae el acceso de lectura y escritura al archivo loginusers.vdf y a su respaldo auxiliar.
    /// </summary>
    public interface ISteamLoginUsersStore
    {
        /// <summary>
        /// Lee todas las cuentas almacenadas por Steam para una instalacion dada.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="log">Callback opcional para registrar diagnosticos.</param>
        /// <returns>Listado de usuarios parseados.</returns>
        Task<IReadOnlyList<SteamLoginUserEntry>> GetUsersAsync(string steamPath, Action<string>? log = null);
        Task<SteamLoginUserEntry?> GetUserAsync(string steamPath, string steamId, Action<string>? log = null);
        IReadOnlyList<SteamLoginUserEntry> GetUsers(string steamPath, Action<string>? log = null);

        /// <summary>
        /// Busca una entrada concreta de loginusers por SteamId.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId objetivo.</param>
        /// <param name="log">Callback opcional para registrar diagnosticos.</param>
        /// <returns>Entrada encontrada o <see langword="null"/> si no existe.</returns>
        SteamLoginUserEntry? GetUser(string steamPath, string steamId, Action<string>? log = null);

        /// <summary>
        /// Reescribe loginusers para dejar una cuenta marcada como proxima candidata al cambio, online u offline.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId que debe quedar preparado.</param>
        /// <param name="offline"><see langword="true"/> para dejar marcada la entrada como offline.</param>
        /// <param name="log">Callback obligatorio para registrar cada mutacion aplicada.</param>
        /// <param name="updatedUser">Devuelve la entrada ya actualizada cuando la operacion tiene exito.</param>
        /// <returns><see langword="true"/> si el documento pudo actualizarse y escribirse.</returns>
        bool TryPrepareUserForSwitch(string steamPath, string steamId, bool offline, Action<string> log, out SteamLoginUserEntry? updatedUser);

        /// <summary>
        /// Neutraliza las banderas de autologin de las cuentas locales para que Steam muestre el selector o login manual.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="log">Callback obligatorio para registrar cada mutacion aplicada.</param>
        /// <returns><see langword="true"/> si el documento pudo actualizarse o no habia entradas que cambiar.</returns>
        bool TryPrepareForManualLogin(string steamPath, Action<string> log);

        /// <summary>
        /// Elimina del store una cuenta concreta, por ejemplo cuando ya no debe mostrarse en el launcher.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId a eliminar.</param>
        /// <param name="log">Callback obligatorio para registrar el proceso.</param>
        /// <param name="removedUser">Devuelve la entrada removida cuando existia.</param>
        /// <returns><see langword="true"/> si el archivo pudo actualizarse correctamente.</returns>
        bool TryRemoveUser(string steamPath, string steamId, Action<string> log, out SteamLoginUserEntry? removedUser);

        /// <summary>
        /// Intenta restaurar el archivo principal desde el respaldo mantenido por el launcher.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="log">Callback obligatorio para registrar el proceso.</param>
        /// <returns><see langword="true"/> si pudo recuperarse el archivo principal.</returns>
        bool TryRepairPrimaryFromBackup(string steamPath, Action<string> log);
    }
}
