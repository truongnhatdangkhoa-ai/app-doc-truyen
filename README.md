# App đọc và nghe truyện (bản chạy thử)

Trang web đọc truyện chữ và nghe máy đọc to bằng tiếng Việt, mở được trên điện thoại.

- `index.html`: toàn bộ giao diện và code của trang.
- `ort/`: ONNX Runtime Web 1.18.0 (giấy phép MIT), để chạy giọng Piper trên trình duyệt.
- `piper/`: bộ tách âm piper_phonemize từ gói @diffusionstudio/piper-wasm 1.0.0 (gói ghi MIT; bên trong có espeak-ng, giấy phép GPL-3). File dữ liệu được lưu dạng base64 (`piper_phonemize.data.b64.txt`).
- `voices/`: chỗ đặt file giọng Piper (.onnx và .onnx.json).

Bộ đọc có hai lựa chọn:
1. Giọng của máy (Web Speech API, lang vi-VN), miễn phí, có sẵn trên điện thoại.
2. Giọng Piper chạy ngay trên trình duyệt (ONNX Runtime Web + espeak-ng).

Giấy phép các giọng: Ngọc Huyền mới ghi Apache-2.0. Ngọc Huyền và Huyền Ngọc không ghi giấy phép.
