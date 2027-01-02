// Package an electron-builder linux-unpacked directory on Windows with Unix modes.
const fs = require('node:fs');
const fsp = require('node:fs/promises');
const path = require('node:path');
const { Readable } = require('node:stream');
const { pipeline } = require('node:stream/promises');
const { createGzip } = require('node:zlib');
const source = path.resolve(process.argv[2]);
const output = path.resolve(process.argv[3]);
function header(name, size, directory, executable) {
  const h = Buffer.alloc(512);
  let prefix = '';
  if (Buffer.byteLength(name) > 100) {
    const split = name.lastIndexOf('/');
    prefix = name.slice(0, split); name = name.slice(split + 1);
    if (Buffer.byteLength(prefix) > 155 || Buffer.byteLength(name) > 100) throw Error('Tar path too long');
  }
  h.write(name, 0, 100);
  const oct = (n, offset, length) => h.write(n.toString(8).padStart(length - 1, '0') + '\0', offset, length);
  oct(directory || executable ? 0o755 : 0o644, 100, 8);
  oct(0, 108, 8); oct(0, 116, 8); oct(size, 124, 12); oct(Math.floor(Date.now()/1000), 136, 12);
  h.fill(32, 148, 156); h[156] = directory ? 53 : 48;
  h.write('ustar\0', 257); h.write('00', 263); h.write(prefix, 345, 155);
  const sum = h.reduce((a,b) => a+b, 0);
  h.write(sum.toString(8).padStart(6,'0') + '\0 ', 148, 8); return h;
}
async function* entries(dir, relative = 'ChessStudio') {
  for (const item of await fsp.readdir(dir, { withFileTypes: true })) {
    const full = path.join(dir, item.name), name = relative + '/' + item.name;
    if (item.isDirectory()) { yield header(name + '/', 0, true, false); yield* entries(full, name); }
    else if (item.isFile()) {
      const stat = await fsp.stat(full);
      const executable = ['chess-studio-native', 'chrome-sandbox', 'chrome_crashpad_handler'].includes(item.name);
      yield header(name, stat.size, false, executable);
      for await (const chunk of fs.createReadStream(full)) yield chunk;
      if (stat.size % 512) yield Buffer.alloc(512 - stat.size % 512);
    }
  }
}
async function* archive() { yield* entries(source); yield Buffer.alloc(1024); }
pipeline(Readable.from(archive()), createGzip(), fs.createWriteStream(output)).catch(e => { console.error(e); process.exitCode = 1; });
