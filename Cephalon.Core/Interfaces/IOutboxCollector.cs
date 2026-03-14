using System;
using System.Collections.Generic;
using System.Text;

namespace Cephalon.Core.Interfaces;

public interface IOutboxCollector
{
    void Enqueue(object message);
    IReadOnlyList<object> DequeueAll();
}

public class OutboxCollector : IOutboxCollector
{
    private readonly List<object> _items = new();

    public void Enqueue(object message) => _items.Add(message);

    public IReadOnlyList<object> DequeueAll()
    {
        var copy = _items.ToArray();
        _items.Clear();
        return copy;
    }
}