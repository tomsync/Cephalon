using Cephalon.Core.Contracts;

namespace Cephalon.Core.Interfaces;

public interface IMessageTransactionSettingsResolver
{
    MessageTransactionSettings Resolve(object message);
}
