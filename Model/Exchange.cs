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
    public int AvailableFunds => Money.Get(TownId).Balance;
    void Issue(Guid account, int amount)
    {
        if (account != TownId || amount <= 0) return;
        Money.Get(account).Balance = checked(Money.Get(account).Balance + amount);
        Money.Issued += amount;
    }
    public static int InnPrice(string id) => id switch { "berry" => 2, "greens" => 3, "bread" => 4, "meal" => 5, _ => 0 };
    void ReceiveInnPayment(Worker visitor, string id)
    {
        int amount = InnPrice(id);
        var treasury = Money.Get(TownId);
        treasury.Balance = checked(treasury.Balance + amount);
        treasury.Income += amount;
        Money.Issued += amount;
        Money.Record(new(Elapsed, visitor.Id, TownId, amount, "Inn meal", id));
        Log?.Add(Elapsed, "payment", visitor, "Inn meal", amount);
    }
    // Former economy APIs remain inert for old scenario clients.
    public bool TransferFunds(Actor from, Actor? to, int amount) => false;
    void Pay(Worker w) => Log?.Add(Elapsed, "completed", w, w.Step.ToString());
    public bool Market(Actor actor, Cell c, bool enable) => false;
    public bool Price(Actor actor, Cell c, string id, int price, bool request = false) => false;
    public bool Trade(Actor a, Cell c, string id, bool buy) { TradeError = "Trade not implemented"; return false; }
}
