#requires -Version 5.1
# Run with Windows PowerShell 5.1 x64 against a built DLL. No game connection.
[CmdletBinding()]param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Numerics
$code=@'
using System;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.Serialization;

public static class WrothPuddleChecks
{
    const BindingFlags F=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
    static void Check(bool condition,string reason)
    {
        if(!condition)throw new InvalidOperationException(reason);
    }
    static object Field(object source,string name)
    {
        return source.GetType().GetField(name,F).GetValue(source);
    }
    public static void Run(string dll)
    {
        Assembly a=Assembly.LoadFrom(dll);
        const string ns="Simulant.Content.U6a.Presets.";
        var logic=a.GetType(ns+"P6邪念之炎全程Logic",true);
        var plan=a.GetType(ns+"P6WrothPlan",true);
        var player=a.GetType("Simulant.Simulation.Mechanics.PartyMemberSnapshot",true);
        var party=a.GetType("Simulant.Simulation.Mechanics.PartySnapshot",true);
        var timeline=a.GetType("Simulant.Simulation.Timeline.SimTimeline",true);
        var sim=FormatterServices.GetUninitializedObject(logic);
        var tl=Activator.CreateInstance(timeline);
        var target=new int[4];
        var pools=new Vector2[4];
        logic.GetField("_target",F).SetValue(sim,target);
        logic.GetField("_firepos",F).SetValue(sim,pools);
        var capture=logic.GetMethod("LockStack",F);
        Check(capture!=null,"Puddles must be locked at the hit");
        var memberCtor=player.GetConstructors()[0];
        Func<Vector2[],object> snapshot=positions=>{
            var list=Array.CreateInstance(player,8);
            for(int i=0;i<8;i++)list.SetValue(memberCtor.Invoke(new object[]{null,positions[i],i}),i);
            return party.GetConstructors()[0].Invoke(new object[]{list});
        };
        logic.GetMethod("Append",F).Invoke(sim,new[]{tl});
        var nodes=((Array)timeline.GetMethod("Snapshot",F).Invoke(tl,null)).Cast<object>().ToArray();
        Func<string,double> time=name=>(double)Field(nodes.Single(n=>(string)Field(n,"Name")==name),"Seconds");
        var hits=new[]{13.284,14.931,16.494,18.052};
        for(int w=0;w<4;w++){
            Check(Math.Abs(time("死亡轮回"+(w+1))-hits[w])<.0001,"Hit timing");
            Check(Math.Abs(time("全队带地火"+w)-hits[w]-.03)<.0001,"Movement timing");
            Check(Math.Abs(time("第"+(w+1)+"处地火显现")-hits[w]-.97)<.0001,"Display timing");
        }
        int count=0;
        foreach(int lane in new[]{-1,0,1})
        foreach(int edge in new[]{-1,1})
        foreach(int x in new[]{-1,1})
        foreach(int z in new[]{-1,1})
        foreach(bool wing in new[]{true,false})
        {
            var p=Activator.CreateInstance(plan,F,null,new object[]{new Random(23),lane,edge,x,z,wing},null);
            plan.GetProperty("Moogle",F).SetValue(p,true,null);
            var route=Enumerable.Range(0,5).Select(w=>(Vector2)plan.GetMethod("Route",F).Invoke(p,new object[]{w})).ToArray();
            for(int seed=0;seed<8;seed++){
                for(int w=0;w<4;w++){
                    target[w]=(seed+3*w)%8;
                    var points=Enumerable.Range(0,8).Select(i=>(Vector2)plan.GetMethod("Cluster",F)
                        .Invoke(p,new object[]{route[w],i})).ToArray();
                    // One failed stack must still leave a pool under its actual target.
                    if(seed==7)points[(target[w]+1)%8]+=new Vector2(7,0);
                    var frozen=snapshot(points);
                    var rule=capture.Invoke(sim,new object[]{w,frozen});
                    var moved=snapshot(Enumerable.Repeat(route[w+1],8).ToArray());
                    var result=rule.GetType().GetMethod("Evaluate",F).Invoke(rule,new[]{moved});
                    Check((bool)result.GetType().GetProperty("Success").GetValue(result,null)==(seed!=7),"Wrong hit roster");
                    Check(pools[w]==points[target[w]] && pools[w]==(Vector2)result.GetType().GetProperty("Center").GetValue(result,null),
                        "Puddle must use the frozen hit center, even on failure");
                    count++;
                }
                var first=pools[1]-pools[0];
                var second=pools[2]-pools[1];
                Check(first.Y*second.Y<0 && Vector2.Dot(first,second)<0 && first.X*second.X>0,"Lost V turn");
                Check(Vector2.Distance(pools[3],new Vector2(100,100))>10,"Fourth pool entered center");
            }
        }
        Console.WriteLine("PASS {0} frozen hit centers, 48 mirrored layouts, all targets, failed stacks and delayed visuals.",count);
    }
}
'@
Add-Type -TypeDefinition $code -ReferencedAssemblies System.Core.dll,System.Numerics.dll
[WrothPuddleChecks]::Run((Resolve-Path -LiteralPath $AssemblyPath).Path)
