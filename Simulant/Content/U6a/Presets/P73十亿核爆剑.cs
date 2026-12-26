using Simulant.Core;
using Simulant.Core.Environment;
using Simulant.Game;
using Simulant.Game.FFCS.Client.System.Framework;
using Simulant.Simulation;
using Simulant.Simulation.Geometry;
using Simulant.Simulation.Mechanics;
using Simulant.Simulation.Options;
using Simulant.Simulation.Runtime;
using Simulant.Simulation.Timeline;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace Simulant.Content.U6a.Presets
{
    [PhaseSelectionOrder(7.3)]
    internal sealed class P73十亿核爆剑 : P7Preset
    {
        public override string Name => "P7-3 十亿核爆剑（核爆）";
        private const string OrderHint = "数字标 1、2、3 依次标出爆点。先去 1 的对面，注意钢铁或月环，每次炸完绕到下一颗的对面。";
        protected override string MoogleDescription => OrderHint + TrinityInstructions;
        public override string Description => OrderHint + "之后接两次三剑一体。";
        public override Type SimLogicType => typeof(十亿核爆剑Logic);
        public override List<SimOptionBase> Options { get; } = new List<SimOptionBase>
        {
            GuideOption(),
            PlayerOption(),
            BaitOrderOption()
        };
    }

    internal sealed class 十亿核爆剑Logic : P7ExerciseLogic
    {
        public 十亿核爆剑Logic(PluginHost host, SimPresetBase preset) : base(host, preset, 4)
        {
        }

        protected override SimTimeline BuildExercise()
        {
            const double start = 3;
            var timeline = new SimTimeline();
            timeline.At(start, () => Play(new GigaflareRound(this, start, 1, MainTankDirection).Build()), "第 1 轮十亿核爆剑");
            AddTrinity(timeline, 2, 30.19);
            Finish(timeline, 36);
            return timeline;
        }
    }

    internal abstract partial class P7ExerciseLogic
    {
        private readonly GameMarkers.TemporaryNumbers _gigaflareNumbers = new GameMarkers.TemporaryNumbers();
        private bool CanMarkGigaflares => Session.IsCurrentWorld && Session.Result != SimSessionResult.ZoneChanged
            && _host.ZoneService.IsInSimulatedTerritory && _host.FirewallEnabled;

        private void GigaflareMarks(Vector2[] impacts, int first, int end)
        {
            if (!CanMarkGigaflares || !Session.IsCurrentAttempt(Scheduler) || Session.Result.HasValue) return;
            try { _gigaflareNumbers.Show(impacts,first,end); }
            catch (Exception e) { _host.LogWarning("十亿核爆数字标显示失败，保留预兆和顺序提示。" + e.Message); }
        }

        private void RestoreGigaflareNumbers()
        {
            if (_gigaflareNumbers?.Active != true) return;
            try { _gigaflareNumbers.Restore(CanMarkGigaflares); }
            catch (Exception e) { _host.LogWarning("十亿核爆数字标复原失败。" + e.Message); }
        }

        private void GigaflareNotice(string text)
        {
            var scheduler = Scheduler;
            if (EntityManager.BlindPractice || !Session.IsCurrentAttempt(scheduler) || Session.Result.HasValue) return;
            try
            {
                GameInterop.Connection.RunInFrame(() =>
                {
                    if (Session.IsCurrentAttempt(scheduler) && !Session.Result.HasValue)
                        Framework.Instance.UIModule.ShowWideText(text);
                });
            }
            catch (Exception e) { _host.LogWarning("核爆横幅显示失败。" + e.Message); }
            try { GameChat.SendEcho("［十亿核爆］" + text); }
            catch (Exception e) { _host.LogWarning("核爆顺序提示失败。" + e.Message); }
        }

        // 以起读时的正面为 12 点。爆点与死亡轮回的三座塔相反，距场心 14 米。
        internal static Vector2[] GigaflareImpacts(Vector2 front, int first, int turn)
        {
            var spots = new[] { Relative(front,0,14), Relative(front,12.124356f,-7), Relative(front,-12.124356f,-7) };
            return Enumerable.Range(0,3).Select(i=>spots[(first+i*turn+3)%3]).ToArray();
        }

        protected sealed class GigaflareRound
        {
            private readonly P7ExerciseLogic _fight;
            private readonly double _offset;
            private readonly int _occurrence;
            private readonly Vector2 _front;

            internal GigaflareRound(P7ExerciseLogic fight, double offset, int occurrence, Vector2 front)
            {
                _fight = fight;
                _offset = offset;
                _occurrence = occurrence;
                _front = front;
            }

            internal SimTimeline Build()
            {
                var timeline = new SimTimeline();
                var ice = _fight.Ice();
                var turn = _fight.Random.Next(2) == 0 ? -1 : 1;
                var first = _fight.Random.Next(3);
                var impacts = GigaflareImpacts(_front,first,turn);
                var rotation = turn == 1 ? "顺时针" : "逆时针";
                var clocks = new[] { 12,4,8 };
                var order = string.Join(" → ",Enumerable.Range(0,3).Select(i=>clocks[(first+i*turn+3)%3]));
                var name = $"第 {_occurrence} 轮十亿核爆剑";
                var actions = new[] { ActionId.十亿核爆剑_第一击, ActionId.十亿核爆剑_第二击, ActionId.十亿核爆剑_第三击 };
                timeline.At(0, () => _fight.CastBoss(ActionId.十亿核爆剑_读条, 7.7f, _front), name + "本体读条");
                timeline.At(7.96, () => _fight.BossEffect(ActionId.十亿核爆剑_读条, _front), name + "读条结算");
                _fight.InOut(timeline, 0.933, 9.12, ice, _front, name);
                for (var i = 0; i < 3; i++)
                {
                    var round = i;
                    var impact = impacts[round];
                    var direction = Vector2.Normalize(impact - Center);
                    var cast = actions[round];
                    var hit = 8.99 + round * 4;
                    var moveStart = round == 0 ? 0.95 : hit - (round == 1 ? 3.7 : 3.85);
                    var safeRadius = round == 0 && ice ? 7.65f : _fight.UseMoogleGuide ? 9.4f : 11;
                    var safe = Center - direction * safeRadius;
                    // 三次读条同时开始。只错开同款预兆和数字标，不能平移命中时点。
                    timeline.At(0, () => _fight.CastAt(round, cast, impact, 0, 8.7f + round * 4, omenDelay:round),
                        name + $"第 {round + 1} 颗核爆读条");
                    timeline.At(round+.05, () =>
                    {
                        _fight.GigaflareMarks(impacts,0,round+1);
                        if (round == 2)
                        {
                            _fight.BlindCue("［十亿核爆］起读正面为 12 点　爆点 " + order, banner:false);
                            _fight.GigaflareNotice("起读正面为 12 点　爆点 " + order + "　" + rotation + "绕");
                        }
                    }, name + $"显示第 {round + 1} 个数字标");
                    timeline.At(moveStart, () =>
                    {
                        if (round == 0)
                            _fight.GigaflareNotice("1 号先爆，去 1 号对面，注意钢铁或月环");
                        else
                            _fight.GigaflareNotice(round+" 号已爆　"+rotation+"去 "+(round+1)+" 号对面");
                        if (_fight.UseMoogleGuide && round > 0)
                        {
                            var via = Center - Vector2.Normalize(impacts[round-1] + impact - 2 * Center) * 9.4f;
                            foreach (var slot in Slots.Where(s => s != _fight._self))
                                _fight.Party[slot].MoveForMechanic(SimPosition.Ellipse(safe, .12f), new[] { via },
                                    _fight.Origin + _offset + hit - .15, _fight.Origin + _offset + hit + .22);
                            return;
                        }
                        foreach (var slot in Slots)
                            _fight.Move(slot, safe, _offset + hit - 0.15, _offset + hit + 0.22, _fight.UseMoogleGuide ? .12f : round == 0 && ice ? 0.15f : 0.35f, urgent: round != 0);
                    }, name + $"远离第 {round + 1} 颗核爆");
                    timeline.At(hit, () =>
                    {
                        var snapshot = PartySnapshot.Capture(_fight.Party);
                        _fight.PointEffect(round, cast, impact, snapshot.Members.Select(member => member.Actor));
                        _fight.GigaflareMarks(impacts,round+1,3);
                        // 宝宝椅以距核爆中心 21 米作为衰减后伤害的常数段。
                        var unsafeArea = ActionArea.Circle(21);
                        var tooClose = snapshot.InArea(unsafeArea, impact).Select(member => member.Slot).ToArray();
                        if (tooClose.Length == 0)
                            return;
                        var label = name + $"／第 {round + 1} 颗核爆";
                        _fight.Report(MechanicError.Rule(label, tooClose, "距离爆点不足 21 米。").WithAttribution(tooClose));
                    }, name + $"第 {round + 1} 颗核爆结算");
                }
                timeline.At(17.9,_fight.RestoreGigaflareNumbers,name+"恢复原数字标");
                return timeline;
            }
        }
    }
}
