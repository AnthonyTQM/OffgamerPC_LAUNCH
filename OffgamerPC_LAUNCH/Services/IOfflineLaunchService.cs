using System.Threading;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Define el contrato del workflow frgil que manipula Steam para cambios de cuenta y lanzamientos offline u online.
    /// </summary>
    public interface IOfflineLaunchService
    {
        /// <summary>
        /// Abre manualmente el login de Steam cuando el launcher necesita que el usuario introduzca credenciales.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="cancellationToken">Token de cancelacion del workflow.</param>
        /// <returns>Resultado del intento de apertura del login.</returns>
        Task<LaunchExecutionResult> OpenManualLoginAsync(string steamPath, CancellationToken cancellationToken = default);

        /// <summary>
        /// Prepara una cuenta concreta en Steam y opcionalmente lanza un juego en el modo solicitado.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="account">Cuenta objetivo.</param>
        /// <param name="appId">AppId del juego o cadena vacia para solo cambiar cuenta.</param>
        /// <param name="gameName">Nombre del juego para mensajes.</param>
        /// <param name="offline">Indica si el flujo debe terminar en modo offline.</param>
        /// <param name="personaState">Estado online deseado cuando corresponda.</param>
        /// <param name="cancellationToken">Token de cancelacion del workflow.</param>
        /// <returns>Resultado consolidado del cambio de cuenta y lanzamiento.</returns>
        Task<LaunchExecutionResult> SwitchAccountAndLaunchAsync(string steamPath, SteamAccountModel account, string appId, string gameName, bool offline, int personaState = -1, CancellationToken cancellationToken = default);

        /// <summary>
        /// Ejecuta diferentes niveles de reparacion sobre el estado local de Steam para una cuenta concreta.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="account">Cuenta afectada.</param>
        /// <param name="repairLevel">Nivel de reparacion a aplicar.</param>
        /// <param name="cancellationToken">Token de cancelacion del workflow.</param>
        /// <returns>Resultado del proceso de reparacion.</returns>
        Task<LaunchExecutionResult> RepairOfflineAccountStateAsync(string steamPath, SteamAccountModel account, RepairLevel repairLevel, CancellationToken cancellationToken = default);
    }
}
