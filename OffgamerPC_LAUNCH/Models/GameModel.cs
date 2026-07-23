using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Representa un juego detectado dentro de las bibliotecas locales de Steam junto con su metadata visual y de asociacion.
    /// </summary>
    public class GameModel
    {
        /// <summary>
        /// Identificador AppId de Steam.
        /// </summary>
        public string AppId { get; set; } = string.Empty;

        /// <summary>
        /// Nombre legible del juego.
        /// </summary>
        public string Name { get; set; } = string.Empty;

        /// <summary>
        /// Nombre de carpeta de instalacion reportado por el manifiesto.
        /// </summary>
        public string InstallDir { get; set; } = string.Empty;

        /// <summary>
        /// Tamano en disco informado por Steam para mostrar contexto en la UI.
        /// </summary>
        public long SizeOnDisk { get; set; }

        /// <summary>
        /// Ruta raiz de la libreria donde vive el manifiesto del juego.
        /// </summary>
        public string LibraryPath { get; set; } = string.Empty;

        /// <summary>
        /// Ruta del icono final resuelto.
        /// </summary>
        public string IconPath { get; set; } = string.Empty;

        /// <summary>
        /// Ruta de la caratula final resuelta.
        /// </summary>
        public string CoverPath { get; set; } = string.Empty;

        /// <summary>
        /// Modo de ajuste visual recomendado para la caratula.
        /// </summary>
        public string CoverFitMode { get; set; } = "cover";

        /// <summary>
        /// SteamId asociado heuristica o manualmente al juego.
        /// </summary>
        public string AssociatedSteamId { get; set; } = string.Empty;

        /// <summary>
        /// Etiqueta descriptiva de cuanta confianza tiene la asociacion de cuenta calculada.
        /// </summary>
        public string AssociationConfidence { get; set; } = "Unknown";

        /// <summary>
        /// Ruta de los archivos de guardado.
        /// </summary>
        public string SavePath { get; set; } = string.Empty;
    }

    /// <summary>
    /// Agrupa el resultado completo del escaneo de juegos instalados junto con el log operativo del proceso.
    /// </summary>
    public class GameDetectionResult
    {
        /// <summary>
        /// Lista de juegos detectados satisfactoriamente.
        /// </summary>
        public List<GameModel> Games { get; set; } = new List<GameModel>();

        /// <summary>
        /// Traza textual del escaneo y de las heuristicas aplicadas.
        /// </summary>
        public List<string> Logs { get; set; } = new List<string>();

        /// <summary>
        /// Indica si el proceso de deteccion termino sin errores fatales.
        /// </summary>
        public bool Success { get; set; } = true;
    }
}
