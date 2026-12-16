/**
 * Kho truyện trên Google Drive cho app Đọc truyện.
 *
 * Script này chạy trên tài khoản Google của bạn và làm "người gác cửa" cho một
 * thư mục Drive riêng tư:
 *   - Điện thoại dùng MÃ ĐỌC để xem danh sách và tải truyện, giọng đọc.
 *   - App máy tính dùng MÃ QUẢN LÝ để đẩy file lên, xoá file và đổi mã đọc.
 * Thư mục không chia sẻ với ai. Ai không có mã thì không xem được gì.
 *
 * Cài đặt (làm một lần): xem kho-drive/HUONG-DAN.md trong kho mã.
 *   1. Chạy hàm caiDat() trong trình soạn thảo, rồi mở Nhật ký thực thi để xem 2 mã.
 *   2. Triển khai > Triển khai mới > Ứng dụng web, Thực thi với tư cách: Tôi,
 *      Ai có quyền truy cập: Bất kỳ ai.
 *
 * Các hàm chạy tay trong trình soạn thảo:
 *   caiDat()      tạo thư mục kho và 2 mã (chạy lại không làm mất gì)
 *   xemMa()       ghi 2 mã hiện tại ra nhật ký
 *   doiMaDoc()    tạo mã đọc mới (mã cũ trên điện thoại hết dùng được)
 *   doiMaQuanLy() tạo mã quản lý mới (nhập lại vào app máy tính)
 */

var PHIEN_BAN = 1;
var TEN_THU_MUC = 'Kho truyện (app Đọc truyện)';
var TEN_DANH_SACH = 'kho.json';
var PHAN_TOI_DA = 12 * 1024 * 1024; // mỗi phần tối đa 12 MB (app máy tính gửi 4 MB)

/* ---------- các hàm chạy tay ---------- */

function caiDat() {
  var p = PropertiesService.getScriptProperties();
  var folder = layThuMuc_(false);
  if (!folder) {
    folder = DriveApp.createFolder(TEN_THU_MUC);
    p.setProperty('THU_MUC', folder.getId());
  }
  if (!p.getProperty('MA_DOC')) p.setProperty('MA_DOC', taoMa_());
  if (!p.getProperty('MA_QUAN_LY')) p.setProperty('MA_QUAN_LY', taoMa_());
  if (!timFile_(folder, TEN_DANH_SACH)) folder.createFile(TEN_DANH_SACH, '[]', 'application/json');
  xemMa();
}

function xemMa() {
  var p = PropertiesService.getScriptProperties();
  Logger.log('Thư mục kho: ' + TEN_THU_MUC);
  Logger.log('MÃ ĐỌC (cho điện thoại): ' + p.getProperty('MA_DOC'));
  Logger.log('MÃ QUẢN LÝ (cho app máy tính): ' + p.getProperty('MA_QUAN_LY'));
}

function doiMaDoc() {
  PropertiesService.getScriptProperties().setProperty('MA_DOC', taoMa_());
  xemMa();
}

function doiMaQuanLy() {
  PropertiesService.getScriptProperties().setProperty('MA_QUAN_LY', taoMa_());
  xemMa();
}

/* ---------- cổng web ---------- */

// GET: dùng cho điện thoại (và app máy tính khi xem danh sách)
//   ?a=list&k=MÃ                 danh sách truyện, giọng
//   ?a=info&k=MÃ&id=ID           thông tin thêm của một mục (vd cấu hình giọng)
//   ?a=part&k=MÃ&id=ID&i=0       phần thứ i của file, dạng base64
//   ?a=ping                      kiểm tra script còn chạy
function doGet(e) {
  return chay_(function () {
    var q = (e && e.parameter) || {};
    return xuLy_(q.a || 'ping', q);
  });
}

// POST (thân là JSON, kiểu text/plain): dùng cho app máy tính
//   {a:'begin', k, kind, name, by, info}  -> {id}
//   {a:'put', k, id, i, data}             gửi phần thứ i (base64)
//   {a:'finish', k, id, parts, size, sha256}
//   {a:'del', k, id}
//   {a:'newkey', k}                        đổi mã đọc, trả mã mới
//   cùng các lệnh của GET
function doPost(e) {
  return chay_(function () {
    var body = {};
    if (e && e.postData && e.postData.contents) body = JSON.parse(e.postData.contents);
    return xuLy_(body.a || 'ping', body);
  });
}

function xuLy_(a, q) {
  if (a === 'ping') return { ok: true, v: PHIEN_BAN };
  var quyen = kiemTraMa_(q.k);
  switch (a) {
    case 'list': return { ok: true, v: PHIEN_BAN, admin: quyen === 'admin', items: docDanhSach_().filter(function (x) { return x.done; }).map(tomTat_) };
    case 'info': return { ok: true, info: docThongTin_(q.id) };
    case 'part': return docPhan_(q.id, Number(q.i));
  }
  if (quyen !== 'admin') throw loi_('Mã này chỉ dùng để đọc, không sửa được kho', 403);
  switch (a) {
    case 'begin': return batDau_(q);
    case 'put': return ghiPhan_(q);
    case 'finish': return xong_(q);
    case 'del': return xoa_(q.id);
    case 'newkey':
      var ma = taoMa_();
      PropertiesService.getScriptProperties().setProperty('MA_DOC', ma);
      return { ok: true, readKey: ma };
    case 'readkey':
      return { ok: true, readKey: PropertiesService.getScriptProperties().getProperty('MA_DOC') };
  }
  throw loi_('Lệnh không đúng: ' + a, 400);
}

/* ---------- đọc ---------- */

function tomTat_(x) {
  return { id: x.id, kind: x.kind, name: x.name, by: x.by || '', size: x.size, parts: x.parts.length,
    sha256: x.sha256 || '', chapters: x.chapters || 0, added: x.added, hasInfo: !!x.info };
}

function timMuc_(id) {
  var list = docDanhSach_();
  for (var i = 0; i < list.length; i++) if (list[i].id === id) return list[i];
  throw loi_('Không có mục này trong kho', 404);
}

function docThongTin_(id) {
  var x = timMuc_(id);
  if (!x.info) return null;
  return DriveApp.getFileById(x.info).getBlob().getDataAsString('UTF-8');
}

function docPhan_(id, i) {
  var x = timMuc_(id);
  if (!x.done) throw loi_('Mục này chưa tải lên xong', 409);
  if (!(i >= 0 && i < x.parts.length)) throw loi_('Không có phần ' + i, 404);
  var bytes = DriveApp.getFileById(x.parts[i]).getBlob().getBytes();
  return { ok: true, i: i, parts: x.parts.length, data: Utilities.base64Encode(bytes) };
}

/* ---------- ghi ---------- */

function batDau_(q) {
  var kind = q.kind === 'voice' ? 'voice' : 'story';
  var name = String(q.name || '').trim().slice(0, 150);
  if (!name) throw loi_('Thiếu tên', 400);
  var root = layThuMuc_(true);
  var sub = root.createFolder((kind === 'voice' ? 'Giọng - ' : 'Truyện - ') + name.replace(/[\\/:*?"<>|]/g, ' '));
  var x = { id: sub.getId(), kind: kind, name: name, by: String(q.by || '').slice(0, 120), parts: [],
    chapters: Number(q.chapters) || 0, size: 0, added: new Date().toISOString(), done: false, info: '' };
  if (q.info) x.info = sub.createFile('info.json', String(q.info), 'application/json').getId();
  suaDanhSach_(function (list) {
    // dọn các lần tải dở quá 1 ngày
    var cu = Date.now() - 24 * 3600 * 1000;
    list = list.filter(function (y) {
      if (!y.done && Date.parse(y.added) < cu) { thungRac_(y.id); return false; }
      return true;
    });
    list.push(x);
    return list;
  });
  return { ok: true, id: x.id };
}

function ghiPhan_(q) {
  var i = Number(q.i);
  if (!(i >= 0 && i < 10000)) throw loi_('Số phần không đúng', 400);
  var bytes = Utilities.base64Decode(String(q.data || ''));
  if (bytes.length > PHAN_TOI_DA) throw loi_('Phần quá lớn', 413);
  var x = timMuc_(q.id);
  if (x.done) throw loi_('Mục này đã xong, không ghi thêm được', 409);
  var sub = DriveApp.getFolderById(x.id);
  var ten = 'p' + ('0000' + i).slice(-4) + '.bin';
  var cu = timFile_(sub, ten);
  if (cu) cu.setTrashed(true); // gửi lại phần này thì thay phần cũ
  sub.createFile(Utilities.newBlob(bytes, 'application/octet-stream', ten));
  return { ok: true, i: i, size: bytes.length };
}

function xong_(q) {
  var x = timMuc_(q.id);
  var n = Number(q.parts);
  var sub = DriveApp.getFolderById(x.id);
  var ids = [], tong = 0;
  for (var i = 0; i < n; i++) {
    var f = timFile_(sub, 'p' + ('0000' + i).slice(-4) + '.bin');
    if (!f) throw loi_('Thiếu phần ' + i + ', hãy gửi lại', 409);
    ids.push(f.getId());
    tong += f.getSize();
  }
  if (q.size != null && Number(q.size) !== tong) throw loi_('Kích thước không khớp (' + tong + ' / ' + q.size + ')', 409);
  suaDanhSach_(function (list) {
    for (var j = 0; j < list.length; j++) if (list[j].id === x.id) {
      list[j].parts = ids; list[j].size = tong; list[j].sha256 = String(q.sha256 || ''); list[j].done = true;
      list[j].added = new Date().toISOString();
    }
    return list;
  });
  return { ok: true, id: x.id, size: tong, parts: n };
}

function xoa_(id) {
  var bo = false;
  suaDanhSach_(function (list) {
    return list.filter(function (y) { if (y.id === id) { bo = true; return false; } return true; });
  });
  if (!bo) throw loi_('Không có mục này trong kho', 404);
  thungRac_(id);
  return { ok: true };
}

/* ---------- tiện ích ---------- */

function chay_(fn) {
  var out;
  try { out = fn(); }
  catch (err) { out = { ok: false, error: String(err && err.message || err), code: (err && err.code) || 500 }; }
  return ContentService.createTextOutput(JSON.stringify(out)).setMimeType(ContentService.MimeType.JSON);
}

function loi_(msg, code) { var e = new Error(msg); e.code = code; return e; }

function kiemTraMa_(k) {
  var p = PropertiesService.getScriptProperties();
  var doc = p.getProperty('MA_DOC'), ql = p.getProperty('MA_QUAN_LY');
  if (!doc || !ql) throw loi_('Kho chưa cài đặt: hãy chạy hàm caiDat trong trình soạn thảo', 503);
  k = String(k || '');
  if (k && k === ql) return 'admin';
  if (k && k === doc) return 'read';
  throw loi_('Sai mã', 401);
}

function taoMa_() {
  var s = Utilities.getUuid().replace(/-/g, '') + Utilities.getUuid().replace(/-/g, '');
  return s.slice(0, 32);
}

function layThuMuc_(batBuoc) {
  var id = PropertiesService.getScriptProperties().getProperty('THU_MUC');
  if (id) { try { var f = DriveApp.getFolderById(id); if (!f.isTrashed()) return f; } catch (e) {} }
  if (batBuoc) throw loi_('Không thấy thư mục kho: hãy chạy lại hàm caiDat', 503);
  return null;
}

function timFile_(folder, name) {
  var it = folder.getFilesByName(name);
  while (it.hasNext()) { var f = it.next(); if (!f.isTrashed()) return f; }
  return null;
}

function docDanhSach_() {
  var f = timFile_(layThuMuc_(true), TEN_DANH_SACH);
  if (!f) return [];
  var t = f.getBlob().getDataAsString('UTF-8');
  try { var v = JSON.parse(t); return Array.isArray(v) ? v : []; } catch (e) { return []; }
}

function suaDanhSach_(fn) {
  var lock = LockService.getScriptLock();
  lock.waitLock(30000);
  try {
    var root = layThuMuc_(true);
    var list = fn(docDanhSach_());
    var f = timFile_(root, TEN_DANH_SACH);
    var t = JSON.stringify(list);
    if (f) f.setContent(t); else root.createFile(TEN_DANH_SACH, t, 'application/json');
  } finally { lock.releaseLock(); }
}

function thungRac_(id) { try { DriveApp.getFolderById(id).setTrashed(true); } catch (e) {} }
