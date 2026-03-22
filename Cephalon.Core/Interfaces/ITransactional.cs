using System.Data;

namespace Cephalon.Core.Interfaces;

public interface ITransactional
{
    IsolationLevel IsolationLevel => IsolationLevel.Serializable;
    bool UseOutbox => false;
}
