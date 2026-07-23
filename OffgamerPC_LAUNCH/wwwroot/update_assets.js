const fs = require('fs');

// 1. Update script.js
let scriptContent = fs.readFileSync('script.js', 'utf8');

const newCreateGameCard = `function createGameCard(game) {
    const card = document.createElement('div');
    card.className = 'game-card';
    card.addEventListener('click', () => {
        if (!game.AssociatedSteamId) {
            openAccountModal(game.AppId);
        } else {
            playGame(game.AppId, !!document.getElementById('offlineModeToggle')?.checked);
        }
    });

    // Background Image
    const coverUrl = game.CoverPath && game.CoverPath.trim() !== '' ? game.CoverPath : getGameCoverPlaceholder(game.Name);
    const bgImage = document.createElement('div');
    bgImage.className = 'game-card-bg';
    bgImage.style.backgroundImage = \`url('\${escapeHtml(coverUrl).replace(/'/g, "\\\\'")}')\`;
    card.appendChild(bgImage);

    // Gradient Overlay
    const overlay = document.createElement('div');
    overlay.className = 'game-card-overlay';
    card.appendChild(overlay);

    // Content
    const content = document.createElement('div');
    content.className = 'game-card-content';

    const titleText = document.createElement('div');
    titleText.className = 'game-logo-text';
    titleText.textContent = game.Name ? game.Name.toUpperCase() : 'JUEGO DESCONOCIDO';
    content.appendChild(titleText);

    // Mock Stats (Playtime and Completion)
    const statsRow = document.createElement('div');
    statsRow.className = 'game-stats';
    
    // Generate some mock playtime based on app id length to make it look varied
    const mockHours = game.AppId ? (game.AppId.length * 14) % 200 : 0;
    const mockCompletion = game.AppId ? (game.AppId.length * 23) % 100 : 0;
    
    const playtime = document.createElement('span');
    playtime.className = 'playtime';
    playtime.textContent = \`\${mockHours} hrs\`;
    
    const completion = document.createElement('span');
    completion.className = 'completion';
    completion.textContent = \`\${mockCompletion}%\`;
    
    statsRow.appendChild(playtime);
    statsRow.appendChild(completion);
    content.appendChild(statsRow);

    // Mock Progress Bar
    const progressBar = document.createElement('div');
    progressBar.className = 'game-progress-bar';
    const progressFill = document.createElement('div');
    progressFill.className = 'game-progress-fill';
    progressFill.style.width = \`\${mockCompletion}%\`;
    progressBar.appendChild(progressFill);
    content.appendChild(progressBar);

    // Original Top Actions (Hidden but logic preserved if needed, or we just rely on the card click)
    // The previous implementation had a complex menu, which we should ideally preserve in a hover state or context menu.
    // To match the exact image, the card just has the visual stats. Let's add a small dots menu for the original logic.
    const menuContainer = document.createElement('div');
    menuContainer.className = 'game-settings-container';
    menuContainer.style.position = 'absolute';
    menuContainer.style.top = '16px';
    menuContainer.style.right = '16px';
    menuContainer.style.zIndex = '10';

    const menuBtn = document.createElement('button');
    menuBtn.className = 'split-arrow game-settings-btn';
    menuBtn.innerHTML = '<svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="#fff" stroke-width="2"><circle cx="12" cy="12" r="3"></circle><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-2 2 2 2 0 0 1-2-2v-.09A1.65 1.65 0 0 0 9 19.4a1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06a1.65 1.65 0 0 0 .33-1.82 1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1-2-2 2 2 0 0 1 2-2h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06a1.65 1.65 0 0 0 1.82.33H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 2-2 2 2 0 0 1 2 2v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06a1.65 1.65 0 0 0-.33 1.82V9a1.65 1.65 0 0 0 1.51 1H21a2 2 0 0 1 2 2 2 2 0 0 1-2 2h-.09a1.65 1.65 0 0 0-1.51 1z"></path></svg>';
    menuBtn.style.background = 'rgba(0,0,0,0.5)';
    menuBtn.style.borderRadius = '50%';
    menuBtn.style.border = 'none';
    menuBtn.style.padding = '6px';
    menuBtn.style.opacity = '0';
    menuBtn.style.transition = 'opacity 0.2s';
    
    card.addEventListener('mouseenter', () => menuBtn.style.opacity = '1');
    card.addEventListener('mouseleave', () => menuBtn.style.opacity = '0');

    const menuList = document.createElement('div');
    menuList.className = 'game-menu';
    
    const externalLinkIcon = '<svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6"></path><polyline points="15 3 21 3 21 9"></polyline><line x1="10" y1="14" x2="21" y2="3"></line></svg>';
    const folderIcon = '<svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2"><path d="M22 19a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h5l2 3h9a2 2 0 0 1 2 2z"></path></svg>';
    const uninstallIcon = '<svg viewBox="0 0 24 24" width="18" height="18" fill="none" stroke="currentColor" stroke-width="2"><path d="M3 6h18"></path><path d="M8 6V4a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2"></path><path d="M19 6l-1 14a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2L5 6"></path></svg>';
    
    // Add "Play Offline" and "Play Online" if account exists
    const associatedAccount = cachedAccounts.find(account => account.SteamId === game.AssociatedSteamId);
    
    if (associatedAccount) {
        menuList.append(createMenuItem('', 'Iniciar Online', () => playGame(game.AppId, false)));
        menuList.append(createMenuItem('', 'Iniciar Offline', () => playGame(game.AppId, true)));
        menuList.append(createMenuItem('', 'Cambiar cuenta', () => openAccountModal(game.AppId)));
    } else {
        menuList.append(createMenuItem('', 'Asignar cuenta', () => openAccountModal(game.AppId)));
    }
    
    menuList.append(
        createMenuItem(folderIcon, 'Carpeta de instalacion', () => openGameFolder(game.LibraryPath || '', game.InstallDir || '')),
        createMenuItem(externalLinkIcon, 'Crear acceso directo', () => createShortcut(game.Name || '', game.AppId || '', game.AssociatedSteamId || '', getAccountDisplayLabel(associatedAccount), game.IconPath || '')),
        createMenuItem(uninstallIcon, 'Desinstalar juego', () => uninstallGame(game.AppId || '', game.Name || ''), true)
    );

    menuBtn.addEventListener('click', (e) => {
        e.stopPropagation();
        toggleMenu(menuList, e);
    });
    
    menuContainer.append(menuBtn, menuList);
    card.appendChild(menuContainer);

    card.appendChild(content);
    return card;
}`;

// Replace the old createGameCard function block
const startIndex = scriptContent.indexOf('function createGameCard(game) {');
let endIndex = scriptContent.indexOf('function renderGames(games) {');
if (startIndex !== -1 && endIndex !== -1) {
    scriptContent = scriptContent.substring(0, startIndex) + newCreateGameCard + '\n\n' + scriptContent.substring(endIndex);
    fs.writeFileSync('script.js', scriptContent, 'utf8');
    console.log('script.js updated successfully!');
} else {
    console.log('Could not find createGameCard in script.js');
}

// 2. Append to style.css
const newCss = `
/* --- NEW VISUAL DESIGN OVERRIDES --- */
:root {
    --bg-primary: #0a0a0c;
    --bg-secondary: #0f1015;
    --bg-card: rgba(20, 20, 25, 0.6);
    --accent-primary: #00f0ff;
    --text-primary: #ffffff;
    --text-secondary: #8b8e99;
    --border-color: rgba(255, 255, 255, 0.08);
}

body {
    font-family: 'Inter', sans-serif;
    background-color: var(--bg-primary);
}

.app-container {
    display: flex;
    height: 100vh;
}

/* Sidebar overriding */
.sidebar {
    width: 260px;
    background: rgba(15, 16, 21, 0.85);
    backdrop-filter: blur(20px);
    border-right: 1px solid var(--border-color);
    padding: 30px 20px;
    display: flex;
    flex-direction: column;
}

.logo-area {
    display: flex;
    align-items: center;
    gap: 12px;
    margin-bottom: 40px;
    justify-content: flex-start;
}

.logo-text {
    font-size: 18px;
    font-weight: 700;
    letter-spacing: 2px;
    color: #fff;
}

.collapse-btn {
    margin-left: auto;
    background: transparent;
    border: none;
    color: var(--text-secondary);
    cursor: pointer;
}

.nav-menu {
    display: flex;
    flex-direction: column;
    gap: 8px;
}

.nav-item {
    display: flex;
    align-items: center;
    gap: 16px;
    padding: 12px 16px;
    border-radius: 12px;
    color: var(--text-secondary);
    font-weight: 500;
    cursor: pointer;
    font-size: 15px;
    transition: all 0.3s ease;
}

.nav-item.active {
    background: var(--accent-primary);
    color: #000;
    border: none;
    box-shadow: 0 0 20px rgba(0, 240, 255, 0.4);
}

.sidebar-divider {
    height: 1px;
    background: var(--border-color);
    margin: 30px 0;
}

.profile-section {
    margin-top: auto;
}

.profile-label {
    font-size: 11px;
    color: var(--text-secondary);
    font-weight: 600;
    margin-bottom: 12px;
    letter-spacing: 1px;
}

.profile-info {
    display: flex;
    align-items: center;
    gap: 12px;
    margin-bottom: 16px;
}

.avatar-container {
    position: relative;
    width: 40px;
    height: 40px;
}

.profile-avatar {
    width: 100%;
    height: 100%;
    border-radius: 50%;
    object-fit: cover;
}

.profile-info .status-dot {
    position: absolute;
    bottom: 0;
    right: 0;
    width: 12px;
    height: 12px;
    background: #00ff66;
    border: 2px solid #0f1015;
    border-radius: 50%;
}

.profile-details {
    display: flex;
    flex-direction: column;
}

.profile-name {
    font-weight: 600;
    font-size: 14px;
}

.profile-status {
    font-size: 12px;
    color: #00ff66;
}

.friends-link {
    color: var(--text-secondary);
    font-size: 13px;
    cursor: pointer;
    transition: color 0.2s;
}

.friends-link:hover {
    color: #fff;
}

/* Main content overriding */
.main-content {
    flex: 1;
    background: var(--bg-secondary);
    padding: 30px 40px;
    overflow-y: auto;
    display: flex;
    flex-direction: column;
    position: relative;
}

.top-bar {
    display: flex;
    justify-content: space-between;
    align-items: center;
    margin-bottom: 40px;
}

.search-box {
    position: relative;
    width: 300px;
}

.search-box svg {
    position: absolute;
    left: 16px;
    top: 50%;
    transform: translateY(-50%);
    width: 18px;
    height: 18px;
    color: var(--text-secondary);
}

.search-box input {
    width: 100%;
    background: rgba(255, 255, 255, 0.03);
    border: 1px solid var(--border-color);
    border-radius: 999px;
    padding: 12px 20px 12px 46px;
    color: #fff;
    font-family: inherit;
    font-size: 14px;
    outline: none;
    transition: all 0.3s ease;
}

.search-box input:focus {
    border-color: var(--accent-primary);
    background: rgba(255, 255, 255, 0.05);
}

.top-bar-actions {
    display: flex;
    align-items: center;
    gap: 16px;
}

.top-icon-btn {
    position: relative;
    background: rgba(255, 255, 255, 0.05);
    border: 1px solid var(--border-color);
    width: 40px;
    height: 40px;
    border-radius: 50%;
    display: flex;
    align-items: center;
    justify-content: center;
    color: var(--text-secondary);
    cursor: pointer;
    transition: all 0.2s;
}

.top-icon-btn:hover {
    color: #fff;
    border-color: rgba(255, 255, 255, 0.2);
}

.notification-dot {
    position: absolute;
    top: 10px;
    right: 12px;
    width: 6px;
    height: 6px;
    background: var(--accent-primary);
    border-radius: 50%;
}

.top-avatar {
    width: 40px;
    height: 40px;
    border-radius: 50%;
    object-fit: cover;
    margin-left: 8px;
}

.games-header h1 {
    font-size: 32px;
    font-weight: 700;
    color: #fff;
    margin-bottom: 24px;
    -webkit-text-fill-color: initial;
    background: none;
}

/* Game Card Override */
.games-grid {
    grid-template-columns: repeat(auto-fill, minmax(220px, 1fr)) !important;
    gap: 24px !important;
    padding-bottom: 80px; /* Space for bottom bar */
}

.game-card {
    border-radius: 16px !important;
    min-height: 320px !important;
    border: 2px solid transparent !important;
    overflow: hidden !important;
    position: relative;
    cursor: pointer;
    background: transparent !important;
    padding: 0 !important;
}

.game-card:hover {
    transform: translateY(-6px) !important;
    border-color: var(--accent-primary) !important;
    box-shadow: 0 10px 30px rgba(0, 240, 255, 0.2) !important;
}

.game-card-bg {
    filter: brightness(0.8);
    transition: filter 0.3s ease, transform 0.4s ease;
}

.game-card:hover .game-card-bg {
    filter: brightness(1);
    transform: scale(1.03);
}

.game-card-overlay {
    background: linear-gradient(to top, rgba(10, 10, 12, 0.95) 0%, rgba(10, 10, 12, 0.4) 50%, transparent 100%) !important;
}

.game-card-content {
    justify-content: flex-end !important;
    padding: 20px !important;
}

.game-logo-text {
    font-size: 20px;
    font-weight: 700;
    color: #fff;
    margin-bottom: 12px;
    line-height: 1.1;
    text-shadow: 0 2px 10px rgba(0,0,0,0.5);
}

/* Stats inside game card */
.game-stats {
    display: flex;
    justify-content: space-between;
    align-items: center;
    font-size: 12px;
    font-weight: 600;
    color: var(--text-secondary);
    margin-bottom: 8px;
}

.game-stats .playtime {
    color: #fff;
}

.game-stats .completion {
    color: var(--accent-primary);
}

.game-progress-bar {
    height: 4px;
    background: rgba(255, 255, 255, 0.1);
    border-radius: 2px;
    overflow: hidden;
    margin-bottom: 4px;
}

.game-progress-fill {
    height: 100%;
    background: var(--accent-primary);
    border-radius: 2px;
}

/* Bottom Progress Bar */
.bottom-progress-bar {
    position: absolute;
    bottom: 30px;
    left: 40px;
    right: 40px;
    background: rgba(20, 20, 25, 0.85);
    backdrop-filter: blur(10px);
    border: 1px solid var(--border-color);
    border-radius: 12px;
    padding: 16px 24px;
    display: flex;
    align-items: center;
    justify-content: space-between;
    z-index: 100;
    box-shadow: 0 10px 30px rgba(0,0,0,0.5);
}

.progress-info {
    display: flex;
    align-items: center;
    gap: 16px;
    font-size: 13px;
    color: var(--text-secondary);
}

.progress-status strong {
    color: #fff;
    font-weight: 600;
}

.progress-divider {
    color: rgba(255, 255, 255, 0.1);
}

.progress-track-container {
    display: flex;
    align-items: center;
    gap: 16px;
    flex: 1;
    max-width: 400px;
    margin-left: 20px;
}

.progress-track {
    flex: 1;
    height: 6px;
    background: rgba(255, 255, 255, 0.1);
    border-radius: 3px;
    overflow: hidden;
}

.progress-fill {
    height: 100%;
    background: var(--accent-primary);
    border-radius: 3px;
    box-shadow: 0 0 10px var(--accent-primary);
}

.pause-btn {
    background: rgba(255, 255, 255, 0.1);
    border: none;
    width: 28px;
    height: 28px;
    border-radius: 50%;
    display: flex;
    align-items: center;
    justify-content: center;
    color: #fff;
    cursor: pointer;
}
.pause-btn:hover {
    background: rgba(255, 255, 255, 0.2);
}
`;

fs.appendFileSync('style.css', newCss, 'utf8');
console.log('style.css updated successfully!');
