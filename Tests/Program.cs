using Hearth;
using System;
using System.IO;
using System.Linq;
using System.Numerics;

static void Check(bool condition, string detail)
{
    if (!condition) throw new Exception(detail);
}
var data = Catalog.Load(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));
Recipe RecipeFor(string id) => data.Recipes.Single(r => r.Product == id);
var a = new Inventory(10);
var b = new Inventory(3);
Check(a.Add("wood", 5) && a.Add("wood", 3) && a["wood"] == 8, "stack");
Check(!a.Transfer(b, "wood", 4) && !a.Remove("wood", -1) && a["wood"] == 8, "atomic capacity");
Check(a.Transfer(b, "wood", 3) && b["wood"] == 3 && a["wood"] == 5, "transfer");
Check(a.Hold(4) && !a.Add("stone", 2), "reserved space");
Console.WriteLine("PASS inventory");

var w = new World(data);
var p = w.Player;
var bag = p.Bag;
Cell bench = new(21, 16), chest = new(24, 16), bed = new(22, 18), door = new(22, 17);
void Walk(int x, int y)
{
    var dest = new Cell(x, y).Center;
    w.Move(p, dest - p.Position);
    Check(Vector2.Distance(dest, p.Position) < .001f, $"walk to {x},{y}: {p.Position}");
}
void Make(string id, int count = 1)
{
    for (int i = 0; i < count; i++)
    {
        var r = RecipeFor(id);
        int before = bag[id];
        w.Start(r, bench);
        w.Tick(r.Seconds * .5f);
        Check(bag[id] == before && w.Current != null, "craft timing " + id);
        w.Tick(r.Seconds * .6f);
        Check(bag[id] == before + r.Output[id] && w.Current == null, "output " + id);
    }
}
void Wait(float seconds)
{
    for (int i = 0; i < seconds * 50; i++) w.Tick(.02f);
}
Check(!w.Gather(p, new(17, 17)), "reach");
w.Move(p, new(-4, 0));
Check(p.Position.X > 21 && p.Position.X < 22, "tree collision");
Check(w.Gather(p, new(20, 17)), "starter tree");
Walk(18, 17);
Check(w.Gather(p, new(17, 17)), "second tree");
Walk(15, 17);
Check(w.Gather(p, new(14, 17)), "west tree");
Walk(18, 17);
Walk(18, 14);
Check(w.Gather(p, new(17, 14)), "third tree");
Walk(18, 20);
Check(w.Gather(p, new(17, 20)), "fourth tree");
Walk(22, 20);
Walk(22, 17);
w.Start(RecipeFor("plank"), bench);
Check(w.Current == null, "no phantom workstation");
Make("bench");
Check(w.Place(bench, "bench") && !w.Place(bench, "bench"), "bench");
Make("plank", 14);
Make("wall", 7);
Make("door");
Make("bed");
Make("chest");
Make("floor");
Console.WriteLine("PASS gathering, movement and timed crafting");

Check(w.Place(bed, "floor") && w.Place(bed, "bed"), "floor under bed");
for (int y = 17; y <= 19; y++)
    for (int x = 21; x <= 23; x++)
    {
        Cell c = new(x, y);
        if (c != bed && c != door) Check(w.Place(c, "wall"), "place " + c);
    }
Check(w.Rooms.Count == 0 && w.Beds.Count == 0, "open room");
Check(w.Place(door, "door") && w.Open(door), "passable door");
Check(w.Rooms.Single().Bedroom && w.Rooms.Single().Size == 1 && w.Beds.Count == 1, "bedroom");
Wait(data.ArrivalSeconds - .2f);
Check(w.Residents.Count == 0, "delay");
Wait(.5f);
var worker = w.Residents.Single();
Check(worker.Bed == bed, "arrival");
Check(w.Place(chest, "chest") && w.Transfer(chest, "wood", true, 12), "deposit");
Check(!w.Remove(chest), "protect stored items");
Console.WriteLine("PASS construction, flood fill and housing");

var plank = RecipeFor("plank");
Check(w.Configure(bench, plank, 20, true), "configure");
Wait(60);
Check(w.Stock("plank") == 20 && w.Stock("wood") == 2 && worker.Step == Step.Idle, "stop at target");
Check(w.Transfer(chest, "plank", false, 4), "withdraw");
Wait(20);
Check(w.Stock("plank") == 20 && w.Stock("wood") == 0, "automatic restock");
Check(w.Remove(door) && worker.Bed == null && w.Rooms.Count == 0, "housing invalidation");
Check(w.Place(door, "door"), "restore");
Wait(6);
Check(worker.Bed == bed && w.Residents.Count == 1, "rehouse");
Console.WriteLine("PASS full stock scenario and rehousing");

w.Residents.Add(new(door.Center));
Check(w.Configure(bench, plank, 4, false), "fixed order");
Wait(1);
Check(w.Residents.All(r => r.Step == Step.Idle), "no inputs");
Check(w.Transfer(chest, "wood", true, 2), "restock wood");
Wait(.7f);
Check(w.Residents.Count(r => r.Step != Step.Idle) == 1 && !w.Remove(bench), "exclusive reservation");
Wait(20);
Check(w.Stock("plank") == 24 && !w.Orders.Any() && w.Locked.Count == 0, "fixed quantity");
w.Gathering.Add(new(24, 18));
Wait(10);
Check(w.Stock("stone") == 8 && w.Gathering.Count == 0, "gather and deliver");
var store = w.Chests[chest];
store.Add("wood", store.Free);
w.Configure(bench, plank, 30, true);
Wait(5);
Check(w.Stock("plank") == 24 && w.Locked.Count == 0, "full storage");
Console.WriteLine("PASS reservations, fixed order, harvest and full storage");

var rooms = new World(data);
rooms.Gather(rooms.Player, new(24, 18));
rooms.Move(rooms.Player, new(.4f, .4f));
rooms.Player.Bag.Add("wall", 12);
rooms.Player.Bag.Add("bench", 1);
rooms.Player.Bag.Add("bed", 1);
for (int x = 21; x <= 24; x++)
    for (int y = 16; y <= 19; y++)
        if (x == 21 || x == 24 || y == 16 || y == 19)
            Check(rooms.Place(new(x, y), "wall"), "perimeter");
Check(rooms.Rooms.Single().Label == "Unassigned", "empty");
rooms.Move(rooms.Player, new(-.4f, -.4f));
Check(rooms.Place(new(23, 18), "bench") && rooms.Place(new(23, 17), "bed"), "furnish");
Check(rooms.Rooms.Single() is { Bedroom: true, Workshop: true, Size: 4 }, "dual classification");
Check(rooms.Route(new(22, 17), new(20, 17)) == null, "sealed path");
Console.WriteLine("PASS multiple room roles and unreachable target");

var interrupted = new World(data);
interrupted.Player.Bag.Add("bench", 1);
interrupted.Player.Bag.Add("chest", 1);
interrupted.Player.Bag.Add("wall", 4);
Check(interrupted.Place(bench, "bench") && interrupted.Place(chest, "chest"), "setup");
interrupted.Chests[chest].Add("wood", 1);
interrupted.Residents.Add(new(new Cell(22, 17).Center));
interrupted.Configure(bench, plank, 2, true);
interrupted.Tick(.02f);
Check(!interrupted.Transfer(chest, "wood", false, 1), "protect committed wood");
for (int i = 0; i < 100 && interrupted.Residents[0].Step != Step.Craft; i++) interrupted.Tick(.02f);
Check(interrupted.Residents[0].Bag["wood"] == 1, "worker carries real input");
interrupted.Move(interrupted.Player, new(-.1f, -.1f));
foreach (var cell in bench.Neighbors()) Check(interrupted.Place(cell, "wall"), "block route");
for (int i = 0; i < 250; i++) interrupted.Tick(.02f);
Check(interrupted.Locked.Count == 0 && interrupted.Stock("wood") == 1, "recover interrupted cargo");
Check(interrupted.Remove(new(22, 16)), "open path");
for (int i = 0; i < 500; i++) interrupted.Tick(.02f);
Check(interrupted.Stock("plank") == 2 && interrupted.Stock("wood") == 0, "retry after opening");
Console.WriteLine("PASS input reservation, route interruption and recovery");
