using System.Threading;
using System.Threading.Tasks;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Coordina la resolucion de cuenta, juego y modalidad antes de delegar el flujo real de Steam.
    /// </summary>
    public interface IGameLaunchCoordinatorService
    {
        /// <summary>
        /// Ejecuta un lanzamiento de juego o cambio de cuenta de extremo a extremo.
        /// </summary>
        /// <param name="steamPath">Ruta raiz de Steam.</param>
        /// <param name="request">Solicitud preparada desde la UI o un acceso directo.</param>
        /// <param name="cancellationToken">Token para cancelar el workflow si el usuario lo solicita.</param>
        /// <returns>Resultado consolidado del flujo de lanzamiento.</returns>
        Task<LaunchExecutionResult> LaunchGameAsync(string steamPath, LaunchRequest request, CancellationToken cancellationToken = default);
    }
}
