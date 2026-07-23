namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Describe la informacion minima necesaria para resolver caratulas e iconos de un juego instalado desde Steam.
    /// </summary>
    public class GameArtworkRequest
    {
        /// <summary>
        /// Ruta raiz de la instalacion de Steam que se usa para buscar assets locales y metadatos auxiliares.
        /// </summary>
        public string SteamPath { get; set; } = string.Empty;

        /// <summary>
        /// Identificador de aplicacion de Steam del juego solicitado.
        /// </summary>
        public string AppId { get; set; } = string.Empty;

        /// <summary>
        /// Nombre visible del juego usado para heuristicas de busqueda de imagenes.
        /// </summary>
        public string GameName { get; set; } = string.Empty;

        /// <summary>
        /// Ruta de la libreria de Steam donde esta instalado el juego.
        /// </summary>
        public string LibraryPath { get; set; } = string.Empty;

        /// <summary>
        /// Nombre de la carpeta de instalacion declarada por el manifiesto del juego.
        /// </summary>
        public string InstallDir { get; set; } = string.Empty;

        /// <summary>
        /// Obtiene la ruta absoluta esperada de instalacion del juego dentro de la libreria de Steam.
        /// </summary>
        public string InstallPath =>
            string.IsNullOrWhiteSpace(LibraryPath) || string.IsNullOrWhiteSpace(InstallDir)
                ? string.Empty
                : System.IO.Path.Combine(LibraryPath, "steamapps", "common", InstallDir);
    }

    /// <summary>
    /// Contiene las rutas finales de artwork resueltas para renderizar la tarjeta visual de un juego.
    /// </summary>
    public class ResolvedGameArtwork
    {
        /// <summary>
        /// Ruta publicada para la caratula que consumira el frontend.
        /// </summary>
        public string CoverPath { get; set; } = string.Empty;

        /// <summary>
        /// Ruta absoluta local de la caratula resuelta, util para pasos posteriores como iconos derivados.
        /// </summary>
        public string CoverLocalPath { get; set; } = string.Empty;

        /// <summary>
        /// Modo CSS sugerido para ajustar la caratula en la interfaz.
        /// </summary>
        public string CoverFitMode { get; set; } = "cover";

        /// <summary>
        /// Ruta del icono final usado por la UI y por la creacion de accesos directos.
        /// </summary>
        public string IconPath { get; set; } = string.Empty;
    }

    /// <summary>
    /// Resume el mejor material visual encontrado al inspeccionar directamente la carpeta de instalacion del juego.
    /// </summary>
    public class InstallFolderArtworkResult
    {
        /// <summary>
        /// Ruta de instalacion inspeccionada.
        /// </summary>
        public string InstallPath { get; set; } = string.Empty;

        /// <summary>
        /// Ruta de la imagen mas prometedora encontrada dentro de la carpeta del juego.
        /// </summary>
        public string BestImagePath { get; set; } = string.Empty;

        /// <summary>
        /// Ejecutable principal detectado y priorizado para extraer iconos o lanzar heuristicas.
        /// </summary>
        public string PrimaryExecutablePath { get; set; } = string.Empty;

        /// <summary>
        /// Ejecutable secundario util cuando el principal no ofrece un icono o nombre representativo.
        /// </summary>
        public string SecondaryExecutablePath { get; set; } = string.Empty;
    }
}
