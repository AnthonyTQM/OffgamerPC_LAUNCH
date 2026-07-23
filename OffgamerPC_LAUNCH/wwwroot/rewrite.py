import json
import re

# 1. READ HTML
with open('index.html', 'r', encoding='utf-8') as f:
    html = f.read()

# 2. EXTRACT SECTIONS TO PRESERVE
def extract_section(id_name):
    pattern = r'(<div id="' + id_name + '".*?</div>\n            </div>)'
    match = re.search(pattern, html, re.DOTALL)
    if not match:
        pattern2 = r'(<div id="' + id_name + '".*?</div>\n        </main>)'
        match = re.search(pattern2, html, re.DOTALL)
        if match:
            return match.group(1).replace('\n        </main>', '')
    return match.group(1) if match else ""

# Extract modales to preserve
pattern_modals = r'(<div id="accountModal".*?</html>)'
modals_match = re.search(pattern_modals, html, re.DOTALL)
modals_content = modals_match.group(1) if modals_match else ""

view_accounts = extract_section('viewAccounts')
view_settings = extract_section('viewSettings')
view_solutions = extract_section('viewSolutions')
view_website = extract_section('viewWebsite')

# Modificaciones menores en view_accounts para mantener la estructura pero no fallar el CSS
view_accounts = view_accounts.replace('<h1>Cuentas de Steam</h1>', '<h1>Inicio / Cuentas</h1>')
view_settings = view_settings.replace('<h1>Configuracion</h1>', '<h1>Ajustes</h1>')

# Construir el nuevo HTML
new_html = f"""<!DOCTYPE html>
<html lang="es-419">
<head>
    <meta charset="UTF-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>OffgamerPC Launcher</title>
    <link rel="preconnect" href="https://fonts.googleapis.com">
    <link rel="preconnect" href="https://fonts.gstatic.com" crossorigin>
    <link href="https://fonts.googleapis.com/css2?family=Inter:wght@400;500;600;700&display=swap" rel="stylesheet">
    <link rel="stylesheet" href="style.css">
</head>
<body>
    <div class="app-container">
        <!-- SIDEBAR -->
        <aside class="sidebar">
            <div class="logo-area">
                <svg width="24" height="24" viewBox="0 0 24 24" fill="none" xmlns="http://www.w3.org/2000/svg">
                    <path d="M12 2C6.48 2 2 6.48 2 12C2 17.52 6.48 22 12 22C17.52 22 22 17.52 22 12C22 6.48 17.52 2 12 2ZM11 19.93C7.05 19.43 4 16.05 4 12C4 7.95 7.05 4.57 11 4.07V19.93ZM13 4.07C16.95 4.57 20 7.95 20 12C20 16.05 16.95 19.43 13 19.93V4.07Z" fill="#00f0ff"/>
                </svg>
                <span class="logo-text">OFFGAMERPC</span>
                <button class="collapse-btn">
                    <svg viewBox="0 0 24 24" width="16" height="16" stroke="currentColor" stroke-width="2" fill="none"><path d="M15 18l-6-6 6-6"/></svg>
                </button>
            </div>

            <nav class="nav-menu">
                <div class="nav-item" id="navAccounts" onclick="switchView('accounts')">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"></path><polyline points="9 22 9 12 15 12 15 22"></polyline></svg>
                    Inicio
                </div>
                <div class="nav-item active" id="navGames" onclick="switchView('games')">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="3" y="3" width="7" height="7" rx="1.5"></rect><rect x="14" y="3" width="7" height="7" rx="1.5"></rect><rect x="14" y="14" width="7" height="7" rx="1.5"></rect><rect x="3" y="14" width="7" height="7" rx="1.5"></rect></svg>
                    Biblioteca
                </div>
                <div class="nav-item" id="navSolutions" onclick="switchView('solutions')">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="9" cy="21" r="1"></circle><circle cx="20" cy="21" r="1"></circle><path d="M1 1h4l2.68 13.39a2 2 0 0 0 2 1.61h9.72a2 2 0 0 0 2-1.61L23 6H6"></path></svg>
                    Tienda
                </div>
                <div class="nav-item" id="navWebsite" onclick="switchView('website')">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2"></path><circle cx="9" cy="7" r="4"></circle><path d="M23 21v-2a4 4 0 0 0-3-3.87"></path><path d="M16 3.13a4 4 0 0 1 0 7.75"></path></svg>
                    Comunidad
                </div>
                <div class="nav-item" id="navDownloads" onclick="switchView('games')">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"></path><polyline points="7 10 12 15 17 10"></polyline><line x1="12" y1="15" x2="12" y2="3"></line></svg>
                    Descargas
                </div>
                <div class="nav-item" id="navSettings" onclick="switchView('settings')">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="3"></circle><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09a1.65 1.65 0 0 0-1-1.51 1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06A1.65 1.65 0 0 0 4.6 15a1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06A1.65 1.65 0 0 0 8.91 4.6H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06A1.65 1.65 0 0 0 19.4 9c0 .64.38 1.22.97 1.48.2.09.41.14.63.14H21a2 2 0 0 1 0 4h-.09c-.22 0-.43.05-.63.14-.59.26-.97.84-.97 1.48z"></path></svg>
                    Ajustes
                </div>
            </nav>

            <div class="sidebar-divider"></div>
            
            <div class="profile-section">
                <div class="profile-label">PERFIL</div>
                <div class="profile-info">
                    <img src="https://cdn.pixabay.com/photo/2015/10/05/22/37/blank-profile-picture-973460_1280.png" alt="Avatar" class="profile-avatar">
                    <div class="profile-details">
                        <div class="profile-name">Alex R.</div>
                        <div class="profile-status">En línea</div>
                    </div>
                    <div class="status-dot"></div>
                </div>
                <div class="friends-link">
                    Amigos
                </div>
            </div>

            <!-- Keep this hidden so logic doesn't break -->
            <div class="launch-options" id="launchOptions" style="display: none;">
                <label class="toggle-switch">
                    <input type="checkbox" id="offlineModeToggle" checked>
                    <span class="slider"></span>
                </label>
            </div>
        </aside>

        <!-- MAIN CONTENT -->
        <main class="main-content">
            <div class="top-bar">
                <div class="search-box">
                    <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="11" cy="11" r="8"></circle><line x1="21" y1="21" x2="16.65" y2="16.65"></line></svg>
                    <input type="text" id="gamesSearch" placeholder="Buscar Juegos..." oninput="filterGames()">
                </div>
                <div class="top-bar-actions">
                    <button class="top-icon-btn notification">
                        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M18 8A6 6 0 0 0 6 8c0 7-3 9-3 9h18s-3-2-3-9"></path><path d="M13.73 21a2 2 0 0 1-3.46 0"></path></svg>
                        <span class="notification-dot"></span>
                    </button>
                    <button class="top-icon-btn">
                        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="3"></circle><path d="M19.4 15a1.65 1.65 0 0 0 .33 1.82l.06.06a2 2 0 0 1 0 2.83 2 2 0 0 1-2.83 0l-.06-.06a1.65 1.65 0 0 0-1.82-.33 1.65 1.65 0 0 0-1 1.51V21a2 2 0 0 1-4 0v-.09a1.65 1.65 0 0 0-1-1.51 1.65 1.65 0 0 0-1.82.33l-.06.06a2 2 0 0 1-2.83 0 2 2 0 0 1 0-2.83l.06-.06A1.65 1.65 0 0 0 4.6 15a1.65 1.65 0 0 0-1.51-1H3a2 2 0 0 1 0-4h.09A1.65 1.65 0 0 0 4.6 9a1.65 1.65 0 0 0-.33-1.82l-.06-.06a2 2 0 0 1 0-2.83 2 2 0 0 1 2.83 0l.06.06A1.65 1.65 0 0 0 8.91 4.6H9a1.65 1.65 0 0 0 1-1.51V3a2 2 0 0 1 4 0v.09a1.65 1.65 0 0 0 1 1.51 1.65 1.65 0 0 0 1.82-.33l.06-.06a2 2 0 0 1 2.83 0 2 2 0 0 1 0 2.83l-.06.06A1.65 1.65 0 0 0 19.4 9c0 .64.38 1.22.97 1.48.2.09.41.14.63.14H21a2 2 0 0 1 0 4h-.09c-.22 0-.43.05-.63.14-.59.26-.97.84-.97 1.48z"></path></svg>
                    </button>
                    <img src="https://cdn.pixabay.com/photo/2015/10/05/22/37/blank-profile-picture-973460_1280.png" alt="Avatar" class="top-avatar">
                </div>
            </div>

            <div class="views-container">
                <!-- VIEW GAMES -->
                <div id="viewGames" class="view-section active">
                    <header class="games-header">
                        <h1>Mi Biblioteca</h1>
                    </header>

                    <div class="games-grid" id="gamesGrid"></div>

                    <div class="empty-state" id="gamesEmptyState" style="display: none;">
                        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><circle cx="12" cy="12" r="10"></circle><line x1="12" y1="8" x2="12" y2="12"></line><line x1="12" y1="16" x2="12.01" y2="16"></line></svg>
                        <h3>No se encontraron juegos</h3>
                        <p>No se detectaron juegos instalados en las carpetas locales de Steam.</p>
                        <button class="launch-btn" onclick="requestGames()">Volver a escanear</button>
                    </div>
                </div>

                {view_accounts}
                {view_settings}
                {view_solutions}
                {view_website}
            </div>
            
            <div class="bottom-progress-bar">
                <div class="progress-info">
                    <span class="progress-status">INSTALANDO: <strong>STARFIELD</strong> (82%)</span>
                    <span class="progress-divider">|</span>
                    <span class="progress-stats">51.1 GB / 62.3 GB</span>
                    <span class="progress-divider">|</span>
                    <span class="progress-speed">18.3 MB/s</span>
                </div>
                <div class="progress-track-container">
                    <div class="progress-track">
                        <div class="progress-fill" style="width: 82%;"></div>
                    </div>
                    <button class="pause-btn">
                        <svg viewBox="0 0 24 24" fill="currentColor"><rect x="6" y="4" width="4" height="16"></rect><rect x="14" y="4" width="4" height="16"></rect></svg>
                    </button>
                </div>
            </div>
        </main>
    </div>

    {modals_content}
"""

with open('index.html', 'w', encoding='utf-8') as f:
    f.write(new_html)

print("index.html rewritten successfully!")
