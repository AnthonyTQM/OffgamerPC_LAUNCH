using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Encapsula la creacion de accesos directos orientados a flujos especificos del launcher.
    /// </summary>
    public interface IShortcutService
    {
        /// <summary>
        /// Crea un acceso directo que lanza un juego usando una cuenta y modo predeterminados.
        /// </summary>
        /// <param name="gameName">Nombre visible del juego.</param>
        /// <param name="appId">AppId del juego.</param>
        /// <param name="steamId">SteamId que debe prepararse antes del lanzamiento.</param>
        /// <param name="accountLabel">Etiqueta amigable de la cuenta para nombrar el acceso directo.</param>
        /// <param name="iconPath">Ruta del icono a embeder en el acceso directo.</param>
        /// <returns>Resultado de la creacion.</returns>
        ShortcutCreationResult CreateOfflineLaunchShortcut(string gameName, string appId, string steamId, string accountLabel, string iconPath);

        /// <summary>
        /// Crea un acceso directo dedicado a cambiar la cuenta activa de Steam.
        /// </summary>
        /// <param name="accountLabel">Etiqueta amigable de la cuenta.</param>
        /// <param name="steamId">SteamId objetivo.</param>
        /// <param name="accountName">Account name tecnico requerido por Steam.</param>
        /// <param name="personaState">Persona state a fijar cuando el flujo es online.</param>
        /// <returns>Resultado de la creacion.</returns>
        ShortcutCreationResult CreateAccountSwitchShortcut(string accountLabel, string steamId, string accountName, int personaState);
    }
}
