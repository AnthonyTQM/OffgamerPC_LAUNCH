using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using OffgamerPC_LAUNCH.Models;

namespace OffgamerPC_LAUNCH.Services
{
    /// <summary>
    /// Administra el icono de bandeja y su menu contextual para accesos rapidos del launcher.
    /// </summary>
    public sealed class TrayManagerService : IDisposable
    {
        private readonly Func<SteamAccountModel, bool, Task> _switchAccountAsync;
        private readonly Action _showLauncher;
        private readonly Action _exitLauncher;
        private NotifyIcon? _notifyIcon;
        private LauncherSettingsModel _settings = new();
        private IReadOnlyList<SteamAccountModel> _accounts = Array.Empty<SteamAccountModel>();

        /// <summary>
        /// Inicializa el administrador de bandeja con callbacks hacia la ventana principal.
        /// </summary>
        /// <param name="switchAccountAsync">Callback para cambiar cuenta desde el menu.</param>
        /// <param name="showLauncher">Callback para restaurar la ventana principal.</param>
        /// <param name="exitLauncher">Callback para cerrar completamente la aplicacion.</param>
        public TrayManagerService(
            Func<SteamAccountModel, bool, Task> switchAccountAsync,
            Action showLauncher,
            Action exitLauncher)
        {
            _switchAccountAsync = switchAccountAsync;
            _showLauncher = showLauncher;
            _exitLauncher = exitLauncher;
        }

        /// <summary>
        /// Indica si el icono de bandeja esta actualmente activo.
        /// </summary>
        public bool IsEnabled => _notifyIcon != null;

        /// <summary>
        /// Aplica ajustes relacionados con bandeja y recrea el icono si hace falta.
        /// </summary>
        /// <param name="settings">Configuracion general actual del launcher.</param>
        public void ApplySettings(LauncherSettingsModel settings)
        {
            _settings = settings ?? new LauncherSettingsModel();

            if (!_settings.EnableTray)
            {
                DisposeNotifyIcon();
                return;
            }

            EnsureNotifyIcon();
            RebuildMenu();
        }

        /// <summary>
        /// Actualiza la lista de cuentas visible en el menu contextual de bandeja.
        /// </summary>
        /// <param name="accounts">Cuentas actualmente disponibles.</param>
        public void UpdateAccounts(IReadOnlyList<SteamAccountModel> accounts)
        {
            _accounts = accounts == null
                ? Array.Empty<SteamAccountModel>()
                : accounts.ToList();

            if (_notifyIcon != null)
            {
                RebuildMenu();
            }
        }

        /// <summary>
        /// Muestra una notificacion balloon desde la bandeja cuando el icono esta activo.
        /// </summary>
        /// <param name="message">Mensaje a mostrar.</param>
        /// <param name="icon">Icono del balloon.</param>
        public void ShowNotification(string message, ToolTipIcon icon = ToolTipIcon.Info)
        {
            if (_notifyIcon == null || string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            _notifyIcon.BalloonTipTitle = "OffgamerPC Launcher";
            _notifyIcon.BalloonTipText = message;
            _notifyIcon.BalloonTipIcon = icon;
            _notifyIcon.ShowBalloonTip(2500);
        }

        /// <summary>
        /// Libera el icono de bandeja y sus recursos asociados.
        /// </summary>
        public void Dispose()
        {
            DisposeNotifyIcon();
        }

        private void EnsureNotifyIcon()
        {
            if (_notifyIcon != null)
            {
                _notifyIcon.Visible = true;
                return;
            }

            _notifyIcon = new NotifyIcon
            {
                Text = "OffgamerPC Launcher",
                Visible = true,
                Icon = ResolveTrayIcon()
            };

            _notifyIcon.DoubleClick += (_, _) => _showLauncher();
            _notifyIcon.MouseClick += (_, args) =>
            {
                if (args.Button == MouseButtons.Left)
                {
                    _showLauncher();
                }
            };
        }

        private void RebuildMenu()
        {
            if (_notifyIcon == null)
            {
                return;
            }

            _notifyIcon.ContextMenuStrip?.Dispose();
            var menu = new ContextMenuStrip();

            var openItem = new ToolStripMenuItem("Abrir launcher");
            openItem.Click += (_, _) => _showLauncher();
            menu.Items.Add(openItem);
            menu.Items.Add(new ToolStripSeparator());

            var switchMenu = new ToolStripMenuItem("Cambio rapido");
            var quickAccounts = _accounts
                .OrderByDescending(account => account.IsCurrentAccount)
                .ThenByDescending(account => account.IsPreparedAccount)
                .ThenByDescending(account => ParseTimestamp(account.Timestamp))
                .Take(Math.Max(3, _settings.TrayQuickAccountCount))
                .ToList();

            if (quickAccounts.Count == 0)
            {
                switchMenu.DropDownItems.Add(new ToolStripMenuItem("Sin cuentas detectadas") { Enabled = false });
            }
            else
            {
                foreach (var account in quickAccounts)
                {
                    var accountItem = new ToolStripMenuItem(BuildAccountMenuLabel(account));

                    var offlineItem = new ToolStripMenuItem("Sin conexion");
                    offlineItem.Click += async (_, _) => await _switchAccountAsync(account, true);

                    var onlineItem = new ToolStripMenuItem("En linea");
                    onlineItem.Click += async (_, _) => await _switchAccountAsync(account, false);

                    accountItem.DropDownItems.Add(offlineItem);
                    accountItem.DropDownItems.Add(onlineItem);
                    switchMenu.DropDownItems.Add(accountItem);
                }
            }

            menu.Items.Add(switchMenu);
            menu.Items.Add(new ToolStripSeparator());

            var exitItem = new ToolStripMenuItem("Salir");
            exitItem.Click += (_, _) => _exitLauncher();
            menu.Items.Add(exitItem);

            _notifyIcon.ContextMenuStrip = menu;
        }

        private void DisposeNotifyIcon()
        {
            if (_notifyIcon == null)
            {
                return;
            }

            _notifyIcon.Visible = false;
            _notifyIcon.ContextMenuStrip?.Dispose();
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }

        private static Icon ResolveTrayIcon()
        {
            try
            {
                var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wwwroot", "icon_cropped.ico");
                if (File.Exists(iconPath))
                {
                    return new Icon(iconPath);
                }
            }
            catch
            {
                // TODO: Empty catch block - needs proper error handling.
            }

            return SystemIcons.Application;
        }

        private static string BuildAccountMenuLabel(SteamAccountModel account)
        {
            var label = string.IsNullOrWhiteSpace(account.Name)
                ? (string.IsNullOrWhiteSpace(account.AccountName) ? account.SteamId : account.AccountName)
                : account.Name;

            if (account.IsCurrentAccount)
            {
                return $"{label} [Actual]";
            }

            if (account.IsPreparedAccount)
            {
                return $"{label} [{account.PreparedModeLabel}]";
            }

            return label;
        }

        private static long ParseTimestamp(string timestamp)
        {
            return long.TryParse(timestamp, out var parsed) ? parsed : 0L;
        }
    }
}
