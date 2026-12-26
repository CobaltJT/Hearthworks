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
if (args.Contains("--headless") || args.Contains("--help")) { try { Environment.ExitCode = Runner.Run(data, args); } catch (Exception e) { Console.Error.WriteLine(e.Message); Environment.ExitCode = 2; } return; }
if (args.Contains("--benchmark")) { Benchmark.Run(data); IdentityChecks.Measure(data); return; }
if (!args.Contains("--profile=fast")) IdentityChecks.Run(data);
VisitorChecks.Run(data);
WorldGenerationChecks.Run(data);
FoodChecks.Run(data);
BuildChecks.Run(data);
FootprintChecks.Run(data);
ActorChecks.Run(data);
HousingChecks.Run(data);
RoutineChecks.Run(data);
Recipe RecipeFor(string id) => data.Recipes.First(r => r.Product == id);
var a = new Inventory(10);
var b = new Inventory(3);
Check(a.Add("wood", 5) && a.Add("wood", 3) && a["wood"] == 8, "stack");
Check(!a.Transfer(b, "wood", 4) && !a.Remove("wood", -1) && a["wood"] == 8, "atomic capacity");
Check(a.Transfer(b, "wood", 3) && b["wood"] == 3 && a["wood"] == 5, "transfer");
Check(a.Hold(4) && !a.Add("stone", 2), "reserved space");
Console.WriteLine("PASS inventory");

var harvest = new World(data);
var founder = harvest.Founder;
Cell node = new(20, 17), nearby = new(21, 17);
founder.Position = nearby.Center;
foreach (var (id, resource) in data.Resources)
{
    harvest.Objects[node] = id;
    if (resource.Tool is string tool)
    {
        Check(!harvest.Begin(founder, node, "Gather"), "missing harvest tool " + id);
        Check(founder.Bag.Add(tool, 1) && harvest.Equip(founder, tool), "equip harvest tool " + id);
    }
    int yieldBefore = founder.Bag[resource.Item];
    Check(harvest.Begin(founder, node, "Gather") && harvest.Locked.Contains(node), "reserve harvest " + id);
    float duration = harvest.Uses[founder].Left;
    Check(duration > 0 && !harvest.Begin(founder, node, "Gather"), "positive, exclusive harvest " + id);
    harvest.Tick(duration * .5f);
    Check(harvest.At(node) == id && founder.Bag[resource.Item] == yieldBefore &&
        !harvest.Depleted.ContainsKey(node), "no early harvest yield " + id);
    harvest.Cancel(founder);
    Check(harvest.At(node) == id && !harvest.Locked.Contains(node) &&
        founder.Bag[resource.Item] == yieldBefore, "cancel harvest " + id);
    Check(harvest.Begin(founder, node, "Gather"), "restart harvest " + id);
    harvest.Tick(harvest.Uses[founder].Left + .01f);
    Check(harvest.At(node) == null && !harvest.Locked.Contains(node) &&
        founder.Bag[resource.Item] == yieldBefore + resource.Count &&
        harvest.Depleted.ContainsKey(node) == (resource.Regrow > 0), "completed harvest " + id);
    Check(founder.Bag.Remove(resource.Item, resource.Count), "clear harvested cargo");
    harvest.Depleted.Remove(node);
}
harvest.Objects[node] = "tree";
founder.Bag.Capacity = data.Resources["tree"].Count - 1;
Check(!harvest.Begin(founder, node, "Gather") && !harvest.Locked.Contains(node), "no reservation when bag is full");

var gatherTown = new World(data);
Cell rock = new(24, 18), gatherChest = new(24, 16);
Check(gatherTown.Founder.Bag.Add("chest", 1) && gatherTown.Place(gatherTown.Founder, gatherChest, "chest"), "harvest storage");
var gatherer = new Worker(new Cell(24, 17).Center);
gatherTown.Residents.Add(gatherer);
gatherTown.Gathering.Add(rock);
gatherTown.Tick(.01f);
float rockDuration = data.Resources["rock"].Seconds;
Check(gatherer.Step == Step.Gather && gatherer.Delay == rockDuration && gatherTown.Locked.Contains(rock),
    "worker reserves and uses the same harvest work");
gatherTown.Tick(.25f);
Check(gatherer.Delay < rockDuration && gatherTown.At(rock) == "rock" && gatherer.Bag["stone"] == 0,
    "worker spends time before harvesting");
for (int tick = 0; tick < 500 && gatherTown.Stock("stone") == 0; tick++) gatherTown.Tick(.02f);
Check(gatherTown.Stock("stone") == data.Resources["rock"].Count && gatherTown.At(rock) == null,
    "worker harvests then delivers");
Console.WriteLine("PASS timed natural resource harvesting, tools, cancellation and worker delivery");

var w = new World(data);
var p = w.Founder;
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
        w.Start(w.Founder, r, bench);
        w.Tick(r.Seconds * .5f);
        Check(bag[id] == before && w.CraftFor(w.Founder) != null, "craft timing " + id);
        w.Tick(r.Seconds * .6f);
        Check(bag[id] == before + r.Output[id] && w.CraftFor(w.Founder) == null, "output " + id);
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
w.Start(w.Founder, RecipeFor("plank"), bench);
Check(w.CraftFor(w.Founder) == null, "no phantom workstation");
Make("bench");
Check(w.Place(w.Founder, bench, "bench", legacy: true) && !w.Place(w.Founder, bench, "bench", legacy: true), "bench");
Make("plank", 14);

Make("bed");
Make("chest");

Console.WriteLine("PASS gathering, movement and timed crafting");

Check(w.Place(w.Founder, bed, "floor") && w.Place(w.Founder, bed, "bed", legacy: true), "floor under bed");
for (int y = 17; y <= 19; y++)
    for (int x = 21; x <= 23; x++)
    {
        Cell c = new(x, y);
        if (c != bed && c != door) Check(w.Place(w.Founder, c, "wall"), "place " + c);
    }
Check(w.Rooms.Count == 0 && w.Beds.Count == 0, "open room");
Check(w.Place(w.Founder, door, "door") && w.Open(door), "passable door");
Check(w.Rooms.Single().Bedroom && w.Rooms.Single().Size == 1 && w.Beds.Count == 1, "bedroom");
Check(w.Residents.Count == 0 && !w.Visitors.Any(), "no scripted opening visitor");
var hungryOffer = w.Visit("Free Marches")!;
hungryOffer.Position = p.Position;
Check(!w.Invite(w.Founder, hungryOffer) && w.Assess(hungryOffer).Reason == "Stock shared food", "food required");
w.Command("remove v0");
Check(w.Place(w.Founder, chest, "chest"), "provisions chest");
Walk(22, 15);
Check(w.Gather(p, new(22, 13)), "gather berries");
Walk(22, 17);
Check(w.Transfer(w.Founder, chest, "berry", true, 8), "food deposit");
Check(w.Residents.Count == 0, "explicit recruitment required");
void WelcomeGuest(World town)
{
    var visitor = town.Visitors.FirstOrDefault() ?? town.Visit()!;
    visitor.Stats.Faction = "Free Marches"; visitor.Position = town.Founder.Position;
    Check(town.Invite(town.Founder, visitor), "explicit invitation " + town.Assess(visitor).Reason);
}
WelcomeGuest(w);
var worker = w.Residents.Single();
Check(worker.Bed == bed, "arrival");
Check(w.Transfer(w.Founder, chest, "wood", true, 12), "deposit");
Check(!w.Remove(w.Founder, chest), "protect stored items");
Console.WriteLine("PASS construction, flood fill and housing");

var plank = RecipeFor("plank");
Check(w.Configure(w.Founder, bench, plank, 20, true), "configure");
Wait(60);
Check(w.Stock("plank") == 20 && w.Stock("wood") == 2 && worker.Step == Step.Idle, "stop at target");
Check(w.Transfer(w.Founder, chest, "plank", false, 4), "withdraw");
Wait(20);
Check(w.Stock("plank") == 20 && w.Stock("wood") == 0, "automatic restock");
Check(w.Remove(w.Founder, door) && worker.Bed == null && w.Rooms.Count == 0, "housing invalidation");
Check(w.Place(w.Founder, door, "door"), "restore");
Wait(6);
Check(worker.Bed == bed && w.Residents.Count == 1, "rehouse");
Console.WriteLine("PASS full stock scenario and rehousing");

w.Residents.Add(new(door.Center));
Check(w.Configure(w.Founder, bench, plank, 4, false), "fixed order");
Wait(1);
Check(w.Residents.All(r => r.Step == Step.Idle), "no inputs");
Check(w.Transfer(w.Founder, chest, "wood", true, 2), "restock wood");
// Observe the first reservation, even when a short haul finishes within 0.7s.
for (int tick = 0; tick < 35 && !w.Locked.Contains(bench); tick++) w.Tick(.02f);
Check(w.Residents.Count(r => r.Step != Step.Idle) == 1 && !w.Remove(w.Founder, bench), "exclusive reservation");
Wait(20);
Check(w.Stock("plank") == 24 && !w.Orders.Any() && w.Locked.Count == 0, "fixed quantity");
w.Gathering.Add(new(24, 18));
Wait(10);
Check(w.Stock("stone") == 8 && w.Gathering.Count == 0, "gather and deliver");
var store = w.Chests[chest];
store.Add("wood", store.Free);
w.Configure(w.Founder, bench, plank, 30, true);
Wait(5);
Check(w.Stock("plank") == 24 && w.Locked.Count == 0, "full storage");
Console.WriteLine("PASS reservations, fixed order, harvest and full storage");

var rooms = new World(data);
rooms.Gather(rooms.Founder, new(24, 18));
rooms.Move(rooms.Founder, new(.4f, .4f));
rooms.Founder.Bag.Add("plank", 24);
rooms.Founder.Bag.Add("bench", 1);
rooms.Founder.Bag.Add("bed", 1);
for (int x = 21; x <= 24; x++)
    for (int y = 16; y <= 19; y++)
        if (x == 21 || x == 24 || y == 16 || y == 19)
            Check(rooms.Place(rooms.Founder, new(x, y), "wall"), "perimeter");
Check(rooms.Rooms.Single().Label == "Unassigned", "empty");
rooms.Move(rooms.Founder, new(-.4f, -.4f));
Check(rooms.Place(rooms.Founder, new(23, 18), "bench", legacy: true) && rooms.Place(rooms.Founder, new(23, 17), "bed", legacy: true), "furnish");
Check(rooms.Rooms.Single() is { Bedroom: true, Workshop: true, Size: 4 }, "dual classification");
Check(rooms.Route(new(22, 17), new(20, 17)) == null, "sealed path");
Console.WriteLine("PASS multiple room roles and unreachable target");

var interrupted = new World(data);
interrupted.Founder.Bag.Add("bench", 1);
interrupted.Founder.Bag.Add("chest", 1);
interrupted.Founder.Bag.Add("plank", 8);
Check(interrupted.Place(interrupted.Founder, bench, "bench", legacy: true) && interrupted.Place(interrupted.Founder, chest, "chest"), "setup");
interrupted.Chests[chest].Add("wood", 1);
interrupted.Residents.Add(new(new Cell(22, 17).Center));
interrupted.Configure(interrupted.Founder, bench, plank, 2, true);
interrupted.Tick(.02f);
Check(!interrupted.Transfer(interrupted.Founder, chest, "wood", false, 1), "protect committed wood");
for (int i = 0; i < 100 && interrupted.Residents[0].Step != Step.Deliver; i++) interrupted.Tick(.02f);
Check(interrupted.Residents[0].Bag["wood"] == 1, "worker carries real input");
interrupted.Move(interrupted.Founder, new(-.1f, -.1f));
foreach (var cell in bench.Neighbors()) Check(interrupted.Place(interrupted.Founder, cell, "wall"), "block route");
for (int i = 0; i < 250; i++) interrupted.Tick(.02f);
Check(interrupted.Locked.Count == 0 && interrupted.Stock("wood") == 1, "recover interrupted cargo");
Check(interrupted.Remove(interrupted.Founder, new(22, 16)), "open path");
for (int i = 0; i < 500; i++) interrupted.Tick(.02f);
Check(interrupted.Stock("plank") == 2 && interrupted.Stock("wood") == 0, "retry after opening");
Console.WriteLine("PASS input reservation, route interruption and recovery");

void Sim(World sim, float duration)
{
    for (int i = 0; i < duration * 25; i++) sim.Tick(.04f);
}
void Put(World sim, Cell cell, string id)
{
    foreach (var (material, count) in sim.BuildCost(id)) Check(sim.Founder.Bag.Add(material, count), "fixture material");
    Check(sim.Place(sim.Founder, cell, id, legacy: true), "install " + id);
}
var town = new World(data);
Cell saw = new(23, 16), second = new(24, 17), blue = new(22, 19);
Put(town, bench, "bench"); Put(town, chest, "chest"); Put(town, saw, "saw"); Put(town, second, "chest");
var carrier = new Worker(door.Center) { Priorities = new[] { 0, 3, 0, 0 } };
var maker = new Worker(door.Center) { Priorities = new[] { 0, 0, 3, 0 } };
town.Residents.AddRange(new[] { carrier, maker });
town.Chests[chest].Add("wood", 10);
town.Chests[chest].Add("berry", 8);
town.SetLimit(town.Founder, chest, "bed", 0);
town.Policies[second].Priority = 3;
Check(town.Configure(town.Founder, bench, RecipeFor("bed"), 2, false, true), "chain order");
Check(town.Schedule().Single().Key == saw, "upstream woodshop");
for (int i = 0; i < 100 && town.Chests[second]["bed"] < 2; i++) Sim(town, 1);
Check(town.Chests[second]["bed"] == 2 && town.Stock("wood") == 4 && town.Stock("woodchip") == 3 && town.Stock("plank") == 2,
    $"chain balance: beds {town.Stock("bed")} wood {town.Stock("wood")} chips {town.Stock("woodchip")} plank {town.Stock("plank")}");
Check(!town.Orders.Any(), "fixed order finished");
Console.WriteLine("PASS specialized hauling, multiple outputs, upstream production and filters");

Check(town.Plan(town.Founder, blue, "bed") && town.Open(blue), "ghost");
maker.Priorities[3] = 3;
for (int i = 0; i < 45 && town.At(blue) == null; i++) Sim(town, 1);
Check(town.At(blue) == "bed" && town.Stock("bed") == 1 && !town.Open(blue), "built");
Cell manual = new(21, 18);
town.Founder.Bag.Add("plank", 2);
Check(town.Plan(town.Founder, manual, "wall") && town.StartBuild(town.Founder, manual), "manual plan");
Sim(town, 5);
Check(!town.Open(manual) && town.Founder.Bag["plank"] == 0, "manual construction");
Check(town.Begin(town.Founder, blue, "Sleep") && !town.Remove(town.Founder, blue), "sleep reserves");
town.Cancel(town.Founder);
Check(!town.Locked.Contains(blue), "cancel");
Console.WriteLine("PASS manual and automated construction, interaction cancellation");

var rest = World.Load(data, w.Save());
var sleepy = rest.Residents.First();
sleepy.Fatigue = 99;
sleepy.Hunger = 99;
int foodBefore = rest.Food;
for (int i = 0; i < 80 && (sleepy.Fatigue >= 15 || sleepy.Hunger >= 50); i++) Sim(rest, 1);
Check(rest.Food < foodBefore && sleepy.Fatigue < 15 && sleepy.Hunger < 50, $"eat and sleep: t={rest.Elapsed:F1} hour={rest.Hour:F1} fatigue={sleepy.Fatigue:F1} hunger={sleepy.Hunger:F1} activity={sleepy.Activity} plan={sleepy.PlanText} use={(rest.Uses.TryGetValue(sleepy, out var sleepingUse) ? sleepingUse.Action.Name : "none")}");
Check(sleepy.Id == w.Residents[0].Id && sleepy.Bed == bed && rest.Rooms.Single().Bedroom, "identity and rooms");
Console.WriteLine("PASS need selection, bed assignment and stable identity");

var transit = new World(data);
Put(transit, bench, "bench"); Put(transit, chest, "chest");
transit.Chests[chest].Add("wood", 3);
transit.Chests[chest].Add("berry", 2);
transit.SetLimit(transit.Founder, chest, "plank", 10);
transit.Plan(transit.Founder, blue, "chair");
transit.Residents.Add(new(door.Center));
transit.Configure(transit.Founder, bench, plank, 6, true);
for (int i = 0; i < 200 && transit.Residents[0].Step != Step.Deliver; i++) transit.Tick(.02f);
Check(transit.Residents[0].Bag["wood"] == 1, "in transit");
var resume = World.Load(data, transit.Save());
Check(resume.Stock("wood") == 2 && resume.Residents[0].Bag["wood"] == 1 && resume.Locked.Count == 0 &&
    resume.Policies[chest].Limits["plank"] == 10 && resume.Plans.ContainsKey(blue), "restore inventory and plan");
resume.Residents[0].Hunger = 96;
Sim(resume, 35);
Check(resume.Stock("plank") == 6 && resume.Stock("wood") == 0 && resume.Food == 1, "resume and eat");
transit.Residents[0].Hunger = 96;
transit.Tick(.04f);
Check(transit.Locked.Count == 0 && transit.Residents[0].Bag["wood"] == 1, "urgent release");
Sim(transit, 35);
Check(transit.Stock("plank") == 6 && transit.Food == 1, "resume interrupted task");
Console.WriteLine("PASS save during delivery, recovery, urgent interruption and conservation");

var cyclic = data with { Recipes = data.Recipes.Append(new Recipe(new() { ["plank"] = 1 }, new() { ["wood"] = 1 }, 1, "bench")).ToArray() };
var loop = new World(cyclic);
Put(loop, chest, "chest");
Put(loop, bench, "bench");
loop.Configure(loop.Founder, bench, plank, 4, true, true);
Check(!loop.Schedule().Any() && loop.Orders[bench].Status.Contains("Cycle"), "cycle");
loop.Configure(loop.Founder, bench, plank, 4, true, false);
Check(!loop.Schedule().Any() && loop.Orders[bench].Status.Contains("Missing wood"), "manual dependencies");
loop.ExtraActions["bench"] = new(){(actor,c)=>new Interaction("Polish",1,()=>true,()=>true,
    Tools:new(){["stone"]=1},Cost:new(){["wood"]=1},Yield:new(){["plank"]=1})};
Check(!loop.Begin(loop.Founder, bench, "Polish"), "tool required");
loop.Founder.Bag.Add("stone", 1); loop.Founder.Bag.Add("wood", 1);
Check(loop.Begin(loop.Founder, bench, "Polish") && !loop.Begin(new Worker(door.Center), bench, "Polish"), "exclusive action");
loop.Cancel(loop.Founder);
Check(loop.Founder.Bag["wood"] == 1 && loop.Begin(loop.Founder, bench, "Polish"), "cancel before charge");
Sim(loop, 2);
Check(loop.Founder.Bag["wood"] == 0 && loop.Founder.Bag["plank"] == 1 && !loop.Locked.Any(), "transaction");
Console.WriteLine("PASS cycle protection, optional planning and interaction costs");

var village = new World(data);
Cell stove = new(23, 16);
Put(village, stove, "stove"); Put(village, chest, "chest");
village.Chests[chest].Add("berry", 10);
village.Chests[chest].Add("wood", 5);
village.Gather(village.Founder, new(20, 17));
village.Move(village.Founder, new(-.45f, 0));
for (int y = 17; y <= 19; y++) Put(village, new(20, y), "wall");
village.Move(village.Founder, new(.45f, 0));
Put(village, new(21, 18), "bed"); Put(village, bed, "bed");
for (int x = 20; x <= 23; x++)
    for (int y = 17; y <= 19; y++)
    {
        var c = new Cell(x, y);
        if (y == 18 && x is 21 or 22) continue;
        if (c == new Cell(20, 17)) continue;
        if (x == 20) continue;
        Put(village, c, y == 17 && x is 21 or 22 ? "door" : "wall");
    }
Check(village.Beds.Count == 2, "shared bedroom");
village.Configure(village.Founder, stove, RecipeFor("meal"), 4, true);
WelcomeGuest(village); WelcomeGuest(village);
Sim(village, 35);
Check(village.Residents.Count == 2 && village.Stock("meal") == 4 && village.Stock("berry") == 6 &&
    village.Stock("wood") == 3, "two residents and mixed inputs");
var after = World.Load(data, village.Save());
Check(after.Residents.Select(x => x.Bed).Distinct().Count() == 2, "distinct beds");
Sim(after, data.Rules.DaySeconds);
Check(after.Eaten >= 2 && after.Residents.All(x => x.Fatigue < 55) && after.Produced > 4, "autonomous daily loop");
Console.WriteLine("PASS growth, cooking, daily activities and long-running production");

var stone = new World(data);
Put(stone, bench, "mason"); Put(stone, chest, "chest");
stone.Chests[chest].Add("stone", 4);
stone.Residents.Add(new(door.Center));
stone.Configure(stone.Founder, bench, RecipeFor("block"), 4, false, true);
for (int i = 0; i < 500 && stone.Stations[bench].Output["block"] == 0; i++) stone.Tick(.04f);
Check(stone.Stations[bench].Output["block"] == 2, "local outputs");
stone = World.Load(data, stone.Save());
Sim(stone, 45);
Check(stone.Stock("stone") == 0 && stone.Stock("block") == 4 && stone.Stations[bench].Empty, "stone balance");
Check(stone.Plan(stone.Founder, blue, "brick"), "plan stone wall");
Sim(stone, 18);
Check(!stone.Open(blue) && stone.Stock("block") == 2, "stone construction");
Console.WriteLine("PASS stone chain, buffer persistence and construction");

var dining = new World(data);
dining.Gather(dining.Founder, new(24, 18));
dining.Move(dining.Founder, new(.4f, .4f));
for (int x = 21; x <= 24; x++)
    for (int y = 16; y <= 19; y++)
        if (x == 21 || x == 24 || y == 16 || y == 19) Put(dining, new(x, y), x == 22 && y == 16 ? "door" : "wall");
dining.Move(dining.Founder, new(-.4f, -.4f));
Put(dining, new(23, 18), "table"); Put(dining, new(23, 17), "chair"); Put(dining, bed, "stove");
Check(dining.InRoom(bed, "Dining room") && dining.Rate(bed) > 1, "dining kitchen");
dining.Move(dining.Founder, new(0, -1));
Put(dining, door, "chest");
Check(dining.InRoom(door, "Storage room"), "storage role");
dining.Move(dining.Founder, new(0, -1));
Check(dining.Begin(dining.Founder, new(22, 16), "Close") && !dining.Open(new(22, 16)), "close door");
Check(dining.Begin(dining.Founder, new(22, 16), "Open") && dining.Open(new(22, 16)), "open door");
Console.WriteLine("PASS combined infrastructure roles and door state");

var map = World.Generate(data, 92);
var same = World.Generate(data, 92);
var other = World.Generate(data, 93);
Check(map.Save() == same.Save() && !map.Landscape.SequenceEqual(other.Landscape), "reproducible map");
Check(map.Landscape.Values.Distinct().Count() == 4 && map.Open(door), "biomes and spawn");
var lake = map.Landscape.First(x => x.Value == "water").Key;
Check(!map.Open(lake) && !map.Designate(lake, "greens"), "water");
var twig = new Cell(20, 17);
Check(map.Gather(map.Founder, twig) && map.Gather(map.Founder, new(24, 18)), "deplete");
Sim(map, 50);
map = World.Load(data, map.Save());
Check(map.Seed == 92 && map.At(twig) == null && map.Ground(lake) == "water", "terrain restore");
Sim(map, 70);
Check(map.At(twig) == "tree" && map.At(new(24, 18)) == null, "regeneration rules");
Put(map, chest, "chest");
map.Groves.Add(new(twig, twig, "tree", true, 1));
map.Residents.Add(new(door.Center));
Sim(map, 8);
Check(map.At(twig) == "tree", "preservation");
map.Groves[0] = map.Groves[0] with { Preserve = 0 };
for (int i = 0; i < 50 && map.Stock("wood") < 8; i++) Sim(map, 1);
Check(map.Stock("wood") == 8 && map.Residents[0].Stats.Skills[(int)Role.Gather] > 0, "zone yield and practice");
Console.WriteLine("PASS seed, terrain, finite deposits, regeneration and harvesting rules");

var farm = World.Generate(data, 18);
Cell field = new(21, 15);
Check(farm.Designate(field, "wheat") && farm.Tend(farm.Founder, field) && !farm.Tend(farm.Founder, field), "prepared requires seed");
farm.Founder.Bag.Add("grain", 1);
Check(farm.Tend(farm.Founder, field) && farm.Founder.Bag["grain"] == 0, "seed spent");
Sim(farm, 20);
farm = World.Load(data, farm.Save());
Check(farm.Stage(farm.Fields[field]) == 2 && !farm.Tend(farm.Founder, field), "save growing crop");
Sim(farm, 26);
Check(farm.Tend(farm.Founder, field) && farm.Founder.Bag["wheat"] == 5 && farm.Founder.Bag["grain"] == 2, "manual harvest");
Put(farm, chest, "chest"); Put(farm, stove, "stove");
farm.Transfer(farm.Founder, chest, "grain", true, 1);
farm.Residents.Add(new(door.Center));
var baker = farm.Residents.Single();
farm.Configure(farm.Founder, stove, RecipeFor("bread"), 2, true, true, true);
for (int i = 0; i < 145 && (farm.Stock("bread") < 3 || farm.Fields[field].Sown == null); i++) Sim(farm, 1);
Check(farm.Stock("bread") >= 3 && farm.Fields[field].Sown != null && baker.Stats.Skills[4] > 0,
    $"food loop {farm.Stock("bread")} {farm.Stock("wheat")} {baker.Step} {farm.Orders[stove].Status}");
Check(farm.Goal(farm.Orders[stove]) == 4, "per capita");
farm.Residents.Add(new(door.Center));
Check(farm.Goal(farm.Orders[stove]) == 6, "demand grows");
Console.WriteLine("PASS real seed inventory, resumed growth, automated replanting and bread demand");

var economy = new World(data);
Put(economy, chest, "chest");
economy.Chests[chest].Add("berry", 3);
var consumer = new Worker(door.Center) { Hunger = 90 };
economy.Residents.Add(consumer);
Check(!economy.AssignOwner(economy.Founder, chest, consumer.Id) && economy.Food == 3 && economy.Access(economy.Founder, chest), "shared stock");
economy.Reserve["berry"] = 3;
Check(!economy.Begin(consumer, chest, "Eat berry"), "reserve");
economy.Reserve["berry"] = 2;
economy.Restricted.Add("berry");
Check(!economy.Begin(consumer, chest, "Eat berry"), "restricted use");
economy.Restricted.Clear();
Sim(economy, 19);
Check(economy.Food == 2 && economy.Consumed["berry"] == 1, "consumption");
consumer.Stats.Clothing = 0; consumer.Stats.Household = 0;
economy.Chests[chest].Add("shirt", 1); economy.Chests[chest].Add("soap", 1);
Sim(economy, 15);
Check(consumer.Stats.Clothing > 85 && consumer.Stats.Household > 85 && economy.Stock("soap") == 0, "household goods");
economy.AssignOwner(economy.Founder, chest, consumer.Id);
economy = World.Load(data, economy.Save());
Check(economy.Shared(chest) && economy.Owners.Count == 0 && economy.Reserve["berry"] == 2 && economy.Consumed["soap"] == 1, "economy save");
Console.WriteLine("PASS personal and shared stock, distribution rules and household consumption");

var tools = World.Generate(data, 51);
var oak = new Cell(17, 14);
tools.Founder.Position = new Cell(18, 14).Center;
Check(!tools.Gather(tools.Founder, oak), "tool gate");
tools.Founder.Bag.Add("axe", 1); tools.Founder.Bag.Add("pack", 1);
Check(tools.Equip(tools.Founder, "axe") && tools.Equip(tools.Founder, "pack") && tools.Gather(tools.Founder, oak), "equipment");
tools = World.Load(data, tools.Save());
Check(tools.Founder.Bag.Capacity == 220 && tools.Founder.Bag["wood"] == 16 && tools.Founder.Bag["pack"] == 0 &&
    tools.Equip(tools.Founder, "pack") && tools.Founder.Bag.Capacity == 160 && tools.Founder.Bag["pack"] == 1, "equipment balance");
var legacy = ActorChecks.Legacy(tools, 1); legacy.Remove("Region"); legacy["Player"]!.AsObject().Remove("Stats");
var migrated = World.Load(data, legacy.ToJsonString());
Check(migrated.Seed == null && migrated.Founder.Bag["wood"] == 16 && migrated.Fields.Count == 0, "v1 migration");
Console.WriteLine("PASS tool gates, equipment conservation and v1 migration");

var renewable = World.Generate(data with { Culture = data.Culture with { Grace = 2000 } }, 123); // isolated field without housing
Put(renewable, chest, "chest");
renewable.Chests[chest].Add("pip", 1);
renewable.Designate(field, "greens");
renewable.Residents.Add(new(door.Center));
Sim(renewable, data.Rules.DaySeconds * 4);
Check(renewable.Eaten >= 4 && renewable.Stock("greens") >= 10 && renewable.Chests[chest].Free > 65, $"renewable food {renewable.Eaten} {renewable.Stock("greens")} {renewable.Chests[chest].Free}");
Check(renewable.Residents[0].Stats.Skills[4] > 1, "farm specialization");
Console.WriteLine("PASS renewable vegetables over multiple days without storage overflow");

var lounge = new World(data);
lounge.Move(lounge.Founder, new(.4f, .4f));
lounge.Gather(lounge.Founder, new(24, 18));
for (int x = 21; x <= 24; x++)
    for (int y = 16; y <= 19; y++)
        if (x == 21 || x == 24 || y == 16 || y == 19) Put(lounge, new(x, y), x == 22 && y == 16 ? "door" : "wall");
lounge.Move(lounge.Founder, new(-.4f, -.4f));
Put(lounge, bed, "bed");
var modest = lounge.Evaluate(lounge.Rooms.Single());
Put(lounge, new(23, 18), "lamp"); Put(lounge, new(23, 17), "chair");
var improved = lounge.Evaluate(lounge.Rooms.Single());
Check(improved.Value > modest.Value && lounge.InRoom(bed, "Common room"), "quality improves");
lounge.Residents.Add(new(door.Center) { Bed = bed });
lounge.Residents[0].Mind.Sociability = 1; lounge.Residents[0].Mind.Ambition = 3;
Sim(lounge, 85);
Check(lounge.Residents.Single().Stats.LastRest > 0, "resident uses common room");
Console.WriteLine("PASS quality breakdown and shared recreation");

var workshop = new World(data);
Put(workshop, chest, "chest");
Put(workshop, bench, "bench");
workshop.Chests[chest].Add("wood", 4);
var owner = new Worker(door.Center);
var helper = new Worker(door.Center);
workshop.Residents.AddRange(new[] { helper, owner });
Check(workshop.Configure(workshop.Founder, bench, plank, 4, false) && workshop.Offer(workshop.Founder, bench, "Carpenter", 1, 0, false), "assign operator");
Sim(workshop, 18);
Check(workshop.Stock("plank") == 4 && owner.Stats.Skills[2] + helper.Stats.Skills[2] > 0, "private operation, shared delivery");
Check(owner.Stats.Skills[2] + helper.Stats.Skills[2] > 0, "building experience");
Check(workshop.Configure(workshop.Founder, bench, plank, 4, true, true, true), "new demand");
workshop = World.Load(data, workshop.Save());
Sim(workshop, 24);
Check(workshop.Stock("plank") == 6 && workshop.Stock("wood") == 1 && workshop.Orders.Count == 1, "unique demand order after load");
Console.WriteLine("PASS assigned operator, skill effect and demand order continuity");
SocietyChecks.Run(data);
if (args.FirstOrDefault(x => x.StartsWith("--profile=")) is string profile) Environment.ExitCode = Cases.Profile(data, profile[10..]);
