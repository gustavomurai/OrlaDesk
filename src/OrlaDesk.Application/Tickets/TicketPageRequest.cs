namespace OrlaDesk.Application.Tickets;

public sealed class TicketPageRequest
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    private TicketPageRequest(int page, int pageSize, int offset)
    {
        Page = page;
        PageSize = pageSize;
        Offset = offset;
    }

    public int Page { get; }
    public int PageSize { get; }
    public int Offset { get; }

    public static TicketPageRequest? TryCreate(int page = DefaultPage, int pageSize = DefaultPageSize)
    {
        if (page < 1 || pageSize is < 1 or > MaxPageSize)
        {
            return null;
        }

        var offset = (page - 1L) * pageSize;
        return offset <= int.MaxValue ? new TicketPageRequest(page, pageSize, (int)offset) : null;
    }
}
