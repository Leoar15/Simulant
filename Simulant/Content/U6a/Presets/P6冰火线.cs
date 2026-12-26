using Simulant.Core;
using Simulant.Game;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    internal sealed partial class P6双龙逻辑
    {
        private const ushort Boiling = 0xB52, Freezing = 0xB53, Pyretic = 0x3C0, DeepFreeze = 0xD98;
        private readonly uint[] _breathLinks = new uint[8];
        private readonly int[] _breathElement = new int[8];
        private readonly bool[] _movedDuringHeat = new bool[8];
        private Vector2[] _elementOrigins;
        private P6BreathPlan _breathPlan;

        private Vector2[] BreathPositions() => Party.Select(actor => actor.JudgementPosition).ToArray();
        private SimActor BreathSource(int slot) => _breathPlan.Fire(slot) ? _dark : _white;

        // 连线出现时刻为零。整段起算分别为 14.65 秒和 135 秒，保留两轮实际的细微时差。
        private void AddBreaths(SimTimeline tl, double start, bool second)
        {
            var name = second ? "第二轮冰火线" : "第一轮冰火线";
            double hit = start + (second ? 7.17 : 7.18);
            if (!second)
                tl.At(Math.Max(0, start - 3), () =>
                {
                    var initial = new[] { new Vector2(-3, -3), new Vector2(3, -3), new Vector2(-5.5f, 13),
                        new Vector2(5.5f, 13), new Vector2(-.3f, 9.3f), new Vector2(.3f, 9.3f),
                        new Vector2(-5.5f, 14), new Vector2(5.5f, 14) };
                    MoveBreathParty(slot => Center + initial[slot], start, start + .1);
                    GuideEcho("［莫古力·一冰火］南侧三角，左 H1/D3、右 H2/D4、中 D1/D2。同色组的 D2、D3、D4 对换。");
                }, "三角冰火预站位");
            tl.At(start, () =>
            {
                var masks = P6BreathPlan.FireMasks;
                _breathPlan = new P6BreathPlan(second, masks[Random.Next(masks.Length)], Random.Next(3), Random.Next(2) == 0);
                Array.Clear(_breathElement, 0, _breathElement.Length);
                UpdateBreathLinks();
                if (EntityManager.BlindPractice)
                {
                    // 队友模型被隐藏时，按职能列出线色。只在连线生成时发一次，线长变化不重发。
                    string LineGroup(bool fire) => string.Join("、", P6BreathPlan.Tethered
                        .Where(s => _breathPlan.Fire(s) == fire).Select(s => Roles[s]));
                    BlindCue($"［{name}］火线 {LineGroup(true)}　冰线 {LineGroup(false)}", banner:false);
                }
                MoveBreathParty(slot => _breathPlan.Stations[slot], hit - .35, hit + .18);
            }, name + "六人连线");
            tl.Repeat(start + .1, .1, 70, _ => UpdateBreathLinks(), name + "线长变化");
            tl.At(start + (second ? .08 : .09), CastBreaths, name + "双龙吐息读条");
            tl.At(hit - .81, () =>
            {
                _dark.ExecuteActionEffect(BreathCast(0), _dark);
                _white.ExecuteActionEffect(BreathCast(1), _white);
            }, name + "读条结束");
            tl.At(hit - .09, ResolveBlizzard, name + "暴风雪月环");
            tl.At(hit, ResolveBreaths, name + "六道吐息与双坦死刑");
            if (!second)
            {
                tl.At(hit + 10.95, () =>
                {
                    foreach (int slot in P6BreathPlan.Tethered)
                        if (_breathElement[slot] != 0)
                            Party[slot].RemoveStatus(_breathElement[slot] > 0 ? Boiling : Freezing, BreathSource(slot));
                }, "收回首轮未抵消的残留状态");
                return;
            }

            tl.At(hit + .35, () =>
            {
                MoveBreathParty(slot => Center + (slot < 2 ? new Vector2(slot == 0 ? -4 : 4, -14) :
                    new Vector2((slot - 4.5f) * .4f, -9)), start + 13.25, start + 13.5);
                GuideEcho("［莫古力·双龙俯冲］去 A 侧等待。双坦挡第一人，MT 左 ST 右。渐冻吃邪龙，渐热吃圣龙。");
            }, "双龙俯冲北侧预站位");
            tl.At(start + 13.5, () =>
            {
                for (int lane = 0; lane < 2; lane++)
                {
                    var dragon = DiveDragon(lane);
                    dragon.SetTargetable(false);
                    dragon.ActorSetPos(V(_breathPlan.DiveOrigin(lane)), 0);
                    dragon.ActorControl(ActorControlCategory.PlayActionTimeline, 0x1E43);
                }
                MoveBreathParty(_breathPlan.DiveStation, start + 17.75, start + 19.85);
                BlindCue(_breathPlan.FireLeft ? "［双龙俯冲］左邪龙　右圣龙" : "［双龙俯冲］左圣龙　右邪龙");
                string side = _breathPlan.AssignedLane(PlayerSlot - 1) == 0 ? "左" : "右";
                GuideEcho("［莫古力·双龙俯冲］" + (_breathPlan.FireLeft ? "左邪右圣" : "左圣右邪") +
                    "，你去" + side + (PlayerSlot <= 2 ? "侧最前方。" : "侧坦克身后，站稳停手。"));
            }, "双龙出现并选相反属性半场");
            tl.At(start + 14.7, () =>
            {
                _dark.Cast(0x6D3Eu, target:_dark, omenHeading:0, castTime:4.7f, executeOnFinish:false);
                _white.Cast(0x6D3Fu, target:_white, omenHeading:0, castTime:4.7f, executeOnFinish:false);
            }, "双龙俯冲读条");
            tl.At(start + 18.13, TurnBreathElements, "渐热渐冻转为热病冻结");
            tl.Repeat(start + 18.18, .10, 16, _ => ObservePyretic(), "检查热病位移");
            tl.At(start + 19.70, ResolveCleansingDive, "双龙俯冲消冰火");
            tl.At(start + 20.10, () =>
            {
                MoveBreathParty(P6BreathPlan.NorthWall, start + 25.7, start + 26.75);
                GuideEcho("［莫古力·双龙落地］贴北墙躲距离衰减，D1、D2 在正北等待最后一次传毒。");
            }, "躲双龙落地距离衰减");
            tl.At(start + 21, ClearTransformedElements, "清理未消除的热病与冻结");
            tl.At(start + 21.7, () =>
            {
                _dark.Entity.DisableDraw();
                _white.Entity.DisableDraw();
            }, "俯冲后双龙离场");
            tl.At(start + 24.5, () =>
            {
                _dark.ActorSetPos(V(P6BreathPlan.Landings[0]), 0);
                _white.ActorSetPos(V(P6BreathPlan.Landings[1]), (float)Math.PI);
                foreach (var dragon in new[] { _dark, _white })
                {
                    dragon.EnableDraw();
                    dragon.SetReadyToDraw();
                    dragon.SetTargetable(true);
                }
            }, "双龙归位");
            tl.At(start + 25.8, () =>
            {
                _dark.ExecuteActionEffect(0x6D40u, _dark);
                _white.ExecuteActionEffect(0x6D40u, _white);
            }, "双龙落地动作");
            tl.At(start + 26.69, ResolveTouchdown, "双龙落地衰减判定");
        }

        private void MoveBreathParty(Func<int, Vector2> destination, double arrive, double hold)
        {
            foreach (int slot in P6BreathPlan.Slots)
                if (slot != PlayerSlot - 1)
                    Party[slot].MoveForMechanic(SimPosition.Ellipse(destination(slot), .08f),
                        _origin + arrive, _origin + hold, urgent:true);
        }

        private void UpdateBreathLinks()
        {
            foreach (int slot in P6BreathPlan.Tethered)
            {
                uint link = _breathPlan.Line(slot, Party[slot].JudgementPosition);
                if (_breathLinks[slot] == link) continue;
                if (_breathLinks[slot] != 0) Party[slot].CancelTether(0, _breathLinks[slot]);
                _breathLinks[slot] = link;
                Party[slot].TetherTo(BreathSource(slot), link);
            }
        }

        private void RemoveBreathLinks()
        {
            foreach (int slot in P6BreathPlan.Tethered)
            {
                if (_breathLinks[slot] == 0) continue;
                if (slot < Party.Count && Party[slot].IsActive) Party[slot].CancelTether(0, _breathLinks[slot]);
                _breathLinks[slot] = 0;
            }
        }

        private uint BreathCast(int dragon)
        {
            bool glow = _breathPlan.Glowing == P6BreathPlan.Both || _breathPlan.Glowing == dragon + 1;
            return (dragon == 0 ? 0x6D32u : 0x6D34u) + (glow ? 1u : 0u);
        }

        private void CastBreaths()
        {
            _dark.Cast(BreathCast(0), target:_dark, castTime:6, executeOnFinish:false);
            _white.Cast(BreathCast(1), target:_white, castTime:6, executeOnFinish:false);
            _helpers[6].ActorSetPos(V(Center), 0);
            _helpers[6].Cast(0x6D38u, target:_helpers[6], omenPosition:V(Center), castTime:6.7f, executeOnFinish:false);
            int self = PlayerSlot - 1;
            var glow = _breathPlan.Glowing == P6BreathPlan.Both ? "双龙发光" :
                _breathPlan.Glowing == P6BreathPlan.FireGlow ? "邪龙发光" : "圣龙发光";
            var line = self < 2 ? "无连线" : _breathPlan.Fire(self) ? "火线" : "冰线";
            BlindCue($"［冰火线］本人{line}　{glow}");
            string instruction;
            if (self < 2)
                instruction = _breathPlan.Glowing == P6BreathPlan.Both ? "双龙发光，双坦场中重合。" :
                    (_breathPlan.Glowing == P6BreathPlan.FireGlow ? "邪龙发光，ST 接风圈。" : "圣龙发光，MT 接风圈。") +
                    (self == 0 ? "去左上躲扇形。" : _breathPlan.Second ? "去右下躲扇形。" : "去右上躲扇形。");
            else
            {
                var place = _breathPlan.Stations[self];
                string side = place.X < 99 ? "左下" : place.X > 101 ? "右下" : "2、3 之间";
                string[] fixedSpots = { "A 侧月环内沿", "C 侧月环内沿", "1 内侧白砖", "3 内侧白砖", "右上月环内沿", "左下月环内沿" };
                instruction = (_breathPlan.Fire(self) ? "火线，" : "冰线，") + (_breathPlan.Second ?
                    fixedSpots[self-2] + "单独接线。" : "去" + side + "，和 " + Roles[_breathPlan.Partners[self]] + " 叠在一起。");
            }
            GuideEcho((_breathPlan.Second ? "［莫古力·二冰火］" : "［莫古力·一冰火］") + instruction);
        }

        private void ResolveBlizzard()
        {
            var hits = P6BreathPlan.Slots.Where(slot => P6BreathPlan.InBlizzard(Party[slot].JudgementPosition)).ToArray();
            _helpers[6].ExecuteActionEffectAt(0x6D38u, V(Center), 0, hitTargets:hits.Select(s => Party[s]), damageHits:false);
            if (hits.Length != 0) ReportPracticeMistake(hits, "暴风雪：请站在月环内。");
        }

        private void ResolveBreaths()
        {
            var positions = BreathPositions();
            var plan = _breathPlan;
            RemoveBreathLinks();
            var hits = plan.BreathHits(positions);
            foreach (int slot in P6BreathPlan.Tethered)
            {
                var helper = _helpers[slot - 2];
                float heading = P6BreathPlan.Face(plan.Source(slot), positions[slot]);
                helper.ActorSetPos(V(plan.Source(slot)), heading);
                helper.ExecuteActionEffect(plan.Fire(slot) ? 0x6D36u : 0x6D37u, Party[slot], heading,
                    hits[slot].Select(s => Party[s]), 8, 0, false);
            }
            plan.CountBreaths(hits, out var fire, out var ice);
            foreach (int slot in P6BreathPlan.Slots)
            {
                var actor = Party[slot];
                if (fire[slot] > 0) actor.SetStatus((ushort)0xB56, 3, source:_dark);
                if (ice[slot] > 0) actor.SetStatus((ushort)0xB57, 3, source:_white);
                if (fire[slot] + ice[slot] > 0) actor.SetStatus((ushort)695, 3, source:fire[slot] > 0 ? _dark : _white);
                if (slot < 2) continue;
                _breathElement[slot] = Math.Sign(fire[slot] - ice[slot]);
                if (_breathElement[slot] != 0)
                    actor.SetStatus(_breathElement[slot] > 0 ? Boiling : Freezing, 11, source:BreathSource(slot));
            }
            var offenders = plan.Offenders(positions, false);
            int self = PlayerSlot - 1;
            if (self >= 2 && (plan.Second || _breathElement[self] != 0))
                BlindCue("［吐息］本人状态　" + (_breathElement[self] > 0 ? "渐热" : _breathElement[self] < 0 ? "渐冻" : "无属性"));
            if (offenders.Length != 0)
                ReportPracticeMistake(offenders, plan.Second ? "二冰火：六人各自单吃，保留属性进双龙俯冲。" :
                    "一冰火：每组需要一火一冰相互抵消，双坦避开冰火扇形。");
            for (int dragon = 0; dragon < 2; dragon++)
            {
                var source = dragon == 0 ? _dark : _white;
                var targets = plan.TankHits(positions, dragon).Select(slot => Party[slot]);
                bool shared = plan.Glowing == P6BreathPlan.Both;
                bool cone = plan.Glowing == dragon + 1;
                uint action = shared ? 0x6D39u + (uint)dragon : cone ? 0x6D3Bu + (uint)dragon : 0x6D3Du;
                source.ExecuteActionEffect(action, cone ? source : Party[dragon], dragon == 0 ? East : -East, targets, 8, 0, false);
            }
            var tankErrors = plan.Offenders(positions, true);
            if (tankErrors.Length != 0)
                ReportPracticeMistake(tankErrors, plan.Glowing == P6BreathPlan.Both ?
                    "光暗死刑：双坦在中场一起承受，其他人远离。" : "风圈死刑：离开正面扇形，避开风圈坦克。");
        }

        private SimActor DiveDragon(int lane) => _breathPlan.IsFireLane(lane) ? _dark : _white;

        private void TurnBreathElements()
        {
            _elementOrigins = BreathPositions();
            Array.Clear(_movedDuringHeat, 0, _movedDuringHeat.Length);
            foreach (int slot in P6BreathPlan.Tethered)
            {
                if (_breathElement[slot] == 0) continue;
                bool hot = _breathElement[slot] > 0;
                Party[slot].RemoveStatus(hot ? Boiling : Freezing, BreathSource(slot));
                Party[slot].SetStatus(hot ? Pyretic : DeepFreeze, 30, source:BreathSource(slot));
                if (slot == PlayerSlot - 1) BlindCue(hot ? "［双龙俯冲］你获得热病" : "［双龙俯冲］你被冻结");
            }
        }

        private void ObservePyretic()
        {
            foreach (int slot in P6BreathPlan.Tethered)
                if (_breathElement[slot] > 0 && Vector2.DistanceSquared(Party[slot].JudgementPosition, _elementOrigins[slot]) > 1)
                    _movedDuringHeat[slot] = true;
        }

        private void ResolveCleansingDive()
        {
            ObservePyretic();
            var positions = BreathPositions();
            var errors = new HashSet<int>();
            var lanes = new int[8];
            for (int lane = 0; lane < 2; lane++)
            {
                bool fire = _breathPlan.IsFireLane(lane);
                var hits = _breathPlan.DiveHits(positions, lane);
                var source = DiveDragon(lane);
                source.ExecuteActionEffect(fire ? 0x6D3Eu : 0x6D3Fu, source, 0, hits.Select(s => Party[s]), 8, 0, false);
                int? baitError = _breathPlan.DiveBaitError(positions, lane, hits);
                if (baitError.HasValue) errors.Add(baitError.Value);
                if (hits.Length > 0)
                    Party[hits[0]].SetStatus((ushort)(fire ? 0xB81 : 0xB82), 27, source:source);
                foreach (int slot in hits)
                {
                    lanes[slot]++;
                    if (slot < 2) continue;
                    if (_breathElement[slot] != (fire ? -1 : 1)) { errors.Add(slot); continue; }
                    Party[slot].RemoveStatus(fire ? DeepFreeze : Pyretic, BreathSource(slot));
                }
            }
            foreach (int slot in P6BreathPlan.Slots)
                if (lanes[slot] != 1 || P6BreathPlan.Outside(positions[slot])) errors.Add(slot);
            if (errors.Count > 0) ReportPracticeMistake(errors, "双龙俯冲：MT 挡左、ST 挡右。渐热吃冰，渐冻吃火，避开中线。");
            var moved = P6BreathPlan.Tethered.Where(slot => _movedDuringHeat[slot]).ToArray();
            if (moved.Length > 0) ReportPracticeMistake(moved, "热病生效后需要站定至俯冲命中。");
        }

        private void ClearTransformedElements()
        {
            foreach (int slot in P6BreathPlan.Tethered)
            {
                if (_breathElement[slot] == 0 || slot >= Party.Count || !Party[slot].IsActive) continue;
                var source = BreathSource(slot);
                if (source?.IsActive != true) continue;
                Party[slot].RemoveStatus(_breathElement[slot] > 0 ? Pyretic : DeepFreeze, source);
            }
            _elementOrigins = null;
        }

        private void ResolveTouchdown()
        {
            var p = BreathPositions();
            var hits = new HashSet<int>();
            for (int dragon = 0; dragon < 2; dragon++)
            {
                var source = dragon == 0 ? _dark : _white;
                source.ExecuteActionEffectAt(0x70E7u, V(P6BreathPlan.Landings[dragon]), 0, hitTargets:Party, damageHits:false);
                hits.UnionWith(P6BreathPlan.Slots.Where(slot => P6BreathPlan.NearLanding(p[slot], dragon)));
            }
            if (hits.Count != 0) ReportPracticeMistake(hits, "双龙落地：距离落点太近，去北侧场边。");
        }

        private void ClearBreaths()
        {
            if (_breathPlan == null) return;
            RemoveBreathLinks();
            if (_elementOrigins != null) ClearTransformedElements();
        }
    }
}
