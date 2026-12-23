using System;
using System.Collections.Generic;
using System.Linq;
using Hearth;

record ScenarioCase(string Id, string Scenario, long Duration, string Description, Action<Experiment, long, List<string>> Run);
static class Cases
{
    static void Expect<T>(List<string> results, string assertion, T expected, T actual)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new Exception($"{assertion}: expected {expected}, actual {actual}");
        results.Add(assertion + " = " + actual);
    }
    static void Execute(Experiment lab, params string[] commands) { foreach (string op in commands) lab.Execute(op); }
    static void Reject(Experiment lab, string command)
    {
        try { lab.Execute(command); } catch (ArgumentException) { return; }
        throw new Exception($"Expected rejection, accepted {command}");
    }
    public static ScenarioCase Get(string id) => All.SingleOrDefault(t => t.Id == id) ?? throw new ArgumentException("Unknown test " + id);
    public static readonly ScenarioCase[] All ={
        new("recruit","lab",2000,"Empty rooms, identity, timed expiry",(lab,t,a)=>{
            var w=lab.State;
            if(t==0)Execute(lab,"template bedroom 1 1","template storage 10 1","items chest:11:2 bread 8");
            if(t==200){
                Expect(a,"no automatic residents",0,w.Residents.Count);
                Execute(lab,"visitor Free Elf","move v0 22 17");
                var v=w.Visitors.Single();lab.Execute("invite v0");
                Expect(a,"identity",true,w.Residents.Single()==v);
                lab.Execute("visitor Verdant");
            }
            if(t==235)Expect(a,"second visitor remains after first recruits",1,w.Visitors.Count);
        }),
        new("expiry","lab",1950,"Guest deadline",(lab,t,a)=>{
            if(t==0)lab.Execute("visitor Iron");
            if(t==1950)Expect(a,"expired",0,lab.State.Visitors.Count);
        }),
        new("luxury","lab",2,"Size, value and occupancy",(lab,t,a)=>{
            if(t!=0)return;
            var w=lab.State;
            Execute(lab,"template bedroom 1 1","template storage 10 1","items chest:11:2 bread 10","visitor Ashen","move v0 22 17");
            Expect(a,"size refusal",true,w.Assess(w.Visitors[0]).Reason.Contains("size"));
            Execute(lab,"demolish 2 2","template luxury 16 1","demolish 20 2");
            Expect(a,"wealth refusal",true,w.Assess(w.Visitors[0]).Reason.Contains("value"));
            Execute(lab,"place ornate 20 2","invite v0","visitor Ashen");
            Expect(a,"one resident",1,w.Residents.Count);
            Expect(a,"occupied home excluded",false,w.Assess(w.Visitors[0]).Accept);
            Execute(lab,"demolish 20 2","evaluate");
            Expect(a,"loss of comfort",true,w.Residents[0].Stats.UnhappySince>=0);
        }),
        new("garden","lab",2,"Environment responds to new plants",(lab,t,a)=>{
            if(t!=0)return;
            Execute(lab,"template bedroom 4 4","template storage 12 1","items chest:13:2 bread 10","visitor Verdant");
            var w=lab.State;float before=w.Appeal["Verdant Covenant"];
            Expect(a,"garden missing",false,w.Assess(w.Visitors[0]).Accept);
            lab.Execute("template garden 4 8");
            Expect(a,"Covenant appeal",true,w.Appeal["Verdant Covenant"]>before&&w.Assess(w.Visitors[0]).Accept);
        }),
        new("specialist","industrial",2,"Workplace compatibility and tools",(lab,t,a)=>{
            if(t!=0)return;
            var w=lab.State;
            Execute(lab,"visitor Iron","set v0 interest Cook");
            Expect(a,"incompatible cook",false,w.Assess(w.Visitors[0]).Accept);
            lab.Execute("set v0 interest Woodworker");
            Expect(a,"vacant skilled position",true,w.Assess(w.Visitors[0]).Accept);
            Execute(lab,"order 16 29 ornate 1 fixed","supply 16 29","demolish 19 29");
            Reject(lab,"finish 16 29");
            Expect(a,"no output after tool loss",0,w.Stations[new(16,29)].Output["ornate"]);
            Execute(lab,"place jig 19 29","finish 16 29");
            Expect(a,"consumed inputs",0,w.Stations[new(16,29)].Input.Items.Count);
            Expect(a,"produced one",1,w.Stations[new(16,29)].Output["ornate"]);
        }),
        new("stock","starter",18000,"Physical inputs and replenishment",(lab,t,a)=>{
            var w=lab.State;
            if(t==0){lab.Execute("arrivals off");w.Policies[new(9,29)].Limits["plank"]=0;}
            if(t==10800){
                Expect(a,"target reached",20,w.Stock("plank"));Expect(a,"filter",0,w.Chests[new(9,29)]["plank"]);
                var site=w.Chests.First(p=>p.Value["plank"]>=4).Key;
                lab.Execute($"items chest:{site.X}:{site.Y} plank -4");
            }
            if(t==18000){
                Expect(a,"resumed",20,w.Stock("plank"));Expect(a,"wood spent",12L,lab.Trace.Counts.GetValueOrDefault("input/wood"));
                Expect(a,"stock conserved",33,w.Inventories().Sum(b=>b["wood"]));
            }
        }),
        new("farming","agricultural",5400,"Wheat to bread",(lab,t,a)=>{
            if(t==0)Expect(a,"growth stages",4,lab.State.Fields.Values.Select(lab.State.Stage).Distinct().Count());
            if(t!=5400)return;
            var counts=lab.Trace.Counts;
            Expect(a,"harvest feeds stove",true,counts.GetValueOrDefault("harvest/wheat")>0&&counts.GetValueOrDefault("produced/bread")>0);
            Expect(a,"wheat conserved",counts["harvest/wheat"]-counts["input/wheat"],lab.State.Inventories().Sum(b=>(long)b["wheat"]));
        }),
        new("wages","economic",3600,"Market settlement and payroll",(lab,t,a)=>{
            var w=lab.State;
            if(t==0){
                lab.Execute("move player 31 30");
                int coins=w.Wallet(w.Founder).Balance;
                Expect(a,"invalid trade",false,w.Trade(w.Founder,new(31,29),"stone",true));
                Expect(a,"balance unchanged",coins,w.Wallet(w.Founder).Balance);
                Expect(a,"purchase",true,w.Trade(w.Founder,new(31,29),"bread",true));
                Expect(a,"price",coins-2,w.Wallet(w.Founder).Balance);
                Expect(a,"purchase delivered",1,w.Founder.Bag["bread"]);
            }
            if(t==3600)Expect(a,"wage paid",true,lab.Trace.Counts.GetValueOrDefault("payment/Wage")>0);
        }),
        new("retention","crisis",6000,"Recover within grace and allow others to leave",(lab,t,a)=>{
            if(t==300){
                Expect(a,"grace",6,lab.State.Residents.Count);
                Execute(lab,"items chest:12:29 bread 25","set r0 hunger 0","evaluate");
                Expect(a,"recovery",true,lab.State.Residents[0].Stats.UnhappySince<0);
            }
            if(t==6000)Expect(a,"homeless left",3,lab.State.Residents.Count);
        }),
        new("restore","mixed",1800,"Restore at an active boundary",(lab,t,a)=>{
            if(t==90)Execute(lab,"capture A","shortage");
            if(t==200){
                lab.Execute("restore A");Expect(a,"clock restored",90L,lab.Ticks);
                Expect(a,"food restored",true,lab.State.Food>0);lab.State.Audit();
            }
            if(t==1800)Expect(a,"simulation continues",true,lab.State.Produced>0);
        }),
        new("commands","lab",300,"Command validity, independent clocks and snapshots",(lab,t,a)=>{
            if(t==0){
                Execute(lab,"money town 25","items player wood 3","resident Free Elf","set r0 hunger 45","skill r0 Farm 5","set r0 strength 2","rep Iron 15","next Iron","arrivals on","capture one");
                Reject(lab,"move r0 0 0");
                Reject(lab,"money town -999999");
                Execute(lab,"clear player","remove r0","restore one");
                Expect(a,"goods restored",3,lab.State.Founder.Bag["wood"]);
                Expect(a,"skill restored",5f,lab.State.Residents[0].Stats.Skills[(int)Role.Farm]);
            }
            if(t==300){
                Expect(a,"next faction survives without a scripted opening arrival","Iron Compact",lab.State.NextFaction);
                Expect(a,"early automatic visitors",0,lab.State.Visitors.Count);
                lab.Execute("visitor Iron");
                Expect(a,"forced faction","Iron Compact",lab.State.Visitors.Single().Stats.Faction);
                Execute(lab,"delete one","remove v0","remove r0","audit");
            }
        }),
        new("interrupt","starter",450,"Cancel a reserved operation and recover cargo",(lab,t,a)=>{
            var w=lab.State;
            if(t==0)lab.Execute("arrivals off");
            if(t>0&&a.Count==0&&w.Residents.Any(r=>r.Step==Step.Deliver&&r.Bag["wood"]>0)){
                lab.Execute("cancel 2 29");
                Expect(a,"unlocked",false,w.Locked.Contains(new(2,29)));
                Expect(a,"wood intact",45,w.Inventories().Sum(b=>b["wood"]));
            }
            if(t==450)Expect(a,"observed physical haul",true,a.Count>0);
        }),
        new("templates","lab",5,"Rotate all templates and reject overlaps",(lab,t,a)=>{
            if(t!=0)return;
            foreach(string name in Layout.Names){
                lab.Execute($"template {name} 2 2 1");
                var before=lab.State.Save();
                Reject(lab,"template bedroom 2 2");Expect(a,"atomic "+name,true,before==lab.State.Save());
                lab.Execute("reload");
            }
        })
    };
    public static int Profile(Catalog data, string profile)
    {
        if (profile is not ("fast" or "standard" or "extended")) throw new ArgumentException("Unknown profile");
        foreach (var c in All)
        {
            if (profile == "fast" && c.Duration > 2000) continue;
            if (Runner.Run(data, new[] { "--scenario=" + c.Scenario, "--test=" + c.Id, "--check=60", "--out=reports/" + c.Id, "--history=128" }) != 0) return 1;
        }
        if (profile == "extended")
        {
            foreach (var pair in new[] { ("mixed", 7), ("natural", 30), ("starter", 90), ("stress", 1) })
                if (Runner.Run(data, new[] { "--scenario=" + pair.Item1, "--days=" + pair.Item2, "--seed=42,231", "--sample=5400", "--out=reports/" + pair.Item1 }) != 0) return 1;
            Benchmark.Run(data); IdentityChecks.Measure(data);
        }
        return 0;
    }
}
