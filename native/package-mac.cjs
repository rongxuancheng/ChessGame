// Assemble an unsigned macOS app from the official Electron distribution.
// Use electron-builder on macOS for signed distribution builds.
const fs = require('node:fs');
const path = require('node:path');
const { pipeline } = require('node:stream/promises');
const yauzl = require('yauzl');
const yazl = require('yazl');
const plist = require('plist');
const arch = process.argv[2];
if (!['arm64', 'x64'].includes(arch)) throw Error('Expected arm64 or x64');
const readZip = file => new Promise((resolve, reject) => yauzl.fromBuffer(fs.readFileSync(file), { lazyEntries: true }, (e,z) => e ? reject(e) : resolve(z)));
const streamOf = (zip, entry) => new Promise((resolve, reject) => zip.openReadStream(entry, (e,s) => e ? reject(e) : resolve(s)));
async function bufferOf(stream) { const parts = []; for await (const p of stream) parts.push(p); return Buffer.concat(parts); }
async function main() {
  const { downloadArtifact } = await import('@electron/get');
  const version = require('electron/package.json').version;
  console.log(`Downloading Electron ${version} for macOS ${arch}`);
  const file = await downloadArtifact({ version, artifactName: 'electron', platform: 'darwin', arch });
  const input = await readZip(file), output = new yazl.ZipFile();
  const dest = path.join(__dirname, '..', 'downloads', `ChessGame-macOS-${arch}-unsigned.zip`);
  const done = pipeline(output.outputStream, fs.createWriteStream(dest));
  await new Promise((resolve, reject) => {
    input.on('error', reject); input.on('end', resolve);
    input.on('entry', async entry => {
      try {
        let name = entry.fileName.replace(/^Electron\.app\//, 'Chess Studio.app/');
        if (name.startsWith('Chess Studio.app/Contents/_CodeSignature/') || name === 'Chess Studio.app/Contents/Resources/default_app.asar') { input.readEntry(); return; }
        const mode = entry.externalFileAttributes >>> 16;
        if (name.endsWith('/')) output.addEmptyDirectory(name);
        else if (name === 'Chess Studio.app/Contents/Info.plist') {
          const info = plist.parse((await bufferOf(await streamOf(input, entry))).toString());
          Object.assign(info, { CFBundleName: 'Chess Studio', CFBundleDisplayName: 'Chess Studio', CFBundleIdentifier: 'com.chessstudio.game', CFBundleShortVersionString: '1.2.0', CFBundleVersion: '1.2.0' });
          output.addBuffer(Buffer.from(plist.build(info)), name, { mode: mode || 0o100644 });
        } else {
          const stream = await streamOf(input, entry);
          output.addReadStream(stream, name, { mode: mode || 0o100644, size: entry.uncompressedSize });
          await new Promise((resolve, reject) => { stream.on('end', resolve); stream.on('error', reject); });
        }
        input.readEntry();
      } catch (e) { reject(e); }
    });
    input.readEntry();
  });
  const base = 'Chess Studio.app/Contents/Resources/app/';
  output.addFile(path.join(__dirname, 'desktop.cjs'), base + 'desktop.cjs');
  output.addBuffer(Buffer.from(JSON.stringify({ name: 'chess-studio', version: '1.2.0', main: 'desktop.cjs' })), base + 'package.json');
  function add(dir, prefix) {
    for (const item of fs.readdirSync(dir, { withFileTypes: true })) {
      const full = path.join(dir, item.name), name = prefix + item.name;
      if (item.isDirectory()) add(full, name + '/'); else output.addFile(full, name);
    }
  }
  add(path.join(__dirname, 'www'), base + 'www/');
  output.end(); await done;
  console.log(dest);
}
main().catch(e => { console.error(e); process.exitCode = 1; });
