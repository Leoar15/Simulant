using Simulant.Core;
using Simulant.Core.Party;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed partial class P6双龙逻辑
    {
        private void AddRelayDrill(SimTimeline tl)
        {
            double[] times = { 6, 14, 22, 30, 39 };
            AddInitial(tl, times, .2);
            for (int i=1; i<=3; ++i)
                AddPass(tl, i, times, times[i-1]+1);
            tl.At(30.5, () =>
            {
                MoveTeam(i => P6VowPlan.North + new Vector2(i==4 || i==5 ? (i==4 ? -.4f : .4f) : (i%2==0 ? -9 : 9), 0), 35.8);
                GuideEcho("［四传预备］去 A 侧北墙模拟双龙落地。D1、D2 留在原地，其他人散开。");
            }, "四传前到北墙");
            AddPass(tl, 4, times, 36);
            FinishAt(tl, 40.5);
        }

        private void AddInitial(SimTimeline tl, double[] times, double spread)
        {
            tl.At(spread, () =>
            {
                GuideEcho("［灭杀的誓言］双坦双奶回中，四名 DPS 远离场中并分散。");
                MoveTeam(P6VowPlan.Spread, times[0]);
            }, "首毒前四人分散");
            tl.At(times[0], () =>
            {
                int holder = _vow.Holders[0];
                VowHit(0, holder);
                GiveVow(0, times);
                GuideEcho("［首毒］" + string.Join(" → ", _vow.Holders.Select(i => Roles[i])) + "。");
            }, "灭杀的誓言首毒");
        }

        private void VowHit(int pass, int source)
        {
            var pos = Party.Select(a=>a.JudgementPosition).ToArray();
            var hits = P6VowPlan.VowHits(pos,source);
            _dark.ExecuteActionEffect(pass == 0 ? 0x6D30u : 0x6D31u, Party[source], null, hits.Select(i=>Party[i]), 8, 0, false);
            var errors = _vow.VowErrors(pos, pass);
            if (errors.Length == 0) return;
            string hint = pass == 0 ? "四名 DPS 彼此拉开，坦奶回中。" :
                $"第 {pass} 传应由 {Roles[source]} 和 {Roles[_vow.Holders[pass]]} 在{(pass == 4 ? "北墙" : "场中")}单独交接，实际命中 {string.Join("、", hits.Select(i=>Roles[i]))}。";
            ReportPracticeMistake(errors, "灭杀的誓言：" + hint);
        }

        private void GiveVow(int pass, double[] times)
        {
            float duration = pass < 4 ? (float)(times[pass+1]-times[pass]) + .15f : 34;
            Party[_vow.Holders[pass]].SetStatus(Vow, duration, source:_dark);
            CueVow(pass);
        }

        private void CueVow(int pass)
        {
            int holder = _vow.Holders[pass];
            bool mine = holder == PlayerSlot - 1;
            BlindCue($"［灭杀的誓言］{(pass == 0 ? "首毒" : $"第 {pass} 传")}　{Roles[holder]}{(mine ? "（你）" : "")}", banner:mine);
        }

        private void RestoreRelay(int previous, double[] times)
        {
            var member = Party[_vow.Holders[previous]];
            member.SetStatus(Vow, (float)times[previous+1]+.15f, source:_dark);
            for (int i=1; i<=previous; ++i)
                if (times[i]+100 > 0)
                    Party[_vow.Holders[i-1]].SetStatus(Immunity, (float)(times[i]+100), source:_dark);
            CueVow(previous);
            GuideEcho("［传毒接续］" + string.Join(" → ", _vow.Holders.Skip(previous).Select(i=>Roles[i])) + "。");
        }

        private void AddPass(SimTimeline tl, int pass, double[] times, double prepare)
        {
            int source = _vow.Holders[pass-1], target = _vow.Holders[pass];
            tl.At(prepare, () =>
            {
                string area = pass == 4 ? "留在北墙，其余人向南" : "场中交接，其余人远离";
                GuideEcho($"［第 {pass} 传］{Roles[source]} → {Roles[target]}，{area}。");
                MoveTeam(i => _vow.Meet(pass,i), times[pass]);
            }, $"第{pass}传站位");
            tl.At(times[pass], () =>
            {
                VowHit(pass,source);
                // 失误也按既定次序交棒，保证下个机制仍可独立练习。专项按短时间轴缩短首个疫苗。
                Party[source].RemoveStatus(Vow,_dark);
                float duration = Section == 4 && pass == 1 ? (float)(times[4]-times[1]-1.8) : 100;
                Party[source].SetStatus(Immunity,duration,source:_dark);
                GiveVow(pass,times);
            }, $"灭杀的誓言第{pass}传");
        }

        private void ClearRelay()
        {
            foreach (int slot in _vow.Holders.Distinct())
            {
                Party[slot].RemoveStatus(Vow,_dark);
                Party[slot].RemoveStatus(Immunity,_dark);
            }
        }

        private void AddStacks(SimTimeline tl, double start, bool first)
        {
            double hit = start + 8.19;
            bool darkHigh = Random.Next(2) == 0;
            bool balanced = false;
            uint lower = first ? 7600000u : 3900000u;
            string name = first ? "第一次死亡顿悟" : "第二次死亡顿悟";
            tl.At(start, () =>
            {
                _white.Cast(0x6D41, target:_white, castTime:7.97f);
                _dark.Cast(0x6D43, target:_dark, castTime:7.97f);
                _dark.Entity.SetNetworkVitals(darkHigh ? lower+500000 : lower);
                _white.Entity.SetNetworkVitals(darkHigh ? lower : lower+500000);
                MoveTeam(P6VowPlan.Stack,hit);
                GuideEcho("［" + name + "］MT 组跟 H1 北，ST 组跟 H2 南，四人分摊。" +
                    (Balance == 0 ? "队友自动修血。" : "选中血量较高的" + (darkHigh ? "邪龙" : "圣龙") + "协助修血。"));
                BlindCue($"［{name}］分摊点名　H1{(PlayerSlot == 3 ? "（你）" : "")}、H2{(PlayerSlot == 4 ? "（你）" : "")}");
            }, name+"读条");
            // 只读模拟场景中的目标，以切换目标练习代替真实输出。
            tl.Repeat(start+.3, .2, 39, n =>
            {
                if (balanced) return;
                var higher = darkHigh ? _dark : _white;
                if (Balance == 0 ? n < 15 : (SimPartyService.GetSelectedTarget() != higher.Address &&
                    SimPartyService.GetSelectedTarget(true) != higher.Address)) return;
                balanced = true;
                higher.Entity.SetNetworkVitals(lower+100000);
                GameChat.SendEcho("［死亡顿悟］模拟血差已降至 1%。");
            }, name+"模拟修血");
            tl.At(hit, () =>
            {
                var pos = Party.Select(a=>a.JudgementPosition).ToArray();
                for (int i=0; i<2; ++i)
                {
                    int healer=2+i;
                    var hits=P6VowPlan.StackHits(pos,healer);
                    (i==0 ? _dark : _white).ExecuteActionEffect(i==0 ? 0x6D44u : 0x6D42u, Party[healer], null,
                        hits.Select(s=>Party[s]), 8, 0, false);
                }
                if (!balanced) ReportPracticeMistake(new[]{PlayerSlot-1},name+"：模拟血差仍有 5%，读条内选中血量较高的龙。");
                var errors=P6VowPlan.StackErrors(pos);
                if (errors.Length != 0)
                    ReportPracticeMistake(errors,name+"：北 MT、H1、D1、D3，南 ST、H2、D2、D4。两组分别跟紧治疗。");
            }, name+"双奶分摊");
        }

        // 转场使用公开时间轴的三个技能间隔。胜利时点是练习用的假定值。
        private static Vector2 RallyPoint(int i)
            => Center + new Vector2((i%4-1.5f)*.6f,i<4 ? -.6f : .6f);

        internal static void RegroupForFinal(System.Collections.Generic.IReadOnlyList<SimActor> party,int self,double now)
        {
            for (int i=0;i<party.Count;i++)
                if (i!=self && !party[i].IsRemoteParticipant)
                    party[i].MoveForMechanic(RallyPoint(i),now+4.9,now+5,urgent:true);
        }

        private void AddTransition(SimTimeline tl, double start, bool continueToP7=false)
        {
            tl.At(start, () =>
            {
                if (Section != 5) ClearRelay();
                foreach (var dragon in new[] { _white, _dark })
                {
                    dragon.StopCasting();
                    dragon.SetTargetable(false);
                    dragon.ActorSetPos(new Vector3(180,180,0), 0);
                }
                if(!continueToP7)MoveTeam(RallyPoint, start+5);
                GuideEcho("［转场］双龙击破，回中集合。依次准备苦闷咆哮、冲击波、异史终结。","［转场］双龙击破。");
            }, "双龙击破");
            if(continueToP7)
            {
                // The P7 intro owns all three pulses, including their support checks.
                FinishAt(tl,start);
                return;
            }
            void Pulse(double time, int index, uint id, string title, string message)
            {
                tl.At(start+time, () =>
                {
                    _helpers[index].ExecuteActionEffectAt(id,V(Center),0,hitTargets:Party,damageHits:false);
                    GameChat.SendEcho("［"+title+"］"+message);
                }, title);
            }
            Pulse(6,0,0x717A,"苦闷咆哮","准备回复与持续伤害处理。");
            Pulse(23,1,0x71E4,"冲击波","注意持续伤害，下一次全屏伤害前准备减伤。");
            tl.At(start+32,()=>GameChat.SendEcho("［莫古力］准备团减、护盾和个人减伤。"),"转场减伤提示");
            Pulse(38.8,2,0x7438,"异史终结","转场结束。");
            FinishAt(tl,start+40);
        }
    }
}
