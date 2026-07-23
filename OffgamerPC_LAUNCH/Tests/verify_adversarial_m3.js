const fs = require('fs');
const path = require('path');
const vm = require('vm');
const assert = require('assert');

console.log('==================================================');
console.log('OffgamerPC Launcher - Milestone 3 Adversarial & Stress Tests');
console.log('==================================================\n');

// 1. Read script.js
const scriptPath = path.join(__dirname, '..', 'wwwroot', 'script.js');
let scriptContent;
try {
    scriptContent = fs.readFileSync(scriptPath, 'utf8');
    console.log('[INFO] Read wwwroot/script.js successfully.');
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
        attributes: {},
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
        setAttribute(name, value) {
            this.attributes[name] = String(value);
        },
        getAttribute(name) {
            return Object.prototype.hasOwnProperty.call(this.attributes, name)
                ? this.attributes[name]
                : null;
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
    elements[id] = el;
    return el;
}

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
    querySelectorAll() {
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

// Configurable image loading behavior
const urlBehaviors = {};

class MockImage {
    constructor() {
        this._src = '';
        this.onload = null;
        this.onerror = null;
    }
    get src() { return this._src; }
    set src(val) {
        this._src = val;
        if (val.startsWith('data:')) {
            setTimeout(() => {
                if (this.onload) this.onload();
            }, 0);
            return;
        }
        const behavior = urlBehaviors[val] || { action: 'load', delay: 10 };
        setTimeout(() => {
            if (behavior.action === 'load') {
                if (this.onload) this.onload();
            } else {
                if (this.onerror) this.onerror();
            }
        }, behavior.delay);
    }
}

let currentMockDate = new Date();
class MockDate {
    constructor(...args) {
        if (args.length > 0) {
            return new Date(...args);
        }
        return new Date(currentMockDate.getTime());
    }
    static now() {
        return currentMockDate.getTime();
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

// Create context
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
    encodeURIComponent: encodeURIComponent,
    escapeHtml: (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#039;'),
    activeGame: null,
    cachedGames: [],
    cachedAccounts: [],
    cachedSettings: null
};

const sandbox = vm.createContext(contextObject);

// Evaluate script.js in sandbox
try {
    vm.runInContext(scriptContent, sandbox);
    console.log('[INFO] script.js evaluated in sandbox.');
} catch (err) {
    console.error('[ERROR] Failed to evaluate script.js:', err);
    process.exit(1);
}

let failedTests = 0;
function testAssert(condition, message) {
    if (condition) {
        console.log(`  [PASS] ${message}`);
    } else {
        console.error(`  [FAIL] ${message}`);
        failedTests++;
    }
}

async function runAdversarialTests() {
    // Make sure DOMContentLoaded triggers initialization if needed
    if (windowMock.domContentLoadedCallback) {
        windowMock.domContentLoadedCallback();
    }

    console.log('\n--------------------------------------------------');
    console.log('Adversarial Test 1: Rapid Clicking Stress Test (100 selection changes)');
    console.log('--------------------------------------------------');
    
    const bg = getElementById('appBackground');
    const bgFade = getElementById('appBackgroundFade');

    // Reset styles
    bg.style.backgroundImage = '';
    bgFade.style.backgroundImage = '';
    bgFade.style.opacity = '0';
    bg.dataset.bgRequestId = '0';

    // Set up url behaviors for 100 mock games
    // We will simulate a mix of fast loads, slow loads, errors, and instant placeholder loads.
    const hoverSequence = [];
    for (let i = 1; i <= 100; i++) {
        const gameId = 1000 + i;
        const coverUrl = `https://appcache/librarycache/${gameId}_library_hero.jpg`;
        urlBehaviors[coverUrl] = {
            action: i % 5 === 0 ? 'error' : 'load',
            delay: Math.floor(Math.random() * 80) + 10 // random delay 10-90ms
        };
        hoverSequence.push({ AppId: gameId, Name: `Stress Game ${i}`, CoverPath: `local_cover_${gameId}.jpg` });
    }

    console.log('[INFO] Starting rapid game switches...');
    // Rapidly trigger setAppBackground
    for (let i = 0; i < hoverSequence.length; i++) {
        sandbox.setAppBackground(hoverSequence[i]);
        // Introduce small micro-delays between some clicks, keep others synchronous
        if (i % 3 === 0) {
            await new Promise(resolve => setTimeout(resolve, Math.floor(Math.random() * 5)));
        }
    }

    console.log('[INFO] All switches triggered. Waiting for all image loads to settle (300ms)...');
    await new Promise(resolve => setTimeout(resolve, 300));

    // The final game in sequence is hoverSequence[99] (Stress Game 100, appId 1100)
    // The expected url should be the hero image of Stress Game 100: https://appcache/librarycache/1100_library_hero.jpg
    const finalGame = hoverSequence[99];
    const expectedUrl = `url('https://appcache/librarycache/${finalGame.AppId}_library_hero.jpg')`;

    // At 300ms, the latest request has finished loading, and applyBackground was called.
    // The transition timeout of 600ms is STILL running. So, the fade background should be set to the final game,
    // and opacity should be 1. The main background should not yet be updated to the final game (unless it didn't use fade).
    testAssert(bgFade.style.backgroundImage === expectedUrl, `appBackgroundFade has final game URL: ${bgFade.style.backgroundImage}`);
    testAssert(bgFade.style.opacity === '1', 'appBackgroundFade opacity is 1 during transition');

    console.log('[INFO] Waiting for transition timeout (600ms) to complete...');
    await new Promise(resolve => setTimeout(resolve, 650));

    // Now the transition should have completed.
    testAssert(bg.style.backgroundImage === expectedUrl, `appBackground background updated to final game: ${bg.style.backgroundImage}`);
    testAssert(bgFade.style.opacity === '0', 'appBackgroundFade opacity reset to 0');
    
    // Ensure no intermediate background leaked
    testAssert(!bg.style.backgroundImage.includes('1050'), 'Intermediate game background was successfully cancelled and did not leak.');

    console.log('\n--------------------------------------------------');
    console.log('Adversarial Test 2: Offline Fallback Flow');
    console.log('--------------------------------------------------');

    // Reset styles
    bg.style.backgroundImage = '';
    bgFade.style.backgroundImage = '';
    bgFade.style.opacity = '0';
    bg.dataset.bgRequestId = '0';

    // We will test a game where ALL image URLs fail
    const offlineGame = { AppId: 9999, Name: 'Offline Adventure', CoverPath: 'missing_local.jpg' };
    
    // Set all possible URLs to error
    urlBehaviors[`https://appcache/librarycache/9999_library_hero.jpg`] = { action: 'error', delay: 5 };
    urlBehaviors[`https://appcache/librarycache/9999_header.jpg`] = { action: 'error', delay: 5 };
    urlBehaviors[`https://cdn.cloudflare.steamstatic.com/steam/apps/9999/library_hero.jpg`] = { action: 'error', delay: 5 };
    urlBehaviors[`https://cdn.cloudflare.steamstatic.com/steam/apps/9999/header.jpg`] = { action: 'error', delay: 5 };
    urlBehaviors[`missing_local.jpg`] = { action: 'error', delay: 5 };

    console.log('[INFO] Setting background for offline game (expecting fallback to SVG placeholder)...');
    sandbox.setAppBackground(offlineGame);

    // Wait for the chain of errors to resolve (approx 5 URLs * 5ms = 25ms + margins)
    await new Promise(resolve => setTimeout(resolve, 100));

    // The background should fall back to the canvas/SVG placeholder
    // The placeholder is data:image/svg+xml;...
    testAssert(bgFade.style.backgroundImage.includes('data:image/svg+xml'), `Background fell back to data URI: ${bgFade.style.backgroundImage.substring(0, 80)}...`);
    
    // Wait for transition completion
    await new Promise(resolve => setTimeout(resolve, 650));
    testAssert(bg.style.backgroundImage.includes('data:image/svg+xml'), `Main background updated to SVG placeholder: ${bg.style.backgroundImage.substring(0, 80)}...`);

    console.log('\n--------------------------------------------------');
    console.log('Adversarial Test 3: Clock Formatting at Boundary Times');
    console.log('--------------------------------------------------');

    const topClock = getElementById('topClock');
    testAssert(typeof sandbox.initClock === 'function', 'initClock is defined');

    // Run initClock
    sandbox.initClock();

    const checkTimeFormat = (hrs, mins, expected24h, expected12h) => {
        // Set mock date
        currentMockDate = new Date(2026, 6, 10, hrs, mins, 0);
        
        // Trigger clock tick manually or simulate interval (we find interval and run it)
        const clockInterval = sandbox.setInterval ? sandbox.setInterval.toString() : null; 
        // We can just call updateClock if we have access, or dispatch click/refresh
        // Wait, updateClock is a local closure inside initClock. But it runs on interval of 1000ms.
        // We can trigger it by triggering the click event to force an update.
        // Wait, does clicking toggle is24Hour? Yes, clicking toggles the format and calls updateClock().
        // So let's toggle twice to keep the format but force updateClock() to run.
        // Or we can just click it!
    };

    // Since updateClock is a local function inside initClock, we can toggle format via click to force redraw.
    const forceClockUpdate = () => {
        topClock.dispatchEvent('click'); // Toggles format, runs updateClock
        topClock.dispatchEvent('click'); // Toggles back, runs updateClock
    };

    const runClockTest = (hrs, mins, is24, expectedText) => {
        currentMockDate = new Date(2026, 6, 10, hrs, mins, 0);
        localStorageStore['clock-24h'] = is24 ? 'true' : 'false';
        
        // Force the clock's state to match localStorage format and redraw
        // Let's check how initClock behaves. It reads `localStorage.getItem('clock-24h') === 'true'`
        // only on initialization. Click toggles is24Hour inside the closure.
        // Wait, if it only reads on initialization, then we can re-initialize or click to toggle.
        // Let's check how initClock is implemented:
        // is24Hour is a local variable: `let is24Hour = localStorage.getItem('clock-24h') === 'true';`
        // To test different formats without re-initializing, we can just click to toggle.
        // Let's re-run initClock to capture the new localStorage value.
        // Wait, does initClock add multiple click listeners if called multiple times?
        // Yes, `clockEl.addEventListener('click', ...)` will add multiple listeners!
        // To avoid that, we can clear listeners or just simulate the click and check values.
        // Since we are mocking getElementById, we can clear topClock's listeners first!
        topClock.listeners['click'] = [];
        sandbox.initClock();
    };

    // 12-hour format tests
    runClockTest(0, 0, false, '12:00 AM');
    testAssert(topClock.textContent === '12:00 AM', `Midnight (00:00) in 12h is "12:00 AM" (actual: ${topClock.textContent})`);

    runClockTest(0, 5, false, '12:05 AM');
    testAssert(topClock.textContent === '12:05 AM', `00:05 in 12h is "12:05 AM" (actual: ${topClock.textContent})`);

    runClockTest(11, 59, false, '11:59 AM');
    testAssert(topClock.textContent === '11:59 AM', `11:59 in 12h is "11:59 AM" (actual: ${topClock.textContent})`);

    runClockTest(12, 0, false, '12:00 PM');
    testAssert(topClock.textContent === '12:00 PM', `Noon (12:00) in 12h is "12:00 PM" (actual: ${topClock.textContent})`);

    runClockTest(12, 1, false, '12:01 PM');
    testAssert(topClock.textContent === '12:01 PM', `12:01 in 12h is "12:01 PM" (actual: ${topClock.textContent})`);

    runClockTest(13, 0, false, '1:00 PM');
    testAssert(topClock.textContent === '1:00 PM', `13:00 in 12h is "1:00 PM" (actual: ${topClock.textContent})`);

    runClockTest(23, 59, false, '11:59 PM');
    testAssert(topClock.textContent === '11:59 PM', `23:59 in 12h is "11:59 PM" (actual: ${topClock.textContent})`);

    // 24-hour format tests
    runClockTest(0, 0, true, '00:00');
    testAssert(topClock.textContent === '00:00', `Midnight (00:00) in 24h is "00:00" (actual: ${topClock.textContent})`);

    runClockTest(9, 5, true, '09:05');
    testAssert(topClock.textContent === '09:05', `09:05 in 24h is "09:05" (actual: ${topClock.textContent})`);

    runClockTest(13, 15, true, '13:15');
    testAssert(topClock.textContent === '13:15', `13:15 in 24h is "13:15" (actual: ${topClock.textContent})`);

    console.log('\n--------------------------------------------------');
    console.log('Adversarial Test 4: Clock Settings Persistence & Empty Storage');
    console.log('--------------------------------------------------');

    // Test default fallback (when localStorage is empty/null)
    delete localStorageStore['clock-24h'];
    topClock.listeners['click'] = [];
    sandbox.initClock();
    // Default should be 12h format. If current mock date is 13:15, it should show "1:15 PM"
    currentMockDate = new Date(2026, 6, 10, 13, 15, 0);
    // Trigger update (initClock calls updateClock on start)
    topClock.listeners['click'] = [];
    sandbox.initClock();
    testAssert(topClock.textContent === '1:15 PM', `Default format is 12h when localStorage is empty (actual: ${topClock.textContent})`);

    // Click to toggle
    topClock.dispatchEvent('click');
    testAssert(localStorageStore['clock-24h'] === 'true', 'Toggling clock updates localStorage to true');
    testAssert(topClock.textContent === '13:15', 'Toggling clock updates display to 24h format (13:15)');

    console.log('\n--------------------------------------------------');
    console.log('Adversarial Test 5: Malformed and Edge-case Game Objects');
    console.log('--------------------------------------------------');

    bg.style.backgroundImage = '';
    bgFade.style.backgroundImage = '';
    bgFade.style.opacity = '0';
    bg.dataset.bgRequestId = '0';

    // Game object with null/undefined values
    const badGame = { AppId: null, Name: undefined, CoverPath: '' };
    console.log('[INFO] Passing malformed game object...');
    
    // This should not crash, it should fallback to getGameCoverPlaceholder(undefined) which will return data URI
    try {
        sandbox.setAppBackground(badGame);
        testAssert(true, 'setAppBackground did not throw an exception with malformed game object');
        
        await new Promise(resolve => setTimeout(resolve, 50));
        testAssert(bgFade.style.backgroundImage.includes('data:image/svg+xml'), `Fell back to SVG placeholder: ${bgFade.style.backgroundImage.substring(0, 80)}...`);
    } catch (e) {
        testAssert(false, `setAppBackground threw an exception: ${e.message}`);
    }

    console.log('\n==================================================');
    if (failedTests === 0) {
        console.log('SUCCESS: All adversarial and stress tests PASSED.');
        process.exit(0);
    } else {
        console.error(`FAILURE: ${failedTests} test(s) FAILED.`);
        process.exit(1);
    }
}

runAdversarialTests();
