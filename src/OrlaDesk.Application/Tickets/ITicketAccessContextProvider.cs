namespace OrlaDesk.Application.Tickets;

public interface ITicketAccessContextProvider
{
    TicketAccessContext? GetCurrent();
}
