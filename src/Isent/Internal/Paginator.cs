using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Isent.Internal;

internal static class Paginator
{
    /// <summary>
    /// Every item of a paginated list, page by page: after each page that says <c>has_more</c>, the next asks for the
    /// items <c>after</c> the last id, keeping the other query parameters.
    /// </summary>
    internal static async IAsyncEnumerable<T> PaginateAsync<T, TRequest>(
        TRequest request,
        Func<TRequest, CancellationToken, Task<IsentList<T>>> page,
        Func<T, string> id,
        [EnumeratorCancellation] CancellationToken cancellationToken)
        where TRequest : PageRequest
    {
        var current = request;
        while (true)
        {
            var list = await page(current, cancellationToken).ConfigureAwait(false);
            foreach (var item in list.Data)
            {
                yield return item;
            }

            if (!list.HasMore || list.Data.Count == 0)
            {
                yield break;
            }

            current = (TRequest)((PageRequest)current with { After = id(list.Data[list.Data.Count - 1]) });
        }
    }
}
