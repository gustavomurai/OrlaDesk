namespace OrlaDesk.Domain.Tickets;

internal static class TicketText
{
    internal static void Validate(string value, int minimumLength, int maximumLength, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);

        if (value.Length < minimumLength || value.Length > maximumLength)
        {
            throw new ArgumentOutOfRangeException(
                parameterName, $"Text must contain between {minimumLength} and {maximumLength} characters.");
        }
    }
}
