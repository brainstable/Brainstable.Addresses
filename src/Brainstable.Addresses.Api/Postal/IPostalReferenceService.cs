using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Postal;

/// <summary>Локальная копия эталонного справочника индексов Почты России.</summary>
public interface IPostalReferenceService
{
    Task<PostalCodeLookupResponse> LookupAsync(string index, CancellationToken cancellationToken);

    Task<PostalReferenceStatusResponse> GetStatusAsync(CancellationToken cancellationToken);

    Task<PostalReferenceStatusResponse> RefreshAsync(CancellationToken cancellationToken);
}
