using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MvcMovie.Data;
using MvcMovie.Models;

namespace MvcMovie.Controllers
{
    public class PersonController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PersonController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Person
        public async Task<IActionResult> Index(string? searchString, int pageNumber = 1)
        {
            ViewBag.SearchString = searchString;
            return View(await TaoDanhSachNguoi(searchString, pageNumber));
        }

        [HttpGet]
        public async Task<IActionResult> GetTableData(string? searchString, int pageNumber = 1)
        {
            var danhSach = await TaoDanhSachNguoi(searchString, pageNumber);
            return PartialView("_PersonTable", danhSach);
        }

        // GET: Person/Create
        public IActionResult Create()
        {
            return View();
        }

        [HttpGet]
        public IActionResult CreateModal()
        {
            return PartialView("_CreateModal", new Person());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAjax([Bind("PersonId,FullName,Address")] Person person)
        {
            if (!ModelState.IsValid)
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return PartialView("_CreateModal", person);
            }

            _context.Add(person);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Đã thêm người." });
        }

        // POST: Person/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("PersonId,FullName,Address")] Person person)
        {
            if (ModelState.IsValid)
            {
                _context.Add(person);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }
            return View(person);
        }

        // GET: Person/Edit/5
        public async Task<IActionResult> Edit(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var person = await _context.Person.FindAsync(id);
            if (person == null)
            {
                return NotFound();
            }
            return View(person);
        }

        [HttpGet]
        public async Task<IActionResult> EditModal(string id)
        {
            if (id == null)
                return NotFound();

            var person = await _context.Person.FindAsync(id);
            return person == null ? NotFound() : PartialView("_EditModal", person);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAjax(string id, [Bind("PersonId,FullName,Address")] Person person)
        {
            if (id != person.PersonId)
                ModelState.AddModelError(nameof(person.PersonId), "Mã người không hợp lệ.");

            if (!ModelState.IsValid)
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return PartialView("_EditModal", person);
            }

            try
            {
                _context.Update(person);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!PersonExists(person.PersonId))
                    return NotFound();
                throw;
            }

            return Json(new { success = true, message = "Đã cập nhật thông tin người." });
        }

        // POST: Person/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string id, [Bind("PersonId,FullName,Address")] Person person)
        {
            if (id != person.PersonId)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(person);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!PersonExists(person.PersonId))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }
            return View(person);
        }

        // GET: Person/Delete/5
        public async Task<IActionResult> Delete(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var person = await _context.Person
                .FirstOrDefaultAsync(m => m.PersonId == id);
            if (person == null)
            {
                return NotFound();
            }

            return View(person);
        }

        [HttpGet]
        public async Task<IActionResult> DeleteModal(string id)
        {
            if (id == null)
                return NotFound();

            var person = await _context.Person.FirstOrDefaultAsync(m => m.PersonId == id);
            return person == null ? NotFound() : PartialView("_DeleteModal", person);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAjax(string id)
        {
            var person = await _context.Person.FindAsync(id);
            if (person == null)
                return NotFound();

            _context.Person.Remove(person);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Đã xóa người." });
        }

        // POST: Person/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var person = await _context.Person.FindAsync(id);
            if (person != null)
            {
                _context.Person.Remove(person);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool PersonExists(string id)
        {
            return _context.Person.Any(e => e.PersonId == id);
        }

        private Task<PaginatedList<Person>> TaoDanhSachNguoi(string? searchString, int pageNumber)
        {
            var query = _context.Person.AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(searchString))
            {
                var keyword = searchString.Trim();
                query = query.Where(p => p.PersonId.Contains(keyword)
                    || p.FullName.Contains(keyword)
                    || p.Address.Contains(keyword));
            }

            return PaginatedList<Person>.CreateAsync(
                query.OrderBy(p => p.PersonId), pageNumber, 5);
        }
    }
}