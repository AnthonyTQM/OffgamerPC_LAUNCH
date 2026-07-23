let cachedGames = [];
let cachedAccounts = [];
let cachedSettings = { DenuvoCooldowns: {} };
let cachedEpicAccounts = [];
let cachedEaAccounts = [];
let epicScanInProgress = false;
let eaScanInProgress = false;
let cachedUbisoftOffline = null;
let cachedAc1Patch = null;
let cachedRd2Solution = null;
let cachedDownloadableFixes = null;
let gamesScanInProgress = false;
let toastTimeoutId = null;
let accountModalState = null;
let repairModalState = null;
let gameDataModalState = null;
let activeSolutionsTab = 'rd2';
const RD2_DOWNLOADABLE_FIX_ID = 'rdr2-es-latam';
const WEBSITE_URL = 'https://offgamerpc.site/juegos_offline.html';

// Error Boundaries (Fase 8)
window.addEventListener('error', function(e) {
    if (typeof showToast === 'function') {
        showToast('Error interno en la interfaz: ' + e.message, true);
    }
    console.error(e);
});

window.addEventListener('unhandledrejection', function(e) {
    if (typeof showToast === 'function') {
        showToast('Error interno asincrono: ' + (e.reason?.message || 'Rechazo desconocido'), true);
    }
    console.error(e);
});

const ICONS = {
    folder: '<svg viewBox="0 0 24 24" width="12" height="12" fill="none" stroke="currentColor" stroke-width="2"><path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"></path></svg>',
    disk: '<svg viewBox="0 0 24 24" width="12" height="12" fill="none" stroke="currentColor" stroke-width="2"><rect x="2" y="2" width="20" height="8" rx="2" ry="2"></rect><rect x="2" y="14" width="20" height="8" rx="2" ry="2"></rect><line x1="6" y1="6" x2="6.01" y2="6"></line><line x1="6" y1="18" x2="6.01" y2="18"></line></svg>',
    arrow: '<svg viewBox="0 0 24 24" width="14" height="14" fill="none" stroke="currentColor" stroke-width="2"><path d="M6 9l6 6 6-6"></path></svg>',
    offline: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="1" y1="1" x2="23" y2="23"></line><path d="M16.72 11.06A10.94 10.94 0 0 1 19 12.55"></path><path d="M5 12.55a10.94 10.94 0 0 1 5.17-2.39"></path><path d="M10.71 5.05A16 16 0 0 1 22.58 9"></path><path d="M1.42 9a15.91 15.91 0 0 1 4.7-2.88"></path><path d="M8.53 16.11a6 6 0 0 1 6.95 0"></path><line x1="12" y1="20" x2="12.01" y2="20"></line></svg>',
    online: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M5 12.55a11 11 0 0 1 14 0"></path><path d="M1.42 9a16 16 0 0 1 21.16 0"></path><path d="M8.53 16.11a6 6 0 0 1 6.95 0"></path><line x1="12" y1="20" x2="12.01" y2="20"></line></svg>',
    folderAction: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"></path></svg>',
    shortcut: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M15 3h6v6"></path><path d="M10 14L21 3"></path><path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"></path></svg>',
    steam: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"></circle><circle cx="12" cy="12" r="3"></circle></svg>',
    copy: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="9" y="9" width="13" height="13" rx="2" ry="2"></rect><path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1"></path></svg>',
    assign: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"></path><circle cx="12" cy="7" r="4"></circle></svg>',
    clearAssociation: '<svg viewBox="0 0 24 24" width="32" height="32" fill="none" stroke="#FF4444" stroke-width="2"><circle cx="12" cy="12" r="10"></circle><line x1="15" y1="9" x2="9" y2="15"></line><line x1="9" y1="9" x2="15" y2="15"></line></svg>'
};

/**
 * Recibe snapshots y notificaciones enviados por MainWindow.xaml.cs y actualiza los caches del frontend.
 * El campo data.type define que renderer o flujo de UI debe refrescarse.
 */
window.chrome.webview.addEventListener('message', event => {
    try {
        const data = JSON.parse(event.data);

        if (data.type === 'accounts') {
            cachedAccounts = Array.isArray(data.data) ? data.data : [];
            renderAccounts(cachedAccounts);
            if (cachedGames.length > 0) {
                filterGames();
            }
            return;
        }

        if (data.type === 'settings') {
            cachedSettings = data.data || {};
            renderSettings(cachedSettings);
            return;
        }

        if (data.type === 'updateStatus') {
            renderUpdateStatus(data.data || {});
            return;
        }

        if (data.type === 'vdfBackups') {
            renderVdfBackups(data.data || []);
            return;
        }

        if (data.type === 'backupSyncConfig') {
            const settings = data.data;
            const backupSyncEnabled = document.getElementById('settingBackupSyncEnabled');
            const backupSyncProvider = document.getElementById('settingBackupSyncProvider');
            const backupSyncLocalPath = document.getElementById('settingBackupSyncLocalPath');
            const backupSyncClientId = document.getElementById('settingBackupSyncClientId');
            const backupSyncClientSecret = document.getElementById('settingBackupSyncClientSecret');
            const backupSyncRefreshToken = document.getElementById('settingBackupSyncRefreshToken');
            const backupSyncFolderId = document.getElementById('settingBackupSyncFolderId');

            if (backupSyncEnabled) backupSyncEnabled.checked = !!settings?.enabled;
            if (backupSyncProvider) backupSyncProvider.value = settings?.provider || 'gdrive';
            if (backupSyncLocalPath) backupSyncLocalPath.value = settings?.localPath || '';
            if (backupSyncClientId) backupSyncClientId.value = settings?.clientId || '';
            if (backupSyncClientSecret) backupSyncClientSecret.value = settings?.clientSecret || '';
            if (backupSyncRefreshToken) backupSyncRefreshToken.value = settings?.refreshToken || '';
            if (backupSyncFolderId) backupSyncFolderId.value = settings?.folderId || '';

            toggleBackupSyncProviderFields();
            return;
        }

        if (data.type === 'testSyncConnectionResult') {
            const label = document.getElementById('settingBackupSyncStatusLabel');
            const spinner = document.getElementById('settingBackupSyncSpinner');
            if (spinner) spinner.style.display = 'none';
            if (label) {
                label.textContent = data.data;
                if (data.data.startsWith('SUCCESS')) {
                    label.style.color = '#4caf50'; // Green
                } else {
                    label.style.color = '#f44336'; // Red
                }
            }
            return;
        }

        if (data.type === 'gameSavePathUpdated') {
            const appId = data.appId;
            const savePath = data.savePath;
            if (activeGame && activeGame.AppId === appId) {
                const savePathInput = document.getElementById('activeGameSavePathInput');
                if (savePathInput) {
                    savePathInput.value = savePath;
                }
            }
            return;
        }

        if (data.type === 'ubisoftOffline') {
            cachedUbisoftOffline = data.data || {};
            renderUbisoftOffline(cachedUbisoftOffline);
            return;
        }

        if (data.type === 'ac1Patch') {
            cachedAc1Patch = data.data || {};
            renderAc1Patch(cachedAc1Patch);
            return;
        }

        if (data.type === 'rd2Solution') {
            cachedRd2Solution = data.data || {};
            renderRd2Solution(cachedRd2Solution);
            return;
        }

        if (data.type === 'downloadableFixes') {
            cachedDownloadableFixes = data.data || {};
            renderDownloadableFixes(cachedDownloadableFixes);
            if (cachedRd2Solution) {
                renderRd2Solution(cachedRd2Solution);
            }
            return;
        }

        if (data.type === 'downloadProgress') {
            const info = data.data;
            if (info && info.fixId) {
                const fillElement = document.getElementById(`progress-fill-${info.fixId}`);
                const textElement = document.getElementById(`progress-text-${info.fixId}`);
                const containerElement = document.getElementById(`progress-container-${info.fixId}`);
                
                if (containerElement) {
                    containerElement.style.display = 'flex';
                }
                
                if (fillElement) {
                    fillElement.style.width = `${info.progressPercentage}%`;
                }
                
                if (textElement) {
                    const mbReceived = (info.bytesReceived / 1048576).toFixed(2);
                    const mbTotal = info.totalBytes > 0 ? (info.totalBytes / 1048576).toFixed(2) : '?';
                    textElement.textContent = `${info.progressPercentage}% (${mbReceived} / ${mbTotal} MB)`;
                }
            }
            return;
        }

        if (data.type === 'games') {
            gamesScanInProgress = false;

            const result = data.data || {};
            console.group('=== Steam Diagnosis Logs ===');
            (result.Logs || []).forEach(log => console.log(log));
            console.groupEnd();

            if (!result.Success) {
                showGamesError('La ruta de Steam tiene un error o la instalación no es válida.');
                return;
            }

            cachedGames = Array.isArray(result.Games) ? result.Games : [];
            if (cachedGames.length === 0) {
                showGamesEmpty();
                return;
            }

            filterGames();
            return;
        }

        if (data.type === 'toast') {
            showToast(data.message || '');
            return;
        }

        if (data.type === 'promptAccountSelection') {
            const promptData = data.data || data;
            switchView('games');
            openAccountModal(promptData.appId);
            return;
        }

        if (data.type === 'epicAccounts') {
            epicScanInProgress = false;
            cachedEpicAccounts = Array.isArray(data.data) ? data.data : [];
            renderEpicAccounts(cachedEpicAccounts);
            return;
        }

        if (data.type === 'eaAccounts') {
            eaScanInProgress = false;
            cachedEaAccounts = Array.isArray(data.data) ? data.data : [];
            renderEaAccounts(cachedEaAccounts);
            return;
        }

        if (data.type === 'backendLog') {
            appendBackendLog(data.log);
            return;
        }
    } catch (error) {
        gamesScanInProgress = false;
        console.error('Message parse error:', error);
    }
});

document.addEventListener('click', event => {
    if (!event.target.closest('.split-arrow') && !event.target.closest('.game-menu')) {
        closeAllMenus();
    }
});

document.addEventListener('mousedown', event => {
    if (event.button !== 0) return;

    const interactiveTarget = event.target.closest('button, input, select, textarea, a, .window-controls, .interactive-no-drag, [role="button"], [contenteditable="true"]');
    if (interactiveTarget) return;

    const topBar = event.target.closest('.top-bar, .logo-area, .sidebar, .views-container > header');
    const isTopArea = topBar || event.clientY <= 50;

    if (isTopArea) {
        if (event.detail === 2) {
            windowControl('toggleMaximizeWindow');
        } else {
            windowControl('startDrag');
        }
    }
});

/**
 * Elimina todos los nodos hijos de un contenedor para poder reconstruirlo desde cero.
 * @param {HTMLElement | null} element
 */
function clearElement(element) {
    while (element.firstChild) {
        element.removeChild(element.firstChild);
    }
}

/**
 * Escapa texto arbitrario antes de inyectarlo dentro de plantillas HTML.
 * @param {*} value
 * @returns {string}
 */
function escapeHtml(value) {
    return String(value ?? '')
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;')
        .replace(/'/g, '&#39;');
}

/**
 * Traduce el modo de arranque a una etiqueta legible para la UI.
 * @param {boolean} offline
 * @param {boolean} [withPrefix=false]
 * @returns {string}
 */
function getLaunchModeLabel(offline, withPrefix = false) {
    if (withPrefix) {
        return offline ? 'modo sin conexión' : 'modo en línea';
    }

    return offline ? 'Sin conexión' : 'En línea';
}

/**
 * Convierte el toggle offline/online al personaState esperado por el backend.
 * @param {boolean} offline
 * @returns {number}
 */
function getSelectedPersonaState(offline) {
    return offline ? 0 : 1;
}

/**
 * Obtiene la mejor etiqueta visible disponible para una cuenta.
 * @param {object} account
 * @returns {string}
 */
function getAccountDisplayLabel(account) {
    if (!account) {
        return '';
    }

    return account.Name || account.AccountName || account.SteamId || '';
}

/**
 * Traduce el nivel de confianza de la asociacion calculada a texto legible.
 * @param {string} confidence
 * @returns {string}
 */
function getAssociationConfidenceLabel(confidence) {
    switch (confidence) {
        case 'Confirmed':
            return 'Confirmada';
        case 'Linked':
            return 'Vinculada';
        case 'Inferred':
            return 'Inferida';
        case 'Manual':
            return 'Manual';
        default:
            return '';
    }
}

function updateTopBarModeChip() {
    const chip = document.getElementById('topBarModeChip');
    const toggle = document.getElementById('offlineModeToggle');
    if (!chip) {
        return;
    }

    const isOffline = !!toggle?.checked;
    chip.textContent = isOffline ? 'Modo sin conexion' : 'Modo en linea';
    chip.classList.toggle('online', !isOffline);
}

function createLibraryStatCard(label, value, hint, tone = 'neutral') {
    const card = document.createElement('article');
    card.className = 'library-stat-card';
    card.dataset.tone = tone;
    if (tone !== 'neutral') {
        card.classList.add(`is-${tone}`);
    }

    const head = document.createElement('div');
    head.className = 'library-stat-head';

    const caption = document.createElement('span');
    caption.className = 'library-stat-label';
    caption.textContent = label;

    const indicator = document.createElement('span');
    indicator.className = 'library-stat-indicator';
    indicator.setAttribute('aria-hidden', 'true');

    const strong = document.createElement('strong');
    strong.className = 'library-stat-value';
    strong.textContent = value;

    const detail = document.createElement('p');
    detail.className = 'library-stat-hint';
    detail.textContent = hint;

    head.append(caption, indicator);
    card.append(head, strong, detail);
    return card;
}

function updateLibraryOverview(visibleGames = cachedGames, term = '') {
    const stats = document.getElementById('libraryStats');
    if (!stats) {
        return;
    }

    const totalGames = Array.isArray(cachedGames) ? cachedGames.length : 0;
    const visibleCount = Array.isArray(visibleGames) ? visibleGames.length : 0;
    const linkedCount = cachedGames.filter(game => !!game.AssociatedSteamId).length;
    const pendingCount = Math.max(totalGames - linkedCount, 0);

    clearElement(stats);
    stats.append(
        createLibraryStatCard(
            'Instalados',
            String(totalGames),
            totalGames > 0 ? `${visibleCount} visibles` : 'Escanea Steam para cargarla.',
            'neutral'
        ),
        createLibraryStatCard(
            'Con cuenta',
            String(linkedCount),
            linkedCount > 0 ? 'Inicio directo listo' : 'Asocia una cuenta',
            linkedCount > 0 ? 'positive' : 'neutral'
        ),
        createLibraryStatCard(
            'Pendientes',
            String(pendingCount),
            pendingCount > 0 ? 'Falta revisar cuenta' : 'Todo listo',
            pendingCount > 0 ? 'warning' : 'positive'
        )
    );
}

function createGameBadge(label, tone = 'neutral') {
    const badge = document.createElement('span');
    badge.className = 'game-badge';
    badge.dataset.tone = tone;
    if (tone !== 'neutral') {
        badge.classList.add(`is-${tone}`);
    }
    badge.textContent = label;
    return badge;
}

function createGameMetaPill(label, tone = 'neutral') {
    const pill = document.createElement('span');
    pill.className = 'game-meta-pill';
    if (tone !== 'neutral') {
        pill.classList.add(`is-${tone}`);
    }
    pill.textContent = label;
    return pill;
}

function closeAllMenus() {
    document.querySelectorAll('.game-menu').forEach(menu => menu.classList.remove('show'));
}

function toggleMenu(menu, event) {
    event.stopPropagation();
    const isShowing = menu.classList.contains('show');
    closeAllMenus();
    if (!isShowing) {
        menu.classList.add('show');
    }
}

/**
 * Muestra un toast temporal reutilizado por casi todas las acciones de UI.
 * @param {string} message
 */
function showToast(message) {
    const toast = document.getElementById('toast');
    if (!toast) {
        return;
    }

    toast.textContent = String(message ?? '');
    toast.classList.add('show');

    if (toastTimeoutId !== null) {
        clearTimeout(toastTimeoutId);
    }

    toastTimeoutId = window.setTimeout(() => {
        toast.classList.remove('show');
        toastTimeoutId = null;
    }, 3000);
}

/**
 * Solicita al backend el lanzamiento normal de un juego usando la cuenta asociada en cache.
 * @param {string} appId
 * @param {boolean} [offline=false]
 */
function playGame(appId, offline = false) {
    const game = cachedGames.find(entry => entry.AppId === appId);
    let steamId = '';
    let accountName = '';
    let personaName = '';

    if (game && game.AssociatedSteamId) {
        const account = cachedAccounts.find(entry => entry.SteamId === game.AssociatedSteamId);
        if (account) {
            if (account.IsSessionExpired && offline) {
                showToast("¡Error! La sesión de esta cuenta ha expirado. Requiere primer inicio Online para renovar credenciales.");
                return;
            }
            steamId = account.SteamId;
            accountName = account.AccountName;
            personaName = account.Name || account.AccountName;
        }
    }

    if (!steamId) {
        showToast('Primero asigna una cuenta.');
        openAccountModal(appId);
        return;
    }

    showToast(`Iniciando con ${personaName}... (${getLaunchModeLabel(offline)})`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'launchGame',
        appId,
        offline,
        personaState: getSelectedPersonaState(offline),
        steamId,
        accountName
    }));
}

/**
 * Solicita al backend el flujo especial de activacion previa para juegos protegidos con Denuvo.
 * @param {string} appId
 */
function activateDenuvoGame(appId) {
    const game = cachedGames.find(entry => entry.AppId === appId);
    let steamId = '';
    let accountName = '';
    let personaName = '';

    if (game && game.AssociatedSteamId) {
        const account = cachedAccounts.find(entry => entry.SteamId === game.AssociatedSteamId);
        if (account) {
            steamId = account.SteamId;
            accountName = account.AccountName;
            personaName = account.Name || account.AccountName;
        }
    }

    if (!steamId) {
        showToast('Primero asigna una cuenta.');
        openAccountModal(appId);
        return;
    }

    showToast(`Preparando inicio por primera vez con ${personaName}... (modo en linea)`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'activateDenuvoGame',
        appId,
        offline: false,
        personaState: getSelectedPersonaState(false),
        steamId,
        accountName
    }));
}

/**
 * Abre el modal de cuentas para asociar manualmente un juego con un SteamId local.
 * @param {string} appId
 */
function openAccountModal(appId) {
    closeAllMenus();
    closeRepairModal();
    closeGameDataModal();

    const modal = document.getElementById('accountModal');
    const list = document.getElementById('modalAccountsList');
    const title = document.getElementById('accountModalTitle');
    const description = document.getElementById('accountModalDescription');
    if (!modal || !list || !title || !description) {
        return;
    }

    accountModalState = {
        mode: 'assign',
        appId
    };

    title.textContent = 'Asignar cuenta de Steam';
    description.textContent = 'Selecciona que cuenta es la duena directa de este juego.';
    clearElement(list);

    if (cachedAccounts.length === 0) {
        const empty = document.createElement('div');
        empty.className = 'modal-account';
        empty.textContent = 'No se encontraron cuentas locales de Steam.';
        list.appendChild(empty);
    } else {
        cachedAccounts.forEach(account => {
            const row = document.createElement('div');
            row.className = 'modal-account';
            row.addEventListener('click', () => assignAccount(appId, account.SteamId));

            const avatar = document.createElement('img');
            avatar.src = getAvatarPlaceholder(account.Name);
            avatar.alt = `Avatar de ${account.Name || account.AccountName || account.SteamId}`;

            const label = document.createElement('span');
            label.textContent = account.Name || account.AccountName || account.SteamId;

            row.append(avatar, label);
            list.appendChild(row);
        });
    }

    const clearRow = document.createElement('div');
    clearRow.className = 'modal-account';
    clearRow.addEventListener('click', () => clearAccount(appId));

    const clearIcon = document.createElement('span');
    clearIcon.innerHTML = ICONS.clearAssociation;

    const clearLabel = document.createElement('span');
    clearLabel.textContent = 'Quitar asociación';
    clearLabel.style.color = '#FF4444';

    clearRow.append(clearIcon, clearLabel);
    list.appendChild(clearRow);

    modal.style.display = 'flex';
}

/**
 * Cierra el modal de asociaciones y limpia su estado temporal.
 */
function closeAccountModal() {
    const modal = document.getElementById('accountModal');
    if (modal) {
        modal.style.display = 'none';
    }

    accountModalState = null;
}

/**
 * Confirma al backend una asociacion manual juego -> cuenta.
 * @param {string} appId
 * @param {string} steamId
 */
function assignAccount(appId, steamId) {
    closeAccountModal();
    showToast('Asignando la cuenta localmente...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'assignAccount', appId, steamId }));
}

/**
 * Solicita al backend eliminar la asociacion manual de un juego.
 * @param {string} appId
 */
function clearAccount(appId) {
    closeAccountModal();
    showToast('Quitando la asociación de la cuenta...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'clearAccount', appId }));
}

/**
 * Abre el modal de operaciones sobre userdata usando la cuenta ya asociada al juego.
 * @param {string} appId
 */
function openGameDataModal(appId) {
    closeAllMenus();
    closeRepairModal();
    closeAccountModal();

    const game = cachedGames.find(entry => entry.AppId === appId);
    if (!game) {
        return;
    }

    const associatedAccount = cachedAccounts.find(account => account.SteamId === game.AssociatedSteamId);
    if (!associatedAccount) {
        showToast('Primero asigna una cuenta para gestionar userdata.');
        openAccountModal(appId);
        return;
    }

    const modal = document.getElementById('gameDataModal');
    const title = document.getElementById('gameDataModalTitle');
    const description = document.getElementById('gameDataModalDescription');
    if (!modal || !title || !description) {
        return;
    }

    gameDataModalState = {
        appId,
        gameName: game.Name || '',
        targetSteamId: associatedAccount.SteamId,
        targetAccountLabel: getAccountDisplayLabel(associatedAccount)
    };

    title.textContent = `Datos guardados de ${game.Name || `AppID ${appId}`}`;
    description.textContent = `Cuenta destino: ${gameDataModalState.targetAccountLabel}. Usa estas acciones para respaldar, restaurar o copiar userdata.`;
    modal.style.display = 'flex';
}

/**
 * Cierra el modal de userdata y limpia su estado temporal.
 */
function closeGameDataModal() {
    const modal = document.getElementById('gameDataModal');
    if (modal) {
        modal.style.display = 'none';
    }

    gameDataModalState = null;
}

/**
 * Solicita un respaldo de userdata para la cuenta asociada al juego seleccionado.
 */
function backupGameUserData() {
    if (!gameDataModalState) {
        return;
    }

    const request = { ...gameDataModalState };
    closeGameDataModal();
    showToast(`Respaldando userdata de ${request.gameName || request.appId}...`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'backupGameUserData',
        appId: request.appId,
        steamId: request.targetSteamId,
        gameName: request.gameName
    }));
}

/**
 * Solicita restaurar userdata previamente respaldada para la cuenta asociada.
 */
function restoreGameUserData() {
    if (!gameDataModalState) {
        return;
    }

    const request = { ...gameDataModalState };
    closeGameDataModal();
    showToast(`Restaurando userdata de ${request.gameName || request.appId}...`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'restoreGameUserData',
        appId: request.appId,
        steamId: request.targetSteamId,
        gameName: request.gameName
    }));
}

/**
 * Reusa el modal de cuentas para elegir la cuenta origen desde la que se copiara userdata.
 */
function openCopyGameUserDataSelector() {
    if (!gameDataModalState) {
        return;
    }

    const request = { ...gameDataModalState };
    closeGameDataModal();

    const modal = document.getElementById('accountModal');
    const list = document.getElementById('modalAccountsList');
    const title = document.getElementById('accountModalTitle');
    const description = document.getElementById('accountModalDescription');
    if (!modal || !list || !title || !description) {
        return;
    }

    accountModalState = {
        mode: 'copyUserData',
        appId: request.appId,
        gameName: request.gameName,
        targetSteamId: request.targetSteamId
    };

    title.textContent = `Copiar userdata a ${request.targetAccountLabel}`;
    description.textContent = 'Selecciona la cuenta origen desde la que quieres copiar los datos guardados.';
    clearElement(list);

    const sourceAccounts = cachedAccounts.filter(account => account.SteamId !== request.targetSteamId);
    if (sourceAccounts.length === 0) {
        const empty = document.createElement('div');
        empty.className = 'modal-account';
        empty.textContent = 'No hay otra cuenta disponible para copiar userdata.';
        list.appendChild(empty);
    } else {
        sourceAccounts.forEach(account => {
            const row = document.createElement('div');
            row.className = 'modal-account';
            row.addEventListener('click', () => copyGameUserDataFromAccount(account.SteamId));

            const avatar = document.createElement('img');
            avatar.src = getAvatarPlaceholder(account.Name);
            avatar.alt = `Avatar de ${account.Name || account.AccountName || account.SteamId}`;

            const label = document.createElement('span');
            label.textContent = account.Name || account.AccountName || account.SteamId;

            row.append(avatar, label);
            list.appendChild(row);
        });
    }

    modal.style.display = 'flex';
}

/**
 * Solicita copiar userdata desde una cuenta origen hacia la cuenta asociada al juego.
 * @param {string} sourceSteamId
 */
function copyGameUserDataFromAccount(sourceSteamId) {
    if (!accountModalState || accountModalState.mode !== 'copyUserData') {
        return;
    }

    const request = {
        appId: accountModalState.appId,
        gameName: accountModalState.gameName,
        targetSteamId: accountModalState.targetSteamId,
        sourceSteamId
    };

    closeAccountModal();
    showToast(`Copiando userdata de ${request.gameName || request.appId}...`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'copyGameUserData',
        appId: request.appId,
        gameName: request.gameName,
        sourceSteamId: request.sourceSteamId,
        targetSteamId: request.targetSteamId
    }));
}

/**
 * Pide al backend abrir la carpeta de instalacion calculada del juego.
 * @param {string} libraryPath
 * @param {string} installDir
 */
function openGameFolder(libraryPath, installDir) {
    let path = `${libraryPath}\\steamapps\\common\\${installDir}`;
    path = path.replace(/\\\\/g, '\\');
    showToast('Abriendo la carpeta de instalación...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'openFolder', path }));
}

/**
 * Solicita crear un acceso directo de lanzamiento de juego.
 * @param {string} name
 * @param {string} appId
 * @param {string} steamId
 * @param {string} accountLabel
 * @param {string} iconPath
 */
function createShortcut(name, appId, steamId, accountLabel, iconPath) {
    showToast('Creando el acceso directo en el escritorio...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'createShortcut', name, appId, steamId, accountLabel, iconPath }));
}

/**
 * Abre el modal con acciones de reparacion para una cuenta concreta.
 * @param {string} steamId
 * @param {string} accountName
 * @param {string} accountLabel
 */
function openRepairModal(steamId, accountName, accountLabel) {
    const modal = document.getElementById('repairModal');
    const title = document.getElementById('repairModalTitle');
    const description = document.getElementById('repairModalDescription');
    if (!modal || !title || !description) {
        return;
    }

    repairModalState = {
        steamId,
        accountName,
        accountLabel: accountLabel || accountName || steamId
    };

    title.textContent = `Soporte para ${repairModalState.accountLabel}`;
    description.textContent = 'Elige el nivel de reparación que quieres ejecutar para esta cuenta o limpia la caché visual del launcher.';
    modal.style.display = 'flex';
}

function closeRepairModal() {
    const modal = document.getElementById('repairModal');
    if (modal) {
        modal.style.display = 'none';
    }

    repairModalState = null;
}

/**
 * Solicita al backend un nivel concreto de reparacion para la cuenta seleccionada.
 * @param {string} level
 */
function runRepair(level) {
    if (!repairModalState) {
        return;
    }

    const request = { ...repairModalState };
    const label = request.accountLabel || request.accountName || request.steamId;
    closeRepairModal();
    showToast(`Ejecutando reparación ${level} para ${label}...`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'repairAccount',
        steamId: request.steamId,
        accountName: request.accountName,
        level
    }));
}

/**
 * Solicita crear un acceso directo dedicado a cambiar de cuenta.
 * @param {string} steamId
 * @param {string} accountName
 * @param {string} accountLabel
 */
function createAccountShortcut(steamId, accountName, accountLabel) {
    const isOffline = !!document.getElementById('offlineModeToggle')?.checked;
    const personaState = getSelectedPersonaState(isOffline);
    showToast('Creando el acceso directo de la cuenta...');
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'createAccountShortcut',
        steamId,
        accountName,
        accountLabel,
        personaState
    }));
}

/**
 * Marca el cache visual del launcher para limpieza diferida en el proximo arranque.
 */
function clearLauncherCache() {
    closeRepairModal();
    showToast('Programando la limpieza de caché...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'clearLauncherCache' }));
}

/**
 * Pide al backend abrir Steam en la pantalla de login para agregar otra cuenta.
 */
function openSteamAccountLogin() {
    showToast('Abriendo Steam para agregar una cuenta...');
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'openSteamAccountLogin'
    }));
}

window.addEventListener('click', event => {
    if (event.target?.id === 'accountModal') {
        closeAccountModal();
    }

    if (event.target?.id === 'repairModal') {
        closeRepairModal();
    }

    if (event.target?.id === 'gameDataModal') {
        closeGameDataModal();
    }
});

function openInSteam(appId) {
    showToast('Abriendo en Steam...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'openInSteam', appId }));
}

function uninstallGame(appId, gameName) {
    if (!appId) {
        showToast('No se encontro el AppID de este juego.');
        return;
    }

    const label = gameName || appId || 'este juego';
    const confirmed = window.confirm(
        `Vas a pedirle a Steam que desinstale ${label}.\n\n` +
        'Steam abrira su flujo de desinstalacion y puede pedir confirmacion adicional.\n' +
        'Esto quitara el juego instalado de este equipo.\n\n' +
        'Deseas continuar?'
    );

    if (!confirmed) {
        return;
    }

    showToast(`Abriendo la desinstalacion de ${label} en Steam...`);
    window.chrome.webview.postMessage(JSON.stringify({ action: 'uninstallGame', appId, gameName }));
}

function copyToClipboardApp(text) {
    showToast('AppID copiado al portapapeles.');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'copyClipboard', text }));
}

function openWebsite() {
    showToast('Abriendo pagina web oficial...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'openWebsite', url: WEBSITE_URL }));
}

function copyWebsiteLink() {
    showToast('Enlace copiado al portapapeles.');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'copyClipboard', text: WEBSITE_URL }));
}

/**
 * Cambia la seccion visible principal y dispara cargas diferidas segun la vista activa.
 * @param {string} viewId
 */
function switchView(viewId) {
    if (viewId === 'epic') {
        switchView('accounts');
        selectAccountsPlatform('epic');
        return;
    }
    if (viewId === 'ea') {
        switchView('accounts');
        selectAccountsPlatform('ea');
        return;
    }

    document.querySelectorAll('.nav-item').forEach(element => element.classList.remove('active'));
    const activeNavMap = {
        accounts: 'navAccounts',
        games: 'navGames',
        settings: 'navSettings',
        solutions: 'navSolutions',
        epic: 'navEpicSwitcher',
        ea: 'navEaSwitcher'
    };
    const activeNavId = activeNavMap[viewId] || 'navAccounts';
    const activeNav = document.getElementById(activeNavId);
    if (activeNav) {
        activeNav.classList.add('active');
    }

    document.querySelectorAll('.view-section').forEach(element => element.classList.remove('active'));

    const viewMap = {
        accounts: 'viewAccounts',
        games: 'viewGames',
        settings: 'viewSettings',
        solutions: 'viewSolutions',
        epic: 'viewEpic',
        ea: 'viewEa'
    };
    const view = document.getElementById(viewMap[viewId] || 'viewAccounts');
    if (view) {
        view.classList.add('active');
    }

    const topBar = document.getElementById('gamesTopBar');
    if (topBar) {
        topBar.classList.toggle('is-visible', viewId === 'games');
    }

    const launchOptions = document.getElementById('launchOptions');
    if (launchOptions) {
        launchOptions.style.display = viewId === 'accounts' ? 'block' : 'none';
    }

    updateTopBarModeChip();

    if (viewId === 'games' && cachedGames.length === 0 && !gamesScanInProgress) {
        requestGames();
    }

    if (viewId === 'settings') {
        requestVdfBackups();
    }

    if (viewId === 'solutions') {
        if (!cachedUbisoftOffline || !cachedAc1Patch || !cachedRd2Solution || !cachedDownloadableFixes) {
            refreshSolutions();
        }

        switchSolutionsTab(activeSolutionsTab);
    }

    // Lazy load Epic/EA accounts on view activation
    if (viewId === 'epic' && cachedEpicAccounts.length === 0 && !epicScanInProgress) {
        requestEpicAccounts();
    }
    if (viewId === 'ea' && cachedEaAccounts.length === 0 && !eaScanInProgress) {
        requestEaAccounts();
    }
}

/**
 * Sincroniza el formulario de ajustes con el snapshot recibido desde el backend.
 * @param {object} settings
 */
function renderSettings(settings) {
    const normalized = {
        EnableTray: !!settings?.EnableTray,
        CloseToTrayOnClose: !!settings?.CloseToTrayOnClose,
        StartWithWindows: !!settings?.StartWithWindows,
        StartMinimizedToTray: !!settings?.StartMinimizedToTray,
        TrayQuickAccountCount: Number(settings?.TrayQuickAccountCount || 5),
        DenuvoActivationDelaySeconds: Number(settings?.DenuvoActivationDelaySeconds || 10),
        EnableEpicSwitcher: !!settings?.EnableEpicSwitcher,
        EpicPath: settings?.EpicPath || '',
        EnableEaSwitcher: !!settings?.EnableEaSwitcher,
        EaPath: settings?.EaPath || ''
    };

    const enableTray = document.getElementById('settingEnableTray');
    const closeToTray = document.getElementById('settingCloseToTray');
    const startWithWindows = document.getElementById('settingStartWithWindows');
    const startMinimizedToTray = document.getElementById('settingStartMinimizedToTray');
    const trayQuickAccountCount = document.getElementById('settingTrayQuickAccountCount');
    if (!enableTray || !closeToTray || !startWithWindows || !startMinimizedToTray || !trayQuickAccountCount) {
        return;
    }

    enableTray.checked = normalized.EnableTray;
    closeToTray.checked = normalized.CloseToTrayOnClose;
    startWithWindows.checked = normalized.StartWithWindows;
    startMinimizedToTray.checked = normalized.StartMinimizedToTray;
    trayQuickAccountCount.value = String(normalized.TrayQuickAccountCount);

    const denuvoDelay = document.getElementById('settingDenuvoDelay');
    if (denuvoDelay) denuvoDelay.value = String(normalized.DenuvoActivationDelaySeconds);

    const enableEpic = document.getElementById('settingEnableEpicSwitcher');
    const epicPath = document.getElementById('settingEpicPath');
    const enableEa = document.getElementById('settingEnableEaSwitcher');
    const eaPath = document.getElementById('settingEaPath');
    if (enableEpic) enableEpic.checked = normalized.EnableEpicSwitcher;
    if (epicPath) epicPath.value = normalized.EpicPath;
    if (enableEa) enableEa.checked = normalized.EnableEaSwitcher;
    if (eaPath) eaPath.value = normalized.EaPath;

    const backupSyncEnabled = document.getElementById('settingBackupSyncEnabled');
    const backupSyncProvider = document.getElementById('settingBackupSyncProvider');
    const backupSyncLocalPath = document.getElementById('settingBackupSyncLocalPath');
    const backupSyncClientId = document.getElementById('settingBackupSyncClientId');
    const backupSyncClientSecret = document.getElementById('settingBackupSyncClientSecret');
    const backupSyncRefreshToken = document.getElementById('settingBackupSyncRefreshToken');
    const backupSyncFolderId = document.getElementById('settingBackupSyncFolderId');

    if (backupSyncEnabled) backupSyncEnabled.checked = !!settings?.BackupSyncEnabled;
    if (backupSyncProvider) backupSyncProvider.value = settings?.BackupSyncProvider || 'gdrive';
    if (backupSyncLocalPath) backupSyncLocalPath.value = settings?.BackupSyncLocalPath || '';
    if (backupSyncClientId) backupSyncClientId.value = settings?.BackupSyncClientId || '';
    if (backupSyncClientSecret) backupSyncClientSecret.value = settings?.BackupSyncClientSecret || '';
    if (backupSyncRefreshToken) backupSyncRefreshToken.value = settings?.BackupSyncRefreshToken || '';
    if (backupSyncFolderId) backupSyncFolderId.value = settings?.BackupSyncFolderId || '';

    toggleBackupSyncProviderFields();

    const globalBackupDest = document.getElementById('settingGlobalBackupDestination');
    if (globalBackupDest) {
        globalBackupDest.value = settings?.GlobalBackupDestination || '';
    }

    updateSettingsUiState(normalized);
}

/**
 * Recoge los controles del formulario y envia la configuracion al backend.
 */
function saveSettingsFromForm() {
    const enableTray = document.getElementById('settingEnableTray');
    const closeToTray = document.getElementById('settingCloseToTray');
    const startWithWindows = document.getElementById('settingStartWithWindows');
    const startMinimizedToTray = document.getElementById('settingStartMinimizedToTray');
    const trayQuickAccountCount = document.getElementById('settingTrayQuickAccountCount');
    if (!enableTray || !closeToTray || !startWithWindows || !startMinimizedToTray || !trayQuickAccountCount) {
        return;
    }

    const settings = {
        EnableTray: !!enableTray.checked,
        CloseToTrayOnClose: !!closeToTray.checked,
        StartWithWindows: !!startWithWindows.checked,
        StartMinimizedToTray: !!startMinimizedToTray.checked,
        TrayQuickAccountCount: Number(trayQuickAccountCount.value || 5),
        DenuvoActivationDelaySeconds: Number(document.getElementById('settingDenuvoDelay')?.value || 10),
        EnableEpicSwitcher: !!document.getElementById('settingEnableEpicSwitcher')?.checked,
        EpicPath: document.getElementById('settingEpicPath')?.value || '',
        EnableEaSwitcher: !!document.getElementById('settingEnableEaSwitcher')?.checked,
        EaPath: document.getElementById('settingEaPath')?.value || '',
        BackupSyncEnabled: !!document.getElementById('settingBackupSyncEnabled')?.checked,
        BackupSyncProvider: document.getElementById('settingBackupSyncProvider')?.value || 'gdrive',
        BackupSyncLocalPath: document.getElementById('settingBackupSyncLocalPath')?.value || '',
        BackupSyncClientId: document.getElementById('settingBackupSyncClientId')?.value || '',
        BackupSyncClientSecret: document.getElementById('settingBackupSyncClientSecret')?.value || '',
        BackupSyncRefreshToken: document.getElementById('settingBackupSyncRefreshToken')?.value || '',
        BackupSyncFolderId: document.getElementById('settingBackupSyncFolderId')?.value || '',
        GlobalBackupDestination: document.getElementById('settingGlobalBackupDestination')?.value || '',
        MaxBackupsPerGame: Number(cachedSettings?.MaxBackupsPerGame || 5),
        GameSavePaths: cachedSettings?.GameSavePaths || {}
    };

    cachedSettings = settings;
    updateSettingsUiState(settings);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'saveSettings',
        settings
    }));
}

/**
 * Ajusta disabled states y feedback visual en funcion de las dependencias entre opciones.
 * @param {object} settings
 */
function updateSettingsUiState(settings) {
    const closeToTrayRow = document.getElementById('settingCloseToTrayRow');
    const startMinimizedRow = document.getElementById('settingStartMinimizedRow');
    const closeToTray = document.getElementById('settingCloseToTray');
    const startMinimizedToTray = document.getElementById('settingStartMinimizedToTray');
    const startWithWindows = document.getElementById('settingStartWithWindows');
    if (!closeToTrayRow || !startMinimizedRow || !closeToTray || !startMinimizedToTray || !startWithWindows) {
        return;
    }

    const trayEnabled = !!settings?.EnableTray;
    const windowsStartupEnabled = !!settings?.StartWithWindows;

    closeToTray.disabled = !trayEnabled;
    startMinimizedToTray.disabled = !trayEnabled || !windowsStartupEnabled;
    closeToTrayRow.classList.toggle('disabled', !trayEnabled);
    startMinimizedRow.classList.toggle('disabled', !trayEnabled || !windowsStartupEnabled);

    const navEpic = document.getElementById('navEpicSwitcher');
    const navEa = document.getElementById('navEaSwitcher');
    if (navEpic) {
        navEpic.style.display = settings.EnableEpicSwitcher ? 'flex' : 'none';
    }
    if (navEa) {
        navEa.style.display = settings.EnableEaSwitcher ? 'flex' : 'none';
    }

    const epicPathRow = document.getElementById('settingEpicPathRow');
    const eaPathRow = document.getElementById('settingEaPathRow');
    if (epicPathRow) epicPathRow.classList.toggle('disabled', !settings.EnableEpicSwitcher);
    if (eaPathRow) eaPathRow.classList.toggle('disabled', !settings.EnableEaSwitcher);
}

/**
 * Solicita una comprobacion manual de la ultima version estable.
 */
function checkForUpdates() {
    const button = document.getElementById('settingCheckUpdatesButton');
    if (button) button.disabled = true;
    window.chrome.webview.postMessage(JSON.stringify({ action: 'checkForUpdates' }));
}

/**
 * Presenta el estado enviado por el actualizador nativo.
 * @param {object} state
 */
function renderUpdateStatus(state) {
    const versionLabel = document.getElementById('settingCurrentVersion');
    const statusLabel = document.getElementById('settingUpdateStatus');
    const progressBar = document.getElementById('settingUpdateProgress');
    const button = document.getElementById('settingCheckUpdatesButton');

    if (versionLabel) {
        versionLabel.textContent = `Version instalada: ${state.currentVersion || 'desconocida'}`;
    }
    if (statusLabel) {
        statusLabel.textContent = state.message || 'Estado no disponible.';
        statusLabel.style.color =
            state.status === 'available' ? '#f6c453' :
            state.status === 'error' ? '#ff6b6b' :
            state.status === 'current' ? '#63d297' :
            '';
    }

    const isBusy = state.status === 'checking' ||
        state.status === 'downloading' ||
        state.status === 'ready';
    if (button) {
        button.disabled = isBusy;
        button.textContent = state.status === 'available'
            ? 'Instalar actualizacion'
            : 'Buscar actualizaciones';
    }

    if (progressBar) {
        const showProgress = state.status === 'downloading' || state.status === 'ready';
        progressBar.style.display = showProgress ? 'block' : 'none';
        progressBar.value = Number.isFinite(Number(state.progress))
            ? Number(state.progress)
            : 0;
    }
}

/**
 * Solicita snapshots frescos de los tres modulos de soluciones.
 */
function refreshSolutions() {
    requestUbisoftOfflineState();
    requestAc1PatchState();
    requestRd2SolutionState();
    requestDownloadableFixesState();
}

/**
 * Cambia la pestana visible del panel de soluciones y dispara carga perezosa cuando hace falta.
 * @param {string} tabId
 */
function switchSolutionsTab(tabId) {
    if (tabId === 'patch') {
        activeSolutionsTab = 'patch';
    } else if (tabId === 'catalog') {
        activeSolutionsTab = 'catalog';
    } else if (tabId === 'rd2') {
        activeSolutionsTab = 'rd2';
    } else {
        activeSolutionsTab = 'bypass';
    }

    const bypassButton = document.getElementById('solutionsTabBypass');
    const catalogButton = document.getElementById('solutionsTabCatalog');
    const rd2Button = document.getElementById('solutionsTabRd2');
    const patchButton = document.getElementById('solutionsTabPatch');
    const bypassPanel = document.getElementById('solutionsPanelBypass');
    const catalogPanel = document.getElementById('solutionsPanelCatalog');
    const rd2Panel = document.getElementById('solutionsPanelRd2');
    const patchPanel = document.getElementById('solutionsPanelPatch');

    if (bypassButton) {
        bypassButton.classList.toggle('active', activeSolutionsTab === 'bypass');
    }
    if (catalogButton) {
        catalogButton.classList.toggle('active', activeSolutionsTab === 'catalog');
    }
    if (rd2Button) {
        rd2Button.classList.toggle('active', activeSolutionsTab === 'rd2');
    }
    if (patchButton) {
        patchButton.classList.toggle('active', activeSolutionsTab === 'patch');
    }
    if (bypassPanel) {
        bypassPanel.classList.toggle('active', activeSolutionsTab === 'bypass');
    }
    if (catalogPanel) {
        catalogPanel.classList.toggle('active', activeSolutionsTab === 'catalog');
    }
    if (rd2Panel) {
        rd2Panel.classList.toggle('active', activeSolutionsTab === 'rd2');
    }
    if (patchPanel) {
        patchPanel.classList.toggle('active', activeSolutionsTab === 'patch');
    }

    if (activeSolutionsTab === 'bypass' && !cachedUbisoftOffline) {
        requestUbisoftOfflineState();
    }

    if (activeSolutionsTab === 'patch' && !cachedAc1Patch) {
        requestAc1PatchState();
    }

    if (activeSolutionsTab === 'catalog' && !cachedDownloadableFixes) {
        requestDownloadableFixesState();
    }

    if (activeSolutionsTab === 'rd2' && !cachedRd2Solution) {
        requestRd2SolutionState();
    }
}

/**
 * Solicita el snapshot actual del modulo Ubisoft Offline.
 */
function requestUbisoftOfflineState() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getUbisoftOfflineState' }));
}

/**
 * Solicita el snapshot actual del modulo AC1 Patch.
 */
function requestAc1PatchState() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getAc1PatchState' }));
}

/**
 * Solicita el snapshot actual del modulo RD2 Solution.
 */
function requestRd2SolutionState() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getRd2SolutionState' }));
}

/**
 * Solicita el snapshot actual del catalogo remoto de fixes descargables.
 */
function requestDownloadableFixesState() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getDownloadableFixesState' }));
}

/**
 * Solicita activar el modo offline del modulo Ubisoft.
 */
function activateUbisoftOffline() {
    showToast('Activando modo offline para Ubisoft...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'activateUbisoftOffline' }));
}

/**
 * Solicita restaurar conectividad y artefactos del modulo Ubisoft.
 */
function restoreUbisoftConnection() {
    showToast('Restaurando la conexion de Ubisoft...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'restoreUbisoftConnection' }));
}

/**
 * Solicita una nueva pasada de diagnostico del modulo Ubisoft.
 */
function runUbisoftOfflineDiagnostics() {
    showToast('Ejecutando diagnostico de Ubisoft Offline...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'runUbisoftOfflineDiagnostics' }));
}

/**
 * Solicita una prueba puntual de deteccion de procesos/titulos para Ubisoft.
 */
function testUbisoftOfflineDetection() {
    showToast('Probando la deteccion de juegos...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'testUbisoftOfflineDetection' }));
}

/**
 * Recolecta el formulario del modulo Ubisoft Offline en el formato esperado por C#.
 * @returns {{GameTitlePatterns: string[], GameProcessPatterns: string[], AutoRestoreOnClose: boolean, MonitorIntervalSec: number}}
 */
function collectUbisoftOfflineConfig() {
    const titlePatterns = document.getElementById('ubisoftTitlePatterns');
    const processPatterns = document.getElementById('ubisoftProcessPatterns');
    const autoRestoreOnClose = document.getElementById('ubisoftAutoRestoreOnClose');
    const monitorInterval = document.getElementById('ubisoftMonitorInterval');

    const parseLines = input => String(input?.value || '')
        .split(/\r?\n/)
        .map(entry => entry.trim())
        .filter(Boolean);

    return {
        GameTitlePatterns: parseLines(titlePatterns),
        GameProcessPatterns: parseLines(processPatterns),
        AutoRestoreOnClose: !!autoRestoreOnClose?.checked,
        MonitorIntervalSec: Number(monitorInterval?.value || 4)
    };
}

/**
 * Envia la configuracion actual del modulo Ubisoft al backend.
 */
function saveUbisoftOfflineConfig() {
    const config = collectUbisoftOfflineConfig();
    showToast('Guardando configuracion de Ubisoft Offline...');
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'saveUbisoftOfflineConfig',
        config
    }));
}

/**
 * Restaura desde el backend la configuracion predeterminada del modulo Ubisoft.
 */
function resetUbisoftOfflineConfig() {
    const confirmed = window.confirm(
        'Esto reemplazara tu configuracion actual de Ubisoft Offline.\n\nDeseas continuar?'
    );
    if (!confirmed) {
        return;
    }

    showToast('Restaurando configuracion por defecto...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'resetUbisoftOfflineConfig' }));
}

/**
 * Solicita aplicar la solucion AC1.
 */
function applyAc1Patch() {
    showToast('Aplicando solucion de AC1...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'applyAc1Patch' }));
}

/**
 * Solicita aplicar la solucion RD2.
 */
function applyRd2Solution() {
    showToast('Selecciona la carpeta de RD2 para descargar y aplicar el fix...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'applyRd2Solution' }));
}

function findRd2DownloadableFix() {
    const items = Array.isArray(cachedDownloadableFixes?.Fixes) ? cachedDownloadableFixes.Fixes : [];
    const normalizedId = String(RD2_DOWNLOADABLE_FIX_ID).toLowerCase();

    return items.find(item => String(item?.Id || '').toLowerCase() === normalizedId)
        || items.find(item => String(item?.SteamAppId || '') === '1174180')
        || items.find(item => String(item?.GameName || '').toLowerCase() === 'red dead redemption 2')
        || null;
}

function canApplyRd2FromDownloadableCatalog() {
    if (findRd2DownloadableFix()) {
        return true;
    }

    return String(cachedDownloadableFixes?.Config?.CatalogUrl || '').trim().length > 0;
}

/**
 * Solicita sincronizar el catalogo remoto de fixes descargables.
 */
function refreshDownloadableFixesCatalog() {
    showToast('Sincronizando catalogo de fixes descargables...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'refreshDownloadableFixesCatalog' }));
}

/**
 * Solicita al backend intentar detectar automaticamente la carpeta de RD2.
 */
function detectRd2SolutionGameDir() {
    showToast('Buscando la carpeta de Red Dead Redemption 2...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'detectRd2SolutionGameDir' }));
}

/**
 * Solicita al backend abrir el selector nativo de carpeta para RD2.
 */
function browseRd2SolutionGameDir() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'browseRd2SolutionGameDir' }));
}

/**
 * Solicita revertir la solucion AC1.
 */
function undoAc1Patch() {
    showToast('Quitando solucion de AC1...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'undoAc1Patch' }));
}

/**
 * Solicita una nueva pasada de diagnostico del parche AC1.
 */
function runAc1PatchDiagnostics() {
    showToast('Ejecutando diagnostico del parche AC1...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'runAc1PatchDiagnostics' }));
}

/**
 * Recolecta la configuracion general del catalogo remoto.
 * @returns {{CatalogUrl: string, AutoRefreshOnStartup: boolean, CreateBackupBeforeApply: boolean}}
 */
function collectDownloadableFixesConfig() {
    const catalogUrl = document.getElementById('downloadableFixesCatalogUrl');
    const autoRefresh = document.getElementById('downloadableFixesAutoRefresh');
    const createBackup = document.getElementById('downloadableFixesCreateBackup');

    return {
        CatalogUrl: String(catalogUrl?.value || '').trim(),
        AutoRefreshOnStartup: !!autoRefresh?.checked,
        CreateBackupBeforeApply: !!createBackup?.checked
    };
}

/**
 * Guarda la configuracion del catalogo descargable.
 */
function saveDownloadableFixesConfig() {
    showToast('Guardando configuracion del catalogo descargable...');
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'saveDownloadableFixesConfig',
        config: collectDownloadableFixesConfig()
    }));
}

/**
 * Restaura la configuracion predeterminada del catalogo descargable.
 */
function resetDownloadableFixesConfig() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'resetDownloadableFixesConfig' }));
}

/**
 * Construye el id DOM del input de carpeta asociado a un fix.
 * @param {string} fixId
 * @returns {string}
 */
function getDownloadableFixGameDirInputId(fixId) {
    return `downloadableFixGameDir-${String(fixId || '').replace(/[^a-zA-Z0-9_-]/g, '_')}`;
}

/**
 * Guarda la ruta manual del juego para un fix concreto.
 * @param {string} fixId
 */
function saveDownloadableFixGameDir(fixId) {
    const input = document.getElementById(getDownloadableFixGameDirInputId(fixId));
    const gameDir = String(input?.value || '').trim();

    if (!gameDir) {
        clearDownloadableFixGameDir(fixId);
        return;
    }

    showToast('Guardando carpeta manual del juego...');
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'saveDownloadableFixGameDir',
        fixId,
        gameDir
    }));
}

/**
 * Elimina la ruta manual almacenada para un fix.
 * @param {string} fixId
 */
function clearDownloadableFixGameDir(fixId) {
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'clearDownloadableFixGameDir',
        fixId
    }));
}

/**
 * Abre el selector nativo de carpetas para un fix concreto.
 * @param {string} fixId
 */
function browseDownloadableFixGameDir(fixId) {
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'browseDownloadableFixGameDir',
        fixId
    }));
}

/**
 * Descarga si hace falta y aplica el fix solicitado.
 * @param {string} fixId
 * @param {string} title
 */
function applyDownloadableFix(fixId, title) {
    showToast(`Aplicando fix descargable: ${title || fixId}...`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'applyDownloadableFix',
        fixId
    }));
}

/**
 * Recolecta el formulario del parche AC1 en el formato esperado por C#.
 * @returns {{GameDir: string, ApplyHostsFix: boolean, PatchExecutables: boolean}}
 */
function collectAc1PatchConfig() {
    const gameDir = document.getElementById('ac1PatchGameDir');
    const applyHostsFix = document.getElementById('ac1PatchApplyHostsFix');
    const patchExecutables = document.getElementById('ac1PatchPatchExecutables');

    return {
        GameDir: String(gameDir?.value || '').trim(),
        ApplyHostsFix: !!applyHostsFix?.checked,
        PatchExecutables: !!patchExecutables?.checked
    };
}

/**
 * Envia la configuracion actual del parche AC1 al backend.
 */
function saveAc1PatchConfig() {
    showToast('Guardando configuracion del parche AC1...');
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'saveAc1PatchConfig',
        config: collectAc1PatchConfig()
    }));
}

/**
 * Restaura desde el backend la configuracion predeterminada del parche AC1.
 */
function resetAc1PatchConfig() {
    const confirmed = window.confirm(
        'Esto reemplazara tu configuracion actual del parche AC1.\n\nDeseas continuar?'
    );
    if (!confirmed) {
        return;
    }

    showToast('Restaurando configuracion por defecto...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'resetAc1PatchConfig' }));
}

/**
 * Recolecta el formulario de RD2 en el formato esperado por C#.
 * @returns {{GameDir: string, CreateBackup: boolean}}
 */
function collectRd2SolutionConfig() {
    const gameDir = document.getElementById('rd2SolutionGameDir');
    const createBackup = document.getElementById('rd2SolutionCreateBackup');

    return {
        GameDir: String(gameDir?.value || '').trim(),
        CreateBackup: !!createBackup?.checked
    };
}

/**
 * Envia la configuracion actual del modulo RD2 al backend.
 */
function saveRd2SolutionConfig() {
    showToast('Guardando configuracion de RD2...');
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'saveRd2SolutionConfig',
        config: collectRd2SolutionConfig()
    }));
}

/**
 * Restaura desde el backend la configuracion predeterminada del modulo RD2.
 */
function resetRd2SolutionConfig() {
    const confirmed = window.confirm(
        'Esto reemplazara la configuracion actual de RD2.\n\nDeseas continuar?'
    );
    if (!confirmed) {
        return;
    }

    showToast('Restaurando configuracion por defecto...');
    window.chrome.webview.postMessage(JSON.stringify({ action: 'resetRd2SolutionConfig' }));
}

/**
 * Renderiza el panel completo de Ubisoft Offline a partir del snapshot recibido.
 * @param {object} snapshot
 */
function renderUbisoftOffline(snapshot) {
    const normalized = snapshot || {};
    const banner = normalized.Banner || {};
    const tone = getUbisoftTone(banner.Tone);

    const bannerCard = document.getElementById('ubisoftBannerCard');
    const bannerTitle = document.getElementById('ubisoftBannerTitle');
    const bannerDetail = document.getElementById('ubisoftBannerDetail');
    const bannerPill = document.getElementById('ubisoftBannerPill');
    const activateButton = document.getElementById('ubisoftActivateButton');
    const restoreButton = document.getElementById('ubisoftRestoreButton');
    const lastActivated = document.getElementById('ubisoftLastActivated');
    const currentGame = document.getElementById('ubisoftCurrentGame');
    const warningBanner = document.getElementById('ubisoftFirewallWarning');

    if (bannerCard) {
        bannerCard.className = `ubisoft-banner-card tone-${tone}`;
    }
    if (bannerTitle) {
        bannerTitle.textContent = banner.Title || 'Sincronizando panel';
    }
    if (bannerDetail) {
        bannerDetail.textContent = banner.Detail || 'Cargando diagnostico y estado del modulo.';
    }
    if (bannerPill) {
        bannerPill.textContent = normalized.OfflineActive ? 'Sesion activa' : normalized.RecoveryPending ? 'Recuperacion pendiente' : 'Disponible';
    }
    if (activateButton) {
        activateButton.disabled = !normalized.CanActivate;
    }
    if (restoreButton) {
        restoreButton.disabled = !normalized.CanRestore;
        restoreButton.textContent = normalized.RestoreButtonLabel || 'Restaurar conexion';
    }
    if (lastActivated) {
        lastActivated.textContent = normalized.LastActivatedAt || 'Nunca';
    }
    if (currentGame) {
        currentGame.textContent = normalized.CurrentGame || 'No detectado';
    }

    if (warningBanner) {
        warningBanner.style.display = normalized.FirewallActive ? 'none' : 'flex';
    }

    const firewallActive = !!normalized.FirewallActive;
    if (!firewallActive && window.lastFirewallState !== false) {
        showToast('Advertencia: El Firewall de Windows está desactivado.', true);
    }
    window.lastFirewallState = firewallActive;

    renderUbisoftStateItems('ubisoftStateList', normalized.StateRows);
    renderUbisoftStateItems('ubisoftDiagnosticsList', normalized.Diagnostics);
    renderUbisoftLogs(normalized.Logs);
    syncUbisoftConfigForm(normalized.Config || {});
}

/**
 * Renderiza el panel completo del parche AC1 a partir del snapshot recibido.
 * @param {object} snapshot
 */
function renderAc1Patch(snapshot) {
    const normalized = snapshot || {};
    const banner = normalized.Banner || {};
    const tone = getUbisoftTone(banner.Tone);
    const hasActiveFix = normalized.HostsStatus === 'Aplicado' || normalized.ExecutableStatus === 'Patcheado';

    const bannerCard = document.getElementById('ac1PatchBannerCard');
    const bannerTitle = document.getElementById('ac1PatchBannerTitle');
    const bannerDetail = document.getElementById('ac1PatchBannerDetail');
    const bannerPill = document.getElementById('ac1PatchBannerPill');
    const applyButton = document.getElementById('ac1PatchApplyButton');
    const undoButton = document.getElementById('ac1PatchUndoButton');
    const lastApplied = document.getElementById('ac1PatchLastApplied');
    const resolvedGameDir = document.getElementById('ac1PatchResolvedGameDir');
    const hostsStatus = document.getElementById('ac1PatchHostsStatus');
    const executableStatus = document.getElementById('ac1PatchExecutableStatus');

    if (bannerCard) {
        bannerCard.className = `ubisoft-banner-card tone-${tone}`;
    }
    if (bannerTitle) {
        bannerTitle.textContent = banner.Title || 'Sincronizando panel';
    }
    if (bannerDetail) {
        bannerDetail.textContent = banner.Detail || 'Cargando diagnostico del parche AC1.';
    }
    if (bannerPill) {
        bannerPill.textContent = hasActiveFix ? 'Fix activo' : normalized.ResolvedGameDir === 'No detectado' ? 'Revision pendiente' : 'Disponible';
    }
    if (applyButton) {
        applyButton.disabled = !normalized.CanApply;
    }
    if (undoButton) {
        undoButton.disabled = !normalized.CanUndo;
    }
    if (lastApplied) {
        lastApplied.textContent = normalized.LastAppliedAt || 'Nunca';
    }
    if (resolvedGameDir) {
        resolvedGameDir.textContent = normalized.ResolvedGameDir || 'No detectado';
    }
    if (hostsStatus) {
        hostsStatus.textContent = normalized.HostsStatus || 'Sin comprobar';
    }
    if (executableStatus) {
        executableStatus.textContent = normalized.ExecutableStatus || 'Sin comprobar';
    }

    renderUbisoftStateItems('ac1PatchStateList', normalized.StateRows);
    renderUbisoftStateItems('ac1PatchDiagnosticsList', normalized.Diagnostics);
    renderUbisoftLogs(normalized.Logs, 'ac1PatchLogList');
    syncAc1PatchConfigForm(normalized.Config || {});
}

/**
 * Renderiza el panel completo de la solucion RD2 a partir del snapshot recibido.
 * @param {object} snapshot
 */
function renderRd2Solution(snapshot) {
    const normalized = snapshot || {};
    const banner = normalized.Banner || {};
    const tone = getUbisoftTone(banner.Tone);
    const hasRemoteFixFlow = canApplyRd2FromDownloadableCatalog();

    const bannerCard = document.getElementById('rd2SolutionBannerCard');
    const bannerTitle = document.getElementById('rd2SolutionBannerTitle');
    const bannerDetail = document.getElementById('rd2SolutionBannerDetail');
    const bannerPill = document.getElementById('rd2SolutionBannerPill');
    const applyButton = document.getElementById('rd2SolutionApplyButton');
    const fileCount = document.getElementById('rd2SolutionFileCount');
    const resolvedGameDir = document.getElementById('rd2SolutionResolvedGameDir');
    const lastApplied = document.getElementById('rd2SolutionLastApplied');
    const backupStatus = document.getElementById('rd2SolutionBackupStatus');
    const packagedSourceDir = document.getElementById('rd2SolutionPackagedSourceDir');

    if (bannerCard) {
        bannerCard.className = `ubisoft-banner-card tone-${tone}`;
    }
    if (bannerTitle) {
        bannerTitle.textContent = banner.Title || 'Sincronizando panel';
    }
    if (bannerDetail) {
        bannerDetail.textContent = banner.Detail || 'Cargando el estado del modulo RD2.';
    }
    if (bannerPill) {
        bannerPill.textContent = Number(normalized.PackagedFilesCount || 0) > 0 ? 'Integrado' : 'Faltante';
    }
    if (applyButton) {
        applyButton.disabled = !normalized.CanApply && !hasRemoteFixFlow;
        applyButton.title = hasRemoteFixFlow
            ? 'Selecciona la carpeta del juego para descargar y aplicar el fix remoto.'
            : 'Selecciona la carpeta del juego para aplicar el paquete integrado.';
    }
    if (fileCount) {
        fileCount.textContent = String(Number(normalized.PackagedFilesCount || 0));
    }
    if (resolvedGameDir) {
        resolvedGameDir.textContent = normalized.ResolvedGameDir || 'No detectado';
    }
    if (lastApplied) {
        lastApplied.textContent = normalized.LastAppliedAt || 'Nunca';
    }
    if (backupStatus) {
        backupStatus.textContent = normalized.BackupStatus || 'Sin configurar';
    }
    if (packagedSourceDir) {
        packagedSourceDir.value = normalized.PackagedSourceDir || '';
    }

    renderUbisoftStateItems('rd2SolutionStateList', normalized.StateRows);
    renderUbisoftStateItems('rd2SolutionDiagnosticsList', normalized.Diagnostics);
    renderUbisoftLogs(normalized.Logs, 'rd2SolutionLogList');
    syncRd2SolutionConfigForm(normalized.Config || {});
}

/**
 * Renderiza el panel del catalogo remoto de fixes descargables.
 * @param {object} snapshot
 */
function renderDownloadableFixes(snapshot) {
    const normalized = snapshot || {};
    const banner = normalized.Banner || {};
    const tone = getUbisoftTone(banner.Tone);

    const bannerCard = document.getElementById('downloadableFixesBannerCard');
    const bannerTitle = document.getElementById('downloadableFixesBannerTitle');
    const bannerDetail = document.getElementById('downloadableFixesBannerDetail');
    const bannerPill = document.getElementById('downloadableFixesBannerPill');
    const catalogVersion = document.getElementById('downloadableFixesCatalogVersion');
    const lastRefresh = document.getElementById('downloadableFixesLastRefresh');
    const availableCount = document.getElementById('downloadableFixesAvailableCount');
    const downloadedCount = document.getElementById('downloadableFixesDownloadedCount');
    const readyCount = document.getElementById('downloadableFixesReadyCount');
    const cacheRoot = document.getElementById('downloadableFixesCacheRoot');

    if (bannerCard) {
        bannerCard.className = `ubisoft-banner-card tone-${tone}`;
    }
    if (bannerTitle) {
        bannerTitle.textContent = banner.Title || 'Sincronizando catalogo';
    }
    if (bannerDetail) {
        bannerDetail.textContent = banner.Detail || 'Cargando manifest, cache local y estado de paquetes.';
    }
    if (bannerPill) {
        bannerPill.textContent = Number(normalized.ReadyToApplyCount || 0) > 0
            ? 'Listo'
            : Number(normalized.AvailableFixesCount || 0) > 0
                ? 'Sincronizado'
                : 'Pendiente';
    }
    if (catalogVersion) {
        catalogVersion.textContent = normalized.CatalogVersion || 'Sin sincronizar';
    }
    if (lastRefresh) {
        lastRefresh.textContent = normalized.LastRefreshAt || 'Nunca';
    }
    if (availableCount) {
        availableCount.textContent = String(Number(normalized.AvailableFixesCount || 0));
    }
    if (downloadedCount) {
        downloadedCount.textContent = String(Number(normalized.DownloadedFixesCount || 0));
    }
    if (readyCount) {
        readyCount.textContent = String(Number(normalized.ReadyToApplyCount || 0));
    }
    if (cacheRoot) {
        cacheRoot.value = normalized.CacheRoot || '';
    }

    renderUbisoftStateItems('downloadableFixesDiagnosticsList', normalized.Diagnostics);
    renderUbisoftLogs(normalized.Logs, 'downloadableFixesLogList');
    syncDownloadableFixesConfigForm(normalized.Config || {});
    renderDownloadableFixItems(normalized.Fixes);
}

/**
 * Refresca los inputs de Ubisoft Offline sin pisar el control actualmente editado.
 * @param {object} config
 */
function syncUbisoftConfigForm(config) {
    const titlePatterns = document.getElementById('ubisoftTitlePatterns');
    const processPatterns = document.getElementById('ubisoftProcessPatterns');
    const autoRestoreOnClose = document.getElementById('ubisoftAutoRestoreOnClose');
    const monitorInterval = document.getElementById('ubisoftMonitorInterval');

    setValueIfIdle(titlePatterns, Array.isArray(config.GameTitlePatterns) ? config.GameTitlePatterns.join('\n') : '');
    setValueIfIdle(processPatterns, Array.isArray(config.GameProcessPatterns) ? config.GameProcessPatterns.join('\n') : '');

    if (autoRestoreOnClose && document.activeElement !== autoRestoreOnClose) {
        autoRestoreOnClose.checked = !!config.AutoRestoreOnClose;
    }
    if (monitorInterval) {
        const normalizedValue = String(Number(config.MonitorIntervalSec || 4));
        setValueIfIdle(monitorInterval, normalizedValue);
    }
}

/**
 * Refresca los inputs del modulo AC1 sin sobrescribir el campo activo del usuario.
 * @param {object} config
 */
function syncAc1PatchConfigForm(config) {
    const gameDir = document.getElementById('ac1PatchGameDir');
    const applyHostsFix = document.getElementById('ac1PatchApplyHostsFix');
    const patchExecutables = document.getElementById('ac1PatchPatchExecutables');

    setValueIfIdle(gameDir, String(config.GameDir || ''));

    if (applyHostsFix && document.activeElement !== applyHostsFix) {
        applyHostsFix.checked = !!config.ApplyHostsFix;
    }
    if (patchExecutables && document.activeElement !== patchExecutables) {
        patchExecutables.checked = !!config.PatchExecutables;
    }
}

/**
 * Refresca los inputs del modulo RD2 sin sobrescribir el campo activo del usuario.
 * @param {object} config
 */
function syncRd2SolutionConfigForm(config) {
    const gameDir = document.getElementById('rd2SolutionGameDir');
    const createBackup = document.getElementById('rd2SolutionCreateBackup');

    setValueIfIdle(gameDir, String(config.GameDir || ''));

    if (createBackup && document.activeElement !== createBackup) {
        createBackup.checked = config.CreateBackup !== false;
    }
}

/**
 * Refresca los inputs del catalogo descargable sin sobrescribir el campo activo.
 * @param {object} config
 */
function syncDownloadableFixesConfigForm(config) {
    const catalogUrl = document.getElementById('downloadableFixesCatalogUrl');
    const autoRefresh = document.getElementById('downloadableFixesAutoRefresh');
    const createBackup = document.getElementById('downloadableFixesCreateBackup');

    setValueIfIdle(catalogUrl, String(config.CatalogUrl || ''));

    if (autoRefresh && document.activeElement !== autoRefresh) {
        autoRefresh.checked = config.AutoRefreshOnStartup !== false;
    }
    if (createBackup && document.activeElement !== createBackup) {
        createBackup.checked = config.CreateBackupBeforeApply !== false;
    }
}

/**
 * Renderiza la lista de fixes descargables publicada por el catalogo.
 * @param {Array<object>} items
 */
function renderDownloadableFixItems(items) {
    const root = document.getElementById('downloadableFixesList');
    if (!root) {
        return;
    }

    clearElement(root);

    if (!Array.isArray(items) || items.length === 0) {
        const empty = document.createElement('div');
        empty.className = 'ubisoft-empty-row';
        empty.textContent = 'No hay fixes publicados en el catalogo actual.';
        root.appendChild(empty);
        return;
    }

    items.forEach(item => {
        const card = document.createElement('article');
        card.className = 'downloadable-fix-card';
        if (item?.NeedsGameDirSelection) {
            card.classList.add('needs-attention');
        }

        const header = document.createElement('div');
        header.className = 'downloadable-fix-header';

        const copy = document.createElement('div');
        copy.className = 'downloadable-fix-copy';

        const titleRow = document.createElement('div');
        titleRow.className = 'downloadable-fix-title-row';

        const title = document.createElement('h4');
        title.textContent = item?.Title || 'Fix descargable';

        const category = document.createElement('span');
        category.className = 'downloadable-fix-tag';
        category.textContent = item?.Category || 'patch';

        const game = document.createElement('p');
        game.className = 'downloadable-fix-game';
        game.textContent = item?.GameName || 'Juego sin nombre';

        const description = document.createElement('p');
        description.className = 'downloadable-fix-description';
        description.textContent = item?.Description || 'Sin descripcion adicional.';

        titleRow.append(title, category);
        copy.append(titleRow, game, description);

        const meta = document.createElement('div');
        meta.className = 'downloadable-fix-meta';
        meta.append(
            buildDownloadableFixMetaItem('Version', item?.Version || '-'),
            buildDownloadableFixMetaItem('Paquete', item?.DownloadStatus || 'Pendiente'),
            buildDownloadableFixMetaItem('Estado', item?.ApplyStatus || 'Sin aplicar'),
            buildDownloadableFixMetaItem('Steam AppId', item?.SteamAppId || 'Manual')
        );

        header.append(copy, meta);

        const pathGroup = document.createElement('div');
        pathGroup.className = 'downloadable-fix-path-group';

        const pathLabel = document.createElement('span');
        pathLabel.className = 'downloadable-fix-path-label';
        pathLabel.textContent = 'Carpeta del juego';

        const pathActions = document.createElement('div');
        pathActions.className = 'ubisoft-inline-action';

        const pathInput = document.createElement('input');
        pathInput.className = 'ubisoft-text-input';
        pathInput.type = 'text';
        pathInput.id = getDownloadableFixGameDirInputId(item?.Id || '');
        pathInput.placeholder = 'Selecciona o pega la carpeta del juego';
        pathInput.value = item?.ResolvedGameDir && item.ResolvedGameDir !== 'No detectado'
            ? item.ResolvedGameDir
            : '';

        const browseButton = document.createElement('button');
        browseButton.className = 'ubisoft-inline-btn';
        browseButton.type = 'button';
        browseButton.textContent = 'Examinar';
        browseButton.addEventListener('click', () => browseDownloadableFixGameDir(item?.Id || ''));

        pathActions.append(pathInput, browseButton);
        pathGroup.append(pathLabel, pathActions);

        const actions = document.createElement('div');
        actions.className = 'downloadable-fix-actions';

        const applyButton = document.createElement('button');
        applyButton.className = 'ubisoft-action-btn primary';
        applyButton.type = 'button';
        applyButton.disabled = !item?.CanApply;
        applyButton.textContent = item?.IsDownloaded ? 'Aplicar fix' : 'Descargar y aplicar';
        applyButton.addEventListener('click', () => applyDownloadableFix(item?.Id || '', item?.Title || ''));

        const saveButton = document.createElement('button');
        saveButton.className = 'ubisoft-action-btn secondary';
        saveButton.type = 'button';
        saveButton.textContent = 'Guardar ruta';
        saveButton.addEventListener('click', () => saveDownloadableFixGameDir(item?.Id || ''));

        const clearButton = document.createElement('button');
        clearButton.className = 'ubisoft-action-btn tertiary';
        clearButton.type = 'button';
        clearButton.textContent = 'Limpiar ruta';
        clearButton.addEventListener('click', () => clearDownloadableFixGameDir(item?.Id || ''));

        actions.append(applyButton, saveButton, clearButton);

        const progressContainer = document.createElement('div');
        progressContainer.className = 'download-progress-container';
        progressContainer.id = `progress-container-${item?.Id}`;
        progressContainer.style.display = 'none';

        const progressBar = document.createElement('div');
        progressBar.className = 'download-progress-bar';

        const progressFill = document.createElement('div');
        progressFill.className = 'download-progress-fill';
        progressFill.id = `progress-fill-${item?.Id}`;

        const progressText = document.createElement('div');
        progressText.className = 'download-progress-text';
        progressText.id = `progress-text-${item?.Id}`;
        progressText.textContent = '0% (0 / 0 MB)';

        progressBar.append(progressFill);
        progressContainer.append(progressBar, progressText);

        const footer = document.createElement('div');
        footer.className = 'downloadable-fix-footer';
        footer.append(
            buildDownloadableFixFootnote('Ultima descarga', item?.LastDownloadedAt || 'Nunca'),
            buildDownloadableFixFootnote('Ultima aplicacion', item?.LastAppliedAt || 'Nunca'),
            buildDownloadableFixFootnote('Ultimo respaldo', item?.LastBackupDir || 'Sin respaldo'),
            buildDownloadableFixFootnote('Ultima copia', item?.LastCopiedFileCount ? `${item.LastCopiedFileCount} archivo(s)` : 'Sin aplicar')
        );

        card.append(header, pathGroup, actions, progressContainer, footer);
        root.appendChild(card);
    });
}

/**
 * Construye una celda de metadatos para un fix descargable.
 * @param {string} label
 * @param {string} value
 * @returns {HTMLDivElement}
 */
function buildDownloadableFixMetaItem(label, value) {
    const item = document.createElement('div');
    item.className = 'downloadable-fix-meta-item';

    const caption = document.createElement('span');
    caption.textContent = label;

    const strong = document.createElement('strong');
    strong.textContent = value;

    item.append(caption, strong);
    return item;
}

/**
 * Construye una nota de pie de card para un fix descargable.
 * @param {string} label
 * @param {string} value
 * @returns {HTMLDivElement}
 */
function buildDownloadableFixFootnote(label, value) {
    const item = document.createElement('div');
    item.className = 'downloadable-fix-footnote';

    const caption = document.createElement('span');
    caption.textContent = label;

    const strong = document.createElement('strong');
    strong.textContent = value;

    item.append(caption, strong);
    return item;
}

function setValueIfIdle(element, value) {
    if (!element || document.activeElement === element) {
        return;
    }

    element.value = value;
}

/**
 * Renderiza listas de estado/diagnostico reutilizadas por los tres modulos de soluciones.
 * @param {string} elementId
 * @param {Array<object>} items
 */
function renderUbisoftStateItems(elementId, items) {
    const root = document.getElementById(elementId);
    if (!root) {
        return;
    }

    clearElement(root);

    if (!Array.isArray(items) || items.length === 0) {
        const empty = document.createElement('div');
        empty.className = 'ubisoft-empty-row';
        empty.textContent = 'Sin datos disponibles.';
        root.appendChild(empty);
        return;
    }

    items.forEach(item => {
        const row = document.createElement('div');
        row.className = `ubisoft-state-row tone-${getUbisoftTone(item?.Tone)}`;

        const header = document.createElement('div');
        header.className = 'ubisoft-state-header';

        const title = document.createElement('strong');
        title.textContent = item?.Component || 'Elemento';

        const status = document.createElement('span');
        status.className = 'ubisoft-state-badge';
        status.textContent = item?.Status || 'Sin estado';

        header.append(title, status);

        const detail = document.createElement('p');
        detail.textContent = item?.Detail || '';

        row.append(header, detail);
        root.appendChild(row);
    });
}

/**
 * Renderiza el historial de logs de un modulo mostrando primero el evento mas reciente.
 * @param {Array<object>} logs
 * @param {string} [elementId='ubisoftLogList']
 */
function renderUbisoftLogs(logs, elementId = 'ubisoftLogList') {
    const root = document.getElementById(elementId);
    if (!root) {
        return;
    }

    clearElement(root);

    if (!Array.isArray(logs) || logs.length === 0) {
        const empty = document.createElement('div');
        empty.className = 'ubisoft-empty-row';
        empty.textContent = 'Todavia no hay eventos registrados.';
        root.appendChild(empty);
        return;
    }

    logs.slice().reverse().forEach(entry => {
        const row = document.createElement('div');
        row.className = 'ubisoft-log-row';

        const meta = document.createElement('div');
        meta.className = 'ubisoft-log-meta';
        meta.textContent = `[${entry?.Timestamp || '--:--:--'}] [${entry?.Level || 'INFO'}]`;

        const message = document.createElement('div');
        message.className = 'ubisoft-log-message';
        message.textContent = entry?.Message || '';

        row.append(meta, message);
        root.appendChild(row);
    });
}

/**
 * Normaliza los tonos del backend al conjunto de clases CSS usadas por la UI.
 * @param {string} tone
 * @returns {string}
 */
function getUbisoftTone(tone) {
    switch (String(tone || '').toLowerCase()) {
        case 'accent':
            return 'accent';
        case 'success':
            return 'success';
        case 'warning':
            return 'warning';
        case 'danger':
        case 'error':
            return 'danger';
        default:
            return 'neutral';
    }
}

/**
 * Solicita el escaneo de juegos al backend evitando lanzar mas de uno en paralelo.
 */
function requestGames() {
    if (gamesScanInProgress) {
        return;
    }

    gamesScanInProgress = true;
    showGamesLoading();
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getGames' }));
}

/**
 * Sustituye la grilla por el estado visual de carga del escaneo.
 */
function showGamesLoading() {
    const grid = document.getElementById('gamesGrid');
    const emptyState = document.getElementById('gamesEmptyState');
    if (!grid || !emptyState) {
        return;
    }

    grid.style.display = 'none';
    emptyState.style.display = 'flex';
    emptyState.innerHTML = `
        <svg viewBox="0 0 24 24" fill="none" class="spin" stroke="currentColor" stroke-width="2"><path d="M21 12a9 9 0 11-6.219-8.56"></path></svg>
        <h3>Escaneando bibliotecas</h3>
        <p>Espera un momento...</p>
    `;
    updateLibraryOverview(cachedGames, (document.getElementById('gamesSearch')?.value || '').trim());
}

/**
 * Sustituye la grilla por un estado de error recuperable.
 * @param {string} message
 */
function showGamesError(message) {
    const grid = document.getElementById('gamesGrid');
    const emptyState = document.getElementById('gamesEmptyState');
    if (!grid || !emptyState) {
        return;
    }

    grid.style.display = 'none';
    emptyState.style.display = 'flex';
    emptyState.innerHTML = `
        <svg viewBox="0 0 24 24" fill="none" stroke="#FF4444" stroke-width="2"><circle cx="12" cy="12" r="10"></circle><line x1="12" y1="8" x2="12" y2="12"></line><line x1="12" y1="16" x2="12.01" y2="16"></line></svg>
        <h3>Error de detección</h3>
        <p>${escapeHtml(message)}</p>
        <button class="launch-btn" onclick="requestGames()">Reintentar escaneo</button>
    `;
    updateLibraryOverview([], '');
}

/**
 * Muestra el estado vacio cuando Steam no devolvio juegos instalados.
 */
function showGamesEmpty() {
    const grid = document.getElementById('gamesGrid');
    const emptyState = document.getElementById('gamesEmptyState');
    if (!grid || !emptyState) {
        return;
    }

    grid.style.display = 'none';
    emptyState.style.display = 'flex';
    emptyState.innerHTML = `
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"></circle><line x1="12" y1="8" x2="12" y2="12"></line><line x1="12" y1="16" x2="12.01" y2="16"></line></svg>
        <h3>No se encontraron juegos</h3>
        <p>No se detectaron juegos instalados en las carpetas locales de Steam.</p>
        <button class="launch-btn" onclick="requestGames()">Volver a escanear</button>
    `;
    updateLibraryOverview([], '');
}

/**
 * Muestra el estado vacio cuando el filtro actual no coincide con ningun juego.
 * @param {string} term
 */
function showGamesNoResults(term) {
    const grid = document.getElementById('gamesGrid');
    const emptyState = document.getElementById('gamesEmptyState');
    if (!grid || !emptyState) {
        return;
    }

    grid.style.display = 'none';
    emptyState.style.display = 'flex';
    emptyState.innerHTML = `
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="11" cy="11" r="8"></circle><line x1="21" y1="21" x2="16.65" y2="16.65"></line></svg>
        <h3>Sin resultados</h3>
        <p>Ningún juego instalado coincide con "${escapeHtml(term)}".</p>
    `;
    updateLibraryOverview([], term);
}

/**
 * Aplica el filtro de busqueda actual sobre los juegos cacheados y renderiza el resultado.
 */
function filterGames() {
    const search = document.getElementById('gamesSearch');
    const term = (search?.value || '').trim().toLowerCase();

    if (cachedGames.length === 0) {
        showGamesEmpty();
        setActiveGame(null);
        return;
    }

    // Filtrar por plataforma (si es null se asume 'steam')
    const platformFiltered = cachedGames.filter(game => {
        const platform = (game.Platform || 'steam').toLowerCase();
        return platform === currentLibraryPlatform;
    });

    // Luego filtrar por término de búsqueda
    const filteredGames = term.length === 0
        ? platformFiltered
        : platformFiltered.filter(game => String(game.Name || '').toLowerCase().includes(term));

    if (filteredGames.length === 0) {
        setActiveGame(null);
        if (term.length > 0) {
            showGamesNoResults(term);
        } else {
            showGamesEmpty();
        }
        return;
    }

    updateLibraryOverview(filteredGames, term);
    renderGames(filteredGames);
}

/**
 * Convierte un tamano en bytes a una cadena legible para tooltips y estadisticas.
 * @param {number} bytes
 * @returns {string}
 */
function formatBytes(bytes) {
    if (!Number.isFinite(bytes) || bytes <= 0) {
        return 'Tamaño desconocido';
    }

    const base = 1024;
    const sizes = ['Bytes', 'KB', 'MB', 'GB', 'TB'];
    const index = Math.floor(Math.log(bytes) / Math.log(base));
    return `${parseFloat((bytes / Math.pow(base, index)).toFixed(2))} ${sizes[index]}`;
}

function getGameCoverPlaceholder(name) {
    const letter = name ? name.charAt(0).toUpperCase() : '?';
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 600 300"><rect width="600" height="300" fill="#141A2B"/><text x="300" y="150" font-family="Segoe UI, Arial, sans-serif" font-size="80" font-weight="700" fill="#00F0FF" text-anchor="middle" dominant-baseline="central" opacity="0.3">${letter}</text></svg>`;
    return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

function createIconElement(markup) {
    const wrapper = document.createElement('span');
    wrapper.innerHTML = markup;
    return wrapper;
}

function createStatItem(iconMarkup, label, title) {
    const item = document.createElement('div');
    item.className = 'stat-item';
    if (title) {
        item.title = title;
    }

    item.append(createIconElement(iconMarkup), document.createTextNode(` ${label}`));
    return item;
}

function createMenuItem(iconMarkup, label, handler, isDanger = false) {
    const item = document.createElement('div');
    item.className = 'menu-item';
    if (isDanger) {
        item.classList.add('danger');
    }
    item.append(createIconElement(iconMarkup), document.createTextNode(` ${label}`));
    item.addEventListener('click', event => {
        event.stopPropagation();
        closeAllMenus();
        handler();
    });
    return item;
}

function createAccountBadge(account, confidence) {
    const badge = document.createElement('div');
    badge.className = 'account-badge';

    let borderColor = 'var(--text-secondary)';
    if (confidence === 'Confirmed' || confidence === 'Linked') {
        borderColor = '#00F0FF';
    } else if (confidence === 'Inferred') {
        borderColor = '#FFAA00';
    } else if (confidence === 'Manual') {
        borderColor = '#00FF66';
    }
    badge.style.borderColor = borderColor;

    const avatar = document.createElement('img');
    avatar.src = getAvatarPlaceholder(account.Name);
    avatar.alt = `Avatar de ${account.Name || account.AccountName || account.SteamId}`;

    const label = document.createElement('span');
    label.textContent = account.Name || account.AccountName || account.SteamId;
    label.title = getAssociationConfidenceLabel(confidence);

    badge.append(avatar, label);
    return badge;
}

function createAccountStateBadge(text, variant) {
    const badge = document.createElement('div');
    badge.className = `account-status-badge ${variant || ''}`.trim();
    badge.textContent = text;
    return badge;
}

/**
 * Global reference and variables for platform selector and active game details.
 */
let activeGame = null;
let currentLibraryPlatform = 'steam';
let currentAccountsPlatform = 'steam';

/**
 * Selecciona una plataforma para filtrar la biblioteca de juegos.
 * @param {string} platform
 */
function selectLibraryPlatform(platform) {
    currentLibraryPlatform = platform;
    document.querySelectorAll('#libraryPlatformTabs .platform-tab').forEach(btn => {
        btn.classList.toggle('active', btn.dataset.platform === platform);
    });
    filterGames();
}

/**
 * Selecciona una plataforma en la vista de cuentas y conmuta la visualización de grillas.
 * @param {string} platform
 */
function selectAccountsPlatform(platform) {
    currentAccountsPlatform = platform;
    document.querySelectorAll('#accountsPlatformTabs .platform-tab').forEach(btn => {
        btn.classList.toggle('active', btn.dataset.platform === platform);
    });

    const steamGrid = document.getElementById('accountsGrid');
    const epicGrid = document.getElementById('epicAccountsGrid');
    const eaGrid = document.getElementById('eaAccountsGrid');
    
    const epicEmpty = document.getElementById('epicAccountsEmptyState');
    const eaEmpty = document.getElementById('eaAccountsEmptyState');

    if (steamGrid) steamGrid.style.display = platform === 'steam' ? 'grid' : 'none';
    
    if (epicGrid) {
        if (platform === 'epic') {
            if (cachedEpicAccounts.length === 0) {
                epicGrid.style.display = 'none';
                if (epicEmpty) epicEmpty.style.display = 'flex';
            } else {
                epicGrid.style.display = 'grid';
                if (epicEmpty) epicEmpty.style.display = 'none';
            }
        } else {
            epicGrid.style.display = 'none';
            if (epicEmpty) epicEmpty.style.display = 'none';
        }
    }

    if (eaGrid) {
        if (platform === 'ea') {
            if (cachedEaAccounts.length === 0) {
                eaGrid.style.display = 'none';
                if (eaEmpty) eaEmpty.style.display = 'flex';
            } else {
                eaGrid.style.display = 'grid';
                if (eaEmpty) eaEmpty.style.display = 'none';
            }
        } else {
            eaGrid.style.display = 'none';
            if (eaEmpty) eaEmpty.style.display = 'none';
        }
    }

    // Actualiza textos explicativos y botones de añadir cuenta
    const statusText = document.getElementById('statusText');
    const addBtn = document.getElementById('addAccountBtn');
    
    if (platform === 'steam') {
        if (statusText) statusText.textContent = 'Selecciona una cuenta para iniciarla directamente en modo sin conexion.';
        if (addBtn) {
            addBtn.innerHTML = `
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                    <path d="M12 5v14"></path>
                    <path d="M5 12h14"></path>
                </svg>
                Añadir cuenta Steam`;
            addBtn.onclick = openSteamAccountLogin;
        }
    } else if (platform === 'epic') {
        if (statusText) statusText.textContent = 'Selecciona una cuenta para iniciar sesion sin conexion en Epic Games.';
        if (addBtn) {
            addBtn.innerHTML = `
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                    <path d="M12 5v14"></path>
                    <path d="M5 12h14"></path>
                </svg>
                Añadir cuenta Epic`;
            addBtn.onclick = openEpicAccountLogin;
        }
        if (cachedEpicAccounts.length === 0 && !epicScanInProgress) {
            requestEpicAccounts();
        }
    } else if (platform === 'ea') {
        if (statusText) statusText.textContent = 'Selecciona una cuenta para iniciar sesion sin conexion en EA App.';
        if (addBtn) {
            addBtn.innerHTML = `
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" aria-hidden="true">
                    <path d="M12 5v14"></path>
                    <path d="M5 12h14"></path>
                </svg>
                Añadir cuenta EA`;
            addBtn.onclick = openEaAccountLogin;
        }
        if (cachedEaAccounts.length === 0 && !eaScanInProgress) {
            requestEaAccounts();
        }
    }
}

/**
 * Ayudante para establecer la imagen de fondo de la aplicación.
 * Prioriza el hero art de Steam CDN y tiene fallback al cover local.
 */
function setAppBackground(game) {
    const bg = document.getElementById('appBackground');
    const bgFade = document.getElementById('appBackgroundFade');
    if (!bg) return;
    
    // Increment and get request ID to avoid race conditions on rapid clicking
    const requestId = (parseInt(bg.dataset.bgRequestId || '0', 10) + 1);
    bg.dataset.bgRequestId = requestId;
    
    if (!game) {
        bg.style.backgroundImage = 'none';
        if (bgFade) {
            bgFade.style.backgroundImage = 'none';
            bgFade.style.opacity = '0';
        }
        return;
    }
    
    const urlsToTry = [];
    const appId = game.AppId;
    const hasAppId = appId && !isNaN(appId) && String(appId).trim() !== '' && String(appId) !== '0';
    
    let landscapeCount = 0;
    if (hasAppId) {
        // 1. Local virtual host hero image
        urlsToTry.push(`https://appcache/librarycache/${appId}_library_hero.jpg`);
        // 2. Local virtual host header image
        urlsToTry.push(`https://appcache/librarycache/${appId}_header.jpg`);
        // 3. Steam CDN library hero
        urlsToTry.push(`https://cdn.cloudflare.steamstatic.com/steam/apps/${appId}/library_hero.jpg`);
        // 4. Steam CDN header
        urlsToTry.push(`https://cdn.cloudflare.steamstatic.com/steam/apps/${appId}/header.jpg`);
        landscapeCount = 4;
    }
    
    // 5. Local cover path
    if (game.CoverPath && game.CoverPath.trim() !== '') {
        urlsToTry.push(game.CoverPath);
    }
    
    // 6. Canvas placeholder
    urlsToTry.push(getGameCoverPlaceholder(game.Name));
    
    function tryLoadBackground(index) {
        if (parseInt(bg.dataset.bgRequestId, 10) !== requestId) return;
        if (index >= urlsToTry.length) return;
        
        const url = urlsToTry[index];
        const img = new Image();
        img.src = url;
        img.onload = () => {
            if (parseInt(bg.dataset.bgRequestId, 10) !== requestId) return;
            applyBackground(url, index < landscapeCount);
        };
        img.onerror = () => {
            if (parseInt(bg.dataset.bgRequestId, 10) !== requestId) return;
            tryLoadBackground(index + 1);
        };
    }
    
    function applyBackground(url, isLandscape) {
        const formattedUrl = `url('${escapeHtml(url).replace(/'/g, "\\'")}')`;
        
        if (bgFade) {
            bgFade.style.backgroundImage = formattedUrl;
            if (isLandscape) {
                bgFade.classList.remove('blurred-bg');
            } else {
                bgFade.classList.add('blurred-bg');
            }
            bgFade.style.opacity = '1';
            
            setTimeout(() => {
                if (parseInt(bg.dataset.bgRequestId, 10) !== requestId) return;
                bg.style.backgroundImage = formattedUrl;
                if (isLandscape) {
                    bg.classList.remove('blurred-bg');
                } else {
                    bg.classList.add('blurred-bg');
                }
                bgFade.style.opacity = '0';
            }, 600);
        } else {
            bg.style.backgroundImage = formattedUrl;
            if (isLandscape) {
                bg.classList.remove('blurred-bg');
            } else {
                bg.classList.add('blurred-bg');
            }
        }
    }
    
    tryLoadBackground(0);
}

/**
 * Inicializa el reloj digital flotante para el tema de consola.
 */
function initClock() {
    const clockEl = document.getElementById('topClock');
    if (!clockEl) return;
    
    let is24Hour = localStorage.getItem('clock-24h') === 'true';
    
    clockEl.addEventListener('click', () => {
        is24Hour = !is24Hour;
        localStorage.setItem('clock-24h', is24Hour);
        updateClock();
    });
    
    function updateClock() {
        const now = new Date();
        let hours = now.getHours();
        const minutes = String(now.getMinutes()).padStart(2, '0');
        
        if (is24Hour) {
            const formattedHours = String(hours).padStart(2, '0');
            clockEl.textContent = `${formattedHours}:${minutes}`;
        } else {
            const ampm = hours >= 12 ? 'PM' : 'AM';
            hours = hours % 12;
            hours = hours ? hours : 12;
            clockEl.textContent = `${hours}:${minutes} ${ampm}`;
        }
    }
    
    updateClock();
    setInterval(updateClock, 1000);
}

/**
 * Establece el juego activo y actualiza el panel de detalles #activeGameDetails.
 * @param {object} game
 */
function setActiveGame(game) {
    if (!game) {
        const panel = document.getElementById('activeGameDetails');
        if (panel) panel.style.display = 'none';
        activeGame = null;
        setAppBackground(null);
        return;
    }
    
    activeGame = game;
    const panel = document.getElementById('activeGameDetails');
    if (panel) panel.style.display = 'flex';

    // Cambiar la imagen de fondo borrosa del backdrop (fallback para temas clásicos)
    const coverUrl = game.CoverPath && game.CoverPath.trim() !== '' ? game.CoverPath : getGameCoverPlaceholder(game.Name);
    const backdrop = panel.querySelector('.active-game-backdrop');
    if (backdrop) {
        backdrop.style.backgroundImage = `url('${escapeHtml(coverUrl).replace(/'/g, "\\'")}')`;
    }
    
    // Establecer el fondo dinámico de la aplicación
    setAppBackground(game);

    // Título y progreso
    const title = document.getElementById('activeGameTitle');
    if (title) title.textContent = game.Name || 'Juego desconocido';

    const progress = document.getElementById('activeGameProgress');
    if (progress) progress.textContent = '45% In progress';

    // Verificar si tiene una cuenta asociada
    const associatedAccount = cachedAccounts.find(account => account.SteamId === game.AssociatedSteamId);
    const hasAssociatedAccount = !!associatedAccount;

    const status = document.getElementById('activeGameStatus');
    if (status) {
        status.textContent = hasAssociatedAccount ? `Cuenta: ${getAccountDisplayLabel(associatedAccount)}` : 'Cuenta pendiente';
        status.className = `active-game-status ${hasAssociatedAccount ? 'ready' : 'pending'}`;
    }

    // Botones de acciones
    const btnPlay = document.getElementById('btnPlayGame');
    const btnDenuvo = document.getElementById('btnDenuvo');
    const btnLink = document.getElementById('btnLinkAccount');

    if (btnPlay) {
        btnPlay.style.display = hasAssociatedAccount ? 'inline-flex' : 'none';
        btnPlay.onclick = () => {
            const isOffline = !!document.getElementById('detailsOfflineModeToggle')?.checked;
            playGame(game.AppId, isOffline);
        };
    }
    if (btnDenuvo) {
        btnDenuvo.style.display = hasAssociatedAccount ? 'inline-flex' : 'none';
        btnDenuvo.onclick = () => {
            activateDenuvoGame(game.AppId);
        };
    }
    if (btnLink) {
        btnLink.style.display = !hasAssociatedAccount ? 'inline-flex' : 'none';
        btnLink.onclick = () => {
            openAccountModal(game.AppId);
        };
    }

    const savePathInput = document.getElementById('activeGameSavePathInput');
    if (savePathInput) {
        savePathInput.value = game.SavePath || '';
    }
    refreshActiveGameCooldown(game);
}

let cooldownTimerInterval = null;
function refreshActiveGameCooldown(game) {
    if (cooldownTimerInterval) {
        clearInterval(cooldownTimerInterval);
        cooldownTimerInterval = null;
    }

    const btnPlay = document.getElementById('btnPlayGame');
    const btnDenuvo = document.getElementById('btnDenuvo');
    const btnReport = document.getElementById('btnDenuvoCooldown');
    const badge = document.getElementById('denuvoCooldownBadge');
    const timeEl = document.getElementById('denuvoCooldownTime');

    if (!badge || !timeEl || !btnReport) return;

    badge.style.display = 'none';
    btnReport.style.display = 'none';

    if (btnPlay) {
        btnPlay.style.opacity = '1';
        btnPlay.style.pointerEvents = 'auto';
    }
    if (btnDenuvo) {
        btnDenuvo.style.opacity = '1';
        btnDenuvo.style.pointerEvents = 'auto';
    }

    if (!game || !game.AssociatedSteamId) {
        return;
    }

    const key = `${game.AssociatedSteamId}_${game.AppId}`;
    const cooldowns = cachedSettings?.DenuvoCooldowns || {};

    if (cooldowns[key]) {
        const expiry = new Date(cooldowns[key]);
        const now = new Date();
        if (expiry > now) {
            badge.style.display = 'flex';
            if (btnPlay) {
                btnPlay.style.opacity = '0.5';
                btnPlay.style.pointerEvents = 'none';
            }
            if (btnDenuvo) {
                btnDenuvo.style.opacity = '0.5';
                btnDenuvo.style.pointerEvents = 'none';
            }

            function updateTimer() {
                const rem = new Date(cooldowns[key]) - new Date();
                if (rem <= 0) {
                    badge.style.display = 'none';
                    btnReport.style.display = 'inline-block';
                    if (btnPlay) {
                        btnPlay.style.opacity = '1';
                        btnPlay.style.pointerEvents = 'auto';
                    }
                    if (btnDenuvo) {
                        btnDenuvo.style.opacity = '1';
                        btnDenuvo.style.pointerEvents = 'auto';
                    }
                    clearInterval(cooldownTimerInterval);
                    cooldownTimerInterval = null;
                    return;
                }
                const hours = String(Math.floor(rem / 3600000)).padStart(2, '0');
                const minutes = String(Math.floor((rem % 3600000) / 60000)).padStart(2, '0');
                const seconds = String(Math.floor((rem % 60000) / 1000)).padStart(2, '0');
                timeEl.textContent = `${hours}:${minutes}:${seconds}`;
            }
            updateTimer();
            cooldownTimerInterval = setInterval(updateTimer, 1000);
            return;
        }
    }

    if (btnPlay) {
        btnPlay.style.opacity = '1';
        btnPlay.style.pointerEvents = 'auto';
    }
    if (btnDenuvo) {
        btnDenuvo.style.opacity = '1';
        btnDenuvo.style.pointerEvents = 'auto';
    }

    if (game.AssociatedSteamId) {
        btnReport.style.display = 'inline-block';
    }
}

function reportActiveGameDenuvoCooldown() {
    if (!activeGame || !activeGame.AssociatedSteamId) return;
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'reportDenuvoCooldown',
        appId: activeGame.AppId,
        steamId: activeGame.AssociatedSteamId
    }));
}

function clearActiveGameDenuvoCooldown() {
    if (!activeGame || !activeGame.AssociatedSteamId) return;
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'clearDenuvoCooldown',
        appId: activeGame.AppId,
        steamId: activeGame.AssociatedSteamId
    }));
}

/**
 * Construye la tarjeta simplificada de un juego (solo carátula y listeners de activación).
 * @param {object} game
 * @returns {HTMLDivElement}
 */
function createGameCard(game) {
    const card = document.createElement('article');
    card.className = 'game-card';

    // Hover y click llaman a setActiveGame(game) y cambian la selección visual
    card.addEventListener('mouseenter', () => {
        setActiveGame(game);
        document.querySelectorAll('#gamesGrid .game-card').forEach(c => c.classList.remove('selected'));
        card.classList.add('selected');
    });
    card.addEventListener('click', () => {
        setActiveGame(game);
        document.querySelectorAll('#gamesGrid .game-card').forEach(c => c.classList.remove('selected'));
        card.classList.add('selected');
    });

    const coverUrl = game.CoverPath && game.CoverPath.trim() !== '' ? game.CoverPath : getGameCoverPlaceholder(game.Name);
    const bgImage = document.createElement('div');
    bgImage.className = 'game-card-bg';
    bgImage.style.backgroundImage = `url('${escapeHtml(coverUrl).replace(/'/g, "\\'")}')`;
    card.appendChild(bgImage);

    // Overlay con el nombre del juego
    const titleOverlay = document.createElement('div');
    titleOverlay.className = 'game-card-title-overlay';
    titleOverlay.textContent = game.Name || 'Juego';
    card.appendChild(titleOverlay);

    return card;
}

/**
 * Renderiza la grilla (ahora carrusel horizontal) de juegos locales.
 * @param {Array<object>} games
 */
function renderGames(games) {
    const grid = document.getElementById('gamesGrid');
    const emptyState = document.getElementById('gamesEmptyState');
    if (!grid || !emptyState) {
        return;
    }

    emptyState.style.display = 'none';
    grid.style.display = 'flex'; // Usar flex layout para el carrusel horizontal
    clearElement(grid);

    games.forEach(game => {
        grid.appendChild(createGameCard(game));
    });

    // Selección automática del juego activo
    if (games.length > 0) {
        const isStillActive = activeGame && games.some(g => g.AppId === activeGame.AppId);
        const targetGame = isStillActive ? games.find(g => g.AppId === activeGame.AppId) : games[0];
        setActiveGame(targetGame);
        
        // Sincronizar clase visual 'selected' en la tarjeta cargada
        setTimeout(() => {
            const cards = grid.querySelectorAll('.game-card');
            cards.forEach((card, idx) => {
                const game = games[idx];
                if (game && game.AppId === (activeGame ? activeGame.AppId : '')) {
                    card.classList.add('selected');
                } else {
                    card.classList.remove('selected');
                }
            });
        }, 20);
    } else {
        setActiveGame(null);
    }
}

function getAvatarPlaceholder(name) {
    const letter = name ? name.charAt(0).toUpperCase() : '?';
    const svg = `<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100"><rect width="100" height="100" fill="#141A2B"/><text x="50" y="50" font-family="Segoe UI, Arial, sans-serif" font-size="44" font-weight="700" fill="#00F0FF" text-anchor="middle" dominant-baseline="central">${letter}</text></svg>`;
    return `data:image/svg+xml;utf8,${encodeURIComponent(svg)}`;
}

/**
 * Construye la tarjeta visual completa de una cuenta local de Steam.
 * @param {object} account
 * @returns {HTMLDivElement}
 */
function createAccountCard(account) {
    const card = document.createElement('div');
    card.className = 'account-card';
    if (account.IsCurrentAccount) {
        card.classList.add('current-account');
    }
    if (account.IsPreparedAccount) {
        card.classList.add('prepared-account');
    }
    card.addEventListener('click', () => launchAccount(account.SteamId, account.AccountName));
    const accountLabel = getAccountDisplayLabel(account);

    if (account.IsCurrentAccount) {
        const currentBadge = document.createElement('div');
        currentBadge.className = 'account-card-top-badge';
        currentBadge.textContent = 'ACTUAL';
        card.appendChild(currentBadge);
    }

    const avatarContainer = document.createElement('div');
    avatarContainer.className = 'avatar-container';

    const avatar = document.createElement('img');
    avatar.src = getAvatarPlaceholder(account.Name);
    avatar.className = 'avatar';
    avatar.alt = `Avatar de ${account.Name || account.AccountName || account.SteamId}`;

    const statusDot = document.createElement('div');
    statusDot.className = 'status-dot';
    avatarContainer.append(avatar, statusDot);

    const info = document.createElement('div');
    info.className = 'account-info';

    const displayName = document.createElement('div');
    displayName.className = 'display-name';
    displayName.textContent = account.Name || 'Desconocido';

    const steamId = document.createElement('div');
    steamId.className = 'steam-id';
    steamId.textContent = account.AccountName || account.SteamId;

    info.append(displayName, steamId);

    const statusRow = document.createElement('div');
    statusRow.className = 'account-status-row';
    if (account.IsCurrentAccount) {
        statusRow.appendChild(createAccountStateBadge('Seleccionada', 'current'));
    }
    if (account.IsPreparedAccount) {
        const preparedLabel = account.PreparedModeLabel
            ? `Preparada ${account.PreparedModeLabel}`
            : 'Preparada';
        statusRow.appendChild(createAccountStateBadge(preparedLabel, 'prepared'));
    }
    if (account.RequiresManualLogin) {
        statusRow.appendChild(createAccountStateBadge('Autologin manual', 'manual'));
    }
    if (account.IsSessionExpired) {
        statusRow.appendChild(createAccountStateBadge('Sesión Expirada', 'expired'));
    }
    const hasActiveCooldown = cachedSettings?.DenuvoCooldowns && Object.keys(cachedSettings.DenuvoCooldowns).some(key => {
        if (key.startsWith(account.SteamId + "_")) {
            const expiry = new Date(cachedSettings?.DenuvoCooldowns[key]);
            return expiry > new Date();
        }
        return false;
    });
    if (hasActiveCooldown) {
        statusRow.appendChild(createAccountStateBadge('Bloqueo Denuvo', 'cooldown'));
    }

    const actions = document.createElement('div');
    actions.className = 'account-actions';

    const launchButton = document.createElement('button');
    launchButton.type = 'button';
    launchButton.className = 'launch-btn';
    launchButton.textContent = 'INICIAR';
    launchButton.tabIndex = -1;
    launchButton.addEventListener('click', event => {
        event.stopPropagation();
        launchAccount(account.SteamId, account.AccountName);
    });

    const repairButton = document.createElement('button');
    repairButton.type = 'button';
    repairButton.className = 'launch-btn secondary-btn';
    repairButton.textContent = 'REPARAR';
    repairButton.tabIndex = -1;
    repairButton.addEventListener('click', event => {
        event.stopPropagation();
        openRepairModal(account.SteamId, account.AccountName, accountLabel);
    });

    const shortcutButton = document.createElement('button');
    shortcutButton.type = 'button';
    shortcutButton.className = 'launch-btn tertiary-btn';
    shortcutButton.textContent = 'ACCESO';
    shortcutButton.tabIndex = -1;
    shortcutButton.addEventListener('click', event => {
        event.stopPropagation();
        createAccountShortcut(account.SteamId, account.AccountName, accountLabel);
    });

    const deleteButton = document.createElement('button');
    deleteButton.type = 'button';
    deleteButton.className = 'launch-btn danger-btn';
    deleteButton.textContent = 'ELIMINAR';
    deleteButton.tabIndex = -1;
    deleteButton.addEventListener('click', event => {
        event.stopPropagation();
        deleteAccount(account.SteamId, account.AccountName, accountLabel);
    });

    actions.append(launchButton, repairButton, shortcutButton, deleteButton);
    card.append(avatarContainer, info);
    if (statusRow.childNodes.length > 0) {
        card.append(statusRow);
    }
    card.append(actions);
    return card;
}

/**
 * Renderiza la grilla completa de cuentas locales.
 * @param {Array<object>} accounts
 */
function renderAccounts(accounts) {
    const grid = document.getElementById('accountsGrid');
    if (!grid) {
        return;
    }

    clearElement(grid);
    accounts.forEach(account => {
        grid.appendChild(createAccountCard(account));
    });
}

/**
 * Solicita eliminar localmente una cuenta recordada de Steam tras confirmacion explicita.
 * @param {string} steamId
 * @param {string} accountName
 * @param {string} accountLabel
 */
function deleteAccount(steamId, accountName, accountLabel) {
    const label = accountLabel || accountName || steamId;
    const confirmed = window.confirm(
        `Vas a eliminar la cuenta local ${label} de este equipo.\n\n` +
        'Esto quita la sesion recordada de Steam y limpia asociaciones manuales del launcher.\n' +
        'No borra tu cuenta real ni tus userdata.\n\n' +
        'Asegurate de cerrar Steam por completo antes de continuar.\n\n' +
        '¿Deseas eliminarla?'
    );

    if (!confirmed) {
        return;
    }

    showToast(`Eliminando cuenta ${label}...`);
    window.chrome.webview.postMessage(JSON.stringify({
        action: 'deleteAccount',
        steamId,
        accountName
    }));
}

/**
 * Solicita al backend preparar o lanzar Steam usando la cuenta elegida desde la vista de cuentas.
 * @param {string} steamId
 * @param {string} accountName
 */
function launchAccount(steamId, accountName) {
    const isOffline = !!document.getElementById('offlineModeToggle')?.checked;
    const account = (cachedAccounts || []).find(a => a.SteamId === steamId);
    if (account && account.IsSessionExpired && isOffline) {
        showToast("¡Error! La sesión de esta cuenta ha expirado. Requiere primer inicio Online para renovar credenciales.");
        return;
    }
    const statusText = document.getElementById('statusText');

    if (statusText) {
        const highlight = document.createElement('strong');
        highlight.style.color = 'var(--accent-primary)';
        highlight.textContent = accountName || steamId;

        statusText.replaceChildren(
            document.createTextNode('Iniciando '),
            highlight,
            document.createTextNode(` en ${getLaunchModeLabel(isOffline, true)}...`)
        );
    }

    window.chrome.webview.postMessage(JSON.stringify({
        action: 'switch',
        steamId,
        accountName,
        offline: isOffline,
        personaState: getSelectedPersonaState(isOffline)
    }));
}

/**
 * Inicializa el tema de la aplicación leyendo de localStorage.
 */
function initTheme() {
    setTheme('dark');
}

/**
 * Cambia el tema de la aplicación (light/dark) y lo persiste en localStorage.
 * @param {string} theme - 'light' o 'dark'
 */
function setTheme(theme) {
    document.documentElement.setAttribute('data-theme', theme);
    localStorage.setItem('app-theme', theme);
    
    // Sincronizar el selector de la UI si existe
    const selector = document.getElementById('settingAppTheme');
    if (selector) {
        selector.value = theme;
    }
}

/**
 * Manejador del evento onChange para el selector de tema en la UI.
 */
function changeThemeFromSelector() {
    const selector = document.getElementById('settingAppTheme');
    if (selector) {
        setTheme(selector.value);
        let themeName = selector.value === 'light' ? 'claro' : 'oscuro';
        showToast(`Tema cambiado a modo ${themeName}`);
    }
}

function windowControl(action) {
    window.chrome.webview.postMessage(JSON.stringify({ action }));
}

window.addEventListener('DOMContentLoaded', () => {
    initTheme();
    updateTopBarModeChip();
    updateLibraryOverview([], '');
    initClock();

    const offlineModeToggle = document.getElementById('offlineModeToggle');
    const detailsOfflineToggle = document.getElementById('detailsOfflineModeToggle');

    if (offlineModeToggle) {
        offlineModeToggle.addEventListener('change', () => {
            if (detailsOfflineToggle) detailsOfflineToggle.checked = offlineModeToggle.checked;
            updateTopBarModeChip();
            if (cachedGames.length > 0) {
                filterGames();
            } else {
                updateLibraryOverview([], (document.getElementById('gamesSearch')?.value || '').trim());
            }
        });
    }

    if (detailsOfflineToggle) {
        detailsOfflineToggle.checked = !!offlineModeToggle?.checked;
        detailsOfflineToggle.addEventListener('change', () => {
            if (offlineModeToggle) offlineModeToggle.checked = detailsOfflineToggle.checked;
            updateTopBarModeChip();
            if (cachedGames.length > 0) {
                filterGames();
            } else {
                updateLibraryOverview([], (document.getElementById('gamesSearch')?.value || '').trim());
            }
        });
    }

    selectAccountsPlatform('steam');
    selectLibraryPlatform('steam');

    switchView('games');
});

function requestVdfBackups() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getVdfBackups' }));
}

function renderVdfBackups(backups) {
    const select = document.getElementById('settingVdfBackups');
    if (!select) return;
    select.innerHTML = '';

    if (backups.length === 0) {
        const option = document.createElement('option');
        option.value = '';
        option.textContent = 'No hay copias de seguridad disponibles';
        select.appendChild(option);
        return;
    }

    backups.forEach(backup => {
        const option = document.createElement('option');
        option.value = backup.timestamp;
        
        let label = backup.dateTime;
        if (backup.hasLoginUsers && backup.hasConfig) {
            label += ' (Completo)';
        } else if (backup.hasLoginUsers) {
            label += ' (Solo loginusers)';
        } else if (backup.hasConfig) {
            label += ' (Solo config)';
        }
        option.textContent = label;
        select.appendChild(option);
    });
}

function restoreSelectedVdfBackup() {
    const select = document.getElementById('settingVdfBackups');
    if (!select) return;
    const timestamp = select.value;
    if (!timestamp) {
        showToast('Selecciona una copia de seguridad válida.');
        return;
    }
    window.chrome.webview.postMessage(JSON.stringify({ action: 'restoreVdfBackup', timestamp: timestamp }));
}

// Communication helpers
function requestEpicAccounts() {
    epicScanInProgress = true;
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getEpicAccounts' }));
}

function requestEaAccounts() {
    eaScanInProgress = true;
    window.chrome.webview.postMessage(JSON.stringify({ action: 'getEaAccounts' }));
}

function openEpicAccountLogin() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'openEpicAccountLogin' }));
}

function openEaAccountLogin() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'openEaAccountLogin' }));
}

function browseEpicPath() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'browseEpicPath' }));
}

function browseEaPath() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'browseEaPath' }));
}

function launchEpicAccount(accountId, accountName) {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'switchEpicAccount', accountId, accountName }));
}

function launchEaAccount(accountId, accountName) {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'switchEaAccount', accountId, accountName }));
}

function deleteEpicAccount(accountId, accountName) {
    if (confirm(`¿Deseas quitar la cuenta de Epic Games "${accountName || accountId}" del Launcher?`)) {
        window.chrome.webview.postMessage(JSON.stringify({ action: 'deleteEpicAccount', accountId }));
    }
}

function deleteEaAccount(accountId, accountName) {
    if (confirm(`¿Deseas quitar la cuenta de EA App "${accountName || accountId}" del Launcher?`)) {
        window.chrome.webview.postMessage(JSON.stringify({ action: 'deleteEaAccount', accountId }));
    }
}

// Epic Renderer
function renderEpicAccounts(accounts) {
    const grid = document.getElementById('epicAccountsGrid');
    const emptyState = document.getElementById('epicAccountsEmptyState');
    if (!grid) return;
    
    clearElement(grid);
    if (accounts.length === 0) {
        grid.style.display = 'none';
        if (emptyState) emptyState.style.display = 'flex';
        return;
    }
    
    grid.style.display = 'grid';
    if (emptyState) emptyState.style.display = 'none';
    
    accounts.forEach(account => {
        const card = createGenericAccountCard(account, 'epic', launchEpicAccount, deleteEpicAccount);
        grid.appendChild(card);
    });
}

// EA Renderer
function renderEaAccounts(accounts) {
    const grid = document.getElementById('eaAccountsGrid');
    const emptyState = document.getElementById('eaAccountsEmptyState');
    if (!grid) return;
    
    clearElement(grid);
    if (accounts.length === 0) {
        grid.style.display = 'none';
        if (emptyState) emptyState.style.display = 'flex';
        return;
    }
    
    grid.style.display = 'grid';
    if (emptyState) emptyState.style.display = 'none';
    
    accounts.forEach(account => {
        const card = createGenericAccountCard(account, 'ea', launchEaAccount, deleteEaAccount);
        grid.appendChild(card);
    });
}

// Generic Card Builder based on createAccountCard pattern
function createGenericAccountCard(account, type, launchFn, deleteFn) {
    const card = document.createElement('div');
    card.className = `account-card ${type}-card`;
    if (account.IsCurrentAccount) {
        card.classList.add('current-account');
    }
    card.addEventListener('click', () => launchFn(account.AccountId, account.AccountName));

    if (account.IsCurrentAccount) {
        const currentBadge = document.createElement('div');
        currentBadge.className = 'account-card-top-badge';
        currentBadge.textContent = 'ACTUAL';
        card.appendChild(currentBadge);
    }

    const avatarContainer = document.createElement('div');
    avatarContainer.className = 'avatar-container';

    const avatar = document.createElement('img');
    avatar.src = getAvatarPlaceholder(account.DisplayName || account.AccountName);
    avatar.className = 'avatar';
    
    const statusDot = document.createElement('div');
    statusDot.className = 'status-dot';
    avatarContainer.append(avatar, statusDot);

    const info = document.createElement('div');
    info.className = 'account-info';

    const displayName = document.createElement('div');
    displayName.className = 'display-name';
    displayName.textContent = account.DisplayName || 'Usuario de ' + (type === 'epic' ? 'Epic' : 'EA');

    const subId = document.createElement('div');
    subId.className = 'steam-id'; // Reuses monospace style
    subId.textContent = account.AccountName || account.AccountId;

    info.append(displayName, subId);

    const actions = document.createElement('div');
    actions.className = 'account-actions';

    const launchButton = document.createElement('button');
    launchButton.type = 'button';
    launchButton.className = 'launch-btn';
    launchButton.textContent = 'INICIAR';
    launchButton.addEventListener('click', event => {
        event.stopPropagation();
        launchFn(account.AccountId, account.AccountName);
    });

    const deleteButton = document.createElement('button');
    deleteButton.type = 'button';
    deleteButton.className = 'launch-btn danger-btn';
    deleteButton.textContent = 'ELIMINAR';
    deleteButton.addEventListener('click', event => {
        event.stopPropagation();
        deleteFn(account.AccountId, account.AccountName);
    });

    actions.append(launchButton, deleteButton);
    card.append(avatarContainer, info, actions);
    return card;
}

function toggleLogConsole() {
    const drawer = document.getElementById('logConsoleDrawer');
    const btn = document.getElementById('logConsoleToggleBtn');
    if (!drawer) return;

    const isExpanded = drawer.classList.toggle('expanded');
    if (btn) {
        btn.innerHTML = isExpanded ? '&#9660;' : '&#9650;';
    }
}

function appendBackendLog(logLine) {
    const container = document.getElementById('logConsoleContent');
    const body = document.getElementById('logConsoleBody');
    if (!container) return;

    const row = document.createElement('div');
    row.className = 'log-console-row';
    
    if (logLine.includes('[error]') || logLine.includes('Failed') || logLine.includes('Error') || logLine.includes('error') || logLine.includes('Failed')) {
        row.classList.add('error');
    } else if (logLine.includes('[warn]') || logLine.includes('Warning') || logLine.includes('warning')) {
        row.classList.add('warn');
    } else if (logLine.includes('[info]') || logLine.includes('Initiating') || logLine.includes('Success') || logLine.includes('success')) {
        row.classList.add('info');
    }

    row.textContent = logLine;
    container.appendChild(row);

    while (container.children.length > 100) {
        container.removeChild(container.firstChild);
    }

    if (body) {
        body.scrollTop = body.scrollHeight;
    }
}

function saveBackupSyncConfigFromForm() {
    saveSettingsFromForm();
}

function browseBackupSyncLocalPath() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'browseBackupSyncLocalPath' }));
}

function testBackupSyncConnection() {
    const label = document.getElementById('settingBackupSyncStatusLabel');
    const spinner = document.getElementById('settingBackupSyncSpinner');
    if (label) {
        label.textContent = 'Probando...';
        label.style.color = 'var(--color-text-muted)';
    }
    if (spinner) spinner.style.display = 'inline-block';
    
    window.chrome.webview.postMessage(JSON.stringify({ action: 'testSyncConnection' }));
}

function toggleBackupSyncProviderFields() {
    const providerSelect = document.getElementById('settingBackupSyncProvider');
    if (!providerSelect) return;
    const provider = providerSelect.value;
    
    const localPathRow = document.getElementById('settingBackupSyncLocalPathRow');
    const gdriveFields = document.querySelectorAll('.gdrive-field');
    const showAdvanced = !!document.getElementById('settingBackupSyncShowAdvanced')?.checked;
    
    if (provider === 'local_nas') {
        if (localPathRow) localPathRow.style.display = 'flex';
        gdriveFields.forEach(el => el.style.display = 'none');
    } else {
        if (localPathRow) localPathRow.style.display = 'none';
        gdriveFields.forEach(el => {
            if (el.classList.contains('advanced-sync-field')) {
                el.style.display = showAdvanced ? 'flex' : 'none';
            } else {
                el.style.display = 'flex';
            }
        });
    }
}

function startBackupSyncOAuth() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'startBackupSyncOAuth' }));
}

function browseGlobalBackupDestination() {
    window.chrome.webview.postMessage(JSON.stringify({ action: 'browseGlobalBackupDestination' }));
}

function browseGameSavePath() {
    if (activeGame) {
        window.chrome.webview.postMessage(JSON.stringify({ action: 'browseGameSavePath', appId: activeGame.AppId }));
    }
}
