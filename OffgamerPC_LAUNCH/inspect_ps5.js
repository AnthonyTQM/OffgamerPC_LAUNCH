const fs = require('fs');
const path = require('path');

const cssPath = path.join(__dirname, 'wwwroot', 'style.css');
if (!fs.existsSync(cssPath)) {
    console.error("style.css not found!");
    process.exit(1);
}

const content = fs.readFileSync(cssPath, 'utf8');

// Find all selectors starting with or containing [data-theme="ps5"]
// We can scan line by line or parse selectors
const lines = content.split('\n');
console.log("Total lines:", lines.length);

const ps5Lines = [];
lines.forEach((line, idx) => {
    if (line.includes('[data-theme="ps5"]')) {
        ps5Lines.push({ lineNum: idx + 1, content: line.trim() });
    }
});

console.log(`Found ${ps5Lines.length} lines containing [data-theme="ps5"]:`);
ps5Lines.forEach(item => {
    console.log(`${item.lineNum}: ${item.content}`);
});
