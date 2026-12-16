# Kho truyện trên Google Drive

Kho này giúp bạn đưa truyện và giọng đọc lên Google Drive từ máy tính, rồi tải về điện thoại chỉ bằng một mã. Điện thoại không cần đăng nhập Google, và máy tính không cần bật thường xuyên.

Có 3 phần:

- **Script trên Google** (`apps-script/Code.gs`): chạy trên tài khoản Google của bạn và giữ một thư mục Drive riêng. Thư mục không chia sẻ với ai. Ai không có mã thì không xem được gì.
- **App máy tính** (`KhoTruyen.exe`, mã nguồn ở `pc-app/`): đưa truyện TXT, EPUB và giọng đọc Piper lên kho. Truyện được chia chương và bỏ dòng quảng cáo ngay trên máy tính, nên điện thoại tải về là đọc được luôn.
- **Mục "Mở kho trên Drive" trong app điện thoại**: xem danh sách và bấm tải về.

Có 2 mã:

- **Mã quản lý** chỉ dùng trên máy tính. Mã này thêm và xoá được mọi thứ trong kho, nên đừng gửi cho ai.
- **Mã đọc** dùng trên điện thoại. Mã này chỉ xem và tải được. App máy tính gói mã đọc thành một **mã kết nối** bắt đầu bằng `KHO1.` để bạn dán vào điện thoại.

## 1. Cài script lên tài khoản Google (làm một lần, khoảng 5 phút)

1. Mở https://script.google.com trên máy tính, đăng nhập tài khoản Google bạn muốn dùng làm kho.
2. Bấm **Dự án mới** (New project). Đặt tên, ví dụ `Kho truyện`.
3. Xoá hết chữ có sẵn trong file `Code.gs`, rồi dán toàn bộ nội dung file [`apps-script/Code.gs`](apps-script/Code.gs) vào. Bấm biểu tượng lưu.
4. Ở thanh trên cùng, chọn hàm **caiDat** rồi bấm **Chạy** (Run).
5. Google hỏi quyền truy cập Drive. Bấm **Xem xét quyền**, chọn tài khoản của bạn. Nếu Google báo "Google chưa xác minh ứng dụng này", bấm **Nâng cao** rồi **Đi tới Kho truyện (không an toàn)**. Cảnh báo này hiện ra vì script do chính bạn tạo, chưa gửi Google duyệt. Script chỉ đọc và ghi trong thư mục kho của nó.
6. Xem **Nhật ký thực thi** (Execution log) ở dưới. Bạn sẽ thấy **MÃ ĐỌC** và **MÃ QUẢN LÝ**. Lúc nào cần xem lại, chạy hàm **xemMa**.
7. Bấm **Triển khai** (Deploy) > **Triển khai mới** (New deployment). Bấm bánh răng cạnh "Chọn loại", chọn **Ứng dụng web** (Web app).
   - Thực thi với tư cách (Execute as): **Tôi** (Me)
   - Ai có quyền truy cập (Who has access): **Bất kỳ ai** (Anyone)
8. Bấm **Triển khai**, rồi chép **URL ứng dụng web**. Link có dạng `https://script.google.com/macros/s/.../exec`.

"Bất kỳ ai" chỉ có nghĩa là ai có link thì gọi được script. Script vẫn đòi đúng mã mới trả về dữ liệu, và thư mục trên Drive vẫn riêng tư.

## 2. Dùng app máy tính

1. Tải `KhoTruyen.exe` ở trang Releases của kho mã (bản có tên "App máy tính Kho truyện"). Không cần cài, mở là chạy. Windows có thể hiện "Windows đã bảo vệ máy tính của bạn" vì file chưa ký số. Bấm **Thông tin thêm** rồi **Vẫn chạy**.
2. Dán link `/exec` và **mã quản lý**, bấm **Kết nối**. App nhớ cho lần sau.
3. **Thêm truyện**: chọn một hay nhiều file TXT hoặc EPUB. Ô "Bỏ dòng quảng cáo" bỏ các dòng kiểu "Đọc truyện full tại ...", "Nguồn: ...". Mẫu lọc sửa được ở mục "Mẫu dòng quảng cáo", và mục "Dòng đã bỏ ở lần thêm gần nhất" cho bạn xem lại những gì đã bỏ.
4. **Thêm giọng đọc**: chọn file `.onnx` của giọng Piper. File `.onnx.json` cùng tên phải nằm cạnh nó.
5. Ở khung **Mã cho điện thoại**, bấm **Chép mã** để lấy mã `KHO1....`.

## 3. Dùng trên điện thoại

1. Trong app Đọc truyện, bấm **Thêm truyện** > **Mở kho trên Drive**.
2. Dán mã `KHO1....`, bấm **Kết nối**. Chỉ cần làm một lần.
3. Bấm **Tải về** cạnh truyện hay giọng đọc bạn muốn. Truyện vào thẳng tủ truyện. Giọng đọc được chọn luôn.

PDF và MOBI vẫn mở trực tiếp trên điện thoại như trước. Kho trên Drive nhận TXT và EPUB.

## Khi lỡ để lộ mã

- Lộ **mã kết nối hay mã đọc**: trong app máy tính mở tab **Cài đặt**, tích **Mở khoá nút đổi mã**, rồi bấm **Đổi mã điện thoại** 2 lần. Chép mã mới ở tab Kho truyện và dán vào điện thoại. Mã cũ hết dùng được ngay. Nút tự khoá lại sau khi đổi hoặc khi bạn rời tab Cài đặt, nên khó bấm nhầm.
- Lộ **mã quản lý**: trong trình soạn thảo script, chạy hàm **doiMaQuanLy**, xem mã mới trong nhật ký, rồi nhập lại vào app máy tính.

## Ghi chú

- Truyện được lưu trên Drive dạng nén, nhỏ hơn file gốc khoảng 5 lần. Drive miễn phí có 15 GB.
- Mỗi lần đưa lên, file được chia thành từng phần 4 MB. Mạng chập chờn thì app tự thử lại.
- Thêm truyện trùng tên mà bật "Thay bản cũ cùng tên" thì bản cũ bị xoá sau khi bản mới lên xong.
- Đừng đưa link `/exec`, mã hay file truyện vào kho mã công khai này.
