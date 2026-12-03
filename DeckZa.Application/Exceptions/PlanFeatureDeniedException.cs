namespace DeckZa.Application.Exceptions;

public class PlanFeatureDeniedException : Exception
{
    public PlanFeatureDeniedException(string message) : base(message)
    {
    }
}
