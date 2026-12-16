# App đọc và nghe truyện (bản chạy thử)

Trang web đọc truyện chữ và nghe máy đọc to bằng tiếng Việt, mở được trên điện thoại.

- `index.html`: toàn bộ giao diện và code của trang.
- `ort/`: ONNX Runtime Web 1.18.0 (giấy phép MIT), để chạy giọng Piper trên trình duyệt.
- `piper/`: bộ tách âm piper_phonemize từ gói @diffusionstudio/piper-wasm 1.0.0 (gói ghi MIT; bên trong có espeak-ng, giấy phép GPL-3). File dữ liệu được lưu dạng base64 (`piper_phonemize.data.b64.txt`).
- `voices/`: giọng Piper Ngọc Huyền mới (.onnx và .onnx.json).

Bộ đọc có hai lựa chọn:
1. Giọng của máy (Web Speech API, lang vi-VN), miễn phí, có sẵn trên điện thoại.
2. Giọng Piper chạy ngay trên trình duyệt (ONNX Runtime Web + espeak-ng).

Giấy phép các giọng: Ngọc Huyền mới ghi Apache-2.0 và có trong kho. Ngọc Huyền và Huyền Ngọc không ghi giấy phép nên không để trong kho; app Android tải thẳng từ Hugging Face khi người dùng chọn.

## App Android

- `native/`: phần riêng của app (trang mở đầu `shell.html`, `native.js` nối giọng đọc Android, đọc khi tắt màn hình và tự cập nhật, `build-web.mjs` gom file vào `www/`). `NATIVE_VERSION` là mã bản app, tăng lên khi sửa code Android.
- `android/`: dự án Capacitor. Kho này công khai, nên khoá ký APK chỉ nằm ở `android/signing/app.p12` dạng đã khoá bằng mật khẩu; mật khẩu là secret `KHOA_KY` của kho, không bao giờ ghi vào kho.
- Mỗi lần đẩy lên nhánh main, `.github/workflows/apk.yml` đóng gói APK, tạo bản phát hành và cập nhật nhánh `ban-moi`. App trên điện thoại đọc `update.json` ở nhánh đó: nếu chỉ trang thay đổi thì tự tải trang mới, nếu mã bản app tăng thì báo cài APK mới.
- Không đưa file truyện có bản quyền vào kho (thư mục `stories/` bị bỏ qua).
