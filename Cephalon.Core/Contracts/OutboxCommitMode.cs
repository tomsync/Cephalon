namespace Cephalon.Core.Contracts;

public enum OutboxCommitMode
{
    WithinWriteTransaction,
    AfterWriteCommit,
}
