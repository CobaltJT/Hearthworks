using System;
using System.Collections.Generic;
using System.Linq;

namespace Hearth;

public record Entry(float Time, Guid From, Guid To, int Amount, string Purpose, string Item);
public class Account
{
    public int Balance;
    public long Income, Spent, Wages, Bought, Sold;
}
public class Books
{
    public long Issued;
    public Dictionary<Guid, Account> Accounts = new();
    public List<Entry> Journal = new();
    public Account Get(Guid id)
    {
        if (!Accounts.TryGetValue(id, out var account)) Accounts[id] = account = new();
        return account;
    }
    public void Record(Entry e)
    {
        if (Journal.Count >= 100) Journal.RemoveAt(0);
        Journal.Add(e);
    }
}
public class Stall
{
    public Dictionary<string, int> Prices = new(), Requests = new();
    public int Missed;
}
public partial class World
{
    public static readonly Guid TownId = new("ffffffff-ffff-ffff-ffff-ffffffffffff");
    public Books Money = new();
    public Dictionary<Cell, Stall> Shops = new();
    public string TradeError = "";
    public Inventory Personal(Actor a) => a is Worker w ? w.Effects : a.Bag;
    public Account Wallet(Actor a) => Money.Get(Identity(a));
    public int AvailableFunds => Money.Get(TownId).Balance - Residents.Sum(w => w.Due) - Petitions.Where(p => p.Approved).Sum(p => p.Fee);
    void Issue(Guid account, int amount)
    {
        if (amount < 0) throw new ArgumentOutOfRangeException(nameof(amount));
        Money.Get(account).Balance = checked(Money.Get(account).Balance + amount);
        Money.Issued += amount;
        Money.Record(new(Elapsed, account, account, amount, "Initial grant", ""));
    }
    bool CanPay(Guid from, Guid to, int price) => price > 0 && from != to &&
        (from == TownId ? AvailableFunds : Money.Get(from).Balance) >= price && Money.Get(to).Balance <= int.MaxValue - price;
    void Post(Guid from, Guid to, int price, string purpose, string item = "")
    {
        Log?.Add(Elapsed, "transaction", null, purpose); Log?.Add(Elapsed, "payment", null, purpose, price);
        var sender = Money.Get(from); var receiver = Money.Get(to);
        sender.Balance -= price; receiver.Balance += price;
        sender.Spent += price; receiver.Income += price;
        if (purpose == "Wage") receiver.Wages += price;
        if (item != "") { sender.Bought++; receiver.Sold++; }
        Money.Record(new(Elapsed, from, to, price, purpose, item));
    }
    public bool TransferFunds(Actor from, Actor? to, int amount)
    {
        var payer = Identity(from); var receiver = to == null ? TownId : Identity(to);
        if (to != null && !from.Near(Cell.At(to.Position)) || !CanPay(payer, receiver, amount)) return false;
        Post(payer, receiver, amount, to == null ? "Donation" : "Gift");
        return true;
    }
    void ReservePay(Worker w, Job j)
    {
        if (!Independent || !Contract(w, j) || w.Mind.Workplace is not Cell c) return;
        int wage = Openings[c].Wage;
        if (wage <= AvailableFunds) w.Due = wage;
        else w.Mind.LastFailure = "Treasury cannot fund wage";
    }
    void Pay(Worker w)
    {
        Log?.Add(Elapsed, "completed", w, w.Step.ToString());
        var owed = w.Due; w.Due = 0;
        if (owed > 0 && CanPay(TownId, w.Id, owed))
        {
            Post(TownId, w.Id, owed, "Wage");
            w.Mind.Note(Elapsed, "Earned " + owed);
        }
    }

    public bool Market(Actor actor, Cell c, bool enable)
    {
        if (!IsControlled(actor) || !actor.Near(c) || !Chests.ContainsKey(c) || Locked.Contains(c) || Owners.ContainsKey(c) || Unclaimed.Contains(c)) return false;
        if (!enable) return Shops.Remove(c);
        return Shops.TryAdd(c, new());
    }
    public bool Price(Actor actor, Cell c, string id, int price, bool request = false)
    {
        if (!IsControlled(actor) || !Shops.TryGetValue(c, out var shop) || !actor.Near(c) || Locked.Contains(c) || !Data.Items.TryGetValue(id, out var item) || item.BuildMaterials != null || price < 0 || price > 999) return false;
        var list = request ? shop.Requests : shop.Prices;
        if (price == 0) list.Remove(id);
        else list[id] = price;
        return true;
    }
    bool Rejected(string reason) { Log?.Add(Elapsed, "tradeFailed", null, reason); TradeError = reason; return false; }

    // All settlement stalls use the public treasury. No balance changes until the physical transfer succeeds.
    public bool Trade(Actor a, Cell c, string id, bool buy)
    {
        using var sample = Metrics.Markets.Measure();
        if (!Data.Items.TryGetValue(id, out var item) || item.BuildMaterials != null) return Rejected("Not an inventory good");
        if (!Shops.TryGetValue(c, out var shop) || !a.Near(c)) return Rejected("Visit a stall");
        if (Locked.Contains(c) && !(a is Worker w && w.Intent?.Choice.Site == c && w.Intent.Choice.Item == id && w.Intent.Choice.Partner == null))
            return Rejected("Counter reserved");
        int price = (buy ? shop.Prices : shop.Requests).GetValueOrDefault(id);
        if (price <= 0) return Rejected("No matching offer");
        Guid from = buy ? Identity(a) : TownId, to = buy ? TownId : Identity(a);
        if (!CanPay(from, to, price)) return Rejected("Insufficient funds");
        Inventory source = buy ? Chests[c] : Personal(a), destination = buy ? Personal(a) : Chests[c];
        if (!buy && RoomFor(c, id) < 1 || destination.Free < 1) return Rejected("No capacity");
        if (!source.Transfer(destination, id, 1)) return Rejected("No stock");
        Post(from, to, price, buy ? "Purchase" : "Sale", id);
        TradeError = "";
        return true;
    }
}
