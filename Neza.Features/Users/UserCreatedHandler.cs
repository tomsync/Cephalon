using Microsoft.Extensions.Logging;

namespace Neza.Features.Users;

public static class UserCreatedHandler
{
    public static void Handle(UserCreated message, ILoggerFactory loggerFactory)
    {
        var logger = loggerFactory.CreateLogger("UserCreatedHandler");
        logger.LogInformation("Processed UserCreated outbox event for {user_id} ({email})", message.id, message.email);
    }
}
