#requires -Version 5.1
# Check P5 blind-mode identities from the built DLL, without ACT or a game client.
[CmdletBinding()]param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
if (![Environment]::Is64BitProcess) { throw 'Run with 64-bit Windows PowerShell.' }
$code=@'
using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;

public static class DsrBlindP5Checks
{
    const string NS="Simulant.Content.U6a.Presets.";
    const BindingFlags All=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static|BindingFlags.Instance;
    static readonly string[] Roles={"MT","ST","H1","H2","D1","D2","D3","D4"};
    static readonly Regex Solution=new Regex("站到|走到|落点|躲开|避开|集合|靠场心|[往走去][东西南北左右]");

    static void Check(bool ok,string reason)
    {
        if(!ok) throw new InvalidOperationException(reason);
    }
    static T Bind<T>(Type type,string name) where T:class
    {
        return (T)(object)Delegate.CreateDelegate(typeof(T),type.GetMethod(name,All));
    }
    static void Expect(string cue,int self,string identity,int number=0)
    {
        string expected=identity+(number==0 ? "" : " "+number);
        Check(!String.IsNullOrWhiteSpace(cue) && cue.Contains(identity) &&
            (number==0 || cue.Contains(number.ToString())),Roles[self]+" expected "+expected+", got "+cue);
        Check(!Solution.IsMatch(cue),"Identity text gave a movement solution: "+cue);
    }
    static void CheckDoom(string cue,int self,bool doomed)
    {
        Expect(cue,self,doomed ? "死宣" : "无死宣");
        Check(doomed!=cue.Contains("无死宣"),"Wrong doom group: "+cue);
    }
    public static void Run(string dll)
    {
        var assembly=Assembly.LoadFrom(dll);
        var identity=assembly.GetType(NS+"DsrBlindIdentity",true);
        var wrath=Bind<Func<int[],int,string>>(identity,"Wrath");
        var green=Bind<Func<int[],int,int,string>>(identity,"Green");
        var doom=Bind<Func<int[],int,bool,string>>(identity,"Doom");
        var chain=Bind<Func<int[],int,bool,string>>(identity,"Chain");
        var tail=assembly.GetType(NS+"WrathTailPlan",true);
        var full=assembly.GetType(NS+"FullDothPlan",true);
        var doth=assembly.GetType(NS+"DothPlan",true);
        var assign=Bind<Func<Random,int,int,bool,int[]>>(doth,"Assign");
        var duty=Bind<Func<int,bool,int>>(doth,"Duty");
        var partner=Bind<Func<int,int>>(doth,"Partner");
        var icon=Bind<Func<int,bool,uint>>(doth,"Icon");
        var symbols=new[]{"圆","三角","方","叉"};
        var seats=Enumerable.Range(0,8).ToArray();
        int first=0,second=0,groups=0,pairs=0;
        Action<int[],bool> checkChains=(slots,mirror)=>{
            var original=(int[])slots.Clone();
            for(int task=0;task<8;task++){
                int self=slots[task],mate=partner(task);
                string text=chain(slots,self,mirror);
                CheckDoom(text,self,task<4);
                uint mark=icon(task,mirror);
                Check(mark>=281 && mark<=284 && mark==icon(mate,mirror),"Unexpected chain markers");
                Expect(text,self,symbols[mark-281]);
                Expect(text,self,Roles[slots[mate]]);
                pairs++;
            }
            Check(slots.SequenceEqual(original),"A chain cue changed the party order");
        };

        foreach(bool moogle in new[]{false,true}){
            var draw=Bind<Func<Random,int,int,int[]>>(full,moogle ? "AssignMoogle" : "Assign");
            var priority=moogle ? seats : new[]{0,1,4,5,6,7,2,3};
            for(int seed=0;seed<32;seed++){
                var random=new Random(seed);
                var order=seats.OrderBy(i=>random.Next()).ToArray();
                if(moogle){
                    object plan=Activator.CreateInstance(tail,All,null,new object[]{random},null);
                    tail.GetMethod("MoogleOrder",All).Invoke(plan,new object[]{order});
                }
                var saved=(int[])order.Clone();
                for(int t=0;t<8;t++){
                    int self=order[t];
                    var text=wrath(order,self);
                    if(t<2){
                        Expect(text,self,"枪线");
                        Expect(text,self,t==0 ? "一" : "二");
                    }else if(t==2) Expect(text,self,"蓝标");
                    else Expect(text,self,"无标",t-2);
                    Check(!text.Contains("绿标"),"Green disclosed before its event");
                    first++;
                    for(int g=3;g<8;g++){
                        var next=green(order,self,g);
                        if(t<3) Check(next==null,"A marked player acquired a second queue number");
                        else if(t==g) Expect(next,self,"绿标");
                        else Expect(next,self,"无标",t-2-(g<t ? 1 : 0));
                        second++;
                    }
                }
                Check(order.SequenceEqual(saved),"A Wrath cue changed the party order");

                foreach(int self in seats){
                    for(int forced=0;forced<=2;forced++){
                        var slots=draw(random,self,forced);
                        bool doomed=slots.Take(4).Contains(self);
                        Check(forced==0 || doomed==(forced==1),"Forced doom assignment failed");
                        var original=(int[])slots.Clone();
                        foreach(int local in seats){
                            bool affected=slots.Take(4).Contains(local);
                            var group=slots.Skip(affected ? 0 : 4).Take(4);
                            int position=Array.IndexOf(priority.Where(s=>group.Contains(s)).ToArray(),local)+1;
                            var text=doom(slots,local,moogle);
                            CheckDoom(text,local,affected);
                            Expect(text,local,"死宣",position);
                            groups++;
                        }
                        Check(slots.SequenceEqual(original),"Doom order changed");
                        checkChains(slots,moogle || seed%2==0);
                    }
                    // Standalone short practice can force any of the six marker combinations.
                    for(int mark=0;mark<=6;mark++){
                        bool mirror=moogle || seed%2==0;
                        var slots=assign(random,self,mark,mirror);
                        Check(mark==0 || duty(Array.IndexOf(slots,self),mirror)==mark,"Forced chain assignment failed");
                        checkChains(slots,mirror);
                    }
                }
            }
        }
        Console.WriteLine("PASS P5 blind cues: {0} Wrath, {1} green, {2} doom ranks, {3} chain identities. Both guides, all seats, forced and random draws.",first,second,groups,pairs);
    }
}
'@
if ($PSVersionTable.PSEdition -eq 'Desktop') {
    Add-Type -TypeDefinition $code -ReferencedAssemblies System.dll,System.Core.dll
} else {
    Add-Type -TypeDefinition $code
}
[DsrBlindP5Checks]::Run((Resolve-Path -LiteralPath $AssemblyPath).Path)
