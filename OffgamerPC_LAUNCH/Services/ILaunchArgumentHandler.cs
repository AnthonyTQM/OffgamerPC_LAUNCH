using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Traduce argumentos de linea de comandos en solicitudes de lanzamiento entendibles por la aplicacion.
    /// </summary>
    public interface ILaunchArgumentHandler
    {
        /// <summary>
        /// Intenta interpretar los argumentos recibidos al iniciar el proceso.
        /// </summary>
        /// <param name="args">Argumentos crudos entregados al ejecutable.</param>
        /// <returns>Una solicitud de lanzamiento valida o <see langword="null"/> si no aplica.</returns>
        LaunchRequest? Parse(string[] args);
    }
}
