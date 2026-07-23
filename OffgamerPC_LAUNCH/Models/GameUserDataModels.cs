using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Describe el resultado de una operacion de respaldo, restauracion o copia de userdata de Steam.
    /// </summary>
    public class GameUserDataOperationResult
    {
        /// <summary>
        /// Indica si la operacion pudo completarse.
        /// </summary>
        public bool Success { get; set; }

        /// <summary>
        /// Mensaje resumido pensado para mostrarse al usuario.
        /// </summary>
        public string Message { get; set; } = string.Empty;

        /// <summary>
        /// Ruta origen usada por la operacion.
        /// </summary>
        public string SourcePath { get; set; } = string.Empty;

        /// <summary>
        /// Ruta destino usada por la operacion.
        /// </summary>
        public string TargetPath { get; set; } = string.Empty;

        /// <summary>
        /// Traza detallada de pasos ejecutados y validaciones realizadas.
        /// </summary>
        public List<string> Logs { get; set; } = new();
    }
}
