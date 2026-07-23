# Original User Request

## Initial Request — 2026-07-09T14:13:54-05:00

Implement a comprehensive suite of improvements to the OffgamerPC Launcher: dynamic Denuvo activation config, Windows Firewall diagnostics, automated Steam VDF backups, Epic/EA app switcher foundations, and enhanced UI transitions with real-time logs.

Working directory: d:/Respaldos/OffgamerPC_LAUNCH/OffgamerPC_LAUNCH
Integrity mode: benchmark

## Requirements

### R1. Dynamic Denuvo Activation
Allow configuring the Denuvo activation wait timer in the UI and verify process launch dynamics. The backend should check for file modification/existence of the local Denuvo ticket (or changes in the game AppData/licenses directory) to confirm activation dynamically.

### R2. Ubisoft Offline Firewall Diagnostic
Add a diagnostic check in `UbisoftOfflineService` to verify if Windows Firewall is enabled (active profiles). Show a warning alert to the user in the UI if the firewall is disabled.

### R3. Steam VDF Backup & Recovery
Automate VDF file backups (both `loginusers.vdf` and `config.vdf`) in a dedicated folder before any write operations. Provide a restore option in the UI settings panel.

### R4. Epic Games & EA App Switcher Architecture
Provide initial C# class architectures (interfaces and mock implementations) for Epic Games and EA App account switching, along with corresponding placeholder options in the frontend sidebar/settings.

### R5. UI Logging & Smooth Transitions
Integrate a real-time event log panel (collapsible drawer) in the web interface showing logs from the C# backend. Implement smooth CSS transition animations between dashboard views.

## Acceptance Criteria

### Denuvo Config
- [ ] UI allows customizing the activation delay (default 10s).
- [ ] Backend checks for file/directory modifications indicating Denuvo ticket generation.

### Firewall Diagnostic
- [ ] Backend detects if the Windows Firewall service/profile is disabled.
- [ ] UI alerts the user when Windows Firewall is disabled.

### VDF Backup & Recovery
- [ ] Backup copy is saved automatically before edits.
- [ ] UI allows restoring a selected VDF backup.

### Epic/EA Architecture
- [ ] Interface files exist for Epic and EA account switching.
- [ ] Sidebar and settings display Epic and EA switcher placeholders.

### UI Logs & Transitions
- [ ] Collapsible console drawer displays live native backend logs.
- [ ] Layout page transition is animated and smooth.

## Verification Plan

### Automated Tests
- Run existing unit tests: `dotnet test Tests/OffgamerPC_LAUNCH.Tests.csproj`
- Add unit tests verifying backup/restore functions and firewall diagnostic logic.

### Manual Verification
- Verify the collapsible log panel shows C# event logs in the WebView2 interface.
- Disable Windows Firewall and verify the diagnostic warning is shown in the Ubisoft solutions tab.

## Follow-up — 2026-07-09T15:21:59-05:00

Implement an automatic, background-based backup synchronization mechanism that uploads Steam VDF and Game Userdata backups to a Google Drive folder (via native HTTP REST requests) and/or copies them to a local network/NAS folder.

Working directory: d:/Respaldos/OffgamerPC_LAUNCH/OffgamerPC_LAUNCH
Integrity mode: benchmark

## Requirements

### R1. Google Drive & NAS Sync Configuration UI
- Add a new section in the settings tab (Ajustes) in `index.html` titled "Sincronización de Respaldos en Nube y Red".
- Provide UI input controls for:
  - Habilitar Sincronización Automática (checkbox).
  - Destino Primario: Google Drive u Carpeta Local/NAS (select dropdown).
  - Ruta de Sincronización Local / NAS: Text input with a "Examinar" folder dialog button.
  - Credenciales Google Drive:
    - Client ID (string input).
    - Client Secret (password/string input).
    - Refresh Token (password/string input).
    - ID de Carpeta Destino (string input, optional folder ID where backups are uploaded).
- Show a status label in the UI indicating connection success or failure (e.g. "Sincronizado con éxito" / "Error de autenticación").

### R2. Native Google Drive REST Client & NAS Copy Engine
- Implement `IBackupSyncService` and `BackupSyncService` in C#.
- Build a lightweight, native OAuth2 and upload client for Google Drive using `System.Net.Http.HttpClient` without external Google SDK dependencies.
- Features:
  - Automatically refresh OAuth2 access tokens using the provided `Client ID`, `Client Secret`, and `Refresh Token`.
  - Check/create the destination folder on Google Drive.
  - Upload backup zip files (`.zip`) created by the launcher (Steam VDF backups and Game Userdata backups) to Google Drive.
- If target is NAS/Local, copy the backups directly to the designated path.
- Trigger this sync process asynchronously in the background immediately after a backup is completed.
- Log progress, start, and results in detail using `ILauncherLogService`.

### R3. WebView2 Bridge Actions
- Implement the following new bridge actions:
  - "getBackupSyncConfig" -> Return the sync settings snapshot.
  - "saveBackupSyncConfig" -> Save settings and validate credentials.
  - "testSyncConnection" -> Perform a test upload of a small text file to Google Drive / test write to NAS and return the result to update the UI connection state.

## Acceptance Criteria

### Settings & Form Sinking
- Settings page displays the sync configuration block and correctly binds saving.
- Folder browser dialog opens when clicking "Examinar" on the sync path input.
- Clicking "Probar Conexión" triggers validation, performs a test write/upload, and displays success/error feedback.

### Automatic Execution
- Making a Steam VDF or Userdata backup automatically triggers the sync engine in the background.
- NAS backups are copied directly.
- Google Drive uploads are executed via native REST requests, using oauth refresh tokens.
- Real-time log drawer displays sync start, progress steps, and completion status.

## Follow-up — 2026-07-09T22:04:22Z

Redesign the window controls to use a standard Windows layout (minimize, maximize, close) positioned at the top-right, and overhaul the general launcher UI styling to be a clean, minimalist design using neutral colors (dark gray and white), smooth layouts, and soft shadows.

Working directory: d:/Respaldos/OffgamerPC_LAUNCH/OffgamerPC_LAUNCH
Integrity mode: development

## Requirements

### R1. Windows Title Bar Controls
- Replace the macOS-style traffic light window controls at the top-left with normal Windows-style titlebar buttons (Minimize, Maximize, Close) positioned at the top-right of the window.
- The buttons should be rectangular, flat, and have native-like interactive behaviors:
  - Minimize: shows a line icon, hovers with a subtle gray background.
  - Maximize: shows a square icon, hovers with a subtle gray background, toggles maximize/restore.
  - Close: shows an '×' icon, hovers with a red background (`#E81123`) and white text.
- Re-order the elements in `index.html` to be: Minimize, Maximize, Close.

### R2. Minimalist & Clean UI Overhaul
- Update `style.css` to transition from macOS-like glassmorphism to a clean, minimalist design:
  - **Color Palette & Theme**: Use neutral dark grays, slate, and clean white accents. Avoid heavy saturated blues or glowing neons; favor smooth, high-contrast layouts.
  - **Typography**: Clean, sharp fonts, headers, and description text with consistent line heights and margins.
  - **Cards & Containers**: Redesign game cards, accounts grids, settings cards, and lists. Use flat panels with very subtle borders (e.g. `1px solid rgba(255,255,255,0.06)`), soft shadows (`box-shadow`), and smooth transitions. Remove heavy gradients.
  - **Sidebar & Logo**: Reposition the main logo and links. Reduce top padding of the sidebar now that controls are moved to the top-right. Highlight active links with a clean, flat accent (e.g. gray/white background capsule) instead of gradient pills.
  - **Buttons & Controls**: Buttons should have solid flat backgrounds, sharp or slightly rounded corners (e.g., `4px` or `6px`), and smooth transition states.

## Acceptance Criteria

### Window Controls
- Controls are aligned to the top-right of the window.
- Buttons are rectangular and have standard Windows icons (line, square, cross).
- Hovering over the close button turns it red, and hovering over minimize/maximize turns them gray.

### General Design & UX
- UI displays a clean, minimalist style with dark gray/white neutral colors and soft shadows.
- No layout overlapping or alignment breaks on any view (Inicio, Biblioteca, Soluciones, Ajustes).
- Tab switching animations are smooth and fluid.
- Main logo and layout fit correctly with the new title bar controls location.


## Follow-up — 2026-07-10T08:02:00-05:00

Complete visual redesign of the OffgamerPC Launcher to match the PS5-inspired console interface from the user-provided image.

Working directory: d:\Respaldos\OffgamerPC_LAUNCH\OffgamerPC_LAUNCH
Integrity mode: benchmark

## Requirements

### R1. PS5 Console Style Home Screen
- **Bottom Navigation Dock**: Replace the left sidebar with a horizontal bottom dock containing minimalist icons: Home (Steam Library), Friends (Accounts Switcher), Trophy (Solutions/Diagnostics), Cog (Settings), and Power (Exit).
- **Horizontal Game Carousel**: Display games as a horizontal scrollable strip of vertical posters near the bottom of the screen. Hovering on a card scales it and shows selection highlights.
- **Dynamic Backgrounds**: When a game is selected in the carousel, the background of the launcher must smoothly transition to the game's landscape/hero artwork (utilizing local cached artwork, a blurred version of the poster, or Steam CDN fallback URLs: `https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/library_hero.jpg`).
- **Active Card Details**: The active card must expand and show progress info ("45% In progress") and action buttons ("Resume / Jugar" or "Vincular Cuenta" if no Steam account is assigned).
- **Upper Platform Selector Tabs**: Include tabs at the top of the Library and Accounts view to filter between platforms (Steam, Epic Games, EA App).
- **Clock**: Display an elegant local text clock (e.g., `3:56 PM`) in the top-right corner.

### R2. Core Logic and Backend Compatibility
- **IPC Message Bridge**: Preserve all existing interactions with the WPF C# backend (minimize/maximize/close window, game launching flow, Ubisoft firewall state, local backup settings, browse path dialogs) via `window.chrome.webview.postMessage` and event listeners.
- **Existing Views Preservation**: Ensure the internal views (Cuentas, Soluciones, Ajustes) are restyled to look consistent with the console interface (full screen, clean modern layouts, using the `Inter` font) and are fully functional.

## Acceptance Criteria

### Visual Fidelity
- [ ] No left sidebar is rendered anywhere in the app.
- [ ] The bottom navigation dock displays clean minimalist icons. Clicking an icon transitions to the corresponding view (Biblioteca, Cuentas, Soluciones, Ajustes).
- [ ] The library view shows a horizontal scrollable list of vertical game posters instead of a vertical grid.
- [ ] The background dynamically matches the selected game's landscape hero image.
- [ ] The top-right corner displays a live updating digital clock.
- [ ] Upper tabs for "Steam", "Epic Games", and "EA App" are functional.

### Functional Integrity
- [ ] Launching a game triggers the C# game launch flow (including Denuvo timer and Ubisoft offline configurations).
- [ ] Clicking on a game without an assigned account triggers the local account linking modal.
- [ ] Switching accounts changes the current Steam active configuration correctly.
- [ ] Diagnostics, Settings, and Log drawers continue to work and report live status.
- [ ] The application builds and runs in WebView2 without any compilation or console errors.

## Follow-up — 2026-07-10T08:58:04-05:00

Automated Game Save Backup system for the OffgamerPC Launcher that backs up local save files when a game closes.

Working directory: d:\Respaldos\OffgamerPC_LAUNCH\OffgamerPC_LAUNCH
Integrity mode: benchmark

## Requirements

### R1. Game Process Monitoring & Closure Trigger
- The C# backend must monitor when a launched game process terminates.
- Once the game process closes, it must trigger the automated backup process for that game.

### R2. Save Path Configuration & Database
- The backend must maintain a database (JSON or local settings) mapping games to their local save folder paths.
- It must contain default paths for common games (e.g., matching standard paths in Documents, AppData, or Steam userdata) and fallback gracefully if not found.
- The web UI (game details view) must display the current save path and allow the user to manually browse and select a custom save folder.

### R3. Backup Compression & Storage
- The backup service must copy all files in the game's save folder and compress them into a standard `.zip` file.
- The filename format must be: `{GameName}_Backup_{Timestamp}.zip` (e.g., `Hades_Backup_2026-07-10_18-45-00.zip`).
- To prevent infinite disk usage, the system must keep a configurable maximum number of backups per game (default: 5) and automatically delete the oldest backup for that game when the limit is exceeded.

### R4. Configurable Destination (Local, NAS, Cloud folders)
- The settings view in the web UI must allow configuring a global "Backup Destination Directory" (supporting local drives, external USBs, network shared folders/NAS, or local OneDrive/Google Drive synchronization folders).
- Upon successful compression, the backup file must be stored in this destination folder, organized under a subfolder named after the game (e.g., `{Destination}/{GameName}/`).

### R5. Visual Feedback and UI Logs
- The launcher must display a visual Toast/Notification when a backup starts and when it completes successfully or fails.
- The backup status and logs must be sent to the launcher's real-time events console.

## Verification Plan

### Automated Tests
- Implement unit tests in `OffgamerPC_LAUNCH.Tests` to verify:
  1. That a backup is successfully triggered and a zip archive is created when a simulated game process terminates.
  2. That the backup destination directory contains the compressed files under the correct folder structure.
  3. That the max backup rotation works (only keeping the 5 most recent backups).
  4. That changing the save path via the WebView2 IPC message correctly updates the settings.

### Manual Verification
- Launch a game (or a mock process) from the launcher.
- Verify that a toast notification appears saying "Iniciando copia de seguridad..." followed by "Copia de seguridad completada con éxito" after the process is closed.
- Verify that the target backup folder contains the zip archive.

## Acceptance Criteria

### Functionality
- [ ] Closing a game process automatically triggers a `.zip` compression of its local save directory.
- [ ] Backups are saved in the globally configured backup directory, under a subfolder specific to the game.
- [ ] Old backups are rotated, keeping a maximum of 5 archives per game.
- [ ] User can configure a custom save path for any game via the UI's folder browser.
- [ ] WebView2 interface receives real-time progress events and displays Toast notifications for backup success/failure.

### Code Quality & Coverage
- [ ] The C# backend compiles without warnings or errors.
- [ ] Unit tests are added to verify the backup trigger, backup file creation, and backup file rotation logic, and they pass successfully.

## Follow-up — 2026-07-10T17:28:57Z

Implementing visual animations (scale-up, glowing border) and hover-reveal action buttons on the account cards inside the OffgamerPC Launcher.

Working directory: d:\Respaldos\OffgamerPC_LAUNCH\OffgamerPC_LAUNCH
Integrity mode: demo

## Requirements

### R1. Account Card Hover Scale and Glow Animation
- When the mouse hovers over an account card (`.account-card`), apply a scale factor of `1.05` and a dynamic glowing border/box-shadow effect.
- The animation transitions must be smooth, using a transition timing function like `cubic-bezier(0.25, 0.8, 0.25, 1)` with a duration of roughly `0.3s`.

### R2. Hover-Reveal Actions Layout
- Clean up the default look of the account cards by hiding/collapsing the action button group (`.account-actions`) under normal state.
- Transition the opacity and translation (e.g., slide up) of the action buttons smoothly into view only when the parent account card is hovered.

### R3. Theme Accent Customizations
- The hover glowing box-shadow and border color should match the active theme's aesthetics:
  - **PS5 Theme**: Glowing cyan/blue (`#00f0ff` or similar).
  - **macOS Theme**: Soft native shadow/glow (`rgba(0, 122, 255, 0.3)`).
  - **Classic/Dark Theme**: Accent glow matching the primary launcher accent.

## Verification Plan

### Programmatic Check
- Parse `style.css` to verify that `.account-card:hover` contains rules for `transform` (scaling) and `box-shadow` or `border-color`.
- Verify that transition rules exist on `.account-card` and `.account-actions`.

### Manual verification
- Launch the UI, hover over an account card, and confirm that:
  - The card smoothly scales up by 5% and shows a colored shadow glow.
  - The INICIAR/REPARAR buttons fade and slide up into view smoothly.

## Acceptance Criteria

### Functionality & Polish
- [ ] Hovering over any `.account-card` triggers a smooth `transform: scale(1.05)` scaling transition.
- [ ] Hovering over a card creates a glowing border/shadow matching the theme's colors.
- [ ] `.account-actions` (buttons) are collapsed or set to `opacity: 0` / hidden under normal state.
- [ ] `.account-actions` are revealed with a smooth fade-in/slide-up transition on hover.
- [ ] The layouts remain stable during transitions (no visual layout shift of surrounding cards).

## Follow-up — 2026-07-10T19:01:38Z

Fixing visual layouts, visibility, and element scaling under the PlayStation 5 theme inside the OffgamerPC Launcher.

Working directory: d:\Respaldos\OffgamerPC_LAUNCH\OffgamerPC_LAUNCH
Integrity mode: demo

## Requirements

### R1. Cohesive View Container and Flex Layout
- In `[data-theme="ps5"]`, set `.views-container` to `height: 100% !important; display: flex !important; flex-direction: column !important;`.
- Modify `#viewAccounts`, `#viewSettings`, and `#viewSolutions` to use `display: flex !important; flex-direction: column !important; height: 100% !important;`.
- Set the grid elements (`.accounts-grid`, `.settings-grid`, and `.solutions-shell`) to `flex: 1 !important; overflow-y: auto !important; scrollbar-width: none !important;` so that they fill the remaining height and scroll internally while hiding scrollbars.

### R2. Compact Library and Selection Details
- Under `[data-theme="ps5"]`, make `#viewGames` a flex column spanning the full height.
- Style the active game details `#activeGameDetails` to be much more compact (smaller font-sizes, reduced padding, tight margins).
- Align the carousel `#gamesGrid` at the bottom of `#viewGames` with a fixed height (~210px) so it sits cleanly above the floating bottom dock without overlapping or getting cut off.

### R3. Restore Section Headers & Content Visibility
- Explicitly restore visibility to the header texts (titles and subtitles) under `[data-theme="ps5"]`, overriding any global rules (such as `#viewAccounts > .accounts-header .header-text { display: none !important; }`) that hide them.
- Verify that translucent cards (`.accounts-header`, `.settings-view-header`, `.settings-card`) render correctly with the custom PS5 border, backdrop blur, and text color.

## Verification Plan

### Programmatic Check
- Parse `style.css` to confirm that `[data-theme="ps5"]` overrides exist for `.views-container`, `#viewAccounts`, `#viewSettings`, and `#viewSolutions` defining flex layouts and `height: 100%`.
- Verify that `[data-theme="ps5"] #viewAccounts > .accounts-header .header-text` (or equivalent) sets `display: block !important`.

### Manual verification
- Launch the UI, activate the PS5 theme, and switch between "Biblioteca", "Cuentas", and "Ajustes":
  - Confirm the titles ("Mi Biblioteca", "Inicio / Cuentas", "Ajustes") are visible.
  - Selecting a game displays a compact Details card and a fully visible carousel.
  - The accounts and settings grids are properly aligned and scroll internally without visible scrollbars.

## Acceptance Criteria

### Layout Alignment & Visibility
- [ ] `.views-container` stretches to full height (`100%`) under the PS5 theme.
- [ ] Headers in Cuentas (`#viewAccounts`), Ajustes (`#viewSettings`), and Soluciones (`#viewSolutions`) are visible and display their titles.
- [ ] Grids (`.accounts-grid` and `.settings-grid`) scroll internally and have scrollbars hidden.
- [ ] When a game is selected, the carousel `#gamesGrid` remains fully visible above the bottom dock.
- [ ] Active game details panel has a compact layout (less padding, fits game title and controls).

## Follow-up — 2026-07-10T19:57:35Z

Fixing display specificity bug (overlapping views) and game cover layout proportion issues under the PlayStation 5 theme inside the OffgamerPC Launcher.

Working directory: d:\Respaldos\OffgamerPC_LAUNCH\OffgamerPC_LAUNCH
Integrity mode: demo

## Requirements

### R1. Strict Active Section Separation (Hide Inactive)
- Limit all layout and display overrides in `style.css` under `[data-theme="ps5"]` to active sections only by targeting `#viewGames.active`, `#viewAccounts.active`, `#viewSettings.active`, and `#viewSolutions.active`.
- Implement a bulletproof safety selector `[data-theme="ps5"] .view-section:not(.active) { display: none !important; }` to guarantee that inactive sections are completely hidden and never flow or stack together.

### R2. Full-Card Game Cover Rendering
- In `[data-theme="ps5"]`, override the global or macOS height limitations on game covers.
- Set `[data-theme="ps5"] .game-card-bg` to `height: 100% !important; inset: 0 !important; border-radius: 12px !important;` so that the cover artwork covers the entire card body, matching standard console tile proportions.

### R3. Visual Spacing and Layout Stability
- Ensure that switching between tabs renders only the active section inside `.views-container`.
- Verify that each section headers and scrollable content occupy the vertical space correctly, fitting within the layout bounds.

## Verification Plan

### Programmatic Check
- Parse `style.css` to verify that `[data-theme="ps5"]` display properties are constrained to `.active` view selectors.
- Check that `[data-theme="ps5"] .view-section:not(.active)` is set to `display: none !important`.
- Verify that `[data-theme="ps5"] .game-card-bg` overrides height and positioning rules.

### Manual verification
- Launch the UI, activate the PS5 theme, and click through "Biblioteca", "Cuentas", and "Ajustes":
  - Verify that only the selected view's header and grid are visible (no vertical scrolling between sections).
  - Verify that the game covers display at full height inside the `.game-card` elements, with no cropping or black bars.

## Acceptance Criteria

### View Switching & Card Design
- [ ] Inactive views (`.view-section:not(.active)`) are hidden with `display: none !important`.
- [ ] Active views are rendered as distinct layouts (no content from other sections is visible on screen).
- [ ] Game covers (`.game-card-bg`) occupy the full height (`100%`) of the game cards.
- [ ] Game cards inside `#gamesGrid` show their cover art with correct aspect ratio and 12px rounded corners.
