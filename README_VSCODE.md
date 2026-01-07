# Hướng dẫn cài đặt và chạy dự án trong VS Code

## Yêu cầu hệ thống

### 1. Cài đặt .NET SDK 9.0
- Tải và cài đặt từ: https://dotnet.microsoft.com/download/dotnet/9.0
- Kiểm tra đã cài đặt: `dotnet --version` (phải >= 9.0.0)

### 2. Cài đặt SQL Server LocalDB
- SQL Server LocalDB thường được cài kèm với Visual Studio
- Hoặc tải SQL Server Express với LocalDB từ: https://www.microsoft.com/sql-server/sql-server-downloads
- Kiểm tra LocalDB đang chạy: `sqllocaldb info MSSQLLocalDB`

### 3. Cài đặt Entity Framework Core Tools
Chạy lệnh sau để cài đặt EF Core tools:
```bash
dotnet tool install --global dotnet-ef
```

Kiểm tra đã cài đặt:
```bash
dotnet ef --version
```

## Cài đặt VS Code Extensions

Mở VS Code và cài đặt các extension được recommend (VS Code sẽ tự động gợi ý):
- **C# Dev Kit** (ms-dotnettools.csdevkit) - Quan trọng nhất
- **C#** (ms-dotnettools.csharp) - Hỗ trợ C# và debugging
- **.NET Install Tool** (ms-dotnettools.vscode-dotnet-runtime) - Tự động cài .NET runtime

Hoặc cài đặt tất cả bằng cách:
1. Mở Command Palette (Ctrl+Shift+P)
2. Chọn "Extensions: Show Recommended Extensions"
3. Cài đặt tất cả các extension được recommend

## Cấu hình dự án

### 1. Khôi phục packages
```bash
cd WebApplication1
dotnet restore
```

### 2. Cập nhật database
```bash
dotnet ef database update
```

### 3. Đảm bảo SQL LocalDB đang chạy
```bash
sqllocaldb start MSSQLLocalDB
```

## Chạy dự án

### Cách 1: Sử dụng VS Code Debug (Khuyến nghị)
1. Mở file `Program.cs` hoặc bất kỳ file `.cs` nào
2. Nhấn F5 hoặc vào menu Run > Start Debugging
3. Chọn ".NET Core Launch (web)"
4. Ứng dụng sẽ tự động build và chạy

### Cách 2: Sử dụng Terminal
```bash
cd WebApplication1
dotnet run
```

### Cách 3: Sử dụng Watch (tự động reload khi code thay đổi)
1. Mở Command Palette (Ctrl+Shift+P)
2. Chọn "Tasks: Run Task"
3. Chọn "watch"

## Các lệnh hữu ích

### Build project
- Nhấn Ctrl+Shift+B hoặc chạy task "build"

### Tạo migration mới
1. Mở Command Palette (Ctrl+Shift+P)
2. Chọn "Tasks: Run Task"
3. Chọn "ef-migration-add"
4. Nhập tên migration

### Cập nhật database
1. Mở Command Palette (Ctrl+Shift+P)
2. Chọn "Tasks: Run Task"
3. Chọn "ef-database-update"

## Xử lý lỗi thường gặp

### Lỗi: "Cannot connect to database"
1. Kiểm tra SQL LocalDB đang chạy:
   ```bash
   sqllocaldb info MSSQLLocalDB
   ```
2. Nếu không chạy, khởi động:
   ```bash
   sqllocaldb start MSSQLLocalDB
   ```
3. Chạy lại migration:
   ```bash
   dotnet ef database update
   ```

### Lỗi: "dotnet ef command not found"
Cài đặt EF Core tools:
```bash
dotnet tool install --global dotnet-ef
```

### Lỗi: "OmniSharp not working"
1. Mở Command Palette (Ctrl+Shift+P)
2. Chọn "OmniSharp: Restart OmniSharp"
3. Hoặc reload VS Code window (Ctrl+Shift+P > "Developer: Reload Window")

## Cấu trúc thư mục quan trọng

- `.vscode/` - Cấu hình VS Code (launch.json, tasks.json, extensions.json)
- `WebApplication1/` - Thư mục dự án chính
- `WebApplication1/appsettings.json` - Cấu hình connection string
- `WebApplication1/Migrations/` - Database migrations
- `WebApplication1/Data/` - ApplicationDbContext và SeedData

## Ports mặc định

- HTTP: http://localhost:5044
- HTTPS: https://localhost:7124

Có thể thay đổi trong `Properties/launchSettings.json`

