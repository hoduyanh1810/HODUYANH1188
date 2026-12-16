using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcMovie.Data;
using MvcMovie.Models;

namespace MvcMovie.Controllers;

public sealed class KhoaController : Controller
{
    private readonly ApplicationDbContext _db;

    public KhoaController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var departments = await _db.Khoa.AsNoTracking()
            .OrderBy(item => item.MaKhoa)
            .ToListAsync();
        return View(departments);
    }

    public IActionResult Create() => View(new Khoa());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind("MaKhoa,TenKhoa")] Khoa department)
    {
        department.MaKhoa = department.MaKhoa?.Trim() ?? string.Empty;
        department.TenKhoa = department.TenKhoa?.Trim() ?? string.Empty;
        if (await _db.Khoa.AnyAsync(item => item.MaKhoa == department.MaKhoa))
            ModelState.AddModelError(nameof(department.MaKhoa), "Mã khoa đã tồn tại.");

        if (!ModelState.IsValid)
            return View(department);

        _db.Khoa.Add(department);
        try
        {
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
        catch (DbUpdateException)
        {
            ModelState.AddModelError(nameof(department.MaKhoa), "Không thể thêm khoa; mã khoa có thể đã được tạo đồng thời.");
            return View(department);
        }
    }

    public async Task<IActionResult> Edit(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        var department = await _db.Khoa.FindAsync(id);
        return department is null ? NotFound() : View(department);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(string id, [Bind("MaKhoa,TenKhoa")] Khoa department)
    {
        if (id != department.MaKhoa) return NotFound();
        department.TenKhoa = department.TenKhoa?.Trim() ?? string.Empty;
        if (!ModelState.IsValid) return View(department);

        var current = await _db.Khoa.FindAsync(id);
        if (current is null) return NotFound();
        current.TenKhoa = department.TenKhoa.Trim();
        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Delete(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return NotFound();
        var department = await _db.Khoa.AsNoTracking()
            .FirstOrDefaultAsync(item => item.MaKhoa == id);
        if (department is null) return NotFound();
        ViewBag.HasStudents = await _db.SinhVien.AnyAsync(student => student.MaKhoa == id);
        return View(department);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var department = await _db.Khoa.FindAsync(id);
        if (department is null) return NotFound();
        if (await _db.SinhVien.AnyAsync(student => student.MaKhoa == id))
        {
            TempData["KhoaError"] = $"Không thể xóa khoa {id} vì đang có sinh viên tham chiếu. Hãy chuyển hoặc xóa sinh viên trước.";
            return RedirectToAction(nameof(Index));
        }

        _db.Khoa.Remove(department);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["KhoaError"] = $"Không thể xóa khoa {id} vì có dữ liệu liên quan được thêm đồng thời.";
        }
        return RedirectToAction(nameof(Index));
    }
}
