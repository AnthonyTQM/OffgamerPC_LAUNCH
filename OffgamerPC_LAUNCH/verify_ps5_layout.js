const fs = require('fs');
const path = require('path');

const cssPath = path.join(__dirname, 'wwwroot', 'style.css');

if (!fs.existsSync(cssPath)) {
    console.error("Error: wwwroot/style.css does not exist.");
    process.exit(1);
}

const cssContent = fs.readFileSync(cssPath, 'utf8');

// Target selectors to verify under [data-theme="ps5"]
const targets = {
    viewsContainer: {
        description: ".views-container flex/layout check",
        selectors: ['[data-theme="ps5"] .views-container']
    },
    viewAccounts: {
        description: "#viewAccounts theme overrides",
        selectors: ['[data-theme="ps5"] #viewAccounts']
    },
    viewSettings: {
        description: "#viewSettings theme overrides",
        selectors: ['[data-theme="ps5"] #viewSettings']
    },
    viewSolutions: {
        description: "#viewSolutions theme overrides",
        selectors: ['[data-theme="ps5"] #viewSolutions']
    },
    gridSelectors: {
        description: "Grid elements scrolling overrides (accounts, settings, solutions)",
        selectors: [
            '[data-theme="ps5"] .accounts-grid',
            '[data-theme="ps5"] .settings-grid',
            '[data-theme="ps5"] .solutions-shell'
        ]
    },
    viewGames: {
        description: "#viewGames library flex/height setup",
        selectors: ['[data-theme="ps5"] #viewGames']
    },
    activeGameDetails: {
        description: "#activeGameDetails layout adjustments",
        selectors: ['[data-theme="ps5"] #activeGameDetails']
    },
    gamesGrid: {
        description: "#gamesGrid height/carousel rules",
        selectors: ['[data-theme="ps5"] #gamesGrid']
    },
    headerTextSelectors: {
        description: "Restoration of header text visibility",
        selectors: [
            '[data-theme="ps5"] #viewAccounts > .accounts-header .header-text',
            '[data-theme="ps5"] .accounts-header .header-text',
            '[data-theme="ps5"] .settings-view-header .header-text',
            '[data-theme="ps5"] .header-text'
        ]
    },
    translucentCardSelectors: {
        description: "Translucent card border, blur, and opacity settings",
        selectors: [
            '[data-theme="ps5"] .accounts-header',
            '[data-theme="ps5"] .settings-view-header',
            '[data-theme="ps5"] .settings-card'
        ]
    }
};

// We will parse style.css and find all selectors.
// To do this reliably, we can strip comments first, then scan the rules.
function cleanCSS(css) {
    // Strip comments
    return css.replace(/\/\*[\s\S]*?\*\//g, '');
}

const cleaned = cleanCSS(cssContent);

// Regex to extract selector and body
// e.g. selector { properties }
const ruleRegex = /([^{]+)\{([^}]+)\}/g;
let match;
const parsedRules = [];

while ((match = ruleRegex.exec(cleaned)) !== null) {
    const rawSelectors = match[1].trim();
    const body = match[2].trim();
    // Split by comma to get individual selectors
    const selectors = rawSelectors.split(',').map(s => s.trim().replace(/\s+/g, ' '));
    parsedRules.push({ selectors, body });
}

console.log(`Parsed ${parsedRules.length} rules from style.css.`);

// Verify each target
let allPassed = true;
const results = {};

for (const [key, target] of Object.entries(targets)) {
    console.log(`\nVerifying category: ${key} (${target.description})`);
    results[key] = {
        description: target.description,
        verifiedSelectors: {},
        allFound: true
    };

    for (const targetSel of target.selectors) {
        // Look for exact match in parsed rules
        let found = false;
        let foundBody = '';
        for (const rule of parsedRules) {
            if (rule.selectors.includes(targetSel)) {
                found = true;
                foundBody = rule.body;
                break;
            }
        }

        results[key].verifiedSelectors[targetSel] = {
            found: found,
            body: found ? foundBody : null
        };

        if (found) {
            console.log(`  [OK] Found selector: "${targetSel}"`);
            console.log(`       Body: ${foundBody.substring(0, 100)}${foundBody.length > 100 ? '...' : ''}`);
        } else {
            console.log(`  [FAIL] Missing selector: "${targetSel}"`);
            results[key].allFound = false;
            allPassed = false;
        }
    }
}

// Write the detailed results to a file
const reportPath = path.join(__dirname, '.agents', 'challenger_ps5_layout_2', 'css_parse_report.json');
fs.writeFileSync(reportPath, JSON.stringify(results, null, 2), 'utf8');
console.log(`\nDetailed report written to: ${reportPath}`);

if (allPassed) {
    console.log("\n>>> ALL SELECTOR CHECKS PASSED SUCCESSFULLY! <<<");
    process.exit(0);
} else {
    console.error("\n>>> SOME SELECTOR CHECKS FAILED! <<<");
    process.exit(1);
}
