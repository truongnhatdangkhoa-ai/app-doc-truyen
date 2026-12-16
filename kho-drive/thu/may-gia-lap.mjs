// Máy chủ giả lập Google Apps Script để thử Code.gs trên máy, không cần tài khoản Google.
// Chạy: node kho-drive/thu/may-gia-lap.mjs [cổng]  -> in ra MA_DOC, MA_QUAN_LY.
// Drive được giả lập trong bộ nhớ. Chỉ dùng để thử, không dùng thật.
import http from 'node:http';
import vm from 'node:vm';
import fs from 'node:fs';
import crypto from 'node:crypto';
import path from 'node:path';

const here = path.dirname(new URL(import.meta.url).pathname);
const code = fs.readFileSync(path.join(here, '../apps-script/Code.gs'), 'utf8');
const port = Number(process.argv[2] || 8787);

let nid = 1;
const nodes = new Map(); // id -> {folder, name, parent, bytes, trashed, mime}
function mkFile(parent, name, bytes, mime) {
  const id = 'f' + (nid++);
  nodes.set(id, { id, folder: false, name, parent, bytes: Buffer.from(bytes), trashed: false, mime });
  return wrapFile(id);
}
function mkFolder(parent, name) {
  const id = 'd' + (nid++);
  nodes.set(id, { id, folder: true, name, parent, trashed: false });
  return wrapFolder(id);
}
function iter(arr) { let i = 0; return { hasNext: () => i < arr.length, next: () => arr[i++] }; }
function wrapFile(id) {
  const n = nodes.get(id);
  return {
    getId: () => id, getName: () => n.name, getSize: () => n.bytes.length,
    isTrashed: () => n.trashed || isTrashedUp(n.parent), setTrashed: (v) => { n.trashed = v; },
    setContent: (t) => { n.bytes = Buffer.from(t, 'utf8'); },
    getBlob: () => ({ getBytes: () => Array.from(n.bytes).map(b => b > 127 ? b - 256 : b), getDataAsString: () => n.bytes.toString('utf8') }),
  };
}
function isTrashedUp(pid) { while (pid) { const p = nodes.get(pid); if (!p) return false; if (p.trashed) return true; pid = p.parent; } return false; }
function wrapFolder(id) {
  const n = nodes.get(id);
  return {
    getId: () => id, getName: () => n.name,
    isTrashed: () => n.trashed || isTrashedUp(n.parent), setTrashed: (v) => { n.trashed = v; },
    createFolder: (name) => mkFolder(id, name),
    createFile: (a, b, c) => typeof a === 'string' ? mkFile(id, a, Buffer.from(b, 'utf8'), c) : mkFile(id, a.name, a.bytes, a.mime),
    getFilesByName: (name) => iter([...nodes.values()].filter(x => !x.folder && x.parent === id && x.name === name).map(x => wrapFile(x.id))),
  };
}
const props = new Map();
const sandbox = {
  DriveApp: {
    createFolder: (name) => mkFolder(null, name),
    getFolderById: (id) => { const n = nodes.get(id); if (!n || !n.folder) throw new Error('no folder'); return wrapFolder(id); },
    getFileById: (id) => { const n = nodes.get(id); if (!n || n.folder) throw new Error('no file'); return wrapFile(id); },
  },
  PropertiesService: { getScriptProperties: () => ({ getProperty: (k) => props.has(k) ? props.get(k) : null, setProperty: (k, v) => props.set(k, String(v)) }) },
  LockService: { getScriptLock: () => ({ waitLock() {}, releaseLock() {} }) },
  Utilities: {
    getUuid: () => crypto.randomUUID(),
    base64Encode: (bytes) => Buffer.from(bytes.map(b => b & 255)).toString('base64'),
    base64Decode: (s) => Array.from(Buffer.from(s, 'base64')),
    newBlob: (bytes, mime, name) => ({ bytes: Buffer.from(bytes.map(b => b & 255)), mime, name }),
  },
  ContentService: {
    MimeType: { JSON: 'application/json' },
    createTextOutput: (t) => ({ text: t, setMimeType() { return this; } }),
  },
  Logger: { log: (m) => console.log('[nhật ký]', m) },
  console, Date, JSON, Math, String, Number, Array, Error, Buffer,
};
vm.createContext(sandbox);
vm.runInContext(code, sandbox, { filename: 'Code.gs' });
vm.runInContext('caiDat()', sandbox);

const server = http.createServer((req, res) => {
  const u = new URL(req.url, 'http://x');
  const cors = { 'Access-Control-Allow-Origin': '*', 'Content-Type': 'application/json' };
  if (req.method === 'OPTIONS') { res.writeHead(204, cors); return res.end(); }
  // giống Apps Script: /exec trả 302 sang trang kết quả
  if (u.pathname === '/echo') { const t = results.get(u.searchParams.get('t')); results.delete(u.searchParams.get('t')); res.writeHead(t ? 200 : 404, cors); return res.end(t || '{}'); }
  const chunks = [];
  req.on('data', c => chunks.push(c));
  req.on('end', () => {
    let out;
    if (req.method === 'GET') out = sandbox.doGet({ parameter: Object.fromEntries(u.searchParams) });
    else out = sandbox.doPost({ postData: { contents: Buffer.concat(chunks).toString('utf8') } });
    const t = crypto.randomUUID();
    results.set(t, out.text);
    res.writeHead(302, { Location: '/echo?t=' + t, 'Access-Control-Allow-Origin': '*' });
    res.end();
  });
});
const results = new Map();
server.listen(port, () => {
  console.log('Máy giả lập chạy ở http://127.0.0.1:' + port + '/exec');
  console.log('MA_DOC=' + props.get('MA_DOC'));
  console.log('MA_QUAN_LY=' + props.get('MA_QUAN_LY'));
});
