using EByte.Fily.Contracts.Identity;
using EByte.Fily.Contracts.Search;

namespace EByte.Fily.Host.Tests.Fakes;

/// <summary>A search provider that always fails, for tests.</summary>
internal sealed class FailingSearchProvider : ISearchProvider
{
    public Task<IReadOnlyList<SearchResult>> SearchAsync(string text, UserAccount userAccount, int limit, CancellationToken cancellationToken)
    {
        throw new InvalidOperationException("The search index is gone.");
    }
}
