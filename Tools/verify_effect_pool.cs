using System;
using System.Collections.Generic;
using System.Linq;
using VividUnity;

public static class VerifyEffectPool
{
    static void Check(bool condition,string message)
    {
        if (!condition) throw new Exception(message);
    }
    public static void Main()
    {
        foreach (int initialCount in new[] {256,1024})
        {
            var initial=Enumerable.Range(0,initialCount).Select(_=>new EffectSlot()).ToArray();
            int created=0;
            var pool=new EffectSlotPool(initial,index=>{
                Check(index==initialCount+created,"Expansion must preserve draw order.");
                created++;
                return new EffectSlot();
            });
            var hidden=new List<EffectSlot>();
            pool.HideUnused(0,hidden.Add);
            Check(hidden.SequenceEqual(initial),"The first empty frame hides all authored slots.");
            const int peak=4097;
            var frame=Enumerable.Range(0,peak).Select(pool.Get).ToArray();
            pool.HideUnused(peak,hidden.Add);
            Check(pool.Count==peak&&pool.ActiveCount==peak&&created==peak-initialCount,
                "Surface and post pools must grow beyond their serialized capacity.");
            Check(frame.Distinct().Count()==peak&&initial.SequenceEqual(frame.Take(initialCount)),
                "Every batch gets a distinct slot and retains the authored slots.");
            hidden.Clear();
            pool.HideUnused(3,hidden.Add);
            Check(hidden.SequenceEqual(frame.Skip(3))&&pool.ActiveCount==3,
                "A smaller frame must hide every unused expanded graphic and text slot.");
            for (int iteration=0;iteration<100;iteration++)
            {
                for (int i=0;i<peak;i++) Check(ReferenceEquals(pool.Get(i),frame[i]),
                    "Repeated filter passes must reuse the same drawing objects.");
                pool.HideUnused(peak,_=>{});
                pool.HideUnused(iteration%4,_=>{});
            }
            Check(created==peak-initialCount&&pool.Count==peak,
                "Repeated dense frames must not allocate more drawing objects.");
            int prior=created;
            for(int i=pool.InitialCount;i<pool.Count;i++) pool.Get(i);
            Check(created==prior,"Destroying overflow slots must not expand the pool.");
            pool.HideUnused(0,_=>{});
            Check(pool.ActiveCount==0,"Clearing a view must also hide expanded slots.");
            Console.WriteLine("PASS: "+initialCount+" authored slots grow to "+peak+
                ", preserve order and reuse objects across 100 dense filter passes.");
        }
    }
}
