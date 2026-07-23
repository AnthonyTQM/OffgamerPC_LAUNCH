using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Solutions.DownloadableFixes.Models
{
    /// <summary>
    /// Configuracion persistida del catalogo de fixes descargables.
    /// </summary>
    public class DownloadableFixesConfigModel
    {
        /// <summary>
        /// URL HTTP(S), ruta local o file:// del manifest del catalogo.
        /// </summary>
        public string CatalogUrl { get; set; } = string.Empty;

        /// <summary>
        /// Indica si el launcher debe intentar refrescar el catalogo al iniciar.
        /// </summary>
        public bool AutoRefreshOnStartup { get; set; } = true;

        /// <summary>
        /// Indica si deben generarse respaldos antes de sobrescribir archivos del juego.
        /// </summary>
        public bool CreateBackupBeforeApply { get; set; } = true;

        /// <summary>
        /// Rutas manuales por fix cuando no se puede detectar automaticamente la instalacion.
        /// </summary>
        public Dictionary<string, string>? ManualGameDirs { get; set; } = new();
    }

    /// <summary>
    /// Estado persistido del catalogo y de los paquetes descargados.
    /// </summary>
    public class DownloadableFixesStateModel
    {
        /// <summary>
        /// Fecha y hora textual de la ultima sincronizacion del manifest.
        /// </summary>
        public string LastRefreshAt { get; set; } = string.Empty;

        /// <summary>
        /// Version textual del ultimo catalogo sincronizado.
        /// </summary>
        public string CatalogVersion { get; set; } = string.Empty;

        /// <summary>
        /// Ruta o URL absoluta desde la que se obtuvo el catalogo actual.
        /// </summary>
        public string CatalogSource { get; set; } = string.Empty;

        /// <summary>
        /// Ultimo error importante ocurrido al sincronizar o aplicar paquetes.
        /// </summary>
        public string LastError { get; set; } = string.Empty;

        /// <summary>
        /// Estado individual de cada paquete gestionado por el launcher.
        /// </summary>
        public List<DownloadableFixPackageStateModel> Packages { get; set; } = new();

        /// <summary>
        /// Historial reciente del modulo.
        /// </summary>
        public List<DownloadableFixLogEntryModel> Logs { get; set; } = new();
    }

    /// <summary>
    /// Estado persistido por fix descargable.
    /// </summary>
    public class DownloadableFixPackageStateModel
    {
        /// <summary>
        /// Identificador estable del fix.
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Ultimo titulo conocido del fix.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Ultima version descargada en cache.
        /// </summary>
        public string DownloadedVersion { get; set; } = string.Empty;

        /// <summary>
        /// Ultima version aplicada con exito desde este launcher.
        /// </summary>
        public string AppliedVersion { get; set; } = string.Empty;

        /// <summary>
        /// Ruta del paquete descargado cuando existe un archivo zip asociado.
        /// </summary>
        public string CachedPackagePath { get; set; } = string.Empty;

        /// <summary>
        /// Carpeta con el contenido extraido o sincronizado localmente.
        /// </summary>
        public string ExtractedDirectory { get; set; } = string.Empty;

        /// <summary>
        /// Fecha y hora textual de la ultima descarga exitosa.
        /// </summary>
        public string DownloadedAt { get; set; } = string.Empty;

        /// <summary>
        /// Fecha y hora textual de la ultima aplicacion exitosa.
        /// </summary>
        public string LastAppliedAt { get; set; } = string.Empty;

        /// <summary>
        /// Ruta del juego utilizada en la ultima aplicacion.
        /// </summary>
        public string LastResolvedGameDir { get; set; } = string.Empty;

        /// <summary>
        /// Ruta del ultimo respaldo generado para este fix.
        /// </summary>
        public string LastBackupDir { get; set; } = string.Empty;

        /// <summary>
        /// Cantidad de archivos copiados en la ultima aplicacion.
        /// </summary>
        public int LastCopiedFileCount { get; set; }

        /// <summary>
        /// Cantidad de archivos respaldados en la ultima aplicacion.
        /// </summary>
        public int LastBackedUpFileCount { get; set; }
    }

    /// <summary>
    /// Manifest descargado desde el repositorio online propio.
    /// </summary>
    public class DownloadableFixCatalogManifestModel
    {
        /// <summary>
        /// Nombre visible del catalogo.
        /// </summary>
        public string CatalogName { get; set; } = string.Empty;

        /// <summary>
        /// Version textual del manifest.
        /// </summary>
        public string Version { get; set; } = string.Empty;

        /// <summary>
        /// Marca temporal opcional de generacion del manifest.
        /// </summary>
        public string GeneratedAt { get; set; } = string.Empty;

        /// <summary>
        /// Lista de fixes publicados en el catalogo.
        /// </summary>
        public List<DownloadableFixManifestItemModel> Fixes { get; set; } = new();
    }

    /// <summary>
    /// Entrada individual publicada por el catalogo online.
    /// </summary>
    public class DownloadableFixManifestItemModel
    {
        /// <summary>
        /// Identificador estable y unico del fix.
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Titulo visible en la interfaz.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Nombre del juego al que aplica el fix.
        /// </summary>
        public string GameName { get; set; } = string.Empty;

        /// <summary>
        /// Categoria libre: translation, patch, compatibility, mod, etc.
        /// </summary>
        public string Category { get; set; } = "patch";

        /// <summary>
        /// Descripcion resumida del fix.
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Version publicada del paquete.
        /// </summary>
        public string Version { get; set; } = string.Empty;

        /// <summary>
        /// AppId de Steam usado para autodetectar la carpeta del juego cuando sea posible.
        /// </summary>
        public string SteamAppId { get; set; } = string.Empty;

        /// <summary>
        /// URL o ruta del paquete.
        /// </summary>
        public string DownloadUrl { get; set; } = string.Empty;

        /// <summary>
        /// Hash SHA-256 opcional para verificar integridad.
        /// </summary>
        public string Sha256 { get; set; } = string.Empty;

        /// <summary>
        /// Formato del paquete publicado por el catalogo.
        /// </summary>
        public string PackageFormat { get; set; } = "zip";

        /// <summary>
        /// Subcarpeta relativa dentro del juego donde deben copiarse los archivos.
        /// </summary>
        public string InstallSubdirectory { get; set; } = string.Empty;

        /// <summary>
        /// Rutas relativas que deben existir dentro de la carpeta del juego para considerarla valida.
        /// </summary>
        public List<string> RequiredRelativePaths { get; set; } = new();
    }

    /// <summary>
    /// Snapshot completo listo para que la interfaz renderice el panel del catalogo remoto.
    /// </summary>
    public class DownloadableFixesSnapshotModel
    {
        /// <summary>
        /// Configuracion editable actual.
        /// </summary>
        public DownloadableFixesConfigModel Config { get; set; } = new();

        /// <summary>
        /// Tarjeta principal de estado.
        /// </summary>
        public DownloadableFixesStatusCardModel Banner { get; set; } = new();

        /// <summary>
        /// Nombre visible del catalogo cargado.
        /// </summary>
        public string CatalogName { get; set; } = "Sin catalogo";

        /// <summary>
        /// Version textual del catalogo cargado.
        /// </summary>
        public string CatalogVersion { get; set; } = "Sin sincronizar";

        /// <summary>
        /// Fecha de la ultima sincronizacion.
        /// </summary>
        public string LastRefreshAt { get; set; } = "Nunca";

        /// <summary>
        /// Raiz del cache local de paquetes.
        /// </summary>
        public string CacheRoot { get; set; } = string.Empty;

        /// <summary>
        /// Cantidad total de fixes publicados en el catalogo actual.
        /// </summary>
        public int AvailableFixesCount { get; set; }

        /// <summary>
        /// Cantidad de fixes cuyo paquete ya esta cacheado localmente.
        /// </summary>
        public int DownloadedFixesCount { get; set; }

        /// <summary>
        /// Cantidad de fixes listos para aplicar porque ya tienen paquete y ruta del juego valida.
        /// </summary>
        public int ReadyToApplyCount { get; set; }

        /// <summary>
        /// Ultimo error importante visible desde la UI.
        /// </summary>
        public string LastError { get; set; } = string.Empty;

        /// <summary>
        /// Lista de items publicados y su estado local.
        /// </summary>
        public List<DownloadableFixListItemModel> Fixes { get; set; } = new();

        /// <summary>
        /// Diagnosticos tecnicos del modulo.
        /// </summary>
        public List<DownloadableFixesStateItemModel> Diagnostics { get; set; } = new();

        /// <summary>
        /// Historial reciente del modulo.
        /// </summary>
        public List<DownloadableFixLogEntryModel> Logs { get; set; } = new();
    }

    /// <summary>
    /// Tarjeta principal de estado del modulo de fixes descargables.
    /// </summary>
    public class DownloadableFixesStatusCardModel
    {
        /// <summary>
        /// Titulo visible.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Resumen principal.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual para la UI.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Item renderizable de un fix descargable.
    /// </summary>
    public class DownloadableFixListItemModel
    {
        /// <summary>
        /// Identificador estable del fix.
        /// </summary>
        public string Id { get; set; } = string.Empty;

        /// <summary>
        /// Titulo visible.
        /// </summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>
        /// Juego objetivo.
        /// </summary>
        public string GameName { get; set; } = string.Empty;

        /// <summary>
        /// Categoria libre mostrada como etiqueta.
        /// </summary>
        public string Category { get; set; } = "patch";

        /// <summary>
        /// Descripcion resumida del fix.
        /// </summary>
        public string Description { get; set; } = string.Empty;

        /// <summary>
        /// Version visible del paquete.
        /// </summary>
        public string Version { get; set; } = string.Empty;

        /// <summary>
        /// AppId de Steam si el manifest lo declara.
        /// </summary>
        public string SteamAppId { get; set; } = string.Empty;

        /// <summary>
        /// Carpeta resuelta o manual del juego para este fix.
        /// </summary>
        public string ResolvedGameDir { get; set; } = "No detectado";

        /// <summary>
        /// Estado resumido del paquete cacheado.
        /// </summary>
        public string DownloadStatus { get; set; } = "Pendiente";

        /// <summary>
        /// Estado resumido de aplicacion.
        /// </summary>
        public string ApplyStatus { get; set; } = "Sin aplicar";

        /// <summary>
        /// Fecha de la ultima descarga conocida.
        /// </summary>
        public string LastDownloadedAt { get; set; } = "Nunca";

        /// <summary>
        /// Fecha de la ultima aplicacion conocida.
        /// </summary>
        public string LastAppliedAt { get; set; } = "Nunca";

        /// <summary>
        /// Ruta del paquete cacheado si existe.
        /// </summary>
        public string CachedPackagePath { get; set; } = string.Empty;

        /// <summary>
        /// Ruta del ultimo respaldo generado.
        /// </summary>
        public string LastBackupDir { get; set; } = string.Empty;

        /// <summary>
        /// Cantidad de archivos copiados en la ultima aplicacion.
        /// </summary>
        public int LastCopiedFileCount { get; set; }

        /// <summary>
        /// Cantidad de archivos respaldados en la ultima aplicacion.
        /// </summary>
        public int LastBackedUpFileCount { get; set; }

        /// <summary>
        /// Indica si el paquete ya esta cacheado localmente.
        /// </summary>
        public bool IsDownloaded { get; set; }

        /// <summary>
        /// Indica si la accion principal puede aplicarse de inmediato.
        /// </summary>
        public bool CanApply { get; set; }

        /// <summary>
        /// Indica si el usuario necesita seleccionar o corregir la carpeta del juego.
        /// </summary>
        public bool NeedsGameDirSelection { get; set; }
    }

    /// <summary>
    /// Fila de estado o diagnostico reutilizable del modulo.
    /// </summary>
    public class DownloadableFixesStateItemModel
    {
        /// <summary>
        /// Nombre del componente evaluado.
        /// </summary>
        public string Component { get; set; } = string.Empty;

        /// <summary>
        /// Estado corto del componente.
        /// </summary>
        public string Status { get; set; } = string.Empty;

        /// <summary>
        /// Detalle extendido de diagnostico.
        /// </summary>
        public string Detail { get; set; } = string.Empty;

        /// <summary>
        /// Tono visual asociado.
        /// </summary>
        public string Tone { get; set; } = "neutral";
    }

    /// <summary>
    /// Entrada de log persistida por el modulo.
    /// </summary>
    public class DownloadableFixLogEntryModel
    {
        /// <summary>
        /// Marca temporal textual del evento.
        /// </summary>
        public string Timestamp { get; set; } = string.Empty;

        /// <summary>
        /// Nivel de severidad del mensaje.
        /// </summary>
        public string Level { get; set; } = "INFO";

        /// <summary>
        /// Texto del mensaje.
        /// </summary>
        public string Message { get; set; } = string.Empty;
    }

    /// <summary>
    /// Resultado resumido devuelto por comandos del modulo.
    /// </summary>
    public class DownloadableFixesCommandResult
    {
        /// <summary>
        /// Inicializa el resultado visible para la UI.
        /// </summary>
        /// <param name="tone">Tono visual del mensaje.</param>
        /// <param name="message">Mensaje resumido.</param>
        public DownloadableFixesCommandResult(string tone, string message)
        {
            Tone = tone;
            Message = message ?? string.Empty;
        }

        /// <summary>
        /// Tono visual del resultado.
        /// </summary>
        public string Tone { get; }

        /// <summary>
        /// Mensaje final listo para mostrar.
        /// </summary>
        public string Message { get; }

        /// <summary>
        /// Indica si la UI debe tratar este resultado como error.
        /// </summary>
        public bool IsError => string.Equals(Tone, "error", System.StringComparison.OrdinalIgnoreCase);
    }
}
