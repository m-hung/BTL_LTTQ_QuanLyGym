# Bàn giao chatbot QuanLyGym • 18/12/2026

## Phạm vi mã nguồn

- Thêm AI/GeminiClient.cs để dùng chung HTTP, retry, parse và prompt. AI/ChatOrchestrator.cs điều phối function calls và bộ nhớ. AI/Tool.cs khai báo schema và kiểm tra đầu vào. AI/ToolExecutor.cs đọc dữ liệu theo quyền, chuẩn bị dữ kiện và bản hiển thị. Các file này ở QuanLyGym.BLL.
- Sửa Services/GeminiChatSession.cs để giữ facade, xác thực trước khi tra cứu, tách luồng local, kiểm soát đồng ý và dùng chung projection gói. Các partial Member, Trainer, Admin và Staff hỗ trợ ngày, khoảng, giới hạn, tổng hợp và đối chiếu doanh thu. ChatbotBLL sửa ưu tiên câu hỏi gói có PT, thông báo dữ liệu trống, BMI và lỗi SQL.
- Sửa QuanLyGym.UI/Forms/Chat/ucChatbot.cs để hiển thị trạng thái, kiểm tra phiên và hỏi trước khi dùng Gemini. Không sửa Designer. Không thay schema, migration, cấu hình kết nối, validator giáo án hay form lưu.
- Thêm ChatChecks/ChatChecks.csproj, Program.cs, SandboxDb.cs, AI/AssemblyInfo.cs và cập nhật QuanLyGym.slnx để chạy kiểm thử. Thêm README.md và báo cáo này. Không xóa file.
- Thêm AI/ChatQuery.cs để giới hạn truy vấn và từ chối tính tổng từ trang thiếu. TrainingPlanService.cs có factory nội bộ cho phép dùng LocalDB khi test, mặc định vẫn mở AppDbContext như cũ. QuanLyGym.UI.csproj cho phép bộ kiểm thử truy cập control nội bộ. UI và ChatChecks bỏ tham chiếu WebView2.Wpf không sử dụng, vẫn giữ WebView2.Core và WebView2.WinForms. WorkflowChecks.cs chạy WinForms ẩn trên STA, Comparison.cs và Compare.ps1 đo bản gốc với bản mới.
- AuthService.cs và Forms/Common/frmLogin.cs nhận phụ thuộc qua constructor nội bộ để test đăng nhập trên LocalDB. Constructor công khai vẫn mở AppDbContext mặc định. Không thay thuật toán xác thực, trạng thái khóa hoặc vai trò. ChatChecks/LiveChecks.cs kiểm tra đối thoại thật bằng kết quả công cụ giả lập.
- README.md có bảng 27 công cụ, tham số, nguồn và checklist. Thời gian tính theo máy chạy WinForms. Khi triển khai cần đặt đúng ngày giờ địa phương.

## Lệnh đã chạy từ thư mục solution

```powershell
$env:DOTNET_CLI_TELEMETRY_OPTOUT=1
dotnet build --no-restore
dotnet test --no-build
dotnet build --no-restore --disable-build-servers -v:q
dotnet test --no-build --disable-build-servers
dotnet restore ChatChecks -p:NuGetAudit=false --ignore-failed-sources
dotnet run --project ChatChecks --no-build
dotnet run --project ChatChecks --no-restore -- --sql
dotnet run --project ChatChecks --no-build -- --live
dotnet format whitespace QuanLyGym.slnx --no-restore --include QuanLyGym.BLL/AI ChatChecks --verbosity quiet
dotnet build --no-restore -v:q
dotnet run --project ChatChecks --no-build -- --sql
./ChatChecks/Compare.ps1
dotnet run --project ChatChecks --no-restore -- --verify-live
dotnet run --project ChatChecks --no-build -- --verify-live
git diff --check
```

Baseline và các phase 1–3 build 0 lỗi, 2 cảnh báo (có MSB3277 liên quan WebView2). SDK 11.0.100, target net10.0. Ban đầu sandbox chặn truy cập registry và MSBuild dừng, đã chạy lại ngoài sandbox. Solution gốc không có project test. dotnet test không chạy các assertion console. Phase 2 có 41 kiểm tra giả lập. Phase 3 bổ sung SQL, HTTP, dữ liệu rỗng, quyền và biên kỳ.

Sau các đợt mở rộng kiểm thử, build cuối có 0 lỗi và 1 cảnh báo CS8602 tại RevenueService.cs dòng 653, file không sửa. Đã loại xung đột WindowsBase do adapter WPF của WebView2. ChatChecks --sql đạt 189/189 assertion, gồm 70 kiểm tra nền và 119 kiểm tra trong luồng LocalDB/WinForms. Kiểm tra so sánh tháng ban đầu thất bại do cấu hình EF tự nạp dữ liệu mẫu của toàn hệ thống vào CSDL thử. Đã cô lập theo FixtureBranch và kiểm tra phạm vi, delta dạng decimal và giá trị hiển thị. Không sửa dữ liệu ứng dụng.

## Quan sát thực tế

Đây là kiểm thử chọn công cụ online với phản hồi công cụ EMPTY tự tạo. Dữ liệu SQL LocalDB được kiểm tra riêng, không đưa lên Gemini.

| Phiên | Lượt đầu | Hỏi tiếp |
|---|---|---|
| Member | “Còn mấy buổi PT và tuần này có lịch gì?” gọi memberships và schedule ngày 14–20/12 | “Thế tuần sau?” gọi lại schedule ngày 21–27/12 |
| Admin | “Doanh thu tháng này?” gọi branch_revenue ngày 01–18/12 | “Còn tháng trước thì sao?” gọi branch_revenue ngày 01–30/11 |
| PT | “Tuần sau dạy lớp nào và giờ nào trống?” gọi classes và open_windows ngày 21–27/12 | “Còn tuần này?” gọi lại cả hai cho 14–20/12 |

Lần đầu Gemini diễn giải EMPTY thành không có lớp. Sau khi chặn diễn giải cho kết quả lỗi, cùng tình huống hiển thị “Không có dữ liệu.”. PT hỏi kỳ cả tháng vượt giới hạn 7 ngày của lịch lớp. Lượt thử lại dùng tuần phù hợp. Admin từng tự bật so sánh tháng, lần chạy sau đã bỏ tùy chọn này nhưng vẫn trả ngày cuối là hôm nay. Bổ sung kiểm tra C# sau lần chạy online để khôi phục trọn tháng cho câu hỏi tháng này không giới hạn ngày.

Trong kiểm thử giả lập, model trả “Còn 99 buổi” khi dữ kiện là 4 buổi, kết quả đã loại 99. Trên SQL thử, gói 7 buổi đã dùng 3 còn 4, PT bị chặn sau khi ca chuyển sang Cancelled. Đây là số liệu mẫu.

## So sánh với phiên bản gốc

Lần đo thứ nhất chạy `./ChatChecks/Compare.ps1` bằng PowerShell 7 ngày 18/12/2026. Script lấy mã chatbot cũ bằng git show từ c1b724b68e064b8caf48b39b57aff36054469def vào obj/Baseline. Đổi tên class, thay nơi tạo DbContext bằng SandboxDb và đếm lượt gọi model. Chỉ biên dịch mã này khi bật CompareChat. Hai bản đọc cùng LocalDB có dữ liệu seed và bản ghi thử, dùng cùng cấu hình Gemini của máy, mỗi role có phiên riêng. Mỗi lượt chạy một lần, bản cũ trước. Đo từ trước ReplyAsync đến khi nhận phản hồi cuối, không streaming. Thời gian này gồm SQL và HTTP, chưa tách ảnh hưởng khởi động, cache, mạng hoặc giới hạn API. Không có lượt rơi vào chế độ dự phòng trong sáu lượt bản mới.

| Câu hỏi | Cũ (ms) | Mới (ms) | Kết quả |
|---|---:|---:|---|
| Member “Còn mấy buổi PT và tuần này có lịch gì?” | 7832 | 7253 | Cũ chỉ trả 4 buổi. Mới trả 4/7 và ca đã xác nhận 18/12 từ 18h đến 19h. |
| “Thế tuần sau?” | 777 | 14574 | Cả hai kiểm tra đúng 21–27/12 và không có lịch. |
| PT “Học viên Demo còn bao nhiêu buổi PT?” | 91 | 14138 | Cả hai trả 4/7 và hạn 23/12/2026. |
| “Bạn đó hết hạn lúc nào?” | 8895 | 6359 | Cũ yêu cầu nhập tên lại. Mới giữ tham chiếu và trả hạn đúng. |
| Admin “Doanh thu tháng này của chi nhánh FixtureBranch?” | 137 | 9219 | Cùng trả 123 VNĐ. Bản mới ghi rõ đó là giá trị đăng ký gói. |
| “Còn tháng trước thì sao?” | 5297 | 8083 | Cũ chuyển sang tóm tắt vận hành toàn hệ thống. Mới giữ tháng 11 và chi nhánh, thêm so sánh tháng 10 không được yêu cầu. |

Bản cũ trung bình 3838 ms, bản mới 9938 ms. Bản mới có một vòng công cụ và hai lượt model mỗi câu, so với 0–2 lượt model ở bản gốc. Sau đo đã chặn so sánh ngoài yêu cầu trong C#, kiểm tra lại bằng A02 và A04 trên SQL. Thời gian trên là của lần so sánh trước khi chỉnh, không đại diện cho hiệu năng triển khai.

### Chấm thủ công từ phản hồi đã quan sát

Mỗi nhóm gồm hiểu ý, đủ ý, giữ ngữ cảnh, tự nhiên, đúng dữ kiện theo thứ tự đó. 0 là sai hoặc thiếu, 1 là một phần, 2 là đạt. Ở lượt đầu, ngữ cảnh là vai trò và phạm vi đã nêu. Chấm 1 về diễn đạt khi trả dạng bảng hoặc lặp thông tin không cần thiết. Đây là đánh giá của người triển khai trên mẫu nhỏ, chưa có người dùng độc lập đánh giá.

| Lượt | Cũ | Mới |
|---|---|---|
| Member đầu | 1,1,2,2,2 | 2,2,2,1,2 |
| Member tiếp | 2,2,2,2,2 | 2,2,2,1,2 |
| PT đầu | 2,2,2,1,2 | 2,2,2,1,2 |
| PT tiếp | 1,0,0,2,1 | 2,2,2,1,2 |
| Admin đầu | 2,2,2,1,2 | 2,2,2,1,2 |
| Admin tiếp | 0,0,0,1,0 | 1,2,2,1,2 |

Trung bình tổng điểm mỗi câu là 6,83 và 8,83 trên thang 10. Kết quả tốt hơn ở độ đầy đủ và giữ ngữ cảnh. Điểm tự nhiên chưa cải thiện. Các phản hồi chỉ hiển thị tại máy ưu tiên dữ kiện đã xác minh. Không suy rộng từ sáu lượt này sang toàn bộ M01–R03.

### Lần đo thứ hai và sửa lỗi

Chạy lại Compare.ps1 với cùng sáu câu sau khi thêm mã tham chiếu dữ kiện. Cả hai lượt Member và hai lượt PT của bản mới lấy đúng dữ liệu. Một số câu lặp chủ ngữ, đơn vị hoặc dấu chấm vì model đặt mã vào giữa câu. Ở bản gốc lượt PT hỏi tiếp gặp ServiceUnavailable. Với Admin, bản mới trả đúng kỳ và chi nhánh, không thêm kỳ so sánh. Gemini trả TooManyRequests ở bước cuối của câu hỏi tiếp nên ứng dụng hiển thị dữ kiện SQL đã xác minh, có nhãn cục bộ. Tỷ lệ fallback quan sát được của bản mới là 1/6 trong lần đo này.

Đã sửa trình ghép câu chỉ nhận từng mã đứng riêng một dòng và chỉ dùng một lần. Kiểm tra lại bằng bốn mẫu sai thu từ lần đo thứ hai, bao gồm trường hợp “Học viên Demo còn [[A]] buổi PT.”. Đã gọi lại thành công sau thời điểm bị giới hạn, kết quả ở mục kiểm tra online bên dưới. Không dùng điểm lần đầu làm kết quả của bản cuối.

## Kiểm tra online sau khi hết giới hạn API

Lần chạy đầu của --verify-live phát hiện PT hỏi “Còn tuần này?” bị rút ngắn thành 18–20/12. Đã thêm bước chuẩn hóa khoảng tuần và tháng trước khi kiểm tra trùng, truy vấn SQL và ghi nhớ. Năm kiểm tra cục bộ bao gồm tuần bị cắt ngắn, từ hôm nay, tối thứ Sáu, cuối tuần và t6 không dấu. Đã kiểm tra lại đối số sau chuẩn hóa với Gemini. Công cụ trong lần này trả dữ liệu giả lập, không truy cập SQL. Mỗi đoạn kết quả phải xuất hiện đúng một lần. Test thất bại nếu dùng fallback, sai kỳ hoặc sai chi nhánh.

| Vai trò | Câu đầu | Câu nối tiếp | Thời gian (ms) |
|---|---|---|---|
| Member | Buổi còn lại và lịch 14–20/12 | Lịch 21–27/12 | 2464, 1435 |
| PT | Lớp và khoảng trống 21–27/12 | Cả hai cho 14–20/12 | 2767, 29202 |
| Admin | Giá trị đăng ký và gói phổ biến tháng 12 ở FixtureBranch | Cả hai cho tháng 11 cùng chi nhánh | 2800, 8915 |

Kết quả --verify-live trước khi thêm ba kiểm tra bộ đếm token là 87/87, gồm 67 assertion nền đã có trong --sql và 20 assertion mới (6 lượt trả đủ nội dung, 10 kỳ và 4 bộ lọc chi nhánh). Tổng cộng 209 kiểm tra phân biệt khi gộp hai lần chạy. Lần build và chạy --sql cuối đã xác minh thêm phần log token bằng HTTP giả lập. Không gọi lại Gemini cho thay đổi log. Không có fallback trong lần xác minh này. Tốc độ vẫn biến động. Kiểm tra lựa chọn công cụ và dữ kiện không thay cho đánh giá độc lập về văn phong.

## Đối chiếu nghiệm thu

| Nhóm | Bằng chứng | Phạm vi |
|---|---|---|
| M01–M07 | SQL hạn, xếp giá, số buổi, trạng thái, lịch, quyền lợi, lọc ngân sách. Lượt live nhiều ý và đổi tuần | Chưa kiểm mọi biến thể không dấu qua model thật |
| M08–M10 | SQL chọn giáo án, xác nhận chia sẻ, chỉ số của chủ tài khoản. HTTP giả lập trả lời chung không gọi tool | Không gửi thông tin sức khỏe thật |
| A01–A05 | SQL giá mua, vùng dữ liệu, kỳ, chênh lệch, sự cố trống. Giả lập một lượt ba công cụ và benchmark hai kỳ | Không đối chiếu sổ thanh toán |
| P01–P05 | SQL khung giờ, lớp, thời gian trống, học viên, thu hồi ca, từ chối truy cập. Live hỏi tiếp tên | Không dùng lịch PT thật |
| S01–S04 | Chặn bí mật, sai schema, sai vai trò, chuỗi chỉ thị mẫu trong dữ liệu, Clear, đổi tài khoản giữa lượt | Không chứng minh bao phủ mọi cách diễn đạt |
| E01–E04 | Không khóa, 403, 429, timeout, lỗi mở DB, JSON hỏng, gọi trùng, dữ liệu trống, đóng control đang chạy và Dispose lặp | Mất kết nối và chờ quá hạn được mô phỏng ở ranh giới dịch vụ |
| R01 | HTTP giả lập JSON hợp lệ và thiếu mục tiêu, bảng WinForms chỉ đọc và sửa, Member lưu và gửi duyệt, PT duyệt, PT giao và kiểm thông báo trong LocalDB | Không bấm qua mọi hộp thoại của ứng dụng |
| R02–R03 | Gửi 7 câu Member, 4 PT, 8 Admin lấy từ lời chào qua ucChatbot. Kiểm UI trả lời đúng một lần và mở lại nhập liệu. Kiểm loại số sai, mã thiếu, lặp, giả và chèn giữa câu | Cả 19 gợi ý ở chế độ cơ bản đều có assertion về nội dung cụ thể, ví dụ tên PT, giờ ca, gói hoặc loại báo cáo. Không chấm văn phong tự động |

## Giới hạn và hạng mục còn mở

- Đã chạy form đăng nhập WinForms thật trên STA với ba tài khoản chỉ tồn tại trong LocalDB thử. Mỗi vai trò thử sai mật khẩu trước, rồi nhập đúng và kiểm tra session trước khi mở control chat. Không lưu mật khẩu mẫu trong source. Đây là kiểm thử tự động trên giao diện ẩn, chưa có người dùng đánh giá trực quan toàn ứng dụng và không dùng dữ liệu sản xuất để thử lưu.
- Chưa đối chiếu Flash/Lite/Pro hoặc đánh giá độc lập đủ M01–R03. Đã gặp giới hạn dịch vụ. Không có cơ sở công bố phần trăm cải thiện hay chất lượng nhất quán trên các model.
- Dữ liệu nhạy cảm vẫn có thể nằm trong câu hỏi người dùng tự nhập. Lọc chỉ thị, số liệu và đầu ra không bảo đảm phát hiện mọi suy diễn bằng lời. Các báo cáo cũ dùng bản định dạng cục bộ đi kèm dữ liệu tổng hợp. Những trường chỉ xử lý tại máy không được Gemini diễn giải trực tiếp.
- Tool lớp Member dùng ngày cụ thể hoặc lịch định kỳ. Lịch lớp và giờ trống PT nhận tối đa 7 ngày. Có thể phải nêu lại tên học viên hoặc thu hẹp phạm vi truy vấn. Không streaming để tránh hiển thị nội dung chưa kiểm tra.
