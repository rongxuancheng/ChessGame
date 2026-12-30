import { defineConfig } from 'vite';
import { deflateSync } from 'node:zlib';
import { readdir, writeFile } from 'node:fs/promises';
import { resolve, relative, join } from 'node:path';
import { createHash } from 'node:crypto';

// Small geometric knight mark, rendered at build time for home screen icons.
function icon(size) {
  const polygon = [[.30,.72],[.34,.62],[.46,.50],[.35,.52],[.26,.45],[.39,.32],[.44,.22],[.51,.29],[.63,.32],[.70,.43],[.69,.57],[.64,.69],[.72,.72],[.72,.77],[.28,.77]];
  function inside(x,y) {
    let yes = false;
    for (let i=0,j=polygon.length-1;i<polygon.length;j=i++) {
      const [a,b]=polygon[i], [c,d]=polygon[j];
      if ((b>y)!==(d>y) && x<(c-a)*(y-b)/(d-b)+a) yes=!yes;
    }
    return yes && (x-.445)**2+(y-.365)**2 > .014**2;
  }
  const raw=Buffer.alloc((size*4+1)*size);
  for (let y=0;y<size;y++) for (let x=0;x<size;x++) {
    const k=y*(size*4+1)+1+x*4, knight=inside(x/size,y/size), t=(x+y)/(2*size);
    raw[k]=knight?239:Math.round(32-15*t); raw[k+1]=knight?206:Math.round(52-22*t);
    raw[k+2]=knight?136:Math.round(59-25*t); raw[k+3]=255;
  }
  function chunk(type,data) {
    const name=Buffer.from(type), body=Buffer.concat([name,data]); let crc=0xffffffff;
    for (const b of body) { crc^=b; for(let j=0;j<8;j++) crc=(crc>>>1)^((crc&1)?0xedb88320:0); }
    const len=Buffer.alloc(4), end=Buffer.alloc(4); len.writeUInt32BE(data.length); end.writeUInt32BE((crc^0xffffffff)>>>0);
    return Buffer.concat([len,body,end]);
  }
  const header=Buffer.alloc(13); header.writeUInt32BE(size,0); header.writeUInt32BE(size,4); header[8]=8; header[9]=6;
  return Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]),chunk('IHDR',header),chunk('IDAT',deflateSync(raw)),chunk('IEND',Buffer.alloc(0))]);
}
async function files(dir) {
  const entries=await readdir(dir,{withFileTypes:true});
  return (await Promise.all(entries.map(e=>e.isDirectory()?files(join(dir,e.name)):[join(dir,e.name)]))).flat();
}
export default defineConfig({
  build: { outDir: '../web', emptyOutDir: true },
  plugins: [{ name:'studio-offline', apply:'build',
    generateBundle() {
      for (const size of [192,512]) this.emitFile({type:'asset',fileName:`icon-${size}.png`,source:icon(size)});
    },
    async closeBundle() {
      const dir=resolve('../web'), paths=(await files(dir)).filter(p=>!p.endsWith('sw.js')).map(p=>'/'+relative(dir,p).replaceAll('\\','/'));
      const version=createHash('sha256').update(paths.join('|')).digest('hex').slice(0,12);
      const source=`const CACHE=${JSON.stringify('studio-'+version)}, FILES=${JSON.stringify(['/',...paths])};
self.addEventListener('install',e=>e.waitUntil(caches.open(CACHE).then(c=>c.addAll(FILES)).then(()=>self.skipWaiting())));
self.addEventListener('activate',e=>e.waitUntil(caches.keys().then(keys=>Promise.all(keys.filter(k=>k.startsWith('studio-')&&k!==CACHE).map(k=>caches.delete(k)))).then(()=>self.clients.claim())));
self.addEventListener('fetch',e=>{const u=new URL(e.request.url);if(e.request.method!=='GET'||u.origin!==self.location.origin||u.pathname==='/ws')return;
if(e.request.mode==='navigate'){e.respondWith(fetch(e.request).catch(()=>caches.match('/index.html')));return;}
e.respondWith(caches.match(e.request).then(r=>r||fetch(e.request)));});`;
      await writeFile(join(dir,'sw.js'),source);
    }
  }]
});
