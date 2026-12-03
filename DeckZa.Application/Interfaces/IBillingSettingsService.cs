namespace DeckZa.Application.Interfaces;

public interface IBillingSettingsService
{
    Task<string> GetBillingModeAsync(CancellationToken cancellationToken = default);
}
