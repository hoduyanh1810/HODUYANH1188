using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using MvcMovie.Models;
using MvcMovie.Services;

namespace MvcMovie.Controllers;

public sealed class ExcelImportController : Controller
{
    private const string ExcelContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private readonly ExcelImportService _importService;
    private readonly ILogger<ExcelImportController> _logger;

    public ExcelImportController(ExcelImportService importService, ILogger<ExcelImportController> logger)
    {
        _importService = importService;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Index(string entity)
    {
        if (!ExcelImportService.TryGetEntity(entity, out var normalized, out var title, out _))
            return BadRequest("Bảng nghiệp vụ không hợp lệ.");

        return View(new ExcelImportPreviewViewModel { Entity = normalized, EntityTitle = title });
    }

    [HttpGet]
    public IActionResult Template(string entity)
    {
        if (!ExcelImportService.TryGetEntity(entity, out var normalized, out _, out _))
            return BadRequest("Bảng nghiệp vụ không hợp lệ.");

        var bytes = _importService.CreateTemplate(normalized);
        return File(bytes, ExcelContentType, $"MauNhap_{normalized}.xlsx");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Preview(string entity, IFormFile? file, CancellationToken cancellationToken)
    {
        if (!ExcelImportService.TryGetEntity(entity, out var normalized, out var title, out _))
            return BadRequest("Bảng nghiệp vụ không hợp lệ.");

        try
        {
            var preview = await _importService.PreviewAsync(normalized, file, CurrentOwnerId(), cancellationToken);
            return View("Index", preview);
        }
        catch (InvalidDataException exception)
        {
            return View("Index", new ExcelImportPreviewViewModel
            {
                Entity = normalized,
                EntityTitle = title,
                ErrorMessage = exception.Message
            });
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "Không thể đọc file Excel cho bảng {Entity}.", normalized);
            return View("Index", new ExcelImportPreviewViewModel
            {
                Entity = normalized,
                EntityTitle = title,
                ErrorMessage = "File Excel không đọc được hoặc không đúng định dạng .xlsx. Vui lòng tải mẫu và thử lại."
            });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Commit(
        string token, string entity, string mode, bool confirmed, CancellationToken cancellationToken)
    {
        if (!ExcelImportService.TryGetEntity(entity, out var normalized, out var title, out _))
            return BadRequest("Bảng nghiệp vụ không hợp lệ.");

        if (!confirmed)
        {
            return View("Index", new ExcelImportPreviewViewModel
            {
                Entity = normalized,
                EntityTitle = title,
                Token = token,
                ErrorMessage = "Bạn phải đánh dấu xác nhận rõ chế độ ghi trước khi thực hiện."
            });
        }

        try
        {
            var result = await _importService.CommitAsync(token, normalized, mode, CurrentOwnerId(), cancellationToken);
            return View("Result", result);
        }
        catch (InvalidDataException exception)
        {
            return View("Index", new ExcelImportPreviewViewModel
            {
                Entity = normalized,
                EntityTitle = title,
                ErrorMessage = exception.Message
            });
        }
    }

    private string CurrentOwnerId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
}
