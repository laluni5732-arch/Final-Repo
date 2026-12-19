using System.Runtime.CompilerServices;
using Districts;
using GameHUD;

static class Extra
{
    // Headless fixtures supply managed data only. No Unity scene or asset loader runs.
    static T Fixture<T>() where T : class => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));

    public static void Run(Action<string,bool> check)
    {
        var item = Fixture<ItemDefinition>();
        item.displayName = "Test rounds";
        item.maxStack = 10;
        var bag = new ItemContainer("Bag",1);
        check("add and inspect",bag.TryAdd(new ItemStack(item,8)) && bag[0].ToString()=="Test rounds x8");
        var next = new ItemStack(item,5);
        check("partial merge leaves three",!bag.TryAdd(next) && next.Count==3 && bag[0].Count==10);
        check("full stack refuses retry",!bag.TryAdd(next) && next.Count==3);
        check("remove existing units only",bag.Remove(item,12)==10 && bag.UsedSlots==0);
        check("empty removal is harmless",bag.Remove(item,1)==0);
        var definitions = new ZoneDefinition[4];
        typeof(CityZones).GetField("_defs", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)!.SetValue(null,definitions);
        foreach(var (id,level) in new[]{(ZoneId.Subs,1),(ZoneId.Slums,12),(ZoneId.Rich,22)})
        {
            var zone = Fixture<ZoneDefinition>();
            zone.id=id;
            ZoneDefinition.Defaults(zone);
            definitions[(int)id]=zone;
            check(id+" rejects below and allows at threshold", !CityZones.Allows(id,level-1) && CityZones.Allows(id,level));
            check(id+" fallback clearance", zone.requiredLevel==level);
        }
    }
}
