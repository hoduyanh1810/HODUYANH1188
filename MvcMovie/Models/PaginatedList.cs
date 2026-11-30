using Microsoft.EntityFrameworkCore;

namespace MvcMovie.Models
{
    public class PaginatedList<T> : List<T>
    {
        public int PageIndex { get; }
        public int TotalPages { get; }
        public int TotalItems { get; }
        public bool HasPreviousPage => PageIndex > 1;
        public bool HasNextPage => PageIndex < TotalPages;

        private PaginatedList(List<T> items, int count, int pageIndex, int pageSize)
            : base(items)
        {
            TotalItems = count;
            TotalPages = (int)Math.Ceiling(count / (double)pageSize);
            PageIndex = TotalPages == 0 ? 1 : Math.Clamp(pageIndex, 1, TotalPages);
        }

        public static async Task<PaginatedList<T>> CreateAsync(
            IQueryable<T> source, int pageIndex, int pageSize)
        {
            if (pageSize < 1)
                throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be greater than zero.");

            var count = await source.CountAsync();
            var totalPages = (int)Math.Ceiling(count / (double)pageSize);
            var validPageIndex = totalPages == 0 ? 1 : Math.Clamp(pageIndex, 1, totalPages);
            var items = await source.Skip((validPageIndex - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return new PaginatedList<T>(items, count, validPageIndex, pageSize);
        }
    }
}