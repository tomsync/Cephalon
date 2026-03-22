namespace Cephalon.Core.Contracts;

public sealed record OutboxFailure(
    OutboxEnvelope Envelope,
    string Error
);
