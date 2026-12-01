const http = require('node:http');
const https = require('node:https');
const fs = require('node:fs');
const path = require('node:path');

const files = {'/': 'index.html', '/app.js': 'app.js', '/style.css': 'style.css'};
http.createServer((req, res) => {
  if (req.method !== 'GET') { res.writeHead(405).end(); return; }
  if (req.url === '/catalogue') {
    const request = https.get('https://stream.net-fm.ru/api/nowplaying', {timeout: 8000, headers: {Accept: 'application/json'}}, upstream => {
      if (upstream.statusCode !== 200) { upstream.resume(); res.writeHead(502).end('Catalogue unavailable'); return; }
      let size = 0; const chunks = [];
      upstream.on('data', chunk => { size += chunk.length; if (size > 262144) upstream.destroy(); else chunks.push(chunk); });
      upstream.on('end', () => { if (!res.headersSent) { res.writeHead(200, {'Content-Type': 'application/json', 'Cache-Control': 'no-store'}); res.end(Buffer.concat(chunks)); } });
      upstream.on('error', () => { if (!res.headersSent) res.writeHead(502).end('Catalogue interrupted'); });
    });
    request.on('timeout', () => request.destroy());
    request.on('error', () => { if (!res.headersSent) res.writeHead(502).end('Catalogue unavailable'); });
    return;
  }
  const file = files[req.url];
  if (!file) { res.writeHead(404).end(); return; }
  const type = file.endsWith('.html') ? 'text/html' : file.endsWith('.js') ? 'text/javascript' : 'text/css';
  res.writeHead(200, {'Content-Type': `${type}; charset=utf-8`, 'Cache-Control': 'no-store', 'Content-Security-Policy': "default-src 'self'; media-src https://stream.net-fm.ru; connect-src 'self'; object-src 'none'; base-uri 'none'", 'X-Content-Type-Options': 'nosniff'});
  fs.createReadStream(path.join(__dirname, file)).pipe(res);
}).listen(17841, '127.0.0.1', () => console.log('NET FM: http://127.0.0.1:17841'));
