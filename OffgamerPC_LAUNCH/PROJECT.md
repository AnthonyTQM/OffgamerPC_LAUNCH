# Project: OffgamerPC Launcher PS5 Layout Fixes

## Architecture
- Frontend: Web-based user interface using HTML/CSS/JS inside `wwwroot`.
- Backend: WPF C# application (interacted with via WebView2 postMessage).
- Active theme: PlayStation 5 console theme (`[data-theme="ps5"]`).

## Milestones
| # | Name | Scope | Dependencies | Status |
|---|------|-------|-------------|--------|
| 1 | Exploration | Analyze style.css and index.html to locate PS5 styling rules and overlapping views. | None | DONE |
| 2 | Implementation | Modify style.css to implement strict active section separation, safety hidden selector, and full-card game cover rendering. | Milestone 1 | DONE |
| 3 | Verification | Review, challenge, and audit the implemented layout changes. | Milestone 2 | DONE |

## Code Layout
- `wwwroot/index.html` - Core HTML layout
- `wwwroot/style.css` - UI Stylesheets
- `verify_ps5_layout.js` - Script verifying PS5 selectors in style.css
