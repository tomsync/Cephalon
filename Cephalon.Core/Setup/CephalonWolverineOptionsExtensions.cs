using Cephalon.Core.Interfaces;
using Cephalon.Core.Middleware;
using Cephalon.Core.Infrastructures;
using Cephalon.Extensions.Behaviors;
using Wolverine;
using Wolverine.Runtime.Handlers;

namespace Cephalon.Core.Setup;

public static class CephalonWolverineOptionsExtensions
{
    public static WolverineOptions UseCephalonTransactions(this WolverineOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        options.Discovery.IncludeAssembly(typeof(RecordHistoryMessageHandler).Assembly);
        options.Policies.AddMiddleware<EfTxOutboxMiddleware>(RequiresCephalonTransaction);
        return options;
    }

    private static bool RequiresCephalonTransaction(HandlerChain chain)
    {
        var messageType = chain.MessageType;
        return typeof(ITransactional).IsAssignableFrom(messageType)
            || messageType.GetCustomAttributes(typeof(TransactionalAttribute), inherit: true).Length > 0;
    }
}
