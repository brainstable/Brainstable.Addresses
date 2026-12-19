using Brainstable.Addresses.Contracts;

namespace Brainstable.Addresses.Normalization;

/// <summary>Нормализует российский адрес, записанный в свободной форме.</summary>
public interface IAddressNormalizer
{
    NormalizeAddressResponse Normalize(string address);
}
