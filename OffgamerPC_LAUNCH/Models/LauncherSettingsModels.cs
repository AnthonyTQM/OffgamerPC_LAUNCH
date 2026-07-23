using System.Collections.Generic;

namespace OffgamerPC_LAUNCH.Models
{
    /// <summary>
    /// Modela las preferencias persistidas del launcher relacionadas con bandeja del sistema y arranque.
    /// </summary>
    public class LauncherSettingsModel
    {
        /// <summary>
        /// Activa la integracion con la bandeja del sistema.
        /// </summary>
        public bool EnableTray { get; set; }

        /// <summary>
        /// Indica si cerrar la ventana debe ocultarla en la bandeja en lugar de terminar el proceso.
        /// </summary>
        public bool CloseToTrayOnClose { get; set; }

        /// <summary>
        /// Controla si la aplicacion se registra para iniciar con Windows.
        /// </summary>
        public bool StartWithWindows { get; set; }

        /// <summary>
        /// Define si el arranque automatico debe ocurrir minimizado en la bandeja.
        /// </summary>
        public bool StartMinimizedToTray { get; set; }

        /// <summary>
        /// Limita cuantas cuentas aparecen como accesos rapidos en el menu de bandeja.
        /// </summary>
        public int TrayQuickAccountCount { get; set; } = 5;

        /// <summary>
        /// Define el retraso en segundos para la activacion de Denuvo.
        /// </summary>
        public int DenuvoActivationDelaySeconds { get; set; } = 10;

        /// <summary>
        /// Indica si el switcher de Epic Games esta habilitado.
        /// </summary>
        public bool EnableEpicSwitcher { get; set; }

        /// <summary>
        /// Ruta al ejecutable de Epic Games Launcher.
        /// </summary>
        public string EpicPath { get; set; } = string.Empty;

        /// <summary>
        /// Activa el switcher de EA App.
        /// </summary>
        public bool EnableEaSwitcher { get; set; }

        /// <summary>
        /// Ruta al ejecutable de EA App.
        /// </summary>
        public string EaPath { get; set; } = string.Empty;

        /// <summary>
        /// Lista de cuentas recordadas de Epic Games.
        /// </summary>
        public List<string> EpicAccounts { get; set; } = new();

        /// <summary>
        /// Lista de cuentas recordadas de EA App.
        /// </summary>
        public List<string> EaAccounts { get; set; } = new();

        /// <summary>
        /// Cuenta Epic actualmente activa.
        /// </summary>
        public string ActiveEpicAccount { get; set; } = string.Empty;

        /// <summary>
        /// Cuenta EA actualmente activa.
        /// </summary>
        public string ActiveEaAccount { get; set; } = string.Empty;

        public bool BackupSyncEnabled { get; set; }
        public string BackupSyncProvider { get; set; } = "gdrive";
        public string BackupSyncLocalPath { get; set; } = string.Empty;
        public string BackupSyncClientId { get; set; } = string.Empty;
        public string BackupSyncClientSecret { get; set; } = string.Empty;
        public string BackupSyncRefreshToken { get; set; } = string.Empty;
        public string BackupSyncFolderId { get; set; } = string.Empty;

        public string GlobalBackupDestination { get; set; } = string.Empty;
        public Dictionary<string, string> GameSavePaths { get; set; } = new();
        public int MaxBackupsPerGame { get; set; } = 5;
        public Dictionary<string, DateTime> DenuvoCooldowns { get; set; } = new();
    }
}
