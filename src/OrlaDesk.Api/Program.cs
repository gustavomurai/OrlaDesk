using System.ComponentModel.DataAnnotations;
using OrlaDesk.Api.Security;
using OrlaDesk.Application.Tickets;
using OrlaDesk.Infrastructure.Identity;
using OrlaDesk.Infrastructure.Persistence;

var bootstrapRequested = args.FirstOrDefault() == "--provision-first-admin";
var builder = WebApplication.CreateBuilder(bootstrapRequested ? [] : args);

builder.Services.AddControllersWithViews().AddJsonOptions(options => options.AllowInputFormatterExceptionMessages = false);
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.AddOrlaDeskPersistence(builder.Configuration);
builder.Services.AddOrlaDeskIdentity();
builder.Services.AddScoped<TicketQueries>();
builder.Services.AddScoped<TicketCreation>();
builder.Services.AddScoped<TicketComments>();
builder.Services.AddScoped<TicketOperations>();
builder.Services.AddSingleton(TimeProvider.System);

var app = builder.Build();

if (bootstrapRequested)
{
    await using var bootstrapApp = app;
    if (args is not [_, var email] || email.Length > 254 || !new EmailAddressAttribute().IsValid(email))
    {
        Console.Error.WriteLine("Usage: --provision-first-admin <confirmed-requester-email>");
        return 2;
    }

    try
    {
        await using var scope = app.Services.CreateAsyncScope();
        var accounts = scope.ServiceProvider.GetRequiredService<IdentityAccounts>();
        if (await accounts.ProvisionFirstAdminAsync(email, CancellationToken.None))
        {
            Console.WriteLine("The first administrator was provisioned.");
            return 0;
        }
    }
    catch (Exception)
    {
        Console.Error.WriteLine("The administrator could not be provisioned. Check application and database configuration.");
        return 1;
    }

    Console.Error.WriteLine("No administrator was provisioned. A confirmed Requester and an empty Admin role are required.");
    return 1;
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();

await app.RunAsync();
return 0;

public partial class Program;
