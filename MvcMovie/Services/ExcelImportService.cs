using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using MvcMovie.Data;
using MvcMovie.Models;

namespace MvcMovie.Services;

public sealed class ExcelImportService
{
    private const long MaximumFileSize = 10 * 1024 * 1024;
    private const int MaximumDataRows = 5000;
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(20);
    private readonly ApplicationDbContext _db;
    private readonly IMemoryCache _cache;

    public ExcelImportService(ApplicationDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public static bool TryGetEntity(string? value, out string entity, out string title, out string[] headers)
    {
        entity = value?.Trim() ?? string.Empty;
        switch (entity.ToLowerInvariant())
        {
            case "person":
            case "persons":
                entity = "Person";
                title = "Người";
                headers = new[] { "PersonId", "FullName", "Address" };
                return true;
            case "khoa":
                entity = "Khoa";
                title = "Khoa";
                headers = new[] { "MaKhoa", "TenKhoa" };
                return true;
            case "sinhvien":
            case "sinh viên":
                entity = "SinhVien";
                title = "Sinh viên";
                headers = new[] { "MaSinhVien", "HoTen", "MaKhoa" };
                return true;
            default:
                title = string.Empty;
                headers = Array.Empty<string>();
                return false;
        }
    }

    public byte[] CreateTemplate(string entity)
    {
        if (!TryGetEntity(entity, out entity, out _, out var headers))
            throw new ArgumentException("Bảng nhập không hợp lệ.", nameof(entity));

        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("Data");
        for (var index = 0; index < headers.Length; index++)
        {
            var cell = worksheet.Cell(1, index + 1);
            cell.Value = headers[index];
            worksheet.Column(index + 1).Style.NumberFormat.Format = "@";
            worksheet.Column(index + 1).Width = headers[index] switch
            {
                "Address" or "HoTen" or "FullName" or "TenKhoa" => 32,
                _ => 18
            };
        }

        worksheet.Row(1).Style.Font.Bold = true;
        worksheet.Row(1).Style.Fill.BackgroundColor = XLColor.LightBlue;
        worksheet.SheetView.FreezeRows(1);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<ExcelImportPreviewViewModel> PreviewAsync(
        string entity, IFormFile? file, string ownerId, CancellationToken cancellationToken = default)
    {
        if (!TryGetEntity(entity, out entity, out var title, out var headers))
            throw new InvalidDataException("Bảng dữ liệu không hợp lệ.");
        if (file is null || file.Length == 0)
            throw new InvalidDataException("Vui lòng chọn file Excel có dữ liệu.");
        if (file.Length > MaximumFileSize)
            throw new InvalidDataException("Dung lượng file vượt quá giới hạn 10 MB.");
        if (!string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Chỉ chấp nhận file Excel định dạng .xlsx.");

        using var stream = file.OpenReadStream();
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new InvalidDataException("File Excel không có worksheet.");
        var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;
        var lastColumn = worksheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        if (lastRow == 0 || lastColumn != headers.Length)
            throw new InvalidDataException($"File phải có đúng {headers.Length} cột theo mẫu.");

        for (var column = 0; column < headers.Length; column++)
        {
            var actual = worksheet.Cell(1, column + 1).GetFormattedString().Trim();
            if (!string.Equals(actual, headers[column], StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException($"Tiêu đề cột {column + 1} phải là '{headers[column]}'. Tải mẫu để xem đúng cấu trúc.");
        }

        var rows = new List<ParsedRow>();
        var dataRowCount = 0;
        for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var values = new string[headers.Length];
            var hasValue = false;
            for (var column = 0; column < headers.Length; column++)
            {
                var cell = worksheet.Cell(rowNumber, column + 1);
                if (cell.HasFormula)
                    values[column] = "#FORMULA#";
                else
                    values[column] = cell.GetFormattedString().Trim();
                hasValue |= values[column].Length > 0;
            }

            if (!hasValue)
                continue;
            if (++dataRowCount > MaximumDataRows)
                throw new InvalidDataException($"File vượt quá giới hạn {MaximumDataRows} dòng dữ liệu.");

            var parsed = new ParsedRow(rowNumber, values);
            ValidateRow(entity, parsed);
            rows.Add(parsed);
        }

        if (rows.Count == 0)
            throw new InvalidDataException("File không có dòng dữ liệu. Hãy nhập dữ liệu từ dòng 2.");

        var duplicateGroups = rows
            .Where(row => row.Errors.Count == 0)
            .GroupBy(row => GetKey(entity, row.Values), StringComparer.Ordinal)
            .Where(group => group.Count() > 1);
        foreach (var group in duplicateGroups)
        {
            var duplicateLines = string.Join(", ", group.Select(row => row.LineNumber));
            foreach (var row in group)
                row.Errors.Add($"Khóa '{group.Key}' bị lặp trong file (dòng {duplicateLines}).");
        }

        var existingKeys = await GetExistingKeysAsync(entity, cancellationToken);
        var departmentCodes = entity == "SinhVien"
            ? (await _db.Khoa.AsNoTracking().Select(department => department.MaKhoa).ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);

        // Kiểm tra khóa ngoại và đánh dấu khóa đã tồn tại để người dùng chọn chế độ ghi phù hợp.
        foreach (var row in rows.Where(row => row.Errors.Count == 0))
        {
            if (entity == "SinhVien" && !departmentCodes.Contains(row.Values[2]))
            {
                row.Errors.Add($"Mã khoa '{row.Values[2]}' không tồn tại. Hãy nhập Khoa trước.");
                continue;
            }
            row.ExistingKey = existingKeys.Contains(GetKey(entity, row.Values));
        }

        var previewRows = rows.Select(row => new ExcelImportRowViewModel
        {
            RowNumber = row.LineNumber,
            Values = string.Join(" | ", row.Values),
            IsValid = row.Errors.Count == 0,
            ExistingKey = row.ExistingKey,
            Errors = row.Errors
        }).ToList();
        var validRows = rows.Where(row => row.Errors.Count == 0).ToList();
        var result = new ExcelImportPreviewViewModel
        {
            Entity = entity,
            EntityTitle = title,
            ValidCount = validRows.Count,
            ErrorCount = rows.Count - validRows.Count,
            Rows = previewRows
        };

        if (validRows.Count > 0)
        {
            var token = Guid.NewGuid().ToString("N");
            _cache.Set(CacheKey(token), new PendingImport(entity, ownerId,
                    validRows.Select(row => new PendingRow(row.LineNumber, row.Values)).ToList()),
                new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = PreviewLifetime });
            result.Token = token;
        }

        return result;
    }

    public async Task<ExcelImportCommitViewModel> CommitAsync(
        string token, string entity, string mode, string ownerId, CancellationToken cancellationToken = default)
    {
        if (!TryGetEntity(entity, out entity, out var title, out _))
            throw new InvalidDataException("Bảng dữ liệu không hợp lệ.");
        if (mode is not ("Append" or "Overwrite"))
            throw new InvalidDataException("Vui lòng chọn Ghi bổ sung hoặc Ghi đè dữ liệu.");
        if (!_cache.TryGetValue(CacheKey(token), out PendingImport? pending)
            || pending is null
            || pending.Entity != entity
            || pending.OwnerId != ownerId)
            throw new InvalidDataException("Phiên xem trước đã hết hạn hoặc không thuộc tài khoản hiện tại. Vui lòng tải và kiểm tra file lại.");

        var result = new ExcelImportCommitViewModel { Entity = entity, EntityTitle = title };
        if (pending.Rows.Count == 0)
            throw new InvalidDataException("Không có dòng hợp lệ để ghi.");

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var people = entity == "Person"
                ? (await _db.Person.ToListAsync(cancellationToken)).ToDictionary(item => item.PersonId, StringComparer.Ordinal)
                : new Dictionary<string, Person>(StringComparer.Ordinal);
            var departments = entity == "Khoa"
                ? (await _db.Khoa.ToListAsync(cancellationToken)).ToDictionary(item => item.MaKhoa, StringComparer.Ordinal)
                : new Dictionary<string, Khoa>(StringComparer.Ordinal);
            var students = entity == "SinhVien"
                ? (await _db.SinhVien.ToListAsync(cancellationToken)).ToDictionary(item => item.MaSinhVien, StringComparer.Ordinal)
                : new Dictionary<string, SinhVien>(StringComparer.Ordinal);
            var added = 0;
            var updated = 0;
            foreach (var row in pending.Rows)
            {
                var key = GetKey(entity, row.Values);
                switch (entity)
                {
                    case "Person":
                    {
                        people.TryGetValue(key, out var current);
                        if (current is not null && mode == "Append")
                        {
                            result.Errors.Add($"Dòng {row.LineNumber}: PersonId '{key}' đã tồn tại; không ghi bổ sung.");
                            continue;
                        }
                        if (current is null)
                        {
                            current = new Person { PersonId = key, FullName = row.Values[1], Address = row.Values[2] };
                            _db.Person.Add(current);
                            people.Add(key, current);
                            added++;
                        }
                        else
                        {
                            current.FullName = row.Values[1];
                            current.Address = row.Values[2];
                            updated++;
                        }
                        break;
                    }
                    case "Khoa":
                    {
                        departments.TryGetValue(key, out var current);
                        if (current is not null && mode == "Append")
                        {
                            result.Errors.Add($"Dòng {row.LineNumber}: Mã khoa '{key}' đã tồn tại; không ghi bổ sung.");
                            continue;
                        }
                        if (current is null)
                        {
                            current = new Khoa { MaKhoa = key, TenKhoa = row.Values[1] };
                            _db.Khoa.Add(current);
                            departments.Add(key, current);
                            added++;
                        }
                        else
                        {
                            // Cập nhật theo khóa chính; tuyệt đối không xóa Khoa đang được SinhVien tham chiếu.
                            current.TenKhoa = row.Values[1];
                            updated++;
                        }
                        break;
                    }
                    case "SinhVien":
                    {
                        students.TryGetValue(key, out var current);
                        if (current is not null && mode == "Append")
                        {
                            result.Errors.Add($"Dòng {row.LineNumber}: Mã sinh viên '{key}' đã tồn tại; không ghi bổ sung.");
                            continue;
                        }
                        if (current is null)
                        {
                            current = new SinhVien { MaSinhVien = key, HoTen = row.Values[1], MaKhoa = row.Values[2] };
                            _db.SinhVien.Add(current);
                            students.Add(key, current);
                            added++;
                        }
                        else
                        {
                            current.HoTen = row.Values[1];
                            current.MaKhoa = row.Values[2];
                            updated++;
                        }
                        break;
                    }
                }
            }

            await _db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            result.AddedCount = added;
            result.UpdatedCount = updated;
            result.ErrorCount = result.Errors.Count;
            _cache.Remove(CacheKey(token));
            return result;
        }
        catch (Exception exception)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            _db.ChangeTracker.Clear();
            if (exception is OperationCanceledException)
                throw;
            result.AddedCount = 0;
            result.UpdatedCount = 0;
            result.Errors.Add("Giao dịch đã rollback; không có dữ liệu nào được ghi. Có thể khóa ngoại hoặc ràng buộc dữ liệu đã thay đổi sau khi xem trước. Chi tiết: " + exception.GetBaseException().Message);
            result.ErrorCount = pending.Rows.Count;
            return result;
        }
    }

    private async Task<HashSet<string>> GetExistingKeysAsync(string entity, CancellationToken cancellationToken)
    {
        return entity switch
        {
            "Person" => (await _db.Person.AsNoTracking().Select(item => item.PersonId).ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.Ordinal),
            "Khoa" => (await _db.Khoa.AsNoTracking().Select(item => item.MaKhoa).ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.Ordinal),
            "SinhVien" => (await _db.SinhVien.AsNoTracking().Select(item => item.MaSinhVien).ToListAsync(cancellationToken))
                .ToHashSet(StringComparer.Ordinal),
            _ => new HashSet<string>(StringComparer.Ordinal)
        };
    }

    private static void ValidateRow(string entity, ParsedRow row)
    {
        foreach (var value in row.Values)
        {
            if (value == "#FORMULA#")
            {
                row.Errors.Add("Không chấp nhận ô chứa công thức Excel; hãy dán giá trị tĩnh.");
                return;
            }
        }

        switch (entity)
        {
            case "Person":
                Required(row, 0, "PersonId");
                Required(row, 1, "FullName");
                Required(row, 2, "Address");
                break;
            case "Khoa":
                Required(row, 0, "MaKhoa");
                Required(row, 1, "TenKhoa");
                if (row.Values[0].Length > 2) row.Errors.Add("MaKhoa tối đa 2 ký tự.");
                if (row.Values[1].Length > 100) row.Errors.Add("TenKhoa tối đa 100 ký tự.");
                break;
            case "SinhVien":
                Required(row, 0, "MaSinhVien");
                Required(row, 1, "HoTen");
                Required(row, 2, "MaKhoa");
                if (!Regex.IsMatch(row.Values[0], "^\\d{10}$", RegexOptions.CultureInvariant))
                    row.Errors.Add("MaSinhVien phải gồm đúng 10 chữ số; hãy định dạng cột là Text để giữ số 0 đầu.");
                if (row.Values[1].Length > 100) row.Errors.Add("HoTen tối đa 100 ký tự.");
                if (row.Values[2].Length > 2) row.Errors.Add("MaKhoa tối đa 2 ký tự.");
                break;
        }
    }

    private static void Required(ParsedRow row, int index, string column)
    {
        if (string.IsNullOrWhiteSpace(row.Values[index]))
            row.Errors.Add($"{column} là trường bắt buộc.");
    }

    private static string GetKey(string entity, string[] values) => values[0].Trim();
    private static string CacheKey(string token) => "excel-import:" + token;

    private sealed class ParsedRow(int lineNumber, string[] values)
    {
        public int LineNumber { get; } = lineNumber;
        public string[] Values { get; } = values;
        public List<string> Errors { get; } = new();
        public bool ExistingKey { get; set; }
    }

    private sealed record PendingRow(int LineNumber, string[] Values);
    private sealed record PendingImport(string Entity, string OwnerId, List<PendingRow> Rows);
}
