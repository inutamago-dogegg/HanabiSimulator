// 試作ページと比較資料を手元で見るための簡易サーバー(音は扱わない)
import http from 'node:http'; import fs from 'node:fs'; import path from 'node:path';
const root = process.cwd(), port = Number(process.argv[2] || 8791);
const types = { '.html':'text/html; charset=utf-8', '.js':'text/javascript', '.mjs':'text/javascript', '.css':'text/css', '.png':'image/png', '.jpg':'image/jpeg', '.json':'application/json', '.wasm':'application/wasm' };
http.createServer((req, res) => {
  const url = decodeURIComponent(req.url.split('?')[0]);
  const file = path.join(root, url);
  if (!file.startsWith(root)) { res.writeHead(403).end(); return; }
  if (req.method === 'POST' && /^\/(docs\/ui\/art|Assets\/Hanabi\/Art)\//.test(url) && url.endsWith('.png')) {
    const parts = []; req.on('data', d => parts.push(d)); req.on('end', () => { fs.writeFileSync(file, Buffer.concat(parts)); res.end('ok'); }); return;
  }
  fs.readFile(file, (e, d) => e ? res.writeHead(404).end('not found') : res.writeHead(200, { 'content-type': types[path.extname(file)] || 'application/octet-stream', 'cache-control': 'no-store' }).end(d));
}).listen(port, '127.0.0.1', () => console.log('http://localhost:' + port));
