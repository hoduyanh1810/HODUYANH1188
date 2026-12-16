namespace MvcMovie.Models;

public sealed class ExcelImportPreviewViewModel
{
    public string Entity { get; set; } = string.Empty;
    public string EntityTitle { get; set; } = string.Empty;
    public string? Token { get; set; }
    public int ValidCount { get; set; }
    public int ErrorCount { get; set; }
    public string? ErrorMessage { get; set; }
    public List<ExcelImportRowViewModel> Rows { get; set; } = new();
}

public sealed class ExcelImportRowViewModel
{
    public int RowNumber { get; set; }
    public string Values { get; set; } = string.Empty;
    public bool IsValid { get; set; }
    public bool ExistingKey { get; set; }
    public List<string> Errors { get; set; } = new();
}

public sealed class ExcelImportCommitViewModel
{
    public string Entity { get; set; } = string.Empty;
    public string EntityTitle { get; set; } = string.Empty;
    public int AddedCount { get; set; }
    public int UpdatedCount { get; set; }
    public int ErrorCount { get; set; }
    public List<string> Errors { get; set; } = new();
}
