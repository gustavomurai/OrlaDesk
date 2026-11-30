namespace OrlaDesk.Application.Tickets;

public interface ITicketCreationContextProvider
{
    Guid? GetRequesterId();
}
