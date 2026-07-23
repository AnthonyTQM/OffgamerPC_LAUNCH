const fs = require('fs');
const path = require('path');
const vm = require('vm');

console.log('==================================================');
console.log('OffgamerPC Launcher - Milestone 3 Challenger Test');
console.log('==================================================\n');

// 1. Read script.js
const scriptPath = path.join(__dirname, 'wwwroot', 'script.js');
let scriptContent;
try {
    scriptContent = fs.readFileSync(scriptPath, 'utf8');
    console.log('[INFO] Successfully read wwwroot/script.js');
} catch (err) {
    console.error('[ERROR] Failed to read wwwroot/script.js:', err);
    process.exit(1);
}

// 2. Set up mocked DOM environment
const elements = {};

function createMockElement(id, tagName = 'div') {
    const el = {
        id,
        tagName: tagName.toUpperCase(),
        style: {},
        classList: {
            classes: new Set(),
            add(c) { this.classes.add(c); },
            remove(c) { this.classes.delete(c); },
            toggle(c, force) {
                if (force === undefined) {
                    if (this.classes.has(c)) this.classes.delete(c);
                    else this.classes.add(c);
                } else if (force) {
                    this.classes.add(c);
                } else {
                    this.classes.delete(c);
                }
            },
            contains(c) { return this.classes.has(c); }
        },
        dataset: {},
        childNodes: [],
        textContent: '',
        value: '',
        checked: false,
        listeners: {},
        addEventListener(event, cb) {
            if (!this.listeners[event]) this.listeners[event] = [];
            this.listeners[event].push(cb);
        },
        dispatchEvent(event) {
            const name = typeof event === 'string' ? event : event.type;
            if (this.listeners[name]) {
                this.listeners[name].forEach(cb => cb(event));
            }
        },
        get firstChild() { return this.childNodes[0] || null; },
        removeChild(c) {
            const idx = this.childNodes.indexOf(c);
            if (idx > -1) this.childNodes.splice(idx, 1);
            return c;
        },
        append(...nodes) {
            nodes.forEach(n => {
                if (typeof n === 'string') {
                    const textNode = createMockElement(null, 'span');
                    textNode.textContent = n;
                    this.childNodes.push(textNode);
                } else {
                    this.childNodes.push(n);
                }
            });
        },
        appendChild(c) {
            this.childNodes.push(c);
            return c;
        },
        querySelectorAll(selector) {
            return this.childNodes.filter(node => {
                if (selector.startsWith('.')) {
                    const className = selector.substring(1);
                    return node.classList.contains(className) || node.className === className;
                }
                return false;
            });
        },
        querySelector(selector) {
            if (selector.startsWith('.')) {
                const className = selector.substring(1);
                return this.childNodes.find(node => node.classList.contains(className) || node.className === className) || null;
            }
            return null;
        }
    };
    return el;
}

// Global elements registry
const getElementById = (id) => {
    if (!elements[id]) {
        elements[id] = createMockElement(id);
    }
    return elements[id];
};

const documentMock = {
    attributes: {},
    documentElement: {
        setAttribute(name, val) {
            documentMock.attributes[name] = val;
        },
        getAttribute(name) {
            return documentMock.attributes[name] || null;
        }
    },
    createElement(tagName) {
        return createMockElement(null, tagName);
    },
    getElementById,
    addEventListener(event, cb) {
        if (event === 'DOMContentLoaded') {
            windowMock.domContentLoadedCallback = cb;
        }
    },
    querySelectorAll(selector) {
        if (selector === '.nav-item' || selector === '.view-section' || selector === '.gdrive-field' || selector === '.game-menu') {
            return [createMockElement(null, 'div')];
        }
        if (selector === '#libraryPlatformTabs .platform-tab' || selector === '#accountsPlatformTabs .platform-tab') {
            const tabSteam = createMockElement(null, 'button');
            tabSteam.dataset.platform = 'steam';
            const tabEpic = createMockElement(null, 'button');
            tabEpic.dataset.platform = 'epic';
            const tabEa = createMockElement(null, 'button');
            tabEa.dataset.platform = 'ea';
            return [tabSteam, tabEpic, tabEa];
        }
        if (selector === '#gamesGrid .game-card') {
            const grid = getElementById('gamesGrid');
            return grid.querySelectorAll('.game-card');
        }
        return [];
    }
};

const localStorageStore = {};
const localStorageMock = {
    getItem(key) {
        return localStorageStore[key] !== undefined ? localStorageStore[key] : null;
    },
    setItem(key, val) {
        localStorageStore[key] = String(val);
    }
};

// Image class mock with configurable delay
let imageLoadDelay = 50;
let imageLoadTriggerCount = 0;

class MockImage {
    constructor() {
        this._src = '';
        this.onload = null;
        this.onerror = null;
        imageLoadTriggerCount++;
    }
    get src() { return this._src; }
    set src(val) {
        this._src = val;
        setTimeout(() => {
            // Simulate offline/error loading for test purposes
            if (val.includes('error-fallback') || val.includes('fail')) {
                if (this.onerror) this.onerror();
            } else {
                if (this.onload) this.onload();
            }
        }, imageLoadDelay);
    }
}

// Date class mock to return a fixed hour
class MockDate {
    constructor() {
        return new Date(2026, 6, 10, 14, 30, 15); // 14:30:15 (2:30:15 PM)
    }
}

const windowMock = {
    chrome: {
        webview: {
            addEventListener(event, cb) {
                windowMock.webviewMessageCallback = cb;
            },
            postMessage(msg) {
                windowMock.sentMessages.push(msg);
            }
        }
    },
    addEventListener(event, cb) {
        if (event === 'DOMContentLoaded') {
            windowMock.domContentLoadedCallback = cb;
        }
    },
    sentMessages: [],
    domContentLoadedCallback: null,
    webviewMessageCallback: null
};

// Create evaluation context
const contextObject = {
    window: windowMock,
    document: documentMock,
    localStorage: localStorageMock,
    Image: MockImage,
    Date: MockDate,
    console: console,
    setTimeout: setTimeout,
    setInterval: setInterval,
    parseInt: parseInt,
    isNaN: isNaN,
    String: String,
    Array: Array,
    Math: Math,
    Number: Number,
    activeGame: null,
    cachedGames: [],
    cachedAccounts: [],
    cachedSettings: null
};

const sandbox = vm.createContext(contextObject);

// 3. Evaluate script.js inside sandbox
try {
    vm.runInContext(scriptContent, sandbox);
    console.log('[INFO] script.js successfully evaluated in sandbox');
} catch (err) {
    console.error('[ERROR] Evaluating script.js failed:', err);
    process.exit(1);
}

// Assert helper
let failedTests = 0;
function assert(condition, message) {
    if (condition) {
        console.log(`  [PASS] ${message}`);
    } else {
        console.error(`  [FAIL] ${message}`);
        failedTests++;
    }
}

// Run test suites
async function runTests() {
    console.log('\n--------------------------------------------------');
    console.log('Suite 1: Dynamic Background Loading & Transition Cross-Fade');
    console.log('--------------------------------------------------');

    const bg = getElementById('appBackground');
    const bgFade = getElementById('appBackgroundFade');

    // Make sure clean state
    bg.style.backgroundImage = '';
    bgFade.style.backgroundImage = '';
    bgFade.style.opacity = '';
    bg.dataset.bgRequestId = '0';

    // Verify setAppBackground exists
    assert(typeof sandbox.setAppBackground === 'function', 'setAppBackground is a function');

    // Scenario A: Rapid clicking/selection of multiple games
    console.log('[INFO] Simulating rapid hovering/clicking of games...');
    const game1 = { AppId: 101, Name: 'Game A', CoverPath: 'coverA.jpg' };
    const game2 = { AppId: 102, Name: 'Game B', CoverPath: 'coverB.jpg' };

    // Fire first background load
    sandbox.setAppBackground(game1);
    const idAfterGame1 = bg.dataset.bgRequestId;
    assert(String(idAfterGame1) === '1', `Game 1 request ID is 1 (actual: ${idAfterGame1})`);

    // Immediately fire second background load (Game 2) before Game 1 finishes loading
    sandbox.setAppBackground(game2);
    const idAfterGame2 = bg.dataset.bgRequestId;
    assert(String(idAfterGame2) === '2', `Game 2 request ID is 2 (actual: ${idAfterGame2})`);

    // Wait for the simulated image load delays (50ms)
    await new Promise(resolve => setTimeout(resolve, 80));

    // After 80ms, the image loaders have finished.
    // Due to the rapid request cancellation check:
    // if (parseInt(bg.dataset.bgRequestId, 10) !== requestId) return;
    // The Game 1 applyBackground should have aborted, and only Game 2 should apply.
    
    // Check if the fade element has Game 2's image and opacity = 1
    assert(bgFade.style.opacity === '1', 'bgFade opacity is 1 (transition started)');
    assert(bgFade.style.backgroundImage.includes('102_library_hero.jpg'), `bgFade shows Game 2 background: ${bgFade.style.backgroundImage}`);
    assert(!bg.style.backgroundImage.includes('101_library_hero.jpg'), 'bg does NOT show Game 1 background (ignored)');

    // Now wait for the transition timeout (600ms) to verify copy and fade reset
    console.log('[INFO] Waiting for transition cross-fade timeout (600ms)...');
    await new Promise(resolve => setTimeout(resolve, 650));

    assert(bg.style.backgroundImage.includes('102_library_hero.jpg'), `bg background is updated to Game 2: ${bg.style.backgroundImage}`);
    assert(bgFade.style.opacity === '0', 'bgFade opacity goes back to 0 after transition completion');


    console.log('\n--------------------------------------------------');
    console.log('Suite 2: Clock Update Frequency & Format Toggle');
    console.log('--------------------------------------------------');

    const topClock = getElementById('topClock');
    localStorageStore['clock-24h'] = 'true'; // Set default to 24h format

    assert(typeof sandbox.initClock === 'function', 'initClock is a function');
    
    // Call initClock
    sandbox.initClock();

    // The Date mock returns 14:30:15
    assert(topClock.textContent === '14:30', `Clock in 24h format shows 14:30 (actual: ${topClock.textContent})`);

    // Verify click listener is registered and toggle works
    assert(topClock.listeners['click'] && topClock.listeners['click'].length > 0, 'topClock has click listener registered');

    // Click to toggle to 12h format
    console.log('[INFO] Clicking topClock to toggle format...');
    topClock.dispatchEvent('click');

    assert(localStorageStore['clock-24h'] === 'false', 'localStorage clock-24h updated to false');
    assert(topClock.textContent === '2:30 PM', `Clock in 12h format shows 2:30 PM (actual: ${topClock.textContent})`);

    // Click again to toggle back to 24h format
    console.log('[INFO] Clicking topClock again...');
    topClock.dispatchEvent('click');

    assert(localStorageStore['clock-24h'] === 'true', 'localStorage clock-24h updated to true');
    assert(topClock.textContent === '14:30', `Clock toggled back to 24h shows 14:30 (actual: ${topClock.textContent})`);


    console.log('\n--------------------------------------------------');
    console.log('Suite 3: Subview CSS Styling and Conformances');
    console.log('--------------------------------------------------');

    const cssPath = path.join(__dirname, 'wwwroot', 'style.css');
    let cssContent;
    try {
        cssContent = fs.readFileSync(cssPath, 'utf8');
        console.log('[INFO] Successfully read wwwroot/style.css');
    } catch (err) {
        console.error('[ERROR] Failed to read wwwroot/style.css:', err);
        process.exit(1);
    }

    // Verify CSS selectors and rules under [data-theme="ps5"]
    const hasThemeSelector = cssContent.includes('[data-theme="ps5"]');
    assert(hasThemeSelector, 'CSS contains the [data-theme="ps5"] selector');

    // Check account card layout
    const hasAccountCard = cssContent.includes('[data-theme="ps5"] .account-card');
    assert(hasAccountCard, 'CSS contains styling for .account-card under [data-theme="ps5"]');

    // Check settings card layout
    const hasSettingsCard = cssContent.includes('[data-theme="ps5"] .settings-card');
    assert(hasSettingsCard, 'CSS contains styling for .settings-card under [data-theme="ps5"]');

    // Check solutions tab buttons styling
    const hasSolutionsTab = cssContent.includes('[data-theme="ps5"] .solutions-tab-btn');
    assert(hasSolutionsTab, 'CSS contains styling for .solutions-tab-btn under [data-theme="ps5"]');

    // Check typography setting (Inter, sans-serif !important)
    const hasTypography = /\[data-theme="ps5"\]\s*body[^]*font-family:\s*['"]Inter['"],\s*sans-serif\s*!important/i.test(cssContent);
    assert(hasTypography, 'CSS contains correct Inter typography setting with !important priority');

    // Check scrollbars layout
    const hasScrollbar = cssContent.includes('[data-theme="ps5"] .main-content::-webkit-scrollbar');
    assert(hasScrollbar, 'CSS contains custom webkit-scrollbar styling for main-content under [data-theme="ps5"]');


    console.log('\n==================================================');
    if (failedTests === 0) {
        console.log('SUCCESS: All UI Milestone 3 verification tests PASSED.');
        process.exit(0);
    } else {
        console.error(`FAILURE: ${failedTests} test(s) FAILED.`);
        process.exit(1);
    }
}

runTests();
