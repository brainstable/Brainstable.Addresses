namespace Brainstable.Addresses.Fias;

internal interface IFiasTokenProvider
{
    Task<string> GetTokenAsync(CancellationToken cancellationToken);

    void Invalidate();
}
