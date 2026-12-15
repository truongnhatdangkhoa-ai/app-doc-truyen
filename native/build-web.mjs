// Gom các file của trang vào thư mục www/ để Capacitor đóng vào app Android.
// Biến môi trường: WEB_VERSION (vd 1.0.12), UPDATE_SOURCES (các link update.json cách nhau dấu phẩy).
import fs from 'node:fs';
import path from 'node:path';

const root = path.resolve(path.dirname(new URL(import.meta.url).pathname), '..');
const out = path.join(root, 'www');
const native = Number(fs.readFileSync(path.join(root, 'native/NATIVE_VERSION'), 'utf8').trim());
const web = process.env.WEB_VERSION || '1.0.0';
const owner = 'truongnhatdangkhoa-ai';
const sources = (process.env.UPDATE_SOURCES || [
  `https://raw.githubusercontent.com/${owner}/app-doc-truyen-releases/main/update.json`,
  `https://raw.githubusercontent.com/${owner}/app-doc-truyen/ban-moi/update.json`,
].join(',')).split(',').map(s => s.trim()).filter(Boolean);
const build = { web, native, sources, repo: `${owner}/app-doc-truyen`, branch: 'ban-moi' };

fs.rmSync(out, { recursive: true, force: true });
fs.mkdirSync(out, { recursive: true });
for (const dir of ['ort', 'piper', 'pdfjs']) fs.cpSync(path.join(root, dir), path.join(out, dir), { recursive: true });
fs.copyFileSync(path.join(root, 'index.html'), path.join(out, 'app.html'));
fs.copyFileSync(path.join(root, 'native/native.js'), path.join(out, 'native.js'));
const shell = fs.readFileSync(path.join(root, 'native/shell.html'), 'utf8').replace('__BUILD__', JSON.stringify(build));
fs.writeFileSync(path.join(out, 'index.html'), shell);
fs.writeFileSync(path.join(out, 'version.json'), JSON.stringify(build, null, 2));
console.log('www/ xong:', JSON.stringify(build));
