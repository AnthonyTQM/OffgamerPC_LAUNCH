using System;
using System.Linq;
using Microsoft.Win32;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Proyecta las entradas crudas de <c>loginusers.vdf</c> al modelo enriquecido que consume la UI.
    /// </summary>
    public class SteamAccountService : ISteamAccountService
    {
        private readonly ISteamLoginUsersStore _loginUsersStore;
        private readonly ISteamRegistryReader _registryReader;

        /// <summary>
        /// Inicializa el servicio con el store encargado del parseo de <c>loginusers.vdf</c> y el lector del registro.
        /// </summary>
        /// <param name="loginUsersStore">Dependencia que lee el store de usuarios de Steam.</param>
        /// <param name="registryReader">Dependencia que lee el registro de Steam.</param>
        public SteamAccountService(ISteamLoginUsersStore loginUsersStore, ISteamRegistryReader registryReader)
        {
            _loginUsersStore = loginUsersStore;
            _registryReader = registryReader;
        }

        /// <summary>
        /// Devuelve las cuentas locales de Steam enriquecidas con el estado preparado para el launcher.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <returns>Lista de cuentas lista para presentacion en la UI.</returns>
        public IReadOnlyList<SteamAccountModel> GetAccounts(string steamPath)
        {
            var autoLoginUser = _registryReader.GetAutoLoginUser();

            return _loginUsersStore
                .GetUsers(steamPath)
                .Select(account =>
                {
                    // Steam guarda en el registro el AccountName exacto que intentara usar en el siguiente inicio,
                    // mientras que loginusers.vdf describe como quedo marcada cada cuenta tras la ultima preparacion.
                    var isCurrentAccount = !string.IsNullOrWhiteSpace(autoLoginUser) &&
                        string.Equals(autoLoginUser, account.AccountName, StringComparison.OrdinalIgnoreCase);
                    var isPreparedAccount = account.MostRecent && account.RememberPassword;

                    return new SteamAccountModel
                    {
                        SteamId = account.SteamId,
                        Name = (string.IsNullOrWhiteSpace(account.PersonaName)
                            ? account.AccountName
                            : account.PersonaName).Trim(),
                        AccountName = account.AccountName,
                        Timestamp = account.Timestamp,
                        IsCurrentAccount = isCurrentAccount,
                        IsPreparedAccount = isPreparedAccount,
                        PreparedOffline = account.WantsOfflineMode,
                        RequiresManualLogin = isCurrentAccount && isPreparedAccount && !account.AllowAutoLogin,
                        RememberPassword = account.RememberPassword,
                        IsSessionExpired = !account.RememberPassword,
                        PreparedModeLabel = isPreparedAccount
                            ? (account.WantsOfflineMode ? "Sin conexion" : "En linea")
                            : string.Empty
                    };
                })
                .ToList();
        }

        /// <summary>
        /// Busca una cuenta concreta ya enriquecida por su SteamId.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="steamId">SteamId buscado.</param>
        /// <returns>Cuenta encontrada o <see langword="null"/> si no existe.</returns>
        public SteamAccountModel? GetAccountBySteamId(string steamPath, string steamId)
        {
            return GetAccounts(steamPath)
                .FirstOrDefault(account => string.Equals(account.SteamId, steamId?.Trim(), StringComparison.Ordinal));
        }


    }
}
