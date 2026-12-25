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
    static Vector2 Walk(Vector2 from,Vector2 to,double seconds,float speed)
    {
        float distance=Vector2.Distance(from,to);
        float step=(float)Math.Max(0,seconds)*speed;
        return step>=distance ? to : from+(to-from)*(step/distance);
    }
    static void CheckCorner(Vector2[] pools,int side,int end)
    {
        // With Nidhogg at the top of the screen, A is right and D is up.
        var screen=pools.Select(v=>new Vector2((v.Y-100)*end,(v.X-100)*side)).ToArray();
        Check(screen[0].X<12 && screen[0].Y>17,"Start near the inner X edge and outer Y edge");
        for(int i=0;i<3;i++){
            var v=screen[i];
            Check(v.X>9 && v.Y>9 && v.X<21 && v.Y<21,"First three hits must stay in the same safe corner");
            if(i>0)Check(v.X>screen[i-1].X && v.Y<screen[i-1].Y,"Move diagonally across the corner");
        }
        Check(screen[2].X>16 && screen[2].Y<12,"Third hit must reach the far end of the corner");
        Check(screen[3].X>10 && screen[3].X<screen[2].X && screen[3].Y>0 && screen[3].Y<4,
            "Turn out for hit four, then return to center");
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
        var move=Enumerable.Range(0,4).Select(w=>time("全队带地火"+w)).ToArray();
        var area=a.GetType("Simulant.Simulation.Geometry.ActionArea",true);
        var cross=area.GetMethod("Cross",F).Invoke(null,new object[]{44f,6f});
        var dive=area.GetMethod("Rectangle",F).Invoke(null,new object[]{80f,22f});
        var contains=area.GetMethod("Contains",F);
        int count=0,runs=0;
        foreach(int lane in new[]{-1,0,1})
        foreach(int edge in new[]{-1,1})
        foreach(int x in new[]{-1,1})
        foreach(int z in new[]{-1,1})
        foreach(bool wing in new[]{true,false})
        foreach(bool moogle in new[]{true,false})
        {
            var p=Activator.CreateInstance(plan,F,null,new object[]{new Random(23),lane,edge,x,z,wing},null);
            plan.GetProperty("Moogle",F).SetValue(p,moogle,null);
            var route=Enumerable.Range(0,5).Select(w=>(Vector2)plan.GetMethod("Route",F).Invoke(p,new object[]{w})).ToArray();
            var orbs=(Vector2[,])Field(p,"Orb");
            var white=plan.GetProperty("White",F).GetValue(p,null);
            var heading=plan.GetProperty("WhiteHeading",F).GetValue(p,null);
            foreach(float speed in new[]{6f,7.8f})
            foreach(double delay in new[]{0,.2,.4})
            for(int slot=0;slot<8;slot++){
                var points=route.Select(v=>(Vector2)plan.GetMethod("Cluster",F).Invoke(p,new object[]{v,slot})).ToArray();
                Func<double,Vector2> at=t=>{
                    var pos=points[0];
                    for(int w=0;w<4 && move[w]<t;w++){
                        double until=w==3 ? t : Math.Min(t,move[w+1]);
                        pos=Walk(pos,points[w+1],until-move[w]-delay,speed);
                    }
                    return pos;
                };
                Check(!(bool)contains.Invoke(dive,new object[]{at(time("圣力俯冲")),white,heading}),"Clipped by dive");
                for(int w=0;w<3;w++){
                    var pos=at(time("第"+(w+1)+"批十字爆炸"));
                    for(int j=0;j<3;j++)
                        Check(!(bool)contains.Invoke(cross,new object[]{pos,orbs[w,j],0f}),"Clipped by cross wave "+(w+1));
                }
                runs++;
            }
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
                CheckCorner(pools,lane<0?1:-1,-z);
            }
        }
        Console.WriteLine("PASS {0} frozen hit centers, {1} movement checks, 48 mirrored layouts, both guides, all targets, failed stacks and delayed visuals.",count,runs);
    }
}
'@
Add-Type -TypeDefinition $code -ReferencedAssemblies System.Core.dll,System.Numerics.dll
[WrothPuddleChecks]::Run((Resolve-Path -LiteralPath $AssemblyPath).Path)
