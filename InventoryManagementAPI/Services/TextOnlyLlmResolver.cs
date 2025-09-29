using InventoryTrackerApp.Core.Models;
using Microsoft.Extensions.Logging;

namespace InventoryManagementAPI.Services;

public interface ITextOnlyLlmResolver
{
    Task<CanonicalResolution?> ResolveAsync(ProductCandidate candidate, CancellationToken cancellationToken = default);
}

public sealed class NoOpTextOnlyLlmResolver : ITextOnlyLlmResolver
{
    private readonly ILogger<NoOpTextOnlyLlmResolver> _logger;

    public NoOpTextOnlyLlmResolver(ILogger<NoOpTextOnlyLlmResolver> logger)
    {
        _logger = logger;
    }

    public Task<CanonicalResolution?> ResolveAsync(ProductCandidate candidate, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Invoking placeholder text-only LLM resolver for {ProductCore}.", candidate.ProductCore);
        return Task.FromResult<CanonicalResolution?>(null);
    }
}
