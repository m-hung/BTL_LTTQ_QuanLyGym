-- Thêm cột LastLogin vào bảng Accounts để ghi nhận lần đăng nhập cuối
IF COL_LENGTH('Accounts', 'LastLogin') IS NULL
BEGIN
    ALTER TABLE Accounts ADD LastLogin DATETIME NULL;
END
GO
