// Loaded by TestUltimateRoutes.ps1 against the actual merged ACT plugin.
// Only construct the simulation plan. Never invoke native renderer callbacks.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.Serialization;

public static class UltimateRouteChecks
{
    const BindingFlags Flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Static;
    const string NS="Simulant.Content.UltimateRoutes.";
    static object Field(object o,string name){return o.GetType().GetField(name,Flags).GetValue(o);}
    static T Get<T>(object o,string name){return (T)Field(o,name);}
    static object[] List(object o,string name){return ((IEnumerable)Field(o,name)).Cast<object>().ToArray();}
    static void Check(bool ok,string message){if(!ok)throw new InvalidOperationException(message);}
    static object Call(object o,string method,params object[] args){
        return o.GetType().GetMethod(method,Flags).Invoke(o,args);
    }

    public static void Run(Assembly asm,int seeds)
    {
        var logicType=asm.GetType(NS+"UltimateLogic",true);
        var actor=asm.GetType("Simulant.Simulation.Runtime.SimActor",true);
        var travelType=asm.GetType(NS+"RouteTravel",true);
        var beatType=asm.GetType(NS+"Beat",true);
        var failure=beatType.GetMethod("Failure",Flags);
        var scored=beatType.GetProperty("Scored",Flags);
        var at=travelType.GetMethod("At",Flags);
        var compiler=FormatterServices.GetUninitializedObject(logicType);
        int checks=0,negative=0,nodes=0,timelines=0,embedded=0;
        foreach(string name in new[]{"CoilCourse","UltimaCourse","AlexanderCourse"}){
            var preset=Activator.CreateInstance(asm.GetType(NS+name,true));
            var build=Get<Delegate>(preset,"Build");
            var center=Get<Vector2>(preset,"Center");
            var radius=Get<float>(preset,"Radius");
            int events=0,mechanics=0;
            for(int seed=0;seed<seeds;seed++){
                var stages=(Array)build.DynamicInvoke(new Random(seed));
                foreach(object stage in stages){
                    var title=Get<string>(stage,"Title");
                    var duration=Get<double>(stage,"Duration");
                    if(Get<int>(stage,"Legacy")!=0){if(seed==0)embedded++;continue;}
                    var path=Activator.CreateInstance(travelType,Flags,null,new object[]{stage,center},null);
                    var actors=List(stage,"Actors");
                    var beats=List(stage,"Beats");
                    Check(actors.Length>0 && beats.Length>0,title+" empty");
                    foreach(var p in Get<Vector2[]>(path,"Opening"))
                        Check(Vector2.Distance(p,center)<=radius+.01,title+" invalid opening");
                    foreach(var m in List(stage,"Moves")){
                        var t=Get<double>(m,"Time");
                        int index=Get<int>(m,"Index");
                        Check(index>=0 && index<actors.Length && t>=0 && t<=duration,title+" actor time "+t);
                    }
                    var last=Get<Vector2[]>(path,"Opening").ToArray();
                    var available=new double[8];
                    foreach(var leg in List(path,"Legs")){
                        int slot=Get<int>(leg,"Slot");
                        var deadline=Get<double>(leg,"Deadline");
                        Check(Get<double>(leg,"Start")>=available[slot]-.005,title+" overlapping movement "+deadline);
                        Check(Vector2.Distance(last[slot],Get<Vector2>(leg,"From"))<.01,title+" discontinuity "+deadline);
                        available[slot]=Get<double>(leg,"End");
                        last[slot]=Get<Vector2>(leg,"To");
                        Check(Get<double>(leg,"End")<=deadline+.005,title+" unreachable "+deadline);
                        Check(Vector2.Distance(Get<Vector2>(leg,"To"),center)<=radius+.01,title+" out of bounds "+deadline);
                    }
                    if(seed==0){
                        var fx=Activator.CreateInstance(asm.GetType(NS+"RouteEffects",true),Flags,null,new[]{stage},null);
                        Check(actors.Length+List(fx,"Helpers").Length<80,title+" excessive actor count");
                        var assigned=(IDictionary)Field(fx,"_indices");
                        var reservations=new Dictionary<int,double>();
                        foreach(var skill in beats.OrderBy(x=>Get<double>(x,"At")-Get<double>(x,"Cast"))){
                            double finish=Get<double>(skill,"At");
                            double cast=Get<double>(skill,"Cast");
                            var caster=Get<int>(skill,"Source");
                            var pool=(int[])assigned[skill];
                            if(Get<bool>(skill,"DrawTrails"))
                                Check(pool!=null && pool.Length==List(skill,"Trails").Length,title+" missing puddle caster");
                            if(cast<=0)continue;
                            foreach(int key in pool??new[]{-1-caster}){
                                double previous;
                                if(reservations.TryGetValue(key,out previous))
                                    Check(previous<=finish-cast+.0001,title+" overlapping casts "+finish);
                                reservations[key]=finish;
                            }
                        }
                        for(int i=0;i<8;i++){
                            var timeline=Call(compiler,"Compile",stage,path,Array.CreateInstance(actor,actors.Length),fx,i,2,(Action)(()=>{}));
                            var all=((IEnumerable)Call(timeline,"Snapshot")).Cast<object>().ToArray();
                            double endTime=Get<double>(all.Last(),"Seconds");
                            Check(endTime>=duration && all.All(x=>Get<double>(x,"Seconds")<=endTime),title+" orphan nodes");
                            nodes+=all.Length;
                            timelines++;
                        }
                    }
                    foreach(var b in beats){
                        if(seed==0)events++;
                        var time=Get<double>(b,"At");
                        int source=Get<int>(b,"Source");
                        string id=title+" "+time+" "+Field(b,"Name");
                        Check(source>=0 && source<actors.Length && time>=0 && time<=duration,id+" invalid source/time");
                        foreach(var link in List(b,"Links")){
                            int from=Get<int>(link,"Item1"),to=Get<int>(link,"Item2");
                            Check(from>=-actors.Length && to>=-actors.Length && from<8 && to<8 && from!=to,id+" bad tether");
                        }
                        if(Get<bool>(b,"DrawTrails"))Check(List(b,"Trails").Length>0 &&
                            List(b,"Trails").All(t=>Get<double>(t,"Item2")>=Get<double>(b,"Cast")),id+" missing ground sample");
                        if(!(bool)scored.GetValue(b,null))continue;
                        if(seed==0)mechanics++;
                        var p=Enumerable.Range(0,8).Select(i=>(Vector2)at.Invoke(path,new object[]{i,time})).ToArray();
                        var trails=List(b,"Trails").Select(x=>(Vector2)at.Invoke(path,new object[]{
                            Get<int>(x,"Item1"),time-Get<double>(x,"Item2")})).ToArray();
                        for(int i=0;i<8;i++){
                            object heading=null;
                            var facing=(IDictionary)Field(b,"Facing");
                            if(facing.Contains(i)){
                                var rule=facing[i];
                                Vector2 dir=Get<Vector2>(rule,"Item1")-p[i];
                                if(Get<bool>(rule,"Item2"))dir=-dir;
                                heading=(float)Math.Atan2(dir.X,dir.Y);
                            }
                            object move=Field(b,"Moving");
                            if(move!=null){
                                Vector2 prev=(Vector2)at.Invoke(path,new object[]{i,time-.35});
                                Vector2 mid=(Vector2)at.Invoke(path,new object[]{i,time-.17});
                                move=Vector2.Distance(prev,mid)+Vector2.Distance(mid,p[i])>.08;
                            }
                            string error=(string)failure.Invoke(b,new object[]{p,i,trails,heading,move});
                            Check(error==null,id+" seed "+seed+" slot "+i+" "+error);
                            checks++;
                            if(seed!=0)continue;
                            if(heading!=null){
                                Check(failure.Invoke(b,new object[]{p,i,trails,(float)heading+(float)Math.PI,move})!=null,id+" wrong heading accepted");
                                negative++;
                            }
                            if(move!=null){
                                Check(failure.Invoke(b,new object[]{p,i,trails,heading,!(bool)move})!=null,id+" wrong movement accepted");
                                negative++;
                            }
                            if(Field(b,"Spots")!=null && Get<double>(b,"Tolerance")>0){
                                var bad=(Vector2[])p.Clone();
                                bad[i]=center+(p[i].X>=center.X?-1:1)*Vector2.UnitX*(radius-1);
                                Check(failure.Invoke(b,new object[]{bad,i,trails,heading,move})!=null,id+" wrong position accepted");
                                negative++;
                            }
                        }
                    }
                }
            }
            Console.WriteLine("PASS {0}: {1} events, {2} scored mechanics (seed 0 excluding embedded chapters)",name,events,mechanics);
        }
        Check(timelines==184 && embedded==2 && negative>0,"Incomplete timeline coverage");
        Console.WriteLine("PASS {0} seeds, {1} role checks, {2} deliberate errors, {3} timeline plans ({4} nodes), {5} embedded chapters",
            seeds,checks,negative,timelines,nodes,embedded);
    }
}
