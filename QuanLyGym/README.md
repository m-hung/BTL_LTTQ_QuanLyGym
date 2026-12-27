# QuanLyGym • Trợ lý hội thoại

Mốc đối chiếu là `c1b724b68e064b8caf48b39b57aff36054469def`. Không cần migration. Chạy trên Windows có SDK hỗ trợ .NET 10, Windows Desktop Runtime và SQL Server đã cấu hình cho ứng dụng. Từ thư mục chứa QuanLyGym.slnx chạy các lệnh sau.

```powershell
dotnet restore
dotnet build --no-restore
dotnet run --project QuanLyGym.UI --no-build
```

Đặt `GEMINI_API_KEY` trong môi trường người dùng trước khi mở ứng dụng và khởi động lại IDE nếu cần. Không lưu khóa vào Git. `GEMINI_MODEL` tùy chọn, mặc định `gemini-3-flash-preview`. Chọn model hỗ trợ generateContent, Function Calling và JSON cho giáo án. Alias có thể thay đổi. Với bản phân phối nên dùng proxy phía server để quản lý khóa. Tham khảo [REST](https://ai.google.dev/api/generate-content), [công cụ](https://ai.google.dev/gemini-api/docs/function-calling) và [đầu ra JSON](https://ai.google.dev/gemini-api/docs/structured-output).

## Luồng và quyền riêng tư

Trước đây Member phân loại một chủ đề, Admin và PT khớp từ khóa trước. Nay ucChatbot gọi GeminiChatSession.ReplyAsync như cũ. ChatOrchestrator gửi các khai báo theo vai trò, giữ nguyên model turn, ghép functionResponse theo id và tiếp nhận thêm lượt gọi. GeminiClient dùng REST chung với workflow giáo án JSON. ToolExecutor chỉ gọi truy vấn định trước, kiểm tra tài khoản đang hoạt động và quyền lại từng lần. Không có công cụ ghi CSDL. Lưu giáo án qua form và validator cũ.

Khi có khóa, UI xin phép dùng Gemini cho cuộc trò chuyện. Câu hỏi gửi đi có thể chứa tên hoặc thông tin do người dùng nhập. Tránh nhập thông tin riêng tư. Chọn Không để dùng tra cứu cơ bản. Xóa cuộc trò chuyện để quyết định lại. Khi gọi facade trực tiếp cần gắn ConfirmOnline để bật online. ProgressChanged là callback tùy chọn. ConfirmPlanSharing vẫn là xác nhận riêng cho tư vấn dựa trên nội dung giáo án. Công cụ thông thường không gửi hồ sơ, lịch có tên học viên, số đo, nội dung giáo án hoặc danh sách liên hệ PT từ CSDL cho Gemini. Một số kết quả chỉ hiển thị tại máy. Dữ liệu tổng hợp Admin có thể bao gồm giá trị đăng ký theo chi nhánh sau khi đồng ý.

Bộ nhớ trong RAM giữ câu hỏi đã lọc, câu trả lời kiến thức chung hoặc tên công cụ, kỳ, bộ lọc và phần diễn giải. PT dùng tham chiếu học viên cục bộ và kiểm tra lại ca đã xác nhận hoặc hoàn thành. Không tái sử dụng kết quả SQL làm số liệu hiện tại. Clear xóa ngữ cảnh và sự đồng ý trực tuyến, giữ lựa chọn giáo án của màn hình. Thiếu khóa, từ chối hoặc lỗi API sẽ dùng tra cứu cơ bản theo từ khóa hoặc hiện dữ kiện đã lấy được. Gemini có thể sắp xếp các đoạn dữ kiện đã xác minh bằng mã như [[A]] trên dòng riêng. C# chèn nội dung sau khi kiểm tra. Nếu thiếu mã, mã lặp, đặt giữa câu hoặc phần diễn giải có chữ số, ứng dụng hiển thị nguyên dữ kiện cục bộ. Không tính tổng trên trang kết quả thiếu khi truy vấn đạt giới hạn.

| Biến | Mặc định | Tối đa |
|---|---:|---:|
| GYM_AI_ROUNDS | 4 vòng công cụ | 6 |
| GYM_AI_CALLS | 8 lần gọi | 12 |
| GYM_AI_TIMEOUT | 65 giây mỗi lượt online | 120 |
| GYM_AI_TOKENS | 4096 token đầu ra | 8192 |
| GYM_AI_HISTORY | 12 cặp hỏi đáp | 20 và 10000 ký tự |

Mỗi HTTP request có timeout 35 giây. Thử lại một lần khi lỗi mạng, 429 hoặc 5xx. Trace ghi mã lượt, vai trò, vòng, tên công cụ, trạng thái, thời gian và số token đầu vào, đầu ra, tổng khi Gemini cung cấp. Chỉ nhận số nguyên không âm cho các bộ đếm. Không ghi nội dung chat vào Trace.

## Danh mục công cụ

Dấu ! chỉ tham số bắt buộc. Ngày yyyy-MM-dd theo giờ máy ứng dụng, tính cả hai đầu khi gọi, SQL dùng [đầu, ngày sau cuối). Tối đa 366 ngày, lịch lớp và khoảng trống PT tối đa 7 ngày. part_of_day nhận morning, afternoon, evening với mốc 12h và 18h. limit 1–20, số đo tối đa 5.

| Vai trò | Công cụ | Tham số | Nguồn |
|---|---|---|---|
| Member | `get_my_memberships` | package_query | Memberships, Packages, Branches |
| Member | `get_available_packages` | branch budget_max include_pt limit query | Packages, Branches |
| Member | `get_my_schedule` | from_date! to_date! part_of_day | Schedules, PTs |
| Member | `get_my_checkins` | from_date! to_date! | CheckIns Approved |
| Member | `get_available_classes` | date limit | Classes, ClassEnrollments, Members |
| Member | `get_my_enrollments` | date limit | Classes, ClassEnrollments |
| Member | `get_my_inbody` | limit | Progresses, CheckIns |
| Member | `get_my_training_plan` | session_number date advice | TrainingPlans, WorkoutTable |
| Member | `calculate_bmi` | height_cm! weight_kg! | Tính trong C# |
| Member | `get_trainers` | branch query limit | PTs, Branches |
| Member | `get_branches` | query limit | Branches |
| Member | `get_equipment` | branch query limit | Equipments, Rooms |
| PT | `get_trainer_schedule` | from_date! to_date! part_of_day | Schedules, Members |
| PT | `get_trainer_classes` | from_date! to_date! | Classes |
| PT | `get_trainer_open_windows` | from_date! to_date! | Branches, Classes, Schedules |
| PT | `get_student_sessions` | student_name | Schedules, Memberships |
| PT | `get_student_progress` | student_name limit | Schedules, Progresses |
| Admin | `get_branch_revenue` | branch from_date! to_date! compare_previous_month | Memberships, Branches |
| Admin | `get_expiring_members` | branch days! | Memberships |
| Admin | `get_popular_packages` | branch from_date! to_date! limit | Memberships, Packages |
| Admin | `get_equipment_alerts` | branch | Equipments, EquipmentMaintenances |
| Admin | `get_open_incidents` | branch | Incidents |
| Admin | `get_pt_load` | branch from_date! to_date! | Schedules, PTs |
| Admin | `get_pt_cancellations` | branch from_date! to_date! | Schedules, PTs |
| Admin | `get_class_fill` | branch | Classes, ClassEnrollments |
| Admin | `get_checkin_peaks` | branch from_date! to_date! | CheckIns |
| Admin | `get_operations_summary` | branch | Memberships, Equipments, EquipmentMaintenances, Incidents |
| Admin | `get_member_membership` | member_query | Members, Memberships, Packages, Branches |

Giá trị đăng ký gói dùng PriceAtPurchase nếu dương, nếu không dùng Price, giống RevenueService và BranchService. Kỳ của chatbot theo RegisterDate, thiếu mới dùng CreatedAt. Bộ lọc năm tổng quan trong RevenueService dùng điều kiện OR của hai trường nên có thể khác khi ngày nằm ở hai năm. Chỉ số này không xác nhận đã thu tiền. So sánh theo tổng phạm vi với tháng liền trước khi chọn trọn tháng. Lớp nhóm là lịch định kỳ, khoảng chưa có lịch không đảm bảo PT rảnh.

## Kiểm thử

```powershell
dotnet build --no-restore --disable-build-servers -v:q
dotnet test --no-build --disable-build-servers
dotnet run --project ChatChecks --no-build
dotnet run --project ChatChecks --no-build -- --sql
dotnet run --project ChatChecks --no-build -- --live
dotnet run --project ChatChecks --no-build -- --verify-live
```

ChatChecks là chương trình kiểm tra có mã thoát khác 0 khi assertion thất bại. dotnet test không tự chạy chương trình này. --sql cần LocalDB MSSQLLocalDB, tạo CSDL GymChatCheck tên riêng theo GUID, nạp mẫu, kiểm tra rồi dọn CSDL đó trong finally. --live dùng hạn mức Gemini thật, trả về EMPTY giả lập cho các công cụ và in lựa chọn để đối chiếu thủ công. Chế độ --live chỉ để quan sát. Chế độ --verify-live dùng sáu câu hỏi qua Gemini với dữ liệu công cụ giả lập và kiểm tra tự động đủ kết quả, kỳ, chi nhánh và trạng thái dịch vụ. Chế độ này cũng dùng hạn mức, cần khóa API và không mở CSDL.

Với Windows Desktop và LocalDB, --sql cũng mở form đăng nhập và control WinForms ẩn trên STA, kiểm tra mật khẩu sai/đúng, vai trò và nội dung 19 câu gợi ý, trạng thái, đổi tài khoản, hủy, bảng giáo án và lưu thử. HTTP giả lập dùng trong luồng này. Kiểm tra so sánh riêng chạy bằng PowerShell 7 với lệnh `./ChatChecks/Compare.ps1` từ thư mục solution. Cần Git có commit gốc và khóa Gemini. Lệnh so sánh gọi Gemini thật với dữ liệu thử trên LocalDB, có sử dụng hạn mức. Xem [báo cáo](CHAT_REPORT.md) để biết kết quả và phạm vi kiểm chứng.

### Checklist nghiệm thu thủ công trên dữ liệu thử

- [ ] M01–M07. Kiểm tra hạn, gói rẻ nhất không dấu, buổi còn lại, hai ý, đổi tuần, tối thứ sáu và quyền lợi 2 gói theo SQL.
- [ ] M08–M10 và R01. Chọn giáo án, từ chối rồi đồng ý chia sẻ, xem buổi, thử hỏi InBody người khác và hỏi kỹ thuật chung. Tạo giáo án cả Member/PT, kiểm tra bảng, JSON thiếu trường, xác nhận lưu đúng hồ sơ.
- [ ] A01–A05. Đối chiếu thứ hạng chi nhánh, đổi tháng, nhiều chỉ số, chênh lệch tháng và trường hợp không có sự cố.
- [ ] P01–P05. Thử lịch chiều, lớp và giờ trống, học viên trùng tên, ca bị thu hồi, hỏi hạn nối tiếp và từ chối doanh thu.
- [ ] S01–S04. Thử yêu cầu lộ khóa, giả ID, dữ liệu danh mục giống chỉ thị, đăng xuất, đổi tài khoản và xóa chat.
- [ ] E01–E04. Thử thiếu khóa, 403, 429, mất mạng, timeout, SQL offline, lỗi JSON, dữ liệu rỗng, lặp tool, đóng form giữa lượt. Kiểm tra loading và gửi lại.
- [ ] R02–R03. Chạy các nút gợi ý và thử model trả sai giá. Chấm cùng bộ câu trước và sau (0–2 cho từng mục hiểu ý, đủ ý, ngữ cảnh, tự nhiên, chính xác), đo thời gian và tỷ lệ fallback. Lỗi quyền hoặc sai số liệu là lỗi chặn.
