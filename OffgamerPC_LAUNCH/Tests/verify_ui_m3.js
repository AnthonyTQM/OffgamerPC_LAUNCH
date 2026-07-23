const fs = require('fs');
const path = require('path');
const assert = require('assert');
const vm = require('vm');

console.log('=== Starting UI Verification Script (Milestone 3) ===');

// --- 1. SET UP THE MOCK DOM ENVIRONMENT ---
const elements = {};
const eventListeners = {};

function createMockElement(id, tagName = 'div') {
    const el = {
        id,
        tagName: tagName.toUpperCase(),
        style: {},
        classList: {
            classes: new Set(),
            add(cls) { this.classes.add(cls); },
            remove(cls) { this.classes.delete(cls); },
            toggle(cls, force) {
                if (force !== undefined) {
                    if (force) this.classes.add(cls);
                    else this.classes.delete(cls);
                } else {
                    if (this.classes.has(cls)) this.classes.delete(cls);
                    else this.classes.add(cls);
                }
            },
            contains(cls) { return this.classes.has(cls); }
        },
        dataset: {},
        children: [],
        listeners: {},
        addEventListener(event, callback) {
            if (!this.listeners[event]) this.listeners[event] = [];
            this.listeners[event].push(callback);
        },
        dispatchEvent(event) {
            const list = this.listeners[event];
            if (list) {
                list.forEach(cb => cb());
            }
        },
        appendChild(child) {
            this.children.push(child);
        },
        removeChild(child) {
            const idx = this.children.indexOf(child);
            if (idx !== -1) this.children.splice(idx, 1);
        },
        get firstChild() {
            return this.children[0] || null;
        },
        append(...nodes) {
            nodes.forEach(n => this.appendChild(n));
        },
        setAttribute(name, value) {
            this[name] = value;
        },
        getAttribute(name) {
            return this[name];
        },
        value: '',
        textContent: '',
        innerHTML: ''
    };
    elements[id] = el;
    return el;
}

const docElement = createMockElement('html', 'html');

const mockDocument = {
    documentElement: docElement,
    getElementById(id) {
        if (!elements[id]) {
            createMockElement(id);
        }
        return elements[id];
    },
    querySelectorAll(selector) {
        if (selector === '#gamesGrid .game-card') {
            return [];
        }
        if (selector === '.game-menu') {
            return [];
        }
        return [];
    },
    addEventListener(event, cb) {
        if (!eventListeners[event]) eventListeners[event] = [];
        eventListeners[event].push(cb);
    },
    createElement(tag) {
        return createMockElement('temp_' + Math.random(), tag);
    }
};

const mockLocalStorage = {
    store: {},
    getItem(key) {
        return this.store[key] || null;
    },
    setItem(key, value) {
        this.store[key] = String(value);
    }
};

const webviewListeners = [];
const postMessages = [];

const mockWindow = {
    addEventListener(event, cb) {
        if (!eventListeners[event]) eventListeners[event] = [];
        eventListeners[event].push(cb);
    },
    chrome: {
        webview: {
            addEventListener(event, cb) {
                if (event === 'message') {
                    webviewListeners.push(cb);
                }
            },
            postMessage(msg) {
                postMessages.push(msg);
            }
        }
    }
};

// Set up globals
global.window = mockWindow;
global.document = mockDocument;
global.localStorage = mockLocalStorage;

const pendingImages = [];
global.Image = class MockImage {
    constructor() {
        this.src = '';
        this._onload = null;
        this._onerror = null;
        pendingImages.push(this);
    }
    
    set onload(cb) {
        this._onload = cb;
    }
    get onload() {
        return this._onload;
    }
    
    set onerror(cb) {
        this._onerror = cb;
    }
    get onerror() {
        return this._onerror;
    }
    
    triggerLoad() {
        if (this._onload) this._onload();
    }
    
    triggerError() {
        if (this._onerror) this._onerror();
    }
};

const intervals = [];
global.setInterval = (cb, delay) => {
    intervals.push({ cb, delay });
    return intervals.length - 1;
};

// --- 2. LOAD AND EVALUATE FRONTEND SCRIPT ---
const scriptPath = path.join(__dirname, '..', 'wwwroot', 'script.js');
const scriptContent = fs.readFileSync(scriptPath, 'utf8');

// Run the script content in the current global context
vm.runInThisContext(scriptContent, { filename: 'script.js' });

console.log('Frontend script loaded and evaluated successfully.');

// Trigger DOMContentLoaded so initialization occurs
if (eventListeners['DOMContentLoaded']) {
    eventListeners['DOMContentLoaded'].forEach(cb => cb());
}

// --- 3. TEST CASES ---

/**
 * Test 1: Dynamic background loading and transition cross-fade.
 * Verify that rapid changes (simulating hover) are correctly handled,
 * obsolete image onload callbacks are ignored, and cross-fade occurs correctly.
 */
function testDynamicBackground() {
    console.log('\n--- Running Test 1: Dynamic Background & Cross-fade ---');
    
    const bg = mockDocument.getElementById('appBackground');
    const bgFade = mockDocument.getElementById('appBackgroundFade');
    
    // Clear styles
    bg.style.backgroundImage = '';
    bgFade.style.backgroundImage = '';
    bgFade.style.opacity = '0';
    bg.dataset.bgRequestId = '0';
    
    const game1 = { AppId: '100', Name: 'Game One', CoverPath: 'path1.jpg' };
    const game2 = { AppId: '200', Name: 'Game Two', CoverPath: 'path2.jpg' };
    
    // Clear pending images array
    pendingImages.length = 0;
    
    // Simulate hover on game1
    console.log('Hovering over Game 1...');
    setAppBackground(game1);
    const game1ImagesCount = pendingImages.length;
    console.log(` -> Game 1 triggered ${game1ImagesCount} image loads.`);
    
    // Immediately simulate hover on game2 (before game1 images resolve)
    console.log('Immediately hovering over Game 2...');
    setAppBackground(game2);
    const totalImagesCount = pendingImages.length;
    console.log(` -> Game 2 triggered, total pending images: ${totalImagesCount}`);
    
    // Verify request ID has incremented
    assert.strictEqual(String(bg.dataset.bgRequestId), '2', 'Request ID should be incremented to 2');
    
    // Resolve Game 1's first image loader callback
    console.log('Resolving Game 1\'s image loader (obsolete request)...');
    pendingImages[0].triggerLoad();
    
    // Verify Game 1's image load was ignored
    assert.strictEqual(bg.style.backgroundImage, '', 'Game 1 image should be ignored (not applied to appBackground)');
    assert.strictEqual(bgFade.style.backgroundImage, '', 'Game 1 image should be ignored (not applied to appBackgroundFade)');
    
    // Resolve Game 2's first image loader callback (index game1ImagesCount onwards)
    console.log('Resolving Game 2\'s image loader...');
    pendingImages[game1ImagesCount].triggerLoad();
    
    // Verify Game 2's image is applied to the fade container and opacity becomes 1
    const expectedUrl = `url('https://appcache/librarycache/200_library_hero.jpg')`;
    assert.strictEqual(bgFade.style.backgroundImage, expectedUrl, 'Game 2 image should be applied to appBackgroundFade');
    assert.strictEqual(bgFade.style.opacity, '1', 'Fade container opacity should be 1');
    
    // Wait for the transition timer (600ms) to complete
    console.log('Simulating transition timeout of 600ms...');
    // We need to trigger the setTimeout callback. Let's find the active timers in node's event loop or just mock setTimeout.
    // Wait, let's see how setTimeout was mocked. Since we didn't mock setTimeout, it uses global setTimeout,
    // so we can use an actual async function with a delay.
}

async function runAsyncTests() {
    try {
        testDynamicBackground();
        
        // Wait 650ms for transition timeout
        await new Promise(resolve => setTimeout(resolve, 650));
        
        const bg = mockDocument.getElementById('appBackground');
        const bgFade = mockDocument.getElementById('appBackgroundFade');
        const expectedUrl = `url('https://appcache/librarycache/200_library_hero.jpg')`;
        
        // Verify background is copied to main container and fade opacity goes back to 0
        assert.strictEqual(bg.style.backgroundImage, expectedUrl, 'Background should be copied to appBackground');
        assert.strictEqual(bgFade.style.opacity, '0', 'Fade opacity should return to 0');
        console.log(' -> Test 1 PASSED: Obsolete requests aborted, latest applied, cross-fade successfully completed.');
        
        // Test 2: Clock Updates
        testClock();
        
        // Test 3: Subview Styles and CSS check
        testStylesAndThemes();
        
        console.log('\n=== All Verification Tests Passed Successfully! ===');
        process.exit(0);
    } catch (err) {
        console.error('\n!!! Verification Test Failed !!!');
        console.error(err);
        process.exit(1);
    }
}

/**
 * Test 2: Clock update frequency, event handler, format toggle, and localStorage.
 */
function testClock() {
    console.log('\n--- Running Test 2: Clock Updates & 12h/24h Format Toggle ---');
    
    const clockEl = mockDocument.getElementById('topClock');
    assert.ok(clockEl, 'topClock element should exist');
    
    // We registered a click handler on clockEl during initClock()
    // Let's verify initial state: clock-24h in localStorage
    const initial24h = localStorage.getItem('clock-24h') === 'true';
    console.log(`Initial 24h state: ${initial24h}`);
    
    // Trigger click to toggle
    console.log('Clicking topClock to toggle format...');
    clockEl.dispatchEvent('click');
    const toggledState1 = localStorage.getItem('clock-24h') === 'true';
    assert.strictEqual(toggledState1, !initial24h, `State in localStorage should be toggled to ${!initial24h}`);
    
    // Trigger click again to toggle back
    console.log('Clicking topClock again to toggle format back...');
    clockEl.dispatchEvent('click');
    const toggledState2 = localStorage.getItem('clock-24h') === 'true';
    assert.strictEqual(toggledState2, initial24h, `State in localStorage should toggle back to ${initial24h}`);
    
    // Verify interval registration
    assert.ok(intervals.length > 0, 'An interval for clock updates should be registered');
    const clockInterval = intervals.find(inv => inv.delay === 1000);
    assert.ok(clockInterval, 'Interval with 1000ms delay should be registered');
    
    // Simulate interval firing
    console.log('Simulating clock interval tick...');
    clockInterval.cb();
    assert.ok(clockEl.textContent.trim().length > 0, 'Clock display text should not be empty');
    console.log(` -> Clock text content: "${clockEl.textContent}"`);
    console.log(' -> Test 2 PASSED: Click handler toggles format, saves to localStorage, and updates every second.');
}

/**
 * Test 3: Subview styling application and theme verification.
 */
function testStylesAndThemes() {
    console.log('\n--- Running Test 3: Subview Styling & Theme Verification ---');
    
    // Check js theme setting logic
    setTheme('ps5');
    assert.strictEqual(docElement.getAttribute('data-theme'), 'ps5', 'Document theme should be set to "ps5"');
    assert.strictEqual(localStorage.getItem('app-theme'), 'ps5', 'Saved theme in localStorage should be "ps5"');
    
    // Read and verify CSS styles under [data-theme="ps5"]
    const cssPath = path.join(__dirname, '..', 'wwwroot', 'style.css');
    const cssContent = fs.readFileSync(cssPath, 'utf8');
    
    // Verify style selectors exist in CSS file
    const requiredPatterns = [
        /\[data-theme="ps5"\]\s+\.account-card/,
        /\[data-theme="ps5"\]\s+\.settings-card/,
        /\[data-theme="ps5"\]\s+\.solutions-tab-btn/,
        /\[data-theme="ps5"\]\s+\.main-content::-webkit-scrollbar/,
        /font-family:\s*'Inter',\s*sans-serif\s*!important;/
    ];
    
    requiredPatterns.forEach(pattern => {
        assert.ok(pattern.test(cssContent), `CSS should contain rule matching pattern: ${pattern}`);
    });
    
    console.log(' -> CSS verification passed. PS5 specific styles are defined for accounts grid, settings cards, solutions tab buttons, scrollbar, and typography.');
    console.log(' -> Test 3 PASSED: JS theme switches to ps5, CSS defines correct styling rules.');
}

// Run tests
runAsyncTests();
