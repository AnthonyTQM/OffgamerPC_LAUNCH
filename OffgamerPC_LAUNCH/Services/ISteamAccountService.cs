using System.Collections.Generic;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Provee una vista lista para UI sobre las cuentas locales registradas por Steam.
    /// </summary>
    public interface ISteamAccountService
    {
        /// <summary>
        /// Obtiene todas las cuentas detectadas para una instalacion de Steam.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <returns>Lista de cuentas ordenadas y enriquecidas para presentacion.</returns>
        IReadOnlyList<SteamAccountModel> GetAccounts(string steamPath);

        /// <summary>
        /// Recupera una cuenta concreta por su SteamId.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId buscado.</param>
        /// <returns>Cuenta encontrada o <see langword="null"/> si no existe.</returns>
        SteamAccountModel? GetAccountBySteamId(string steamPath, string steamId);
    }
}
