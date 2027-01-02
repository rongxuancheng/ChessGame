const fs = require('node:fs');
const path = require('node:path');
const dest = path.join(__dirname, 'www');
fs.rmSync(dest, { recursive: true, force: true });
fs.cpSync(path.join(__dirname, '..', 'web'), dest, { recursive: true });
// Native shells bundle their assets and do not need a service worker.
fs.rmSync(path.join(dest, 'sw.js'), { force: true });
const index = path.join(dest, 'index.html');
fs.writeFileSync(index, fs.readFileSync(index, 'utf8').replace('<head>', '<head><script>window.CHESS_NATIVE=true;</script>'));
