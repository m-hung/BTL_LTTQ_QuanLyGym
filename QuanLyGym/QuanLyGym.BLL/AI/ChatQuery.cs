using Microsoft.EntityFrameworkCore;

namespace QuanLyGym.BLL.Services;

internal sealed class ChatQueryLimitException() : Exception(
    "Phạm vi tra cứu quá rộng. Hãy chọn một chi nhánh hoặc khoảng thời gian ngắn hơn.");

internal static class ChatQuery
{
    // Never compute an aggregate, ownership match or ranking from a truncated page.
    internal static async Task<List<T>> ReadCompleteAsync<T>(this IQueryable<T> query, CancellationToken token, int maximum = 1000)
    {
        var rows = await query.Take(maximum + 1).ToListAsync(token);
        if (rows.Count > maximum) throw new ChatQueryLimitException();
        return rows;
    }
}
