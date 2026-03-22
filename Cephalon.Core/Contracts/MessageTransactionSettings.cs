using System.Data;

namespace Cephalon.Core.Contracts;

public readonly record struct MessageTransactionSettings(
    bool IsTransactional,
    IsolationLevel IsolationLevel,
    bool UseOutbox);
