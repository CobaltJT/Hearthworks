using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public class Inventory(int capacity)
{
    readonly Dictionary<string, int> stacks = new();
    public IReadOnlyDictionary<string, int> Items => stacks;
    public int Capacity { get; internal set; } = capacity;
    public int Free => Capacity - stacks.Values.Sum() - HeldSpace;
    public int HeldSpace { get; private set; }
    public int this[string item] => stacks.GetValueOrDefault(item);
    public bool Has(Dictionary<string, int> cost) => cost.All(p => this[p.Key] >= p.Value);

    public bool Add(string item, int amount)
    {
        if (amount <= 0 || Free < amount) return false;
        stacks[item] = this[item] + amount;
        return true;
    }

    public bool Remove(string item, int amount)
    {
        if (amount <= 0 || this[item] < amount) return false;
        stacks[item] -= amount;
        if (this[item] == 0) stacks.Remove(item);
        return true;
    }

    public bool Transfer(Inventory other, string item, int amount)
    {
        if (other == this || other.Free < amount || !Remove(item, amount)) return false;
        return other.Add(item, amount);
    }

    public bool Hold(int count)
    {
        if (count < 0 || count > Free) return false;
        HeldSpace += count;
        return true;
    }
    public void Release(int count) => HeldSpace -= count;
}
