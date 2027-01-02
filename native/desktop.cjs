const { app, BrowserWindow } = require('electron');
const http = require('node:http');
const fs = require('node:fs');
const path = require('node:path');
const root = path.join(__dirname, 'www');
const types = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.png': 'image/png', '.webmanifest': 'application/manifest+json' };
let server;
async function openWindow() {
  if (!server) {
    server = http.createServer((req, res) => {
      let name;
      try { name = decodeURIComponent(new URL(req.url, 'http://localhost').pathname); }
      catch { res.writeHead(400).end(); return; }
      const file = path.resolve(root, '.' + (name === '/' ? '/index.html' : name));
      if (!file.startsWith(root + path.sep)) { res.writeHead(404).end(); return; }
      fs.readFile(file, (err, data) => {
        if (err) { res.writeHead(404).end(); return; }
        res.writeHead(200, { 'Content-Type': types[path.extname(file)] || 'application/octet-stream' }); res.end(data);
      });
    });
    await new Promise(resolve => server.listen(0, '127.0.0.1', resolve));
  }
  const win = new BrowserWindow({ width: 1200, height: 850, minWidth: 360, minHeight: 550, webPreferences: { contextIsolation: true, nodeIntegration: false } });
  await win.loadURL(`http://127.0.0.1:${server.address().port}/`);
}
app.whenReady().then(openWindow);
app.on('activate', () => { if (!BrowserWindow.getAllWindows().length) openWindow(); });
app.on('window-all-closed', () => { if (process.platform !== 'darwin') app.quit(); });
app.on('before-quit', () => server?.close());
